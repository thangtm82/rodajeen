using Rodaje.Module.AiEditor;
using Rodaje.Modules.Protocol;

ModuleHost host = new(AiEditorFunctions.Info) { MaxConcurrentCalls = 1 };
host.Register("plan-edits", AiEditorFunctions.InvokeAsync);
return await host.RunAsync(args).ConfigureAwait(false);
