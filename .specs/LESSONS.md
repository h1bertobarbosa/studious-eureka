# LESSONS - auto-maintained by scripts/lessons.py

> Machine-owned. Do NOT hand-edit. Changes are overwritten on the next `lessons.py` write.
> Canonical state lives in `.specs/lessons.json`. Edit lessons only via the script.
> promote_threshold=2 distinct features · window_days=45 · quarantine_threshold=2

## Confirmed (load these at Specify/Design)

Corroborated across multiple features. Safe to apply as guidance.

_none_

## Candidates (under observation - do NOT load as guidance yet)

Seen once or not yet corroborated. Tracked, not trusted.

### L-005 - Assert API pagination with more records than a page, including the default size and database ordering.
- signal: `surviving_mutant` · recurrence: 1 feature(s) · scope: `usuarios/api` · harmful: 0
- features: gestao-usuarios
- evidence: M6 (usuarios/api)
- last seen: 2026-11-19T00:37:39Z

### L-006 - Test successful password changes at both exact inclusive length boundaries with the original credential bytes.
- signal: `surviving_mutant` · recurrence: 1 feature(s) · scope: `auth/password` · harmful: 0
- features: gestao-usuarios
- evidence: M9 (auth/password)
- last seen: 2026-11-19T00:37:39Z

### L-007 - Assert that secrets are never written to either browser storage regardless of the storage key.
- signal: `surviving_mutant` · recurrence: 1 feature(s) · scope: `auth/frontend` · harmful: 0
- features: gestao-usuarios
- evidence: M10 (auth/frontend)
- last seen: 2026-11-19T00:37:40Z

## Quarantined (failed when applied - ignore)

A confirmed lesson that recurred alongside failure. Kept for the maintainer to review.

_none_
