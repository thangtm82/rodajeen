# RodajeEN app updates and release policy

RodajeEN does not currently have an approved application update channel. Both
Windows and the shared Uno UI omit the startup check. **Help › App updates…**
and **Preferences › General › App updates** show local information only: no
request, release link, download, or installation. Existing shortcut assignments
still work. Old update settings, including saved timestamps, are retained when
settings are saved but do not activate the feature.

This policy applies to application binaries. It does not change the signed
package catalogue, optional module model downloads, build dependencies,
upstream attribution, or project formats.

`build/distribuir.ps1` still builds files locally. `build/publicar-release.ps1`
fails without invoking GitHub, even with `-Borrador` (draft). Both jobs in the
inherited draft workflow are guarded for upstream `Dathinel/rodaje` on
`main`; they do not run on RodajeEN. Neither an internal build nor a successful
CI run authorizes a public release or code signing.

Before an application update channel is enabled, review a separate change that
pins the fork's owner/repository and release origin, ignores development/draft
releases, verifies release authenticity and artifact integrity, and tests
redirects and failure cases offline. Any first public release requires separate
approval after launcher identity, notices and installation tests are complete.
