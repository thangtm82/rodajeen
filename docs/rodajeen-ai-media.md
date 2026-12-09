# Generate with AI in the Media Library

## Scope

Add **Generate with AI…** beside **Import** in the Media Library. Users can generate a new image or short silent video from a text prompt, review the result, then choose **Add to Media**. Accepted files become ordinary media assets that users can drag to the timeline. Generating does not edit the timeline.

This feature uses the separate **Generate Media** module process. The editor owns the dialog and project import; the add-on alone talks to fal.ai. It does not require ComfyUI or locally installed models. It supports fal.ai and multiple named provider profiles on Windows (Google Gemini/Veo or an OpenAI-compatible server). It does not offer reference image upload, image-to-video, AI Chat, or prompt-to-timeline editing.

| Mode | Provider model | Options |
| --- | --- | --- |
| Text to image | [FLUX.1 Schnell](https://fal.ai/models/fal-ai/flux/schnell/api) | 9:16, 16:9, or 1:1 |
| Text to video | [Kling v2.6 Pro](https://fal.ai/models/fal-ai/kling-video/v2.6/pro/text-to-video/api) | 9:16, 16:9, or 1:1; fixed at 5 seconds with audio off |

## Setup and usage

1. Build the add-on on the target operating system: `pwsh build/empaquetar-modulo.ps1 -Modulo modulo-generar-media`. In **Add-on Manager → Install from file…**, select the `.paquete` in `dist/modulos`. If the add-on is missing, the Media dialog opens Add-on Manager instead of contacting fal.ai. Unlike the official modules under `modules/`, this sideload-only add-on lives under `addons/` and must be selected explicitly with `-Modulo`. No signed catalog entry has been published.
2. Create a key in [fal.ai API Keys](https://fal.ai/dashboard/keys). In RodajeEN, open **Media → Generate with AI… → Settings**, select **fal.ai**, paste the key, and choose **Save key**. On Windows, add-on version 1.3.0 reads the key from Windows Credential Manager. You can replace or remove it in the same screen without restarting RodajeEN. On other systems use `FAL_KEY` in the environment RodajeEN starts from; on Windows it is also a fallback when no key is saved. Do not put the key in a project, command history, screenshot, or repository.
3. In **Media → Generate with AI…**, select the output type, provider and model in the first row. Choose a size and enter a prompt.
4. Before starting, read the notice: **the prompt and generation settings are sent to the selected provider**, and generating may incur charges on the provider account. Generating is the paid operation, not the later decision to import. Do not submit sensitive prompts unless you are comfortable sending them to the provider.
5. Review the result and choose **Add to Media** to save it as a project asset. Dismissing the result does not import it or reverse any provider charge.

## Provider profiles and Test provider

1. Update the editor and install add-on **1.3.0**. Open **Media → Generate with AI… → Settings → Add provider**.
2. Enter a display name. Select **Google Gemini / Veo** for native Google APIs or **OpenAI-compatible** for a compatible cloud or local server. The built-in fal.ai entry remains available.
3. Configure the image and video API base URLs and comma-separated model IDs independently. Leave model IDs empty for an unsupported output; that provider will not appear for that output in the generation dialog.
4. Gemini uses `https://generativelanguage.googleapis.com/v1beta` by default. Use a Gemini image-generation model with the native `generateContent` image response, and a Veo model for asynchronous text-to-video. Models, access, and quotas depend on the Google account. See [Google's image guide](https://ai.google.dev/gemini-api/docs/image-generation) and [video guide](https://ai.google.dev/gemini-api/docs/video).
5. For OpenAI-compatible servers, include the API prefix (often `/v1`). HTTPS keys are stored in Windows Credential Manager per profile and exact endpoint, not in the project. If both outputs share an endpoint, they share its key. OpenAI-compatible servers may use HTTP (for example `http://192.168.1.20:8188/v1`) without authentication. HTTP sends neither a saved key nor an Authorization header, and prompts and outputs are not encrypted. Use HTTPS for authenticated or sensitive workloads. Gemini/Veo remains HTTPS-only.
6. **Test provider** uses read-only model checks and shows the result separately for image and video. A successful test does not verify engine compatibility, generation, or account balance. Existing custom settings are kept as one editable provider.

OpenAI-compatible providers must support `GET /models/{id}` for testing, `POST /images/generations` returning a base64 PNG for images, and/or `POST /videos` with polling and direct MP4 download for video. Arbitrary ComfyUI, Ollama, or other APIs are not interchangeable with this contract. Generation issues no requests to untrusted download destinations with your credentials.

## Integration and error handling

- **Protocol:** RodajeEN invokes `generate-image` or `generate-video` on `modulo-generar-media` through ModuleManager. It passes prompt, aspect ratio, and its private temporary directory. The module returns a filename or an application error key. RodajeEN rejects a filename outside the staging directory or with an unexpected type. The key is not sent over the module protocol.
- **Credentials:** The add-on reads the current Windows user’s RodajeEN credential for the selected provider. Only fal.ai falls back to `FAL_KEY` from the environment. Do not embed it in the app or write it to the project, settings, URLs, diagnostics, or logs. Attach it only to the fixed fal.ai API requests or same-base custom API requests; never forward it to provider-supplied download URLs.
- **Queue:** Submit to the selected model via the [fal.ai Queue API](https://docs.fal.ai/model-apis/model-endpoints/queue). Track the returned request ID and wait for completion without blocking the UI. Retrieve and review only the matching, supported output; treat malformed results, missing media, and provider errors as failures.
- **Import:** Stage the result outside the project until the user accepts it. On acceptance, copy it to the project's generated-media location and use the existing media import flow. Leave the original timeline and project format unchanged.
- **Cancellation:** Cancel stops RodajeEN from waiting or importing. It does not guarantee termination of the submitted provider job or prevent charges. A subsequent generation is a new, potentially billable submission.
- **Localization:** Route first-party labels, cloud and cost notices, progress states, and errors through the EN/ES `UiText` catalog. Do not log prompts or render raw provider responses containing user data or credentials.

## Acceptance tests

Start with a mocked fal.ai HTTP flow to verify the request and response contract without consuming credits. A live smoke test requires a Windows preview build and an explicitly approved account/budget; the scenarios below are not a report of completed tests.

| Scenario | Expected behavior |
| --- | --- |
| Add-on missing or disabled | Open Add-on Manager without contacting fal.ai. |
| No saved key or `FAL_KEY` | Local setup guidance; no provider request. |
| Save, replace or remove a key on Windows | Status changes without revealing key contents; no network request until Generate. |
| Image flow with each aspect ratio | Correct model and ratio mapping; accepted result is exactly one usable library image. |
| Video flow with each aspect ratio | Correct model and ratio; duration is five seconds and generated audio is disabled. |
| Prompt with accents, Vietnamese text, quotation marks, or line breaks | Correct JSON encoding; the model receives the original text. |
| Queued, running, canceled, or failed generation | Clear user-facing status; canceled or failed work does not alter the project. |
| Provider authentication, quota or malformed output error | No broken media entry, credential disclosure, or automatic duplicate submission. |
| Returned media download | No API authorization header or key in the download request. |
| Review dismissal, then acceptance on a separate run | Dismissal imports nothing; accepted media survives reopening the saved project. |
| Switch between English and Spanish, then restart | New controls, disclosures, and first-party errors follow the selected language. |
