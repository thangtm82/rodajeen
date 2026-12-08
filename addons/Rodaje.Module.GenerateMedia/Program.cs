using Rodaje.Module.GenerateMedia;
using Rodaje.Modules.Protocol;

ModuleHost host = new(GenerateMediaFunctions.Info) { MaxConcurrentCalls = 1 };
host.Register(GenerateMediaFunctions.Image, GenerateMediaFunctions.InvokeAsync);
host.Register(GenerateMediaFunctions.Video, GenerateMediaFunctions.InvokeAsync);
return await host.RunAsync(args).ConfigureAwait(false);
