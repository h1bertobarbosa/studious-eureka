# Cadastro Público de Contas Tasks

## Execution Protocol (MANDATORY -- do not skip)

Implement these tasks with the `tlc-spec-driven` skill: **activate it by name and follow its Execute flow and Critical Rules.** Do not search for skill files by filesystem path. The skill is the source of truth for the full flow (per-task cycle, sub-agent delegation, adequacy review, Verifier, discrimination sensor).

**If the skill cannot be activated, STOP and tell the user - do not proceed without it.**

---

**Design**: none (padrões existentes: `AuthService`/`UsuarioService`/`DbInitializer`)
**Status**: Done

---

## Test Coverage Matrix

> Generated from codebase, project guidelines, and spec - confirm before Execute. Guidelines found: `AGENTS.md` (testes de integração de contrato HTTP para cada endpoint), suíte existente `tests/EstoqueVegetal.Api.Tests`.

| Code Layer | Required Test Type | Coverage Expectation | Location Pattern | Run Command |
| ---------- | ------------------ | -------------------- | ---------------- | ----------- |
| Service (`ContaService`) | integration (PostgreSQL) | Todos os branches 1:1 com CAD-02/CAD-05; atomicidade e hash verificados no banco | `tests/EstoqueVegetal.Api.Tests/Contas/ContaServiceTests.cs` | `dotnet test` |
| Endpoint (`POST /api/v1/contas`) | integration (PostgreSQL) | Caminho feliz + todos os ACs de erro (400/403/409/413/429), Location, login pós-cadastro | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs` | `dotnet test` |
| Wiring (DI, rate limit, flag, OpenAPI, `.http`) | integration (via endpoint) | Coberto pelos testes de contrato do endpoint | idem | `dotnet test` |

## Gate Check Commands

> Generated from codebase - confirm before Execute.

| Gate Level | When to Use | Command |
| ---------- | ----------- | ------- |
| Quick | Após tarefas com testes filtráveis | `dotnet test --filter "FullyQualifiedName~Contas"` |
| Full | Após tarefas com testes de integração | `dotnet test` |
| Build | Fechamento de fase/feature | `dotnet build && dotnet test && dotnet format --verify-no-changes` |

---

## Execution Plan

Phases are ordered and run sequentially - each phase completes before the next begins, and tasks within a phase execute in order.

### Phase 1: Provisionamento atômico de conta

```
T1 → T2
```

---

## Task Breakdown

### F3: Asserir respostas documentadas no OpenAPI (CAD-10)

**What**: Teste OpenAPI passa a assertir o conjunto de status documentados (201/400/403/409/413/429) além do operationId.
**Where**: `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs`
**Depends on**: None (Verifier gap 2)
**Requirement**: CAD-10

**Tests**: integration
**Gate**: quick

**Status**: ✅ Complete

### F4: Aceitar senha unicode sem composição (CAD-04 edge)

**What**: Teste de serviço com senha `"frase secreta com acentuação"` → 201 + hash verificável.
**Where**: `tests/EstoqueVegetal.Api.Tests/Contas/ContaServiceTests.cs`
**Depends on**: None (Verifier gap 4)
**Requirement**: CAD-04

**Tests**: integration
**Gate**: quick

**Status**: ✅ Complete

### T1: Service de provisionamento de conta

**What**: Criar `ContaService` que provisiona tenant ativo e usuário administrador ativo numa única transação (padrão `DbInitializer`: `TenantContext.Initialize` + `PasswordHasher`), retornando resultado tipado com `TenantId`/`UserId` ou conflito de e-mail.
**Where**: `Features/Contas/ContaService.cs`
**Depends on**: None
**Reuses**: `Data/DbInitializer.cs` (inicialização de contexto e hash), `Features/Usuarios/UsuarioService.cs` (tratamento de `PostgresException` unique violation), `Features/Tenancy/Tenant.cs`, `Features/Auth/User.cs`
**Requirement**: CAD-02, CAD-05

**Tools**:

- MCP: serena (navegação simbólica), context7 (docs EF Core/.NET se necessário)
- Skill: NONE

**Done when**:

- [ ] `CreateAsync(ContaRequest, CancellationToken)` cria tenant (`Guid.NewGuid()`, ativo, nome trimado 1–200) e usuário (`IsAdmin=true`, ativo, `NormalizedEmail`, hash) no mesmo `SaveChangesAsync`
- [ ] Conflito de e-mail (unique violation em `normalized_email`) retorna resultado de conflito sem persistir tenant órfão (rollback transacional comprovado no banco)
- [ ] Valores de entrada já chegados ao service são trimados/normalizados como nos endpoints de usuários
- [ ] Testes: happy path persiste tenant+usuário vinculados; e-mail duplicado não deixa tenant; senha não persiste em texto puro; cadastros concorrentes com mesmo e-mail deixam exatamente um par tenant+usuário
- [ ] Gate: `dotnet test --filter "FullyQualifiedName~Contas"` passa

**Tests**: integration
**Gate**: quick

**Commit**: `feat(contas): provision tenant and admin account atomically`

**Status**: ✅ Complete (4/4 testes; gate quick verde)

---

### T2: Endpoint público POST /api/v1/contas

**What**: Expor `POST /api/v1/contas` com validação por campo (400), flag `SIGNUP_ENABLED` (403 antes de validar), rate limit de janela fixa 5/min por IP (429 + `Retry-After`), limite de corpo 16 KiB (413), `201 Created` com corpo `{ tenantId, userId }` e `Location: /api/v1/usuarios/{userId}`; registrar DI, rate limiter e mapeamento em `Program.cs`; documentar no OpenAPI (nome `CreateConta`) e no `estoqueVegetal.http`; registrar `SIGNUP_ENABLED` no `.env.example`.
**Where**: `Features/Contas/ContaEndpoints.cs`
**Depends on**: T1
**Reuses**: `Features/Auth/AuthEndpoints.cs` (filtro de payload, rate limit, problem details), `Features/Usuarios/UsuarioEndpoints.cs` (mensagens de validação em português), `Program.cs` políticas existentes
**Requirement**: CAD-01, CAD-03, CAD-04, CAD-06, CAD-07, CAD-08, CAD-09, CAD-10, CAD-11

**Tools**:

- MCP: serena, context7
- Skill: NONE

**Done when**:

- [ ] Corpo válido retorna 201 com `tenantId`/`userId` persistidos e `Location: /api/v1/usuarios/{userId}`
- [ ] Login com credenciais recém-criadas retorna 200 com JWT `tenant_id` do tenant criado
- [ ] Campos ausentes/limites/formato retornam 400 problem+json com erros por campo (`organizationName`, `name`, `email`, `password`) e nada é persistido
- [ ] E-mail duplicado retorna 409 "Não foi possível utilizar este e-mail." sem tenant órfão
- [ ] `SIGNUP_ENABLED=false` (use setting na factory de teste) retorna 403 antes de validar; valor não booleano trata como false; ausente = habilitado
- [ ] 6ª requisição dentro de 1 minuto do mesmo IP retorna 429 com `Retry-After`
- [ ] Corpo > 16 KiB retorna 413
- [ ] Suítes existentes (auth, tenancy, usuários, estoque, sessões) continuam verdes — CAD-09
- [ ] `dotnet build`, `dotnet test` e `dotnet format --verify-no-changes` passam
- [ ] `.env.example` e `estoqueVegetal.http` atualizados; endpoint nomeado `CreateConta` no OpenAPI

**Tests**: integration
**Gate**: build

**Commit**: `feat(contas): add public account signup endpoint`

**Status**: ✅ Complete (23 testes de endpoint/service; 270/270 na suíte; build+format verdes; `ApiFactory` ganhou settings opcionais para testar a flag)

---

## Phase Execution Map

```
Phase 1:  T1 ------→ T2
```

Execution is strictly sequential - there is no intra-phase parallelism. A single agent works one task at a time, in order.

---

## Task Granularity Check

| Task | Scope | Status |
| ---- | ----- | ------ |
| T1: ContaService | 1 service + testes | ✅ Granular |
| T2: POST /api/v1/contas | 1 endpoint + wiring + testes | ✅ Granular |

---

## Diagram-Definition Cross-Check

| Task | Depends On (task body) | Diagram Shows | Status |
| ---- | ---------------------- | ------------- | ------ |
| T1 | None | T1 (início da fase) | ✅ Match |
| T2 | T1 | T1 → T2 | ✅ Match |

---

## Test Co-location Validation

| Task | Code Layer Created/Modified | Matrix Requires | Task Says | Status |
| ---- | --------------------------- | --------------- | --------- | ------ |
| T1 | Service (`ContaService`) | integration | integration | ✅ OK |
| T2 | Endpoint + wiring | integration | integration | ✅ OK |
