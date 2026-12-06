# RodajeEN identity for internal testing

The editor, launcher and early Windows startup window use the RodajeEN name
and a new play/timeline mark. The desktop Uno app identifies itself as
`io.github.thangtm82.rodajeen`. The original source-credit notice and direct
[upstream link](https://github.com/Dathinel/rodaje) remain in About. The
inherited `assets/marca` directory and upstream website sources are retained
as inherited material, not used as the app/launcher icons.

Windows archive users should extract the entire archive rather than moving a
single executable. The relative path `app/Rodaje.exe`, outer launcher name,
command-line behavior, project extension and serialized identifiers are
unchanged. The launcher uses the Windows UI language only if it cannot start the
editor: Spanish for Spanish locales and English otherwise. The editor still
uses its own persisted language setting.

The new artwork sources and generated ICO files live in `assets/rodajeen`.
`build/generar-iconos.ps1` regenerates the ICO files with FFmpeg/librsvg.
The shared WinUI/Uno mark uses the same shape as `rodaje.svg`.

This change is for internal build verification, not a claim of clearance for
distribution. Review remaining inherited graphics (including onboarding,
docs/website and optional content where applicable) and attribution before any
public distribution. See [TRADEMARK.md](../TRADEMARK.md),
[LICENSE](../LICENSE), and the [release policy](rodajeen-update-policy.md).
