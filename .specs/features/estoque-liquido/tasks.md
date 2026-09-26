# Estoque líquido Tasks

## Execution Protocol (MANDATORY -- do not skip)

Implement these tasks with the `tlc-spec-driven` skill: **activate it by name and follow its Execute flow and Critical Rules.** Do not search for skill files by filesystem path. The skill is the source of truth for the full flow (per-task cycle, sub-agent delegation, adequacy review, Verifier, discrimination sensor).

**If the skill cannot be activated, STOP and tell the user - do not proceed without it.**

---

**Design**: inline (escopo médio, sem decisões arquiteturais novas)
**Spec**: `.specs/features/estoque-liquido/spec.md`
**Status**: Done

---

## Test Coverage Matrix

> Generated from codebase, project guidelines, and spec - confirm before Execute. Guidelines found: `AGENTS.md` (testes de integração do contrato HTTP por endpoint; cobertura de validação, ausência, autorização e limites).

| Code Layer | Required Test Type | Coverage Expectation | Location Pattern | Run Command |
| ---------- | ------------------ | -------------------- | ---------------- | ----------- |
| Serviço (EstoqueLiquidoService) | unit | Conversão L→ml 1:1 com EST-02; consulta por id; casos de borda | `tests/EstoqueVegetal.Api.Tests/Estoque/EstoqueLiquidoServiceTests.cs` | `dotnet test tests/EstoqueVegetal.Api.Tests --filter "FullyQualifiedName~EstoqueLiquidoServiceTests"` |
| Endpoints HTTP | integration | Cada rota: caminho feliz + todos os erros listados + 401 + 413 | `tests/EstoqueVegetal.Api.Tests/Estoque/*EndpointTests.cs` | `dotnet test tests/EstoqueVegetal.Api.Tests` |
| Entidade / mapeamento / migration | none | - (build gate only) | - | build gate only |

## Gate Check Commands

> Generated from codebase - confirm before Execute.

| Gate Level | When to Use | Command |
| ---------- | ----------- | ------- |
| Quick | After tasks with unit tests only | `dotnet test tests/EstoqueVegetal.Api.Tests --filter "FullyQualifiedName~EstoqueLiquidoServiceTests"` |
| Full | After tasks with integration tests | `dotnet test tests/EstoqueVegetal.Api.Tests` |
| Build | After phase completion or entity-only tasks | `dotnet build && dotnet format --verify-no-changes && dotnet test tests/EstoqueVegetal.Api.Tests` |

---

## Execution Plan

Phases are ordered and run sequentially - each phase completes before the next begins, and tasks within a phase execute in order.

### Phase 1: Foundation

```
T1 → T2
```

### Phase 2: HTTP API

```
T3 → T4
```

---

## Task Breakdown

### T1: Entidade EstoqueLiquido com mapeamento e migration

**What**: Criar a entidade `EstoqueLiquido` com coluna `volume_ml` inteira, mapear no `AppDbContext` (tabela `estoques_liquidos`, snake_case) e gerar a migration `AddEstoqueLiquido`.
**Where**: `Features/Estoque/EstoqueLiquido.cs`, `Data/AppDbContext.cs` (modify), `Data/Migrations/*_AddEstoqueLiquido.cs` (generated)
**Depends on**: None
**Reuses**: padrão de mapeamento de `Data/AppDbContext.cs` (User)
**Requirement**: EST-02

**Tools**:

- MCP: NONE
- Skill: NONE

**Done when**:

- [x] Entidade com Id, TipoRecipiente, QuantidadeRecipientes, VolumeMl, MestrePreparo, LocalPreparo, Observacoes, RegistradoPor e CriadoEm
- [x] Colunas em snake_case; `tipo_recipiente` persistido como texto `pet`/`vidro`
- [x] Migration `AddEstoqueLiquido` gera a tabela `estoques_liquidos` sem tocar `users`
- [x] `dotnet build` sem erros

**Tests**: none (matrix: entidade/mapeamento = build gate only)
**Gate**: build ✅

---

### T2: Serviço com conversão de litros para mililitros

**What**: Criar `EstoqueLiquidoService` com `CreateAsync` (valida limites, converte `volumeLitros` decimal para `volumeMl` inteiro multiplicando por 1000, grava auditoria) e `GetByIdAsync`.
**Where**: `Features/Estoque/EstoqueLiquidoService.cs`, `Program.cs` (register), `tests/EstoqueVegetal.Api.Tests/Estoque/EstoqueLiquidoServiceTests.cs`
**Depends on**: T1
**Reuses**: padrão de `Features/Auth/AuthService.cs`; `TimeProvider` já registrado
**Requirement**: EST-02, EST-08, EST-10

**Tools**:

- MCP: NONE
- Skill: NONE

**Done when**:

- [x] 20 litros persistem `VolumeMl` igual a 20000; 20.5 → 20500
- [x] `observacoes` em branco grava null; textos persistem sem espaços nas bordas
- [x] `CriadoEm` em UTC e `RegistradoPor` gravados na criação
- [x] `GetByIdAsync` retorna o lançamento por id e null quando inexistente
- [x] Gate quick passa com todos os testes novos

**Tests**: unit (EstoqueLiquidoServiceTests, EF InMemory) — 9 casos
**Gate**: quick ✅

---

### T3: Endpoint POST /api/v1/estoques-liquidos

**What**: Expor criação autenticada com validação no limite HTTP (tipo, quantidade, volume com até 3 casas, textos, observações), `201 Created` com `Location` e corpo em litros, `400`, `401` e `413`.
**Where**: `Features/Estoque/EstoqueLiquidoEndpoints.cs`, `Program.cs` (map), `tests/EstoqueVegetal.Api.Tests/Estoque/CreateEstoqueLiquidoEndpointTests.cs`
**Depends on**: T2
**Reuses**: padrão de `Features/Auth/AuthEndpoints.cs` (validação, filtro de tamanho, OpenAPI)
**Requirement**: EST-01, EST-02, EST-03, EST-04, EST-05, EST-06, EST-07, EST-08, EST-09, EST-10, EST-11

**Tools**:

- MCP: NONE
- Skill: NONE

**Done when**:

- [x] Caminho feliz retorna `201`, `Location` `/api/v1/estoques-liquidos/{id}` e corpo com `volumeLitros` igual a 20 para entrada 20
- [x] Banco persiste `volume_ml` igual a 20000 e `registrado_por` igual ao id do usuário do token
- [x] Cada campo inválido retorna `400` apontando o campo (volume ≤ 0, > 100000, 4 casas decimais; tipo inválido; quantidade 0 e 10001; mestre/local vazio e 201 chars; observacoes 1001)
- [x] Sem token retorna `401`; corpo acima de 16 KiB retorna `413`
- [x] `tipoRecipiente` `PET` é aceito e normalizado; `observacoes` ausente vira null
- [x] Gate full passa com todos os testes novos e pré-existentes

**Tests**: integration (CreateEstoqueLiquidoEndpointTests, coleção postgres) — 27 casos
**Gate**: full ✅ (68/68 na entrega; 73/73 após fixes)

---

### T4: Endpoint GET /api/v1/estoques-liquidos/{id}

**What**: Expor consulta autenticada por id retornando a representação em litros, com `400` para id não GUID, `404` para inexistente e `401` sem token; atualizar `estoqueVegetal.http`.
**Where**: `Features/Estoque/EstoqueLiquidoEndpoints.cs` (modify), `estoqueVegetal.http` (modify), `tests/EstoqueVegetal.Api.Tests/Estoque/GetEstoqueLiquidoEndpointTests.cs`
**Depends on**: T3
**Reuses**: serialização de resposta do T3
**Requirement**: EST-12, EST-13, EST-14

**Tools**:

- MCP: NONE
- Skill: NONE

**Done when**:

- [x] Id existente retorna `200` com `volumeLitros` igual a 20 para `volume_ml` 20000
- [x] Id não GUID retorna `400`; id inexistente retorna `404` com Problem Details; sem token retorna `401`
- [x] `estoqueVegetal.http` cobre criar e consultar com Bearer token
- [x] Gate full passa; `dotnet format --verify-no-changes` limpo

**Tests**: integration (GetEstoqueLiquidoEndpointTests, coleção postgres) — 4 casos
**Gate**: full ✅ (72/72)

---

## Phase Execution Map

```
Phase 1:  T1 -> T2
Phase 2:  T3 -> T4

Cross-phase: T2 -> T3
```

Execution is strictly sequential - there is no intra-phase parallelism. A single agent (or batch worker) works one task at a time, in order. Total: 4 tasks, single batch, inline execution.

---

## Fix Tasks (do Verifier)

### FIX-1: Alinhar CriadoEm à precisão de microssegundos do armazenamento

**What**: Truncar `CriadoEm` para µs no serviço antes de persistir, eliminando flap do EST-12 (ticks de 100 ns vs `timestamptz` em µs).
**Where**: `Features/Estoque/EstoqueLiquidoService.cs`, `tests/EstoqueVegetal.Api.Tests/Estoque/EstoqueLiquidoServiceTests.cs`
**Requirement**: EST-12
**Status**: ✅ Done

### FIX-2: Persistir tipo de recipiente em minúsculas

**What**: Conversor explícito no mapeamento (`ToString().ToLowerInvariant()` + parse case-insensitive) para a coluna bruta `tipo_recipiente` armazenar `pet`/`vidro`, com asserção de coluna bruta no teste de integração.
**Where**: `Data/AppDbContext.cs`, `tests/EstoqueVegetal.Api.Tests/Estoque/CreateEstoqueLiquidoEndpointTests.cs`
**Requirement**: Edge case de normalização
**Status**: ✅ Done

---

## Task Granularity Check

| Task | Scope | Status |
| ---- | ----- | ------ |
| T1: Entidade + mapeamento + migration | 1 entidade + 1 migration | ✅ Granular |
| T2: Serviço com conversão | 1 serviço + testes unitários | ✅ Granular |
| T3: Endpoint POST | 1 endpoint + testes de integração | ✅ Granular |
| T4: Endpoint GET | 1 endpoint + .http + testes de integração | ✅ Granular |

## Diagram-Definition Cross-Check

| Task | Depends On (task body) | Diagram Shows | Status |
| ---- | ---------------------- | ------------- | ------ |
| T1 | None | Sem aresta de entrada | ✅ Match |
| T2 | T1 | T1 → T2 | ✅ Match |
| T3 | T2 | T2 → T3 | ✅ Match |
| T4 | T3 | T3 → T4 | ✅ Match |

## Test Co-location Validation

| Task | Code Layer Created/Modified | Matrix Requires | Task Says | Status |
| ---- | --------------------------- | --------------- | --------- | ------ |
| T1 | Entidade / mapeamento / migration | none | none | ✅ OK |
| T2 | Serviço | unit | unit | ✅ OK |
| T3 | Endpoint HTTP | integration | integration | ✅ OK |
| T4 | Endpoint HTTP | integration | integration | ✅ OK |
