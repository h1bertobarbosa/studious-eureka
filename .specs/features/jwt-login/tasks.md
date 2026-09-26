# Tarefas do login JWT

## Execution Protocol (MANDATORY -- do not skip)

Implemente estas tarefas com a skill `tlc-spec-driven`: ative-a por nome e siga
o fluxo Execute e suas Critical Rules. Não procure os arquivos da skill por um
caminho presumido.

Se a skill não puder ser ativada, pare e informe o usuário.

**Design:** `.specs/features/jwt-login/design.md`
**Status:** In Progress

## Test Coverage Matrix

> Gerada a partir de `AGENTS.md`, da especificação e do design. O repositório
> ainda não possui testes; aplicam-se os padrões fortes e a decisão aprovada de
> usar xUnit, WebApplicationFactory e PostgreSQL real em Testcontainers.

| Code Layer | Required Test Type | Coverage Expectation | Location Pattern | Run Command |
| ---------- | ------------------ | -------------------- | ---------------- | ----------- |
| Serviço de autenticação e token | unit | Todos os ramos e critérios AUTH-01 a AUTH-05 e AUTH-13 | `tests/**/*.cs` | `dotnet test --filter Category=Unit` |
| Persistência e bootstrap | integration | Migrations, unicidade e casos AUTH-07 a AUTH-10 e AUTH-16 | `tests/**/*.cs` | `dotnet test --filter Category=Integration` |
| Endpoints HTTP | integration | Sucesso, validação e erros de todas as rotas e AUTH-01 a AUTH-15 | `tests/**/*.cs` | `dotnet test --filter Category=Integration` |
| Entidades, options e Docker | none | Build e validação estrutural | `**/*.cs`, `compose.yaml` | build gate only |

## Gate Check Commands

> Gerados a partir do SDK .NET e das regras do repositório.

| Gate Level | When to Use | Command |
| ---------- | ----------- | ------- |
| Quick | Após lógica isolada | `dotnet test estoqueVegetal.slnx --filter Category=Unit` |
| Full | Após persistência ou endpoint | `dotnet test estoqueVegetal.slnx` |
| Build | Após infraestrutura ou fim de fase | `dotnet format estoqueVegetal.slnx --verify-no-changes && dotnet build estoqueVegetal.slnx && dotnet test estoqueVegetal.slnx` |

## Execution Plan

As fases e suas tarefas são sequenciais.

### Phase 1: Foundation

```text
T1 → T2 → T3
```

### Phase 2: Authentication core

```text
T3 → T4 → T5
```

### Phase 3: HTTP integration

```text
T5 → T6 → T7 → T8
```

## Task Breakdown

### T1: Preparar solução, testes e controle de versão

**What:** Criar o baseline versionável e um projeto xUnit capaz de hospedar a
API em testes de integração.
**Where:** `.gitignore`
**Depends on:** None
**Reuses:** `estoqueVegetal.csproj`, `Program.cs`
**Requirement:** AUTH-01, AUTH-06

**Tools:**

- MCP: NONE
- Skill: `tlc-spec-driven`

**Done when:**

- [x] Git está inicializado e artefatos `bin`, `obj`, segredos e ambientes estão
  ignorados.
- [x] A solution inclui a API e `tests/EstoqueVegetal.Api.Tests`.
- [x] O projeto de teste usa xUnit, WebApplicationFactory e Testcontainers.
- [x] O gate build passa sem testes removidos ou ignorados.

**Tests:** none
**Gate:** build
**Commit:** `build(test): scaffold integration test project`

### T2: Adicionar PostgreSQL ao ambiente local

**What:** Definir PostgreSQL 18 Alpine com volume, health check e configuração
externa segura.
**Where:** `compose.yaml`
**Depends on:** T1
**Reuses:** `appsettings.json`
**Requirement:** AUTH-06, AUTH-16

**Tools:**

- MCP: NONE
- Skill: `tlc-spec-driven`

**Done when:**

- [x] `postgres:18-alpine` possui volume persistente e health check com
  `pg_isready`.
- [x] `.env.example` documenta valores locais sem conter segredo real.
- [x] A connection string aceita sobrescrita por variável de ambiente.
- [x] `docker compose config` e o gate build passam.

**Tests:** none
**Gate:** build
**Commit:** `build(database): add postgres docker service`

### T3: Persistir usuários e executar bootstrap

**What:** Criar entidade, DbContext, migration inicial e inicializador
idempotente do administrador.
**Where:** `Data/AppDbContext.cs`
**Depends on:** T2
**Reuses:** EF Core DI, `PasswordHasher<User>`
**Requirement:** AUTH-05, AUTH-07, AUTH-08, AUTH-09, AUTH-10, AUTH-16

**Tools:**

- MCP: NONE
- Skill: `tlc-spec-driven`

**Done when:**

- [x] A migration cria usuários e índice único de e-mail normalizado.
- [x] O initializer aplica migrations e cria o bootstrap somente quando completo.
- [x] Execuções repetidas e concorrentes mantêm um único usuário.
- [x] Ausência de variáveis gera aviso sem dados sensíveis.
- [x] Testes de integração de persistência e bootstrap passam.

**Tests:** integration
**Gate:** full
**Commit:** `feat(auth): persist and bootstrap users`

### T4: Configurar e emitir tokens JWT

**What:** Validar opções JWT e emitir token HMAC SHA-256 com claims e duração
definidas na especificação.
**Where:** `Features/Auth/TokenService.cs`
**Depends on:** T3
**Reuses:** `Microsoft.AspNetCore.Authentication.JwtBearer`, `TimeProvider`
**Requirement:** AUTH-04, AUTH-13, AUTH-16

**Tools:**

- MCP: NONE
- Skill: `tlc-spec-driven`

**Done when:**

- [x] Configuração ausente ou chave menor que 32 bytes impede inicialização.
- [x] Token contém `sub`, `email`, `jti`, `iat`, `nbf` e `exp`.
- [x] Emissor, audiência, assinatura e expiração são validados.
- [x] `expiresIn` é exatamente `3600`.
- [x] Testes unitários validam valores e rejeições, não apenas presença.

**Tests:** unit
**Gate:** quick
**Commit:** `feat(auth): issue and validate jwt tokens`

### T5: Autenticar credenciais com segurança

**What:** Implementar o serviço de login com normalização, consulta e verificação
de hash sem enumeração de usuário.
**Where:** `Features/Auth/AuthService.cs`
**Depends on:** T4
**Reuses:** `AppDbContext`, `PasswordHasher<User>`, `TokenService`
**Requirement:** AUTH-01, AUTH-02, AUTH-04, AUTH-05

**Tools:**

- MCP: NONE
- Skill: `tlc-spec-driven`

**Done when:**

- [x] Credenciais válidas produzem a resposta bearer esperada.
- [x] E-mail ausente, senha incorreta e usuário inativo têm o mesmo resultado.
- [x] Usuário ausente percorre verificação com hash sentinela.
- [x] Senha, hash e token não são registrados.
- [x] Todos os ramos do serviço possuem testes unitários aprovados.

**Tests:** unit
**Gate:** quick
**Commit:** `feat(auth): authenticate email credentials`

### T6: Expor login HTTP com rate limit

**What:** Mapear `POST /api/v1/auth/login`, validar a entrada e limitar cinco
tentativas por minuto por IP.
**Where:** `Features/Auth/AuthEndpoints.cs`
**Depends on:** T5
**Reuses:** `AuthService`, Problem Details, ASP.NET Core rate limiting
**Requirement:** AUTH-01, AUTH-02, AUTH-03, AUTH-14, AUTH-15

**Tools:**

- MCP: NONE
- Skill: `tlc-spec-driven`

**Done when:**

- [ ] Login válido retorna `200` e o payload exato da especificação.
- [ ] Entrada inválida retorna Validation Problem Details `400`.
- [ ] Credenciais inválidas retornam Problem Details genérico `401`.
- [ ] Media type incorreto retorna `415`.
- [ ] A sexta tentativa por IP retorna `429` com `Retry-After`.
- [ ] Testes de integração cobrem todos esses resultados.

**Tests:** integration
**Gate:** full
**Commit:** `feat(auth): expose rate-limited login endpoint`

### T7: Expor identidade autenticada

**What:** Mapear `GET /api/v1/auth/me` e retornar a identidade mínima das claims.
**Where:** `Features/Auth/AuthEndpoints.cs`
**Depends on:** T6
**Reuses:** JWT Bearer middleware, `CurrentUserResponse`
**Requirement:** AUTH-11, AUTH-12, AUTH-13

**Tools:**

- MCP: NONE
- Skill: `tlc-spec-driven`

**Done when:**

- [ ] Token válido retorna somente ID e e-mail com `200`.
- [ ] Token ausente, inválido ou expirado retorna `401`.
- [ ] Testes verificam os valores retornados e a validação criptográfica.

**Tests:** integration
**Gate:** full
**Commit:** `feat(auth): expose current user endpoint`

### T8: Completar composição e documentação executável

**What:** Finalizar o pipeline, OpenAPI, Docker da API e exemplos HTTP para que
o ambiente completo inicie por um único comando.
**Where:** `Program.cs`
**Depends on:** T7
**Reuses:** Todos os componentes e `estoqueVegetal.http`
**Requirement:** AUTH-06, AUTH-07, AUTH-13, AUTH-16

**Tools:**

- MCP: NONE
- Skill: `tlc-spec-driven`

**Done when:**

- [ ] Middleware está na ordem correta e endpoints aparecem no OpenAPI.
- [ ] `Dockerfile` executa a API sem incorporar segredos.
- [ ] `docker compose up --build` aguarda o banco saudável.
- [ ] `estoqueVegetal.http` demonstra login, captura do token e `/me`.
- [ ] Gate build completo passa e não há segredo versionado.

**Tests:** integration
**Gate:** build
**Commit:** `feat(auth): wire authenticated api environment`

## Phase Execution Map

```text
Phase 1 → Phase 2 → Phase 3

Phase 1: T1 → T2 → T3
Phase 2: T3 → T4 → T5
Phase 3: T5 → T6 → T7 → T8
```

## Task Granularity Check

| Task | Scope | Status |
| ---- | ----- | ------ |
| T1 | Baseline de testes | ✅ Coeso |
| T2 | Ambiente PostgreSQL | ✅ Granular |
| T3 | Persistência e bootstrap inseparáveis | ✅ Coeso |
| T4 | Emissão JWT | ✅ Granular |
| T5 | Serviço de login | ✅ Granular |
| T6 | Endpoint de login | ✅ Granular |
| T7 | Endpoint `/me` | ✅ Granular |
| T8 | Composição do host | ✅ Coeso |

## Diagram-Definition Cross-Check

| Task | Depends On | Diagram Shows | Status |
| ---- | ---------- | ------------- | ------ |
| T1 | None | início | ✅ Match |
| T2 | T1 | T1 → T2 | ✅ Match |
| T3 | T2 | T2 → T3 | ✅ Match |
| T4 | T3 | T3 → T4 | ✅ Match |
| T5 | T4 | T4 → T5 | ✅ Match |
| T6 | T5 | T5 → T6 | ✅ Match |
| T7 | T6 | T6 → T7 | ✅ Match |
| T8 | T7 | T7 → T8 | ✅ Match |

## Test Co-location Validation

| Task | Code Layer | Matrix Requires | Task Says | Status |
| ---- | ---------- | --------------- | --------- | ------ |
| T1 | Infraestrutura de testes | none | none | ✅ OK |
| T2 | Docker/configuração | none | none | ✅ OK |
| T3 | Persistência/bootstrap | integration | integration | ✅ OK |
| T4 | Serviço JWT | unit | unit | ✅ OK |
| T5 | Serviço de autenticação | unit | unit | ✅ OK |
| T6 | Endpoint de login | integration | integration | ✅ OK |
| T7 | Endpoint `/me` | integration | integration | ✅ OK |
| T8 | Host e integração | integration | integration | ✅ OK |
