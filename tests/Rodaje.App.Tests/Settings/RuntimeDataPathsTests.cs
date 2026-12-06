using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Media;
using Rodaje.App.Services.Settings;
using Rodaje.App.Tests.Support;
using Rodaje.Media;
using Rodaje.Media.Proxies;
using Rodaje.Media.RenderCache;
using Rodaje.Render.Shaders;

namespace Rodaje.App.Tests.Settings;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RuntimePathEnvironmentGroup
{
    public const string Name = "Runtime paths (process environment)";
}

[Collection(RuntimePathEnvironmentGroup.Name)]
public sealed class RuntimeDataPathsTests
{
    [Fact]
    public void DefaultsAreProductSpecificAndDoNotTouchExistingUpstreamData()
    {
        using var environment = new DataEnvironment(null, null, null);
        string root = AppDataPaths.Root;
        Assert.True(Path.IsPathFullyQualified(root));
        Assert.Equal("RodajeEN", Path.GetFileName(root));
        Assert.Equal(Path.Combine(root, SettingsStore.FileName), SettingsStore.DefaultPath);
        Assert.Equal(Path.Combine(root, "instancias"), InstanceRegistry.DefaultDirectory);
        Assert.Equal(Path.Combine(root, "cache"), ClipVisualsOptions.DefaultCacheDirectory);
        Assert.Equal(Path.Combine(root, "cache", "shaders"), ShaderCache.DefaultDirectory);
        Assert.Equal(Path.Combine(root, "proxies"), ProxyStore.DefaultDirectory);
        Assert.Equal(Path.Combine(root, "render"), RenderCacheStore.DefaultDirectory);
        Assert.Equal(Path.Combine(root, "fallos"), CrashReporter.DefaultFolder);
        if (OperatingSystem.IsWindowsVersionAtLeast(7))
        {
            Assert.Equal(Path.Combine(root, "gpu-perfil.json"), Rodaje.Media.Gpu.GpuProfileReader.DefaultCachePath());
        }

        string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments, Environment.SpecialFolderOption.DoNotVerify);
        Assert.Equal(string.IsNullOrEmpty(documents) ? Path.Combine(root, "Salas") : Path.Combine(documents, "RodajeEN", "Salas"),
            CollabNetwork.DefaultRoomsFolder(null));
    }

    [Theory]
    [InlineData("en", "Default: ", "If an error report was saved")]
    [InlineData("es", "Predeterminada: ", "Si se guardó un informe")]
    public void PortableOverridesAndExplicitLocationsKeepTheirPrecedence(string language, string hintPrefix, string noReportText)
    {
        using var scratch = new TempDirectory();
        string old = scratch.File("Rodaje");
        Directory.CreateDirectory(old);
        string marker = Path.Combine(old, SettingsStore.FileName);
        File.WriteAllText(marker, "{}");
        string portable = scratch.File("Dữ liệu {0}");
        string proxies = scratch.File("Proxy riêng");
        string render = scratch.File("Render riêng");

        using (var environment = new DataEnvironment(portable, " ", null))
        {
            Assert.Equal(portable, AppDataPaths.Root);
            Assert.Equal(Path.Combine(portable, "proxies"), ProxyStore.DefaultDirectory);
            Assert.Equal(Path.Combine(portable, "render"), RenderCacheStore.DefaultDirectory);
            Assert.Equal(Path.Combine(portable, "cache", "shaders"), ShaderCache.DefaultDirectory);
            Assert.Equal(Path.Combine(portable, "instancias"), InstanceRegistry.DefaultDirectory);
            string rooms = Path.Combine(portable, "Salas");
            Assert.Equal(rooms, CollabNetwork.DefaultRoomsFolder(null));
            Assert.Equal(rooms, CollabNetwork.DefaultRoomsFolder(new AppSettings { CollabRoomsFolder = "relative" }));
            string explicitlyChosen = scratch.File("Phòng đã chọn");
            Assert.Equal(explicitlyChosen, CollabNetwork.DefaultRoomsFolder(new AppSettings { CollabRoomsFolder = explicitlyChosen }));

            var locale = new UiText(language);
            Assert.Equal(hintPrefix + rooms, locale.Format("Preferences.Collab.RoomsFolderHint", rooms));
            string absent = UnexpectedErrorNotice.Describe(null, locale);
            string report = Path.Combine(CrashReporter.DefaultFolder, "Báo cáo {0}.txt");
            Assert.Contains(noReportText, absent, StringComparison.Ordinal);
            Assert.Contains(Path.Combine(portable, "fallos"), absent, StringComparison.Ordinal);
            Assert.Contains(report, UnexpectedErrorNotice.Describe(report, locale), StringComparison.Ordinal);
            Assert.False(Directory.Exists(portable));
            Assert.Equal("{}", File.ReadAllText(marker));
        }

        using (var environment = new DataEnvironment(portable, proxies, render))
        {
            Assert.Equal(proxies, ProxyStore.DefaultDirectory);
            Assert.Equal(render, RenderCacheStore.DefaultDirectory);
            Assert.Equal(proxies, new ProxyStore().Directory);
            Assert.Equal(scratch.File("Explicit proxy"), new ProxyStore(scratch.File("Explicit proxy")).Directory);
            Assert.Equal(scratch.File("Explicit render"), new RenderCacheStore(scratch.File("Explicit render")).Directory);
        }
    }

    private sealed class DataEnvironment : IDisposable
    {
        private static readonly string[] Names = [EnvironmentVariables.Datos, EnvironmentVariables.Proxies, EnvironmentVariables.Render];
        private readonly string?[] _old = [.. Names.Select(Environment.GetEnvironmentVariable)];

        internal DataEnvironment(string? data, string? proxy, string? render)
        {
            Environment.SetEnvironmentVariable(Names[0], data);
            Environment.SetEnvironmentVariable(Names[1], proxy);
            Environment.SetEnvironmentVariable(Names[2], render);
        }

        public void Dispose()
        {
            for (int i = 0; i < Names.Length; i++)
            {
                Environment.SetEnvironmentVariable(Names[i], _old[i]);
            }
        }
    }
}
