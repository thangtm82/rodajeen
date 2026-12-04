# RodajeEN upstream synchronization

This fork integrated the [Rodaje v1.0.5 release](https://github.com/Dathinel/rodaje/releases/tag/v1.0.5).
Upstream integration boundary (inclusive): `dd7a935292838da8b71c44f112bb6cb8fc8f43da`.
Previous source baseline: `e2482e0aa478426ea00b3e8d1b75c735f0bbb8ec`.

If this PR is squash-merged, the upstream commit is not a Git ancestor of `main`.
On the next sync use the recorded upstream boundary as the base of the upstream delta.
Do not replay the v1.0.5 changes simply because Git reports them outside the fork history.

## Fork-specific checks

- Recovery notices and actions remain localized. Closing the recovery offer
  should dismiss only that offer; saving a different project must not dismiss it.
- The English/Spanish selector keeps its persisted behavior. New section and note
  captions are UI-only; user text and project field values are not translated.
- Keep the existing upstream attribution and fork CI. This merge imports a
  source baseline; it does not publish or authorize a RodajeEN release.
