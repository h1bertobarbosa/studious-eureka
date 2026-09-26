# Sessões (saída de estoque) Tasks

## Execution Protocol (MANDATORY -- do not skip)

Implement these tasks with the `tlc-spec-driven` skill: **activate it by name and follow its Execute flow and Critical Rules.** Do not search for skill files by filesystem path. The skill is the source of truth for the full flow (per-task cycle, sub-agent delegation, adequacy review, Verifier, discrimination sensor).

**If the skill cannot be activated, STOP and tell the user - do not proceed without it.**

---

**Design**: `.specs/features/sessoes/design.md`
**Spec**: `.specs/features/sessoes/spec.md`
**Status**: Done

---

## Test Coverage Matrix

> Generated from codebase, project guidelines, and spec - confirm before Execute. Guidelines found: `AGENTS.md` (testes de integração do contrato HTTP por endpoint; cobertura de validação, ausência, autorização e limites).

| Code Layer | Required Test Type | Coverage Expectation | Location Pattern | Run Command |
| ---------- | ------------------ | -------------------- | ---------------- | ----------- |
| Serviço transacional (SessaoService) | integration (Postgres real; `FOR UPDATE` não existe no InMemory) | Débito multi-estoque 1:1 com SES-02; 422 de existência/disponibilidade; estoque de saldo; zerado; atomicidade | `tests/EstoqueVegetal.Api.Tests/Sessoes/SessaoServiceTests.cs` | `dotnet test tests/EstoqueVegetal.Api.Tests --filter "FullyQualifiedName~Sessoes"` |
| Endpoints HTTP | integration | Cada rota: caminho feliz + todos os 400/422/401/404 listados + edge cases | `tests/EstoqueVegetal.Api.Tests/Sessoes/*EndpointTests.cs` | `dotnet test tests/EstoqueVegetal.Api.Tests` |
| Entidade / mapeamento / migration | none | - (build gate only) | - | build gate only |

## Gate Check Commands

> Generated from codebase - confirm before Execute.

| Gate Level | When to Use | Command |
| ---------- | ----------- | ------- |
| Quick | Not used in this feature (service tests need Postgres) | - |
| Full | After service and endpoint tasks | `dotnet test tests/EstoqueVegetal.Api.Tests` |
| Build | After phase completion or entity-only tasks | `dotnet build && dotnet format estoqueVegetal.slnx --verify-no-changes && dotnet test tests/EstoqueVegetal.Api.Tests` |

---

## Execution Plan

Phases are ordered and run sequentially - each phase completes before the next begins, and tasks within a phase execute in order.

### Phase 1: Foundation

```
T1 -> T2
```

### Phase 2: HTTP API

```
T3 -> T4
```

```
Cross-phase: T2 -> T3
```

---

## Task Breakdown

### T1: Entidades Sessao e SessaoVegetal com mapeamento e migration

**What**: Criar entidades, mapear no `AppDbContext` (tabelas `sessoes` e `sessao_vegetais`, snake_case, FK cascade) e gerar a migration `AddSessoes`.
**Where**: `Features/Sessoes/Sessao.cs`, `Features/Sessoes/SessaoVegetal.cs`, `Data/AppDbContext.cs` (modify), `Data/Migrations/*_AddSessoes.cs` (generated)
**Depends on**: None
**Reuses**: padrão de mapeamento de `Data/AppDbContext.cs`; truncagem µs da lição L-001
**Requirement**: SES-01 (infra), SES-16 (infra)

**Tools**:

- MCP: NONE
- Skill: NONE

**Done when**:

- [x] Tabelas `sessoes` e `sessao_vegetais` criadas com colunas do design, sem tocar tabelas existentes
- [x] FK `sessao_vegetais.sessao_id` → `sessoes.id` com cascade delete
- [x] `dotnet build` sem erros

**Tests**: none (matrix: entidade/mapeamento = build gate only)
**Gate**: build ✅

---

### T2: Serviço transacional de registro com débito e estoque de saldo

**What**: Criar `SessaoService.RegistrarAsync` com transação + `FOR UPDATE` nos estoques, validação de existência/disponibilidade (422), débito de `volume_ml`, cálculo de consumida e criação do estoque de saldo (`Saldo {sessao} M {dirigente}`).
**Where**: `Features/Sessoes/SessaoService.cs`, `Program.cs` (register), `tests/EstoqueVegetal.Api.Tests/Sessoes/SessaoServiceTests.cs`, `tests/EstoqueVegetal.Api.Tests/Infrastructure/SeedHelper.cs` (novo helper de seed de estoque/usuário se necessário)
**Depends on**: T1
**Reuses**: `EstoqueLiquidoService` (padrão), truncagem µs, conversor lowercase existente
**Requirement**: SES-02, SES-03, SES-04, SES-05 (cálculo), SES-07, SES-08, SES-09, SES-16

**Tools**:

- MCP: NONE
- Skill: NONE

**Done when**:

- [x] Débito de dois estoques (10 L cada) grava sessão e deixa 10000 ml em cada
- [x] Consumida = usada − saldo persistida em ml; filtrada = soma dos itens
- [x] Saldo 5 L cria estoque com observacoes `Saldo {sessao} M {dirigente}`, volume 5000 ml, 1 pet, mestre dirigente, local sessão
- [x] Saldo 0 não cria estoque de saldo
- [x] Estoque inexistente e volume acima do disponível retornam 422 sem alterar nenhum estoque (atomicidade verificada)
- [x] Estoque totalmente debitado permanece com volume 0
- [x] Débito concorrente além do disponível: primeira passa, segunda 422 (sequencial no teste)
- [x] Gate full passa com todos os testes novos e pré-existentes

**Tests**: integration (SessaoServiceTests, coleção postgres) — 7 casos
**Gate**: full ✅ (80/80)

---

### T3: Endpoint POST /api/v1/sessoes

**What**: Expor criação autenticada com validação no limite HTTP (campos da sessão, copos, array vegetal com até 3 casas decimais, fechamento usada = soma, duplicidade), `201` com `Location` e corpo em litros, `400`, `422`, `401`.
**Where**: `Features/Sessoes/SessaoEndpoints.cs`, `Program.cs` (map), `tests/EstoqueVegetal.Api.Tests/Sessoes/CreateSessaoEndpointTests.cs`
**Depends on**: T2
**Reuses**: padrão de `Features/Estoque/EstoqueLiquidoEndpoints.cs` (validação, filtro de tamanho, OpenAPI)
**Requirement**: SES-01, SES-02, SES-03, SES-04, SES-05, SES-06, SES-07, SES-08, SES-10, SES-11, SES-12, SES-13, SES-14, SES-15, SES-16

**Tools**:

- MCP: NONE
- Skill: NONE

**Done when**:

- [x] Caminho feliz com dois estoques retorna `201`, `Location`, corpo com `quantidadeFiltradaLitros` 20, `quantidadeConsumidaLitros` 15, `saldoLitros` 5, `estoqueSaldoId` preenchido e array `vegetal` em litros
- [x] Banco: estoques debitados em ml, sessão + itens persistidos, `registrado_por` = usuário do token
- [x] Cada validação de campo retorna `400` apontando o campo (sessão/data/tipo/dirigente/mestre/auxiliar ausentes ou > limite; copos 0→ok/negativo/100001; vegetal ausente/vazio/>50 itens/volume ≤ 0/> 100000/4 casas; usada ≠ soma; saldo negativo e > usada; duplicidade de estoqueId; explanacao/leitura 1001)
- [x] Estoque inexistente e disponível insuficiente retornam `422` com Problem Details apontando o item; sem token retorna `401`
- [x] Gate full passa com todos os testes novos e pré-existentes

**Tests**: integration (CreateSessaoEndpointTests, coleção postgres) — 28 casos
**Gate**: full ✅ (108/108)

---

### T4: Endpoint GET /api/v1/sessoes/{id}

**What**: Expor consulta autenticada por id retornando a representação em litros com o array `vegetal`, com `400` para id não GUID, `404` para inexistente e `401` sem token; atualizar `estoqueVegetal.http`.
**Where**: `Features/Sessoes/SessaoEndpoints.cs` (modify), `estoqueVegetal.http` (modify), `tests/EstoqueVegetal.Api.Tests/Sessoes/GetSessaoEndpointTests.cs`
**Depends on**: T3
**Reuses**: serialização de resposta do T3; padrão do GET de estoque
**Requirement**: SES-17, SES-18, SES-19

**Tools**:

- MCP: NONE
- Skill: NONE

**Done when**:

- [x] Id existente retorna `200` com a mesma representação do POST, incluindo array `vegetal` em litros
- [x] Id não GUID retorna `400`; id inexistente retorna `404` com Problem Details; sem token retorna `401`
- [x] `estoqueVegetal.http` cobre criar sessão e consultar com Bearer token
- [x] Gate full passa; `dotnet format --verify-no-changes` limpo

**Tests**: integration (GetSessaoEndpointTests, coleção postgres) — 4 casos
**Gate**: full ✅ (112/112)

**Nota**: para o GET devolver `estoqueSaldoId`, a referência passou a ser persistida em `sessoes.estoque_saldo_id` (migration `AddSessaoEstoqueSaldoId`).

---

## Phase Execution Map

```
Phase 1:  T1 -> T2
Phase 2:  T3 -> T4

Cross-phase: T2 -> T3
```

Execution is strictly sequential - there is no intra-phase parallelism. A single agent (or batch worker) works one task at a time, in order. Total: 4 tasks, single batch, inline execution.

---

---

## Fix Tasks (do Verifier)

### FIX-1: Cobrir condições de validação enumeradas sem asserção

**What**: Testes para SES-11/SES-12 e minors: copos ausente; vegetal ausente/null; >50 itens; volumeLitros ausente e >100000 por item; tipoSessao 101; leituraDocumento 1001; débito de estoque com volume 0 (422); trim de dirigente obrigatório.
**Where**: `tests/EstoqueVegetal.Api.Tests/Sessoes/CreateSessaoEndpointTests.cs`
**Requirement**: SES-10, SES-11, SES-12, SES-14
**Status**: ✅ Done

### FIX-2: Matar mutante do FOR UPDATE com débito concorrente real

**What**: Teste com 10 débitos concorrentes de 5000 ml sobre estoque de 20000 ml: exatamente 4 sucesso, 6 falha, volume final 0. Sem `FOR UPDATE`, mais de 4 passam e o teste falha.
**Where**: `tests/EstoqueVegetal.Api.Tests/Sessoes/SessaoServiceTests.cs`
**Requirement**: Edge case de concorrência
**Status**: ✅ Done

---

## Task Granularity Check

| Task | Scope | Status |
| ---- | ----- | ------ |
| T1: Entidades + mapeamento + migration | 2 entidades + 1 migration | ✅ Granular |
| T2: Serviço transacional | 1 serviço + testes de integração | ✅ Granular |
| T3: Endpoint POST | 1 endpoint + testes de integração | ✅ Granular |
| T4: Endpoint GET | 1 endpoint + .http + testes de integração | ✅ Granular |

## Diagram-Definition Cross-Check

| Task | Depends On (task body) | Diagram Shows | Status |
| ---- | ---------------------- | ------------- | ------ |
| T1 | None | Sem aresta de entrada | ✅ Match |
| T2 | T1 | T1 -> T2 | ✅ Match |
| T3 | T2 | T2 -> T3 | ✅ Match |
| T4 | T3 | T3 -> T4 | ✅ Match |

## Test Co-location Validation

| Task | Code Layer Created/Modified | Matrix Requires | Task Says | Status |
| ---- | --------------------------- | --------------- | --------- | ------ |
| T1 | Entidade / mapeamento / migration | none | none | ✅ OK |
| T2 | Serviço transacional | integration | integration | ✅ OK |
| T3 | Endpoint HTTP | integration | integration | ✅ OK |
| T4 | Endpoint HTTP | integration | integration | ✅ OK |
