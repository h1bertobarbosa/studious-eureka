# Resumo de Estoque para o Painel Tasks

## Execution Protocol (MANDATORY -- do not skip)

Implement these tasks with the `tlc-spec-driven` skill: **activate it by name and follow its Execute flow and Critical Rules.** Do not search for skill files by filesystem path. The skill is the source of truth for the full flow (per-task cycle, sub-agent delegation, adequacy review, Verifier, discrimination sensor).

**If the skill cannot be activated, STOP and tell the user - do not proceed without it.**

---

**Design**: none (agregado no `EstoqueLiquidoService` existente + endpoint no grupo atual)
**Status**: Draft

---

## Test Coverage Matrix

> Generated from codebase, project guidelines, and spec - confirm before Execute. Guidelines found: `AGENTS.md` (testes de integração de contrato HTTP para cada endpoint), suíte existente `tests/EstoqueVegetal.Api.Tests`.

| Code Layer | Required Test Type | Coverage Expectation | Location Pattern | Run Command |
| ---------- | ------------------ | -------------------- | ---------------- | ----------- |
| Agregado (`EstoqueLiquidoService.ResumoAsync`) | integration (PostgreSQL) | Todos os ACs RES-01..RES-08 1:1, incluindo classificação EXISTS, débito líquido, zeros e isolamento | `tests/EstoqueVegetal.Api.Tests/Estoque/EstoqueResumoTests.cs` | `dotnet test` |
| Endpoint (`GET /resumo`) | integration (PostgreSQL) | Caminho feliz + 401 + contrato do corpo + OpenAPI | idem | `dotnet test` |

## Gate Check Commands

> Generated from codebase - confirm before Execute.

| Gate Level | When to Use | Command |
| ---------- | ----------- | ------- |
| Quick | Tarefa com testes filtráveis | `dotnet test --filter "FullyQualifiedName~EstoqueResumo"` |
| Build | Fechamento | `dotnet build && dotnet test && dotnet format estoqueVegetal.slnx --verify-no-changes` |

---

## Execution Plan

### Phase 1: Agregado e endpoint

```
T1
```

---

## Task Breakdown

### T1: Agregado de estoque com separação de saldos

**What**: Adicionar `ResumoAsync` ao `EstoqueLiquidoService` (volumes atuais em litros, classificação por `EXISTS(sessoes.estoque_saldo_id)`, contagens) e o endpoint autenticado `GET /api/v1/estoques-liquidos/resumo` nomeado `GetEstoqueResumo`, com OpenAPI e exemplo no `estoqueVegetal.http`.
**Where**: `Features/Estoque/EstoqueLiquidoService.cs`
**Depends on**: None
**Reuses**: `EstoqueLiquidoEndpoints.cs` (grupo, `RequireAuthorization`, padrões `Produces`), `SessaoTestHelpers.cs` para semear sessões com saldo, `TenantTestEnvironment`
**Requirement**: RES-01..RES-09

**Tools**:

- MCP: serena, context7 (EF Core `GroupBy`/`Sum` translation se necessário)
- Skill: NONE

**Done when**:

- [ ] `GET /resumo` retorna 200 com `totalLitros`, `preparacoesLitros`, `saldoLitros`, `totalRegistros`, `preparacoesRegistros`, `saldoRegistros` escopados ao tenant do JWT
- [ ] Classificação: 20 L preparação + 5 L saldo → 20/5/25 com contagens; saldo consumido reduz `saldoLitros`
- [ ] Débito líquido: sessão que consome 10 L de preparação de 20 L → `preparacoesLitros = 10`
- [ ] Tenant vazio → 200 com zeros; sem JWT → 401; tenant vizinho não contamina
- [ ] Litros com até 3 casas decimais (ml/1000)
- [ ] Suíte completa verde (RES-07); OpenAPI `GetEstoqueResumo` + `.http` atualizados
- [ ] Gate build passa

**Tests**: integration
**Gate**: build

**Commit**: `feat(estoque): add tenant stock summary with session balances`

**Status**: ✅ Complete (8/8 testes; 279/279 na suíte; build+format verdes)

---

## Phase Execution Map

```
Phase 1:  T1
```

## Task Granularity Check

| Task | Scope | Status |
| ---- | ----- | ------ |
| T1: ResumoAsync + GET /resumo | 1 agregado + 1 endpoint | ✅ Granular |

## Diagram-Definition Cross-Check

| Task | Depends On (task body) | Diagram Shows | Status |
| ---- | ---------------------- | ------------- | ------ |
| T1 | None | T1 (único) | ✅ Match |

## Test Co-location Validation

| Task | Code Layer Created/Modified | Matrix Requires | Task Says | Status |
| ---- | --------------------------- | --------------- | --------- | ------ |
| T1 | Service + Endpoint | integration | integration | ✅ OK |
