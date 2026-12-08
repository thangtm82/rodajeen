# Generate Media

Optional RodajeEN protocol-v1 module for FLUX.1 Schnell images and Kling 2.6 Pro
videos via fal.ai. It runs in a separate process and does not bundle model files.

Build the package from the RodajeEN checkout with its submodules initialized:

```powershell
pwsh build/empaquetar-modulo.ps1 -Modulo modulo-generar-media
```

In a RodajeEN build that supports this module, install the resulting platform
package from **Add-on Manager → Install from file**. Set your own `FAL_KEY` in the
environment of RodajeEN before starting it. The module inherits that variable
from the editor. Do not put the key in the project, package, or logs.

Generation sends your prompt to fal.ai and can incur charges even if you stop
waiting or discard the result. Nothing is added to the project until you
confirm in the editor.

This module is part of RodajeEN under the project's GPL-3.0-only licensing
terms. It uses fal.ai as a remote service; neither its models nor their weights
are distributed in this package.

On Windows, version 1.1.0 also reads the key from Windows Credential Manager when configured in **Media → Generate with AI… → Settings**. That key takes precedence over the environment variable.
