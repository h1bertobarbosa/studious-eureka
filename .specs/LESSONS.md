# LESSONS - auto-maintained by scripts/lessons.py

> Machine-owned. Do NOT hand-edit. Changes are overwritten on the next `lessons.py` write.
> Canonical state lives in `.specs/lessons.json`. Edit lessons only via the script.
> promote_threshold=2 distinct features · window_days=45 · quarantine_threshold=2

## Confirmed (load these at Specify/Design)

Corroborated across multiple features. Safe to apply as guidance.

_none_

## Candidates (under observation - do NOT load as guidance yet)

Seen once or not yet corroborated. Tracked, not trusted.

### L-001 - Alinhe timestamps à precisão do armazenamento (µs no PostgreSQL) antes de persistir; asserções de igualdade exata entre POST e GET flapam com ticks de 100 ns.
- signal: `ac_gap` · recurrence: 1 feature(s) · scope: `api/ef-core` · harmful: 0
- features: estoque-liquido
- evidence: EST-12 / Features/Estoque/EstoqueLiquidoService.cs:29 (api/ef-core)
- last seen: 2026-09-26T17:23:25Z

### L-002 - HasConversion<string>() de enum persiste o nome do membro com casing original; quando a spec exige valor em minúsculas na coluna, use conversor explícito e assera a coluna bruta por SQL.
- signal: `spec_deviation` · recurrence: 1 feature(s) · scope: `api/ef-core` · harmful: 0
- features: estoque-liquido
- evidence: AppDbContext.cs:41 / edge case tipo_recipiente (api/ef-core)
- last seen: 2026-09-26T17:23:25Z

### L-003 - Bloqueio pessimista (FOR UPDATE) só é provado por teste concorrente real (N operações paralelas sobre o mesmo recurso); testes sequenciais não detectam a remoção do lock.
- signal: `surviving_mutant` · recurrence: 1 feature(s) · scope: `api/ef-core` · harmful: 0
- features: sessoes
- evidence: SessaoService.cs FOR UPDATE / SessaoServiceTests.cs:175 (api/ef-core)
- last seen: 2026-09-26T18:53:19Z

### L-004 - Quando a spec enumera condições de validação por campo (ausente, vazio, limite), cada condição enumerada precisa de sua própria asserção; um teste por campo não basta.
- signal: `ac_gap` · recurrence: 1 feature(s) · scope: `api/testing` · harmful: 0
- features: sessoes
- evidence: SES-11/SES-12 (api/testing)
- last seen: 2026-09-26T18:53:19Z

## Quarantined (failed when applied - ignore)

A confirmed lesson that recurred alongside failure. Kept for the maintainer to review.

_none_
