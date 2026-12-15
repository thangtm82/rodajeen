# AiEditor add-on

Build on the target OS: `pwsh build/empaquetar-modulo.ps1 -Modulo modulo-ai-editor`.
Install the resulting package from dist/modulos using Add-ons > Install from file.
Uninstall through Add-ons; the host retains only the UI and trusted command validation.
No signed catalog entry is published. Settings > AiEditor model is saved per user and retained across reinstall.
The initial provider is local Ollama at 127.0.0.1:11434; install Ollama and pull the configured model (default qwen2.5:3b).
The module returns untrusted proposals; the app validates them and requires confirmation before editing.
