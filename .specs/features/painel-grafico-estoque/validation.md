# Validation — painel-grafico-estoque (backend): FAIL ❌

**Date**: 2026-11-20
**Spec**: `.specs/features/painel-grafico-estoque/spec.md` (RES-01..RES-09)
**Diff range**: `a5587f0..eb39dae` (feat `5a4e80d` + docs `eb39dae`); numstat: 6 files, 482 insertions, **0 deletions** (purely additive)
**Verifier**: independent sub-agent (author ≠ verifier); read-only over real tree, sensor in git worktree scratch
**Overall**: ❌ Not Ready — 1 surviving mutant (zero-volume record dropped from counts is undetected)

---

## Task Completion

| Task | Status | Notes |
| ---- | ------ | ----- |
| T1 | ✅ Done | 8/8 resumo tests; 279/279 suite; build+format green |

---

## Spec-Anchored Acceptance Criteria

| Criterion (WHEN X THEN Y) | Spec-defined outcome | `file:line` + assertion expression | Result |
| ------------------------- | -------------------- | ---------------------------------- | ------ |
| RES-01: authenticated GET `/api/v1/estoques-liquidos/resumo` | `200` + single body with `totalLitros`, `preparacoesLitros`, `saldoLitros`, `totalRegistros`, `preparacoesRegistros`, `saldoRegistros`, tenant-scoped only | `tests/EstoqueVegetal.Api.Tests/Estoque/EstoqueResumoTests.cs:27-36` - `Assert.Equal(HttpStatusCode.OK, …)` + `Assert.Equal(25m, json.GetProperty("totalLitros").GetDecimal())` (+ all 6 fields); tenant scoping via global query filter `Data/AppDbContext.cs:42-43` (`CurrentTenantId != null && item.TenantId == CurrentTenantId`), `Sessoes` filter `Data/AppDbContext.cs:44-45` also scopes the EXISTS subquery | ✅ |
| RES-02: classification 20 L prep + 5 L saldo | `preparacoesLitros = 20`, `saldoLitros = 5`, `totalLitros = 25`, counts 1/1/2; saldo = exactly stocks pointed by `sessoes.estoque_saldo_id` | `EstoqueResumoTests.cs:24,31-36` - seeds `(20000,false),(5000,true)` (saldo seeded with `EstoqueSaldoId = estoque.Id` at `EstoqueResumoTests.cs:220`); asserts `20m/5m/25m` and `2/1/1`; EXISTS at `Features/Estoque/EstoqueLiquidoService.cs:56-61` | ✅ |
| RES-03: session debits 10 L of 20 L prep | net inventory: `preparacoesLitros = 10` | `EstoqueResumoTests.cs:46-55` - session consumes 10 L of seeded 20 000 ml; asserts `10m` prep, `0m` saldo, `1` prep record | ✅ |
| RES-04: tenant with no stocks | `200` with all volumes and counts zero | `EstoqueResumoTests.cs:80-93` - `Assert.Equal(0m, …)` on all 3 volumes and `0` on all 3 counts | ✅ |
| RES-05: no valid JWT | `401`, aggregate not computed | `EstoqueResumoTests.cs:96-103` - unauthenticated client, `Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode)`; `RequireAuthorization()` at `Features/Estoque/EstoqueLiquidoEndpoints.cs:50` | ✅ |
| RES-06: two tenants, distinct stocks | each tenant counts only its own records | `EstoqueResumoTests.cs:107-126` - owner 25m/2 vs neighbor `0m`/`0` via `TenantTestEnvironment` logins | ✅ |
| RES-07: existing contracts of `/api/v1/estoques-liquidos` and `/api/v1/sessoes` unchanged | no regression to existing contracts | `git show 5a4e80d --numstat`: only insertions (12 in `EstoqueLiquidoEndpoints.cs`, 37 in `EstoqueLiquidoService.cs`, 5 in `.http`, new test file); no existing route/test modified; full suite 279/279 green (this run) | ✅ |
| RES-08: non-integer ml volumes in liters | up to 3 decimal places, no silent rounding | `EstoqueResumoTests.cs:128-140` - seeds 1500/250 ml, asserts exact decimals `1.5m/0.25m/1.75m`; `EstoqueLiquidoService.cs:74` `volumeMl / 1000m` on `int` ml (≤3 decimals by construction) | ✅ |
| RES-09: dev environment | OpenAPI documents `GetEstoqueResumo`; `.http` has request example | `EstoqueResumoTests.cs:152-153` - asserts `operationId == "GetEstoqueResumo"` on `/openapi/v1.json`; `Features/Estoque/EstoqueLiquidoEndpoints.cs:46` `.WithName("GetEstoqueResumo")`; `estoqueVegetal.http:100-104` - `GET {{…}}/api/v1/estoques-liquidos/resumo` with `Authorization: Bearer {{auth_token}}` | ✅ |

**Status**: ✅ 9/9 ACs covered with spec-matched assertions (0 spec-precision gaps; RES-08's "no silent rounding" is pinned by exact-decimal asserts and the int-ml/1000m construction)

---

## Edge Cases

- [x] Saldo stock consumed by later session reports remaining as saldo — `EstoqueResumoTests.cs:59-77`: saldo 5 L debited 3 L by second session → asserts `saldoLitros = 2m`, `totalLitros = 12m`, `saldoRegistros = 1`. ✅
- [ ] Stock reaching volume **zero** stays in record counts and adds zero to volume — **NOT covered**: no test seeds a 0 ml (or fully-consumed-to-zero) stock; empirically confirmed by surviving mutant M3 below (`group.Count()` → `group.Count(item => item.VolumeMl > 0)` passed 8/8). ❌ → Fix 1
- [x] `estoque_saldo_id` pointing to another tenant's stock excluded from classification — structurally impossible: composite FK `(TenantId, EstoqueSaldoId)` at `Data/AppDbContext.cs:135`, plus global tenant filters on both entities (`Data/AppDbContext.cs:42-45`); behaviorally backed by RES-06 test `EstoqueResumoTests.cs:107-126`. ✅

---

## Discrimination Sensor

Scratch: `git worktree add /tmp/opencode/estoque-sensor HEAD` (never the real tree); quick gate `dotnet test --filter "FullyQualifiedName~EstoqueResumo"`; `git worktree remove --force` after. Baseline `git status --porcelain` (empty) re-checked after cleanup → identical (**isolation OK**).

| Mutation | File:line | Description | Killed? |
| -------- | --------- | ----------- | ------- |
| M1 | `Features/Estoque/EstoqueLiquidoService.cs:57,61` | Inverted EXISTS classification `sessao.EstoqueSaldoId == item.Id` → `!=` (both SaldoMl and SaldoRegistros) | ✅ Killed (4/8 failed — classification tests at `EstoqueResumoTests.cs:32,36,51,55,73-76`) |
| M2 | `Features/Estoque/EstoqueLiquidoService.cs:74` | Broke ml→L conversion `/1000m` → `/100m` | ✅ Killed (5/8 failed) |
| M3 | `Features/Estoque/EstoqueLiquidoService.cs:55` | Dropped zero-volume records from counts: `group.Count()` → `group.Count(item => item.VolumeMl > 0)` | ❌ **Survived** (8/8 passed) → Fix 1 |

**Sensor depth**: lightweight (3 mutations, highest-risk new code)
**Result**: 2 of 3 killed, 1 survived — verdict FAIL ❌

---

## Gate Check

- **Gate command**: `dotnet test` && `dotnet format estoqueVegetal.slnx --verify-no-changes`
- **Result**: 279 passed, 0 failed, 0 skipped (Testcontainers postgres:18-alpine)
- **Test count before feature**: 271
- **Test count after feature**: 279
- **Delta**: +8 (purely additive: `git show 5a4e80d --numstat` shows the only test change is the new `EstoqueResumoTests.cs`, 228 insertions / 0 deletions; no tests weakened or deleted)
- **Skipped tests**: none
- **Failures**: none; `dotnet format estoqueVegetal.slnx --verify-no-changes` exited 0 (FORMAT_OK)

---

## Code Quality

| Principle | Status |
| --------- | ------ |
| Minimum code (no features beyond spec) | ✅ one service method, one endpoint, one record |
| Surgical changes (only files required) | ✅ 6 files, all insertions |
| No scope creep / no unneeded abstractions | ✅ reuses `EstoqueLiquidoService`, existing group, `Produces` patterns |
| No "improvements" to unrelated code | ✅ 0 deletions anywhere |
| Matches existing patterns/style | ✅ minimal handler delegating to service; `WithName` + `Produces` like siblings |
| Spec-anchored outcome check (asserted values match spec) | ✅ all 9 ACs assert exact spec values |
| Per-layer coverage (domain 1:1 ACs; endpoint happy+error) | ✅ 8 integration tests ↔ RES-01..RES-08+09; endpoint 200+401+OpenAPI |
| Every test maps to a spec requirement | ✅ 8/8 tests map to RES IDs; no unclaimed tests |
| Documented guidelines followed: `AGENTS.md` (integration contract tests per endpoint; `.http`+OpenAPI kept current; multitenant tenant-from-JWT) | ✅ |

**Verdict note**: a senior engineer would approve the implementation itself; the FAIL is a test-discrimination gap, not a code defect.

---

## Fix Plans

### Fix 1: Zero-volume stock must stay in record counts (spec Edge Case, RES-04/RES-02)

- **Root cause**: tests only seed positive volumes (20 000, 5 000, 1 500, 250 ml), so `Count()` mutations that drop zero-volume rows are invisible.
- **Fix task**: in `tests/EstoqueVegetal.Api.Tests/Estoque/EstoqueResumoTests.cs`, add a `[Fact]` seeding e.g. `(0, false)` (+ optionally a fully-debited saldo) and assert `totalRegistros`/`preparacoesRegistros` still count it while volumes sum zero.
- **Verify**: re-run sensor M3 against the new suite — it must be killed.
- **Priority**: Major

---

## Requirement Traceability Update

| Requirement | Previous Status | New Status |
| ----------- | --------------- | ---------- |
| RES-01, RES-03..RES-09 | Verified | Verified (re-derived with evidence above) |
| RES-02 / RES-04 | Verified | Verified at AC level; **edge-case coverage gap** (zero-volume record counting) → reopen after Fix 1 |

(spec.md statuses left untouched by the Verifier; apply the reopen on the fix→re-verify cycle.)

---

## Summary

**Overall**: ❌ Not Ready

**Spec-anchored check**: 9/9 ACs matched spec outcome; 0 spec-precision gaps
**Sensor**: 2/3 mutations killed (M3 survived)
**Gate**: dotnet test 279/279 (+8 additive); dotnet format verify-no-changes clean

**What works**: endpoint, EXISTS classification, net-of-consumption, zeros, 401, tenant isolation, decimal precision, OpenAPI + `.http`, all ACs assert exact spec values.

**Issues found**: Edge case "stock at volume zero kept in counts" has no test; mutant M3 proves the suite cannot detect its regression. Fix 1 (test-only) closes it.

**Next steps**: route Fix 1 to an implementer, then re-verify (max 3 fix→re-verify iterations).
