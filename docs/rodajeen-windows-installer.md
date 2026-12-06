# RodajeEN Windows installer

The fork installer is a separate per-user installation: `%LOCALAPPDATA%\Programs\RodajeEN`, a RodajeEN Start shortcut and its own uninstall entry. Existing `.rodaje` projects keep the same file format and extension. The installer adds **RodajeEN** as an **Open with** choice for projects and supported media; it does not change the default or remove other choices. Continue using the original shortcut for Rodaje, or choose RodajeEN explicitly to open a copy. Do not install into the existing Rodaje program directory.

Uninstall normally keeps both programs' data. The opt-in `/BORRARDATOS` switch for silent uninstall targets only the fixed, default `%LOCALAPPDATA%\RodajeEN` data directory. It does not remove custom `RODAJE_DATOS`, alternate cache roots, the default Documents room-copy folder, or other project folders. If a directory is redirected or cannot be checked, it is left in place. Keep project copies outside application data: opt-in deletion removes the contents of that default data directory, not just settings files.

If you previously used a fork build with the old shared location, do not copy the whole old data directory. Export the personal profile from that build, import it into RodajeEN and choose **Save**. The profile includes the active custom theme; export any other themes you want to keep individually. Open existing projects explicitly. A profile is not an autosave or media backup.

The installer coexistence workflow compiles the real installer with an inert payload on a disposable Windows runner and seeds an upstream-shaped registry/filesystem fixture. It does not install or launch upstream Rodaje, and it doesn't verify Explorer launch or the actual editor after installation. A separate full Windows smoke with two real application builds is required before distribution. This document does not authorize a public release or signing.

## Real applications on a disposable Windows runner

The **Real Windows installer coexistence** workflow builds the unsigned
RodajeEN payload and tests it alongside the official Rodaje 1.0.5 installer.
The upstream release asset is pinned by its SHA-256 digest. The workflow
refuses pre-existing app, profile or association state and never runs against a
workstation. See [test script](../build/probar-instalacion-real.ps1).

The runner checks both application windows reached usable UI, Start menu
shortcuts remain distinct, the original default association and both Open with
registrations work at the registry level, and that ordinary and opt-in
uninstalls preserve the appropriate data. It hashes original files and a
detached Unicode project sentinel before and after. The in-place upgrade
uses two installer metadata versions of the **same** current payload: it is
not a migration test from an older fork binary. The check verifies association
targets, not an Explorer UI click. CI keeps only text logs, never installers.
