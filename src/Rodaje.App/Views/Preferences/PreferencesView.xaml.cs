using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Rodaje.App.Localization;
using Rodaje.App.Services;
using Rodaje.App.Services.Collab;
using Rodaje.App.Services.Crashes;
using Rodaje.App.Services.Format;
using Rodaje.App.Services.Settings;
using Rodaje.App.Services.Shortcuts;
using Rodaje.App.Services.Updates;
using Rodaje.App.Shell;
using Rodaje.App.Theme;
using Rodaje.App.Views.Inspector;
using Rodaje.App.Views.Relink;
using Rodaje.Engine.Timeline;

namespace Rodaje.App.Views.Preferences;

internal sealed partial class PreferencesView : UserControl
{
    private PreferencesViewModel? _model;
    private ShortcutRegistry? _registry;
    private PersonalizationDraft? _draft;
    private WorkspaceProfile? _currentWorkspace;
    private uint? _accent;
    private string? _pendingWorkspaceName;
    private bool _loading;
    private CancellationTokenSource? _relayProbe;

    private readonly UiText _uiText = UiText.Current;

    public string UiLanguageLabel => _uiText.Get("Preferences.Language");

    public string UiLanguageHint => _uiText.Get("Preferences.LanguageHint");

    public string StillCaptureFolderLabel => _uiText.Get("Export.Still.CaptureFolder");

    public string StillCaptureFolderHint => _uiText.Format("Export.Still.CaptureFolderHint", Export.Logic.StillCaptureNaming.DefaultSubfolder);

    public string UpdateSettingsTitle => _uiText.Get("Updates.SettingsTitle");

    public string UpdateSettingsToggle => _uiText.Get("Updates.SettingsToggle");

    public string UpdateSettingsHelp => new UpdateDisplayText(_uiText).SettingsHelp;

    public string AutomaticProxyHelp => _uiText.Get("Preferences.Proxy.AutomaticHelp");

    private readonly PreferencesPageText _pageDisplay;

    public string PrefGeneralTab => _pageDisplay.Get("GeneralTab");

    public string PrefLinkedAudio => _pageDisplay.Get("LinkedAudio");

    public string PrefStillDuration => _pageDisplay.Get("StillDuration");

    public string PrefSeconds => _pageDisplay.Get("Seconds");

    public string PrefAutosaveTitle => _pageDisplay.Get("AutosaveTitle");

    public string PrefAutosaveInterval => _pageDisplay.Get("AutosaveInterval");

    public string PrefAutosaveHelp => _pageDisplay.Get("AutosaveHelp");

    public string PrefGeneratedFolder => _pageDisplay.Get("GeneratedFolder");

    public string PrefBesideProject => _pageDisplay.Get("BesideProject");

    public string PrefPathMapping => _pageDisplay.Get("PathMapping");

    public string PrefPathMappingHelp => _pageDisplay.Get("PathMappingHelp");

    public string PrefPerformanceTab => _pageDisplay.Get("PerformanceTab");

    public string PrefPreviewProxy => _pageDisplay.Get("PreviewProxy");

    public string PrefGenerateProxies => _pageDisplay.Get("GenerateProxies");

    public string PrefPreviewQuality => _pageDisplay.Get("PreviewQuality");

    public string PrefTenBit => _pageDisplay.Get("TenBit");

    public string PrefHdr => _pageDisplay.Get("Hdr");

    public string PrefGpu => _pageDisplay.Get("Gpu");

    public string PrefGpuHelp => _pageDisplay.Get("GpuHelp");

    public string PrefCacheTitle => _pageDisplay.Get("CacheTitle");

    public string PrefCacheMode => _pageDisplay.Get("CacheMode");

    public string PrefCacheFolder => _pageDisplay.Get("CacheFolder");

    public string PrefCacheLimit => _pageDisplay.Get("CacheLimit");

    public string PrefClearCache => _pageDisplay.Get("ClearCache");

    public string PrefCacheHelp => _pageDisplay.Get("CacheHelp");

    public string PrefKeyboardTab => _pageDisplay.Get("KeyboardTab");

    public string PrefKeyboardStyle => _pageDisplay.Get("KeyboardStyle");

    private readonly PreferencesAppearanceText _appearanceDisplay;

    public string PrefAppearancePersonalization => _appearanceDisplay.Get("Personalization");

    public string PrefAppearanceAppearance => _appearanceDisplay.Get("Appearance");

    public string PrefAppearanceTheme => _appearanceDisplay.Get("Theme");

    public string PrefAppearanceCreamCredit => _appearanceDisplay.Get("CreamCredit");

    public string PrefAppearanceAccent => _appearanceDisplay.Get("Accent");

    public string PrefAppearanceScale => _appearanceDisplay.Get("Scale");

    public string PrefAppearanceTimelineFont => _appearanceDisplay.Get("TimelineFont");

    public string PrefAppearanceNewProject => _appearanceDisplay.Get("NewProject");

    public string PrefAppearanceVideoTracks => _appearanceDisplay.Get("VideoTracks");

    public string PrefAppearanceAudioTracks => _appearanceDisplay.Get("AudioTracks");

    public string PrefAppearanceAspect => _appearanceDisplay.Get("Aspect");

    public string PrefAppearanceResolution => _appearanceDisplay.Get("Resolution");

    public string PrefAppearanceFrameRate => _appearanceDisplay.Get("FrameRate");

    public string PrefAppearanceProjectFolder => _appearanceDisplay.Get("ProjectFolder");

    public string PrefAppearanceLastFolder => _appearanceDisplay.Get("LastFolder");

    private readonly ThemeEditorText _themeEditorDisplay;

    private (string Name, string Spec) ThemeFilter => (_themeEditorDisplay.Get("FileType"), "*" + Themes.Extension);

    public string ThemeEditorTab => _themeEditorDisplay.Get("Tab");

    public string ThemeEditorDuplicate => _themeEditorDisplay.Get("Duplicate");

    public string ThemeEditorRename => _themeEditorDisplay.Get("Rename");

    public string ThemeEditorNewName => _themeEditorDisplay.Get("NewName");

    public string ThemeEditorDelete => _themeEditorDisplay.Get("Delete");

    public string ThemeEditorReset => _themeEditorDisplay.Get("Reset");

    public string ThemeEditorResetTip => _themeEditorDisplay.Get("ResetTip");

    public string ThemeEditorImport => _themeEditorDisplay.Get("Import");

    public string ThemeEditorExport => _themeEditorDisplay.Get("Export");

    private readonly PersonalProfileText _profileDisplay;

    private (string Name, string Spec) ProfileFilter => (_profileDisplay.Get("FileType"), "*" + PersonalProfile.Extension);

    public string ProfileTitle => _profileDisplay.Get("Title");

    public string ProfileHelp => _profileDisplay.Get("Help");

    public string ProfileExport => _profileDisplay.Get("Export");

    public string ProfileImport => _profileDisplay.Get("Import");

    public string ProfileResetOpen => _profileDisplay.Get("ResetOpen");

    public string ProfileResetConfirm => _profileDisplay.Get("ResetConfirm");

    public string ProfileReset => _profileDisplay.Get("Reset");

    private readonly CollabPreferencesText _collabDisplay;

    public string PrefCollabTab => _collabDisplay.Get("Tab");

    public string PrefCollabRelayTitle => _collabDisplay.Get("RelayTitle");

    public string PrefCollabRelayRoute => _collabDisplay.Get("RelayRoute");

    public string PrefCollabRelayAddress => _collabDisplay.Get("RelayAddress");

    public string PrefCollabProbe => _collabDisplay.Get("Probe");

    public string PrefCollabRelayOnly => _collabDisplay.Get("RelayOnly");

    public string PrefCollabRelayOnlyHelp => _collabDisplay.Get("RelayOnlyHelp");

    public string PrefCollabIdentity => _collabDisplay.Get("Identity");

    public string PrefCollabAlias => _collabDisplay.Get("Alias");

    public string PrefCollabAliasHint => _collabDisplay.Get("AliasHint");

    public string PrefCollabRoomsFolder => _collabDisplay.Get("RoomsFolder");

    public string PrefCollabRoomsFolderHint => _uiText.Format("Preferences.Collab.RoomsFolderHint", CollabNetwork.DefaultRoomsFolder(null));

    public string PrefCollabBrowse => _collabDisplay.Get("Browse");

    public string PrefCollabOriginals => _collabDisplay.Get("Originals");

    public string PrefCollabCap => _collabDisplay.Get("Cap");

    public string PrefCollabOriginalsHelp => _collabDisplay.Get("OriginalsHelp");

    public string WorkspaceSectionLabel => _uiText.Get("Shell.Menu.Node.WorkspaceMenu");

    public string WorkspaceLayoutLabel => WorkspaceDisplay.Get(_uiText, "Layout");

    public string WorkspaceNamePlaceholder => WorkspaceDisplay.Get(_uiText, "NamePlaceholder");

    public string WorkspaceNameAccessible => WorkspaceDisplay.Get(_uiText, "Name");

    public string WorkspaceSaveCurrentLabel => WorkspaceDisplay.Get(_uiText, "SaveCurrent");

    public string WorkspaceResetLabel => WorkspaceDisplay.Get(_uiText, "Reset");

    public string WorkspaceResetHint => WorkspaceDisplay.Format(_uiText, "ResetTip", _uiText.Get("Workspace.Factory." + WorkspaceProfiles.EditingId));

    internal string SelectedUiLanguage =>
        UiText.PreferenceLanguage((UiLanguageBox.SelectedItem as ComboBoxItem)?.Tag as string);

    public PreferencesView()
    {
        _pageDisplay = new PreferencesPageText(_uiText);
        _appearanceDisplay = new PreferencesAppearanceText(_uiText);
        _themeEditorDisplay = new ThemeEditorText(_uiText);
        _profileDisplay = new PersonalProfileText(_uiText);
        _collabDisplay = new CollabPreferencesText(_uiText);
        InitializeComponent();
        RenderCacheFolderBox.PlaceholderText = Rodaje.Media.RenderCache.RenderCacheStore.DefaultDirectory;
        StillImageDurationBox.NumberFormatter = new TypedNumberFormatter(1, _uiText.NumberFormat);
        AutosaveMinutesBox.NumberFormatter = new TypedNumberFormatter(0, _uiText.NumberFormat);
        RenderCacheCapBox.NumberFormatter = new TypedNumberFormatter(1, _uiText.NumberFormat);
        VideoTracksBox.NumberFormatter = new TypedNumberFormatter(0, _uiText.NumberFormat);
        AudioTracksBox.NumberFormatter = new TypedNumberFormatter(0, _uiText.NumberFormat);
        CollabOriginalCapBox.NumberFormatter = new TypedNumberFormatter(1, _uiText.NumberFormat);
        PreferencesPageText display = _pageDisplay;
        ProxyUsageBox.ItemsSource = display.ProxyModes();
        PreviewQualityBox.ItemsSource = display.PreviewQualities();
        TenBitViewerBox.ItemsSource = display.TenBitModes();
        HdrViewerBox.ItemsSource = display.HdrModes();
        RenderCacheModeBox.ItemsSource = display.CacheModes();
        ShortcutPresetBox.ItemsSource = display.KeyboardStyles();
        CollabRelayBox.Items.Add(_collabDisplay.Get("DefaultRelay"));
        CollabRelayBox.Items.Add(_collabDisplay.Get("CustomRelay"));
        ScaleBox.ItemsSource = _appearanceDisplay.Scales();
        TimelineFontBox.ItemsSource = _appearanceDisplay.TimelineFonts();
        AspectBox.ItemsSource = _appearanceDisplay.Aspects();
        ResolutionBox.ItemsSource = ProjectFormats.Resolutions.Select(value => value.Label).ToArray();
        FrameRateBox.ItemsSource = _appearanceDisplay.FrameRates();

        Loaded += (_, _) =>
        {
            if (XamlRoot is { } root)
            {
                FitHeight(root, null);
                root.Changed += FitHeight;
            }
        };
        Unloaded += (_, _) =>
        {
            if (XamlRoot is { } root)
            {
                root.Changed -= FitHeight;
            }
        };
    }

    /// <summary>Alto fijo de las pestañas, pero que quepa en la ventana: si no, el diálogo añade su propio desplazamiento.</summary>
    private void FitHeight(XamlRoot root, XamlRootChangedEventArgs? args) => Tabs.Height = PreferencesViewModel.TabsHeight(root.Size.Height);

    /// <summary>El espacio de trabajo elegido en la pestaña, para que la ventana lo aplique al guardar.</summary>
    public string? WorkspaceToApply { get; private set; }

    /// <summary>Se confirmó un perfil importado o «Restablecer todo»: la ventana debe guardar los atajos y releer los espacios.</summary>
    public bool ProfileImported { get; private set; }

    public void Attach(AppSettings settings, ShortcutRegistry registry, WorkspaceProfile currentWorkspace)
    {
        _model = new PreferencesViewModel(settings);
        _registry = registry;
        _draft = new PersonalizationDraft(settings, registry);
        _currentWorkspace = currentWorkspace;
        _loading = true;
        string tag = UiText.PreferenceLanguage(settings.UiLanguage);
        UiLanguageBox.SelectedItem = UiLanguageBox.Items.OfType<ComboBoxItem>()
            .First(item => string.Equals(item.Tag as string, tag, StringComparison.Ordinal));
        VideoTracksBox.Value = _model.VideoTracks;
        AudioTracksBox.Value = _model.AudioTracks;
        LinkedAudioTracksPanel.Children.Clear();
        foreach (int number in Enumerable.Range(1, NewProjectTracks.Max))
        {
            LinkedAudioTracksPanel.Children.Add(new CheckBox
            {
                Content = _pageDisplay.VideoTrack(number),
                Tag = number,
                IsChecked = _model.LinkedAudioVideoTracks.Contains(number),
            });
        }
        AutoProxiesBox.IsChecked = _model.GenerateProxies;
        GeneratedFolderBox.Text = _model.GeneratedMediaFolder;
        StillImageDurationBox.Value = _model.StillImageDurationSeconds;
        StillCaptureFolderBox.Text = _model.StillCaptureFolder;
        PathMappingsBox.Text = _model.PathMappings;
        AutosaveMinutesBox.Value = _model.AutosaveMinutes;
        CheckUpdatesBox.IsChecked = _model.CheckForUpdates;
        ProxyUsageBox.SelectedIndex = (int)_model.ProxyUsage;
        PreviewQualityBox.SelectedIndex = (int)_model.PreviewQuality;
        TenBitViewerBox.SelectedIndex = (int)_model.TenBitViewer;
        HdrViewerBox.SelectedIndex = (int)_model.HdrViewer;
        GpuAdapterBox.Items.Clear();
        IReadOnlyList<string> gpus = PreferencesViewModel.GpuAdapterOptions(OperatingSystem.IsWindowsVersionAtLeast(7)
            ? Rodaje.Media.Gpu.GpuProfileReader.Current.Adapters.Where(a => !a.IsSoftware).Select(a => a.Name) : Enumerable.Empty<string>(), _model.GpuAdapter);
        PreferencesPageText display = _pageDisplay;
        for (int i = 0; i < gpus.Count; i++)
        {
            GpuAdapterBox.Items.Add(display.GpuLabel(i, gpus[i]));
        }

        GpuAdapterBox.SelectedIndex = Math.Max(0, gpus.Skip(1).ToList().FindIndex(n => string.Equals(n, _model.GpuAdapter, StringComparison.OrdinalIgnoreCase)) + 1);
        ShortcutPresetBox.SelectedIndex = (int)_model.ShortcutPreset;
        RenderCacheModeBox.SelectedIndex = (int)_model.RenderCacheMode;
        RenderCacheFolderBox.Text = _model.RenderCacheFolder;
        RenderCacheCapBox.Value = _model.RenderCacheCapGb;
        CollabOriginalCapBox.Value = _model.CollabOriginalCapGb;
        CollabRelayUrlBox.Text = _model.CollabRelayUrl;
        CollabRelayBox.SelectedIndex = _model.CollabRelayUrl.Length > 0 ? 1 : 0;
        CollabRelayOnlyBox.IsChecked = _model.CollabRelayOnly;
        CollabAliasBox.Text = _model.CollabAlias;
        CollabRoomsFolderBox.Text = _model.CollabRoomsFolder;
        LoadPersonalization(settings);
        _loading = false;
    }

    /// <summary>«Borrar el render en caché»: devuelve los bytes liberados; nulo sin render en caché.</summary>
    public Func<long>? ClearRenderCache { get; set; }

    private void OnClearRenderCacheClick(object sender, RoutedEventArgs e)
    {
        if (ClearRenderCache is not { } clear)
        {
            return;
        }

        RenderCacheClearButton.IsEnabled = false;
        long freed = clear();
        RenderCacheClearText.Text = _pageDisplay.Freed(freed);
        RenderCacheClearButton.IsEnabled = true;
    }

    // Colaboración

    private void OnCollabRelayChanged(object sender, SelectionChangedEventArgs e)
    {
        CollabRelayOwnPanel.Visibility = CollabRelayBox.SelectedIndex == 1 ? Visibility.Visible : Visibility.Collapsed;
        UpdateCollabRelayHint();
    }

    private void OnCollabRelayUrlChanged(object sender, TextChangedEventArgs e)
    {
        CollabRelayProbeText.Text = "";
        UpdateCollabRelayHint();
    }

    private void UpdateCollabRelayHint()
    {
        if (CollabRelayBox.SelectedIndex != 1 || CollabNetwork.TryNormalizeRelayAddress(CollabRelayUrlBox.Text, out _, out RelayAddressIssue? problem))
        {
            CollabRelayUrlHint.Visibility = Visibility.Collapsed;
        }
        else
        {
            CollabRelayUrlHint.Text = _collabDisplay.AddressProblem(problem);
            CollabRelayUrlHint.Visibility = Visibility.Visible;
        }
    }

    private void OnCollabRelayProbeClick(object sender, RoutedEventArgs e)
    {
        if (_relayProbe is { } probing)
        {
            probing.Cancel();
            return;
        }

        if (!CollabNetwork.TryNormalizeRelayAddress(CollabRelayUrlBox.Text, out string? url, out RelayAddressIssue? problem) || url is null)
        {
            CollabRelayProbeText.Text = _collabDisplay.AddressProblem(problem);
            return;
        }

        var cancel = new CancellationTokenSource();
        _relayProbe = cancel;
        CollabRelayProbeButton.Content = _collabDisplay.Get("Cancel");
        CollabRelayProbeText.Text = _collabDisplay.Get("Testing");
        UiTask.Run(ProbeCollabRelayAsync(url, cancel));
    }

    // La petición sale de la interfaz y vuelve con el texto: no se bloquea ni se manda nada del usuario (solo la versión de Rodaje en la cabecera).
    private async Task ProbeCollabRelayAsync(string url, CancellationTokenSource cancel)
    {
        string text;
        try
        {
            text = _collabDisplay.Probe(await CollabNetwork.ProbeOutcomeAsync(new Uri(url), cancel.Token));
        }
        catch (OperationCanceledException)
        {
            text = _collabDisplay.Get("Canceled");
        }
        finally
        {
            if (ReferenceEquals(_relayProbe, cancel))
            {
                _relayProbe = null;
            }

            CollabRelayProbeButton.Content = PrefCollabProbe;
            cancel.Dispose();
        }

        CollabRelayProbeText.Text = text;
    }

    private void OnCollabRoomsFolderClick(object sender, RoutedEventArgs e)
    {
        if (FolderDialog.Pick(Owner(), _collabDisplay.Get("FolderPicker"), Directory.Exists(CollabRoomsFolderBox.Text) ? CollabRoomsFolderBox.Text : null) is { } picked)
        {
            CollabRoomsFolderBox.Text = picked;
        }
    }

    public void Apply()
    {
        if (_model is not { } model || _draft is not { } draft || _registry is not { } registry) return;
        bool profileChanges = draft.HasProfileChanges;
        draft.Commit(model.Settings, registry);
        ProfileImported = profileChanges;
        model.StillImageDurationSeconds = double.IsFinite(StillImageDurationBox.Value) ? StillImageDurationBox.Value : Rodaje.Core.Model.MediaRef.DefaultStillImageDurationSeconds;
        model.StillCaptureFolder = StillCaptureFolderBox.Text;
        model.PathMappings = PathMappingsBox.Text;
        model.AutosaveMinutes = double.IsFinite(AutosaveMinutesBox.Value) ? (int)Math.Round(AutosaveMinutesBox.Value) : Rodaje.Core.Serialization.AutosaveSchedule.DefaultIntervalMinutes;
        model.CheckForUpdates = CheckUpdatesBox.IsChecked == true;
        model.GenerateProxies = AutoProxiesBox.IsChecked == true;
        model.GeneratedMediaFolder = GeneratedFolderBox.Text;
        model.ProxyUsage = (ProxyUsage)Math.Max(0, ProxyUsageBox.SelectedIndex);
        model.PreviewQuality = (PreviewQuality)Math.Max(0, PreviewQualityBox.SelectedIndex);
        model.TenBitViewer = (TenBitViewer)Math.Max(0, TenBitViewerBox.SelectedIndex);
        model.HdrViewer = (HdrViewer)Math.Max(0, HdrViewerBox.SelectedIndex);
        model.GpuAdapter = GpuAdapterBox.SelectedIndex > 0 ? GpuAdapterBox.SelectedItem as string ?? "" : "";
        model.RenderCacheMode = (Services.RenderCache.RenderCacheMode)Math.Max(0, RenderCacheModeBox.SelectedIndex);
        model.RenderCacheFolder = RenderCacheFolderBox.Text;
        model.RenderCacheCapGb = RenderCacheCapBox.Value;
        model.CollabOriginalCapGb = CollabOriginalCapBox.Value;
        model.CollabRelayUrl = CollabRelayBox.SelectedIndex == 1 ? CollabRelayUrlBox.Text : "";
        model.CollabRelayOnly = CollabRelayOnlyBox.IsChecked == true;
        model.CollabAlias = CollabAliasBox.Text;
        model.CollabRoomsFolder = CollabRoomsFolderBox.Text;
        _relayProbe?.Cancel();
        model.SetLinkedAudioVideoTracks(LinkedAudioTracksPanel.Children.OfType<CheckBox>()
            .Where(checkBox => checkBox.IsChecked == true)
            .Select(checkBox => (int)checkBox.Tag));

        AppSettings s = model.Settings;
        WritePersonalization(s);
        if (_pendingWorkspaceName is { } name && _currentWorkspace is { } current)
        {
            WorkspaceToApply = WorkspaceProfiles.SaveCurrent(s, name, current).Id;
        }
        else if (WorkspaceBox.SelectedItem is WorkspaceChoice chosen && (chosen.Profile.Id != s.Workspace || profileChanges))
        {
            WorkspaceToApply = chosen.Profile.Id;
        }

        draft.CommitThemes(ThemeResources.Store);
        s.Normalize();
        ThemeResources.TimelineFontScale = Personalization.FontFactor(s.TimelineFontSize);
        ThemeResources.ApplyCurrent(s);
    }

    /// <summary>Lo de la pestaña Personalización (y el estilo de teclado, que viaja en el perfil) a <paramref name="s"/>.</summary>
    private void WritePersonalization(AppSettings s)
    {
        s.DefaultVideoTracks = double.IsFinite(VideoTracksBox.Value) ? (int)VideoTracksBox.Value : NewProjectTracks.Default.Video;
        s.DefaultAudioTracks = double.IsFinite(AudioTracksBox.Value) ? (int)AudioTracksBox.Value : NewProjectTracks.Default.Audio;
        s.ShortcutPreset = (ShortcutPreset)Math.Max(0, ShortcutPresetBox.SelectedIndex);
        s.Theme = ThemeBox.SelectedItem is ThemeChoice choice ? choice.Setting : Themes.GraphiteName;
        s.AccentColor = _accent is { } accent ? Personalization.ToHex(accent) : null;
        s.UiScale = Personalization.Scales[Math.Max(0, ScaleBox.SelectedIndex)];
        s.TimelineFontSize = (TimelineFontSize)Math.Max(0, TimelineFontBox.SelectedIndex);
        s.DefaultProjectAspect = ProjectFormats.Aspects[Math.Max(0, AspectBox.SelectedIndex)].Label;
        s.DefaultProjectShortSide = ProjectFormats.Resolutions[Math.Max(0, ResolutionBox.SelectedIndex)].ShortSide;
        s.DefaultProjectFrameRate = ProjectFormats.FrameRates[Math.Max(0, FrameRateBox.SelectedIndex)].Rate;
        s.DefaultProjectFolder = ProjectFolderBox.Text;
    }

    /// <summary>Tras importar un perfil o «Restablecer todo»: los controles muestran la copia pendiente y la app la previsualiza.</summary>
    private void ShowDraft(AppSettings s)
    {
        _loading = true;
        VideoTracksBox.Value = s.DefaultVideoTracks;
        AudioTracksBox.Value = s.DefaultAudioTracks;
        ShortcutPresetBox.SelectedIndex = (int)s.ShortcutPreset;
        _pendingWorkspaceName = null;
        SaveWorkspaceButton.Content = WorkspaceSaveCurrentLabel;
        LoadPersonalization(s);
        _loading = false;
        Preview(PreviewTheme());
    }

    /// <summary>Para la autoprueba: abre una pestaña y previsualiza un tema por su nombre.</summary>
    internal void ShowForSelfTest(int tab, string? themeName)
    {
        Tabs.SelectedIndex = tab;
        if (themeName is not null)
        {
            ThemeBox.SelectedItem = ThemeBox.Items.Cast<ThemeChoice>().First(c => c.Setting == themeName);
        }
    }

    /// <summary>Cancelar: fuera la vista previa, los temas editados, borrados o renombrados y lo importado o restablecido.</summary>
    public void Discard()
    {
        _relayProbe?.Cancel();
        if (_model is not { } model) return;
        ThemeResources.Store.Load();
        ThemeResources.ApplyCurrent(model.Settings);
    }

    private sealed record ThemeChoice(string Setting, string Label)
    {
        public override string ToString() => Label;
    }

    // El texto del desplegable sale de ToString: con Native AOT el enlace por reflexión no ve las propiedades.
    private sealed record WorkspaceChoice(WorkspaceProfile Profile, string Label)
    {
        public override string ToString() => Label;
    }

    private void LoadPersonalization(AppSettings s)
    {
        _accent = s.Accent;
        FillThemeBoxes(s.Theme);
        AccentPanel.Children.Clear();
        foreach ((string fallback, uint argb) in Personalization.AccentPalette)
        {
            uint color = argb;
            var swatch = new Button
            {
                Width = 28, Height = 28, Padding = new Thickness(0), Background = new SolidColorBrush(ThemeResources.ToColor(color)),
                BorderBrush = ThemeResources.Brush("ControlBorderBrush"), BorderThickness = new Thickness(1),
            };
            string name = _appearanceDisplay.Swatch(argb, fallback);
            ToolTipService.SetToolTip(swatch, name);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(swatch, name);
            swatch.Click += (_, _) => SetAccent(color);
            AccentPanel.Children.Add(swatch);
        }

        var custom = new Button { Content = _appearanceDisplay.Get("CustomAccent") };
        var picker = new ColorPicker { IsAlphaEnabled = false, IsMoreButtonVisible = false, IsColorPreviewVisible = false, Color = ThemeResources.ToColor(_accent ?? ThemeResources.Current.Color("AccentBrush")) };
        picker.ColorChanged += (_, e) => SetAccent(ThemeResources.ToArgb(e.NewColor));
        custom.Flyout = new Flyout { Content = picker };
        AccentPanel.Children.Add(custom);
        var fromTheme = new Button { Content = _appearanceDisplay.Get("ThemeAccent") };
        fromTheme.Click += (_, _) => SetAccent(null);
        AccentPanel.Children.Add(fromTheme);
        UpdateAccentNote();

        ScaleBox.SelectedIndex = Math.Max(0, Personalization.Scales.ToList().IndexOf(s.UiScale));
        TimelineFontBox.SelectedIndex = (int)s.TimelineFontSize;
        FillWorkspaces(s);
        AspectBox.SelectedIndex = Math.Max(0, ProjectFormats.Aspects.ToList().FindIndex(a => a.Label == s.DefaultProjectAspect));
        ResolutionBox.SelectedIndex = Math.Max(0, ProjectFormats.Resolutions.ToList().FindIndex(r => r.ShortSide == s.DefaultProjectShortSide));
        FrameRateBox.SelectedIndex = Math.Max(0, ProjectFormats.FrameRates.ToList().FindIndex(r => r.Rate == s.DefaultProjectFrameRate));
        ProjectFolderBox.Text = s.DefaultProjectFolder ?? "";
    }

    private void FillThemeBoxes(string? selected)
    {
        bool loading = _loading;
        _loading = true;
        ThemeBox.Items.Clear();
        EditThemeBox.Items.Clear();
        foreach (ThemeDefinition theme in Themes.BuiltIn.Concat(ThemeResources.Store.Own))
        {
            ThemeBox.Items.Add(new ThemeChoice(theme.Name, _appearanceDisplay.Theme(theme)));
            EditThemeBox.Items.Add(new ThemeChoice(theme.Name, Themes.IsBuiltIn(theme.Name) ? _appearanceDisplay.Theme(theme) : theme.Name));
        }

        ThemeBox.Items.Add(new ThemeChoice(Personalization.FollowWindowsTheme, _appearanceDisplay.Get("FollowWindows")));
        ThemeBox.SelectedIndex = Math.Max(0, ThemeBox.Items.Cast<ThemeChoice>().ToList().FindIndex(c => string.Equals(c.Setting, selected, StringComparison.OrdinalIgnoreCase)));
        string edit = selected is null || selected == Personalization.FollowWindowsTheme ? Themes.GraphiteName : selected;
        EditThemeBox.SelectedIndex = Math.Max(0, EditThemeBox.Items.Cast<ThemeChoice>().ToList().FindIndex(n => string.Equals(n.Setting, edit, StringComparison.OrdinalIgnoreCase)));
        _loading = loading;
        ShowThemeEditor();
    }

    private void FillWorkspaces(AppSettings s)
    {
        WorkspaceBox.Items.Clear();
        foreach (WorkspaceProfile profile in WorkspaceProfiles.All(s))
        {
            WorkspaceBox.Items.Add(new WorkspaceChoice(profile, WorkspaceDisplay.Name(profile, _uiText)));
        }

        WorkspaceBox.SelectedIndex = Math.Max(0, WorkspaceBox.Items.Cast<WorkspaceChoice>().ToList().FindIndex(c => c.Profile.Id == s.Workspace));
    }

    private ThemeDefinition PreviewTheme() => ThemeBox.SelectedItem is ThemeChoice choice
        ? Themes.Resolve(choice.Setting, ThemeResources.Store.Own, choice.Setting == Personalization.FollowWindowsTheme && ThemeResources.WindowsIsLight(), out _)
        : Themes.Graphite;

    private void Preview(ThemeDefinition theme) => ThemeResources.ApplyTheme(theme, _accent);

    private void SetAccent(uint? accent)
    {
        _accent = accent;
        UpdateAccentNote();
        Preview(PreviewTheme());
    }

    private void UpdateAccentNote()
    {
        if (_accent is { } accent && Themes.FitAccent(PreviewTheme(), accent) is (uint fitted, true))
        {
            AccentNote.Text = _appearanceDisplay.AccentAdjusted(fitted);
            AccentNote.Visibility = Visibility.Visible;
        }
        else
        {
            AccentNote.Visibility = Visibility.Collapsed;
        }
    }

    // Los dos desplegables de tema van juntos: el que se ve (y se edita) en Temas es el que queda al pulsar Guardar.
    private void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (ThemeBox.SelectedItem is ThemeChoice choice && choice.Setting != Personalization.FollowWindowsTheme
            && EditThemeBox.Items.Cast<ThemeChoice>().FirstOrDefault(n => string.Equals(n.Setting, choice.Setting, StringComparison.OrdinalIgnoreCase)) is { } editChoice
            && !Equals(EditThemeBox.SelectedItem, editChoice))
        {
            _loading = true;
            EditThemeBox.SelectedItem = editChoice;
            _loading = false;
            ShowThemeEditor();
        }

        UpdateAccentNote();
        Preview(PreviewTheme());
    }

    private void OnSaveWorkspaceClick(object sender, RoutedEventArgs e)
    {
        string name = WorkspaceNameBox.Text.Trim();
        if (name.Length == 0) return;
        _pendingWorkspaceName = name;
        SaveWorkspaceButton.Content = WorkspaceDisplay.Format(_uiText, "Pending", name);
    }

    private void OnResetWorkspaceClick(object sender, RoutedEventArgs e)
    {
        _pendingWorkspaceName = null;
        SaveWorkspaceButton.Content = WorkspaceSaveCurrentLabel;
        WorkspaceBox.SelectedItem = WorkspaceBox.Items.OfType<WorkspaceChoice>().First(c => c.Profile.Id == WorkspaceProfiles.EditingId);
    }

    // Temas

    private ThemeDefinition? EditedTheme => EditThemeBox.SelectedItem is ThemeChoice choice
        ? Themes.BuiltIn.FirstOrDefault(t => t.Name == choice.Setting) ?? ThemeResources.Store.Find(choice.Setting)
        : null;

    private void OnEditThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        ShowThemeEditor();
        if (EditThemeBox.SelectedItem is ThemeChoice editChoice
            && ThemeBox.Items.Cast<ThemeChoice>().FirstOrDefault(c => string.Equals(c.Setting, editChoice.Setting, StringComparison.OrdinalIgnoreCase)) is { } choice)
        {
            _loading = true;
            ThemeBox.SelectedItem = choice;
            _loading = false;
        }

        UpdateAccentNote();
        Preview(PreviewTheme());
    }

    private void ShowThemeEditor()
    {
        ThemeColorsPanel.Children.Clear();
        if (EditedTheme is not { } theme)
        {
            return;
        }

        bool builtIn = Themes.IsBuiltIn(theme.Name);
        RenameThemeButton.IsEnabled = DeleteThemeButton.IsEnabled = ResetThemeButton.IsEnabled = !builtIn;
        ThemeHint.Text = _themeEditorDisplay.Get(builtIn ? "BuiltInHint" : "CustomHint");
        DeleteThemeText.Text = _themeEditorDisplay.Format("DeleteConfirm", theme.Name);
        RenameBox.Text = theme.Name;
        string? group = null;
        foreach ((string key, string groupName, _) in Themes.Slots)
        {
            if (group != groupName)
            {
                group = groupName;
                ThemeColorsPanel.Children.Add(new TextBlock { Text = _themeEditorDisplay.Group(key, groupName), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
            }

            var row = new Grid { ColumnSpacing = 12 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            uint color = theme.Color(key);
            // El color va en un Border dentro del botón: desactivado (tema de serie) el fondo del botón se vuelve transparente.
            var chip = new Border { Width = 36, Height = 16, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(ThemeResources.ToColor(color)) };
            var swatch = new Button { Padding = new Thickness(3), IsEnabled = !builtIn, Content = chip };
            var hex = new TextBlock { Text = Personalization.ToHex(color), VerticalAlignment = VerticalAlignment.Center, Style = ThemeResources.Style("CaptionTextStyle") };
            var picker = new ColorPicker { IsAlphaEnabled = Personalization.Alpha(color) != 0xFF, IsMoreButtonVisible = false, IsColorPreviewVisible = false, Color = ThemeResources.ToColor(color) };
            string slot = key;
            picker.ColorChanged += (_, e) =>
            {
                uint argb = ThemeResources.ToArgb(e.NewColor);
                theme.Set(slot, argb);
                chip.Background = new SolidColorBrush(e.NewColor);
                hex.Text = Personalization.ToHex(argb);
                Preview(PreviewTheme());
                UpdateContrastNote(theme);
            };
            swatch.Flyout = new Flyout { Content = picker };
            string label = _themeEditorDisplay.Slot(key);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(swatch, label);
            var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(swatch, 1);
            Grid.SetColumn(hex, 2);
            row.Children.Add(text);
            row.Children.Add(swatch);
            row.Children.Add(hex);
            ThemeColorsPanel.Children.Add(row);
        }

        UpdateContrastNote(theme);
    }

    private void UpdateContrastNote(ThemeDefinition theme)
    {
        ContrastNote.Text = _themeEditorDisplay.Contrast(theme);
    }

    private void OnDuplicateThemeClick(object sender, RoutedEventArgs e)
    {
        if (EditedTheme is not { } source) return;
        ThemeDefinition copy = source.Copy(ThemeResources.Store.FreeName(source.Name));
        ThemeResources.Store.Own.Add(copy);
        FillThemeBoxes(copy.Name);
        Preview(PreviewTheme());
    }

    private void OnRenameThemeClick(object sender, RoutedEventArgs e)
    {
        if (EditedTheme is not { } theme || Themes.IsBuiltIn(theme.Name) || Themes.CleanName(RenameBox.Text) is not { } name || name == theme.Name) return;
        if (Themes.IsBuiltIn(name) || ThemeResources.Store.Find(name) is not null)
        {
            RenameBox.Header = _themeEditorDisplay.Get("NameTaken");
            return;
        }

        _draft?.RenameTheme(theme, name);
        RenameThemeButton.Flyout.Hide();
        FillThemeBoxes(name);
        Preview(PreviewTheme());
    }

    private void OnDeleteThemeClick(object sender, RoutedEventArgs e)
    {
        if (EditedTheme is not { } theme || Themes.IsBuiltIn(theme.Name)) return;
        _draft?.DeleteTheme(ThemeResources.Store, theme.Name);
        DeleteThemeButton.Flyout.Hide();
        string? selected = ThemeBox.SelectedItem is ThemeChoice c && !string.Equals(c.Setting, theme.Name, StringComparison.OrdinalIgnoreCase) ? c.Setting : Themes.GraphiteName;
        FillThemeBoxes(selected);
        Preview(PreviewTheme());
    }

    private void OnResetThemeClick(object sender, RoutedEventArgs e)
    {
        if (EditedTheme is not { } theme || Themes.IsBuiltIn(theme.Name)) return;
        theme.Colors = new Dictionary<string, string>(Themes.Graphite.Colors, StringComparer.Ordinal);
        ShowThemeEditor();
        Preview(PreviewTheme());
    }

    private void OnExportThemeClick(object sender, RoutedEventArgs e)
    {
        if (EditedTheme is not { } theme || _model is not { } model) return;
        try
        {
            if (FileDialogs.Save(Owner(), _themeEditorDisplay.Get("ExportTitle"), Themes.FileName(theme.Name), Themes.Extension.TrimStart('.'),
                FileDialogFolderPolicy.SaveFolder(model.Settings, SaveDialogKind.Shortcuts), ThemeFilter) is { } path)
            {
                AppDataPaths.WriteAllTextAtomic(path, Themes.Serialize(theme));
                ThemeHint.Text = _themeEditorDisplay.Format("Exported", path);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            ThemeHint.Text = _themeEditorDisplay.Format("ExportFailed", ex.Message);
        }
    }

    private void OnImportThemeClick(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model) return;
        try
        {
            IReadOnlyList<string> picked = FileDialogs.Open(Owner(), _themeEditorDisplay.Get("ImportTitle"), multiple: false, FileDialogFolderPolicy.OpenFolder(model.Settings), ThemeFilter, FileDialogs.AllFilter);
            if (picked.Count == 0) return;
            if (Themes.Parse(Rodaje.Packages.SafeText.ReadAllTextStrict(picked[0])) is not { } theme)
            {
                ThemeHint.Text = _themeEditorDisplay.Format("InvalidFile", Path.GetFileName(picked[0]));
                return;
            }

            theme.Name = ThemeResources.Store.FreeName(theme.Name);
            ThemeResources.Store.Own.Add(theme);
            FillThemeBoxes(theme.Name);
            Preview(PreviewTheme());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.DecoderFallbackException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            ThemeHint.Text = _themeEditorDisplay.Format("ImportFailed", ex.Message);
        }
    }

    // Perfil

    private void OnExportProfileClick(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model || _draft is not { } draft) return;
        // Se exporta lo que muestran los controles sobre una copia: los ajustes vivos no cambian hasta Guardar.
        AppSettings profile = draft.Settings.Clone();
        WritePersonalization(profile);
        if (_pendingWorkspaceName is { } name && _currentWorkspace is { } current)
        {
            WorkspaceProfiles.SaveCurrent(profile, name, current);
        }
        else if (WorkspaceBox.SelectedItem is WorkspaceChoice chosen)
        {
            profile.Workspace = chosen.Profile.Id;
        }

        profile.Normalize();
        try
        {
            if (FileDialogs.Save(Owner(), _profileDisplay.Get("ExportTitle"), "rodaje" + PersonalProfile.Extension, PersonalProfile.Extension.TrimStart('.'),
                FileDialogFolderPolicy.SaveFolder(model.Settings, SaveDialogKind.Shortcuts), ProfileFilter) is { } path)
            {
                PersonalProfile.Export(profile, draft.Registry, ThemeResources.Store.Find(profile.Theme), path);
                Note(ProfileNote, _profileDisplay.Format("Exported", path));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            Note(ProfileNote, _profileDisplay.Format("ExportFailed", ex.Message));
        }
    }

    private void OnImportProfileClick(object sender, RoutedEventArgs e)
    {
        if (_model is not { } model || _draft is not { } draft) return;
        try
        {
            IReadOnlyList<string> picked = FileDialogs.Open(Owner(), _profileDisplay.Get("ImportTitle"), multiple: false, FileDialogFolderPolicy.OpenFolder(model.Settings), ProfileFilter, FileDialogs.AllFilter);
            if (picked.Count == 0) return;
            if (draft.ImportWithIssue(picked[0], ThemeResources.Store) is { } error)
            {
                Note(ProfileNote, _profileDisplay.ImportIssue(error));
                return;
            }
        }
        catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or InvalidOperationException)
        {
            Note(ProfileNote, _profileDisplay.Format("DialogFailed", ex.Message));
            return;
        }

        ShowDraft(draft.Settings);
        Note(ProfileNote, _profileDisplay.Get("ImportPending"));
    }

    private void OnResetAllClick(object sender, RoutedEventArgs e)
    {
        if (_draft is not { } draft) return;
        draft.ResetAll();
        ShowDraft(draft.Settings);
        Note(ProfileNote, _profileDisplay.Get("ResetPending"));
    }

    private static void Note(TextBlock block, string text)
    {
        block.Text = text;
        block.Visibility = Visibility.Visible;
    }

    private nint Owner() =>
        XamlRoot?.ContentIslandEnvironment is { } environment ? Microsoft.UI.Win32Interop.GetWindowFromWindowId(environment.AppWindowId) : 0;
}
