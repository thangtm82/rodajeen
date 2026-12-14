# AiEditor

AiEditor turns natural-language instructions into a reviewed set of registered video-editing tool calls. It currently uses local Ollama with `qwen2.5:3b`. Install Ollama, run `ollama pull qwen2.5:3b`, and keep its service available at `127.0.0.1:11434`. Only prompt text and output-format instructions are sent to the local service; no media files, paths, or frames are uploaded.

## Workflow

1. Pause playback and select exactly one unlocked video clip with the playhead inside it.
2. Open **Tools → AiEditor**, enter an instruction, and choose **Propose edits**.
3. Review the proposed parameter changes. Editing the prompt invalidates the previous proposal.
4. Choose **Apply** to execute all approved calls as one undoable editor command, or close the dialog to discard them. **Ctrl+Z** undoes the complete AI edit.

## AI Tool Registry

The closed allow-list lives in `src/Rodaje.App/Services/Inspector/AiToolRegistry.cs`. The model may invoke only `set_video_effect_parameter`, with an effect type, parameter name and numeric value. Its initial effect allow-list is:

- Transform (`rodaje.transform`): position, scale, rotation, opacity, anchor, skew and axis scale.
- Color (`rodaje.color`): exposure, contrast, saturation, temperature, tint, highlights, shadows and other registered animatable values.
- Vignette (`rodaje.vignette`).
- Blur (`rodaje.blur`).

Parameter names, bounds and animation support are sourced from the engine's `EffectRegistry`. Non-animatable values, unknown effects or parameters, duplicate calls, malformed arguments, non-finite values, out-of-range values and oversized plans are rejected. Accepted calls become one `SequenceEditCommand`; the editor retains target selection, confirmation and undo history.

Values use native project units: scale and opacity are fractions (1.0 = 100%), rotation is clockwise degrees, exposure is EV, and blur radius is pixels. Animatable parameters are applied at the playhead; existing keyframes are updated there.

## Current limits

This first registry slice targets one selected video clip. It does not yet expose clip insertion/deletion, timeline cuts, transitions, audio, subtitles, media generation or project-wide actions. Add those later as narrowly scoped tools with explicit schemas, validation and tests; never grant the model direct access to the project model.
