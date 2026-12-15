# AiEditor

AiEditor is an optional add-on. Build with `pwsh build/empaquetar-modulo.ps1 -Modulo modulo-ai-editor`, install the .paquete from dist/modulos through Add-ons, and uninstall through the same manager. The Tools > AiEditor entry remains as an installation/settings launcher. No signed catalog entry is published.

Open Tools > AiEditor > Settings to select the local Ollama model. Default: qwen2.5:3b. Install Ollama separately and pull the selected model. The endpoint is fixed to loopback port 11434. Settings persist per user, not per project, and survive uninstall.

Select one unlocked video clip, pause, place the playhead inside it, enter a prompt, generate and review the proposal, then Apply. The host validates the returned plan against its effect registry (Transform, Color, Vignette, Blur) and applies one undoable command. No timeline or media files are passed to the module. Unsupported requests are rejected.

Manual acceptance: install, generate, cancel, apply and undo, change model and restart, uninstall, verify no generation is possible, reinstall and verify settings. Live Ollama and package lifecycle require Windows testing.
