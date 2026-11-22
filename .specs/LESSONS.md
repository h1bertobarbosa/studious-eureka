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

### L-008 - OpenAPI contract tests must assert the documented response statuses per endpoint, not only the operationId.
- signal: `ac_gap` · recurrence: 1 feature(s) · scope: `api-tests` · harmful: 0
- features: cadastro-publico
- evidence: CAD-10 / tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:216 (api-tests)
- last seen: 2026-11-20T19:32:45Z

### L-009 - When the contract promises no password composition rules, include a composition-free unicode password case in the suite.
- signal: `ac_gap` · recurrence: 1 feature(s) · scope: `api-tests` · harmful: 0
- features: cadastro-publico
- evidence: CAD-04 edge / tests/EstoqueVegetal.Api.Tests/Contas/ContaServiceTests.cs:16 (api-tests)
- last seen: 2026-11-20T19:32:45Z

### L-010 - When an aggregate returns record counts alongside sums, seed at least one zero-quantity row so tests catch filters that silently drop it from counts.
- signal: `surviving_mutant` · recurrence: 1 feature(s) · scope: `Features/Estoque` · harmful: 0
- features: painel-grafico-estoque
- evidence: tests/EstoqueVegetal.Api.Tests/Estoque/EstoqueResumoTests.cs:24 (Features/Estoque)
- last seen: 2026-11-21T00:06:23Z

## Quarantined (failed when applied - ignore)

A confirmed lesson that recurred alongside failure. Kept for the maintainer to review.

_none_
