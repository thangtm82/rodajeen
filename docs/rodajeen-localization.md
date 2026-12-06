# RodajeEN localization maintenance

English is the fork default. Spanish is selectable in Settings; restart to apply it. Vietnamese UI and installer translation are deferred: the three `vi` probe entries are not production support. Vietnamese filenames, user-authored text and subtitle data remain valid and are covered separately in Windows smoke tests.

## Add or change a label

1. Use a stable, descriptive key in [the embedded UTF-8 catalog](../src/Rodaje.App/Localization/i18n-probe.json). Add the EN and ES wording together, in the same near-neighbour position in each section. Review both diffs and do not sort or rebuild the whole file. The checked-in JSON is the source, not a generated export. The sole EN-only `fallback` key is an intentional test probe.
2. Resolve it with `UiText.Get` or `UiText.Format` (for example, `UiText.Current.Get("Shell.About")`). For static XAML, use an existing view's resource/application pattern: set the localized property at initialization, before the view is ready, and test the actual rendered or accessible value. Use one key for visible text and accessibility only when their wording has the same purpose. Do not add a second visible literal as a design-time placeholder.
3. Keep the same numbered placeholders on both sides. Translators can reorder whole placeholders, not renumber or remove them. Preserve meaningful formatting such as `{0:0.0}`, and escape literal braces per .NET composite formatting. Verify each index, including sparse signatures; the catalog test checks parse validity and argument arity, not all index occurrences.
4. Review the feature in English and Spanish, including tooltips, accessible names and error paths. Add a targeted test for a dynamic message or preference round trip. Keep `InvariantGlobalization`, project/shortcut formats, timecode, export options and FFmpeg arguments unchanged.

### Checks and known limits

- Run the existing `Rodaje.App.Tests` on Windows: `dotnet test tests/Rodaje.App.Tests --filter FullyQualifiedName~LocalizationProbeTests`. The pseudo-locale is an opt-in test helper (`new UiText("qps-ploc")`), not a Settings locale. Assert expansion and preserved values in targeted tests; verify truncation/focus manually in normal EN/ES. The [Windows preview guide](rodajeen-windows-preview.md) covers isolated app data and AOT smoke.
- The Linux Core CI job runs the literal guard on each pull request, comparing its exact base and head commits. Locally use the pinned SDK from the repo root:
  ```sh
  dotnet run --project build/i18n-guard -- --self-test
  dotnet run --project build/i18n-guard -- origin/main HEAD
  dotnet run --project build/i18n-guard -- --inventory HEAD
  ```
- The guard checks known display properties of common XAML controls, their simple text content, and selected C# control initializers and attached accessibility/tooltip calls. It tracks literal counts by file, display property and text; reorder-only edits and unchanged legacy occurrences do not fail. It recognizes Git-detected renames. Diagnostics include a source location; for identical duplicates they identify an excess occurrence, not necessarily the newly inserted line. Test/fixture folders, generated C#, XAML bindings, identifiers, nested/mixed XAML text and most dynamic expressions/calls are outside this check. It is not language detection or proof that an entire UI was translated.
- Baseline at fork commit `1c96e900`: 215 XAML and 64 C# direct-text candidates under the guard's rules. They include overwritten XAML defaults, samples, technical/brand text and real remaining UI text. Use the inventory as triage, not a count of untranslated strings. Check template menus/dialogs, generated-media folder, and mixer or compound editors in the running EN app when changing those flows. For suspected unused keys, search C#, XAML and tests for the exact key **and its prefix**; many controls build keys from stable IDs. No search alone proves a key unused.
- Leave user data, codec names, file extensions, IDs, signed catalogs, template names from users/third parties and raw tool diagnostics intact. Keep required attribution and names. For a deliberately invariant *display* literal that the guard flags, add the minimum occurrence count to [allowances.json](../build/i18n-guard/allowances.json), with a specific path, diagnostic surface, literal text and reason. Example shape: `{"Path":"src/Rodaje.App/Views/Example.xaml","Surface":"ComboBoxItem.Content","Text":"ProRes","Count":1,"Reason":"Official codec name, identical in EN/ES."}` No wildcard exemptions. Review remaining C# render paths manually, including those outside the scanner's narrow scope.

## Sync changes from upstream Rodaje

1. Confirm the latest green fork `main` and no active localization PR. Fetch upstream read-only (`git fetch upstream main`, with `upstream` pointing to [Dathinel/rodaje](https://github.com/Dathinel/rodaje)); branch from the latest fork `main`. Integrate the selected upstream changes on the branch, never force-push fork `main` and never push to upstream.
2. Open a dedicated fork PR. Record the upstream base and target SHAs. Review introduced first-party UI text, add EN/ES keys and review the inventory of exceptions. Do not replace fork localization, installer IDs/data roots, updater restrictions or release guards with upstream versions. Keep unrelated refactors and public release out of the sync.
3. Verify the exact head passes all seven standard jobs and any triggered packaging checks; exercise affected Windows/Uno paths. Merge that PR before starting the next. Build previews from verified green `main`; check [installer coexistence](rodajeen-windows-installer.md) separately. No release or signing is implied by these checks.
