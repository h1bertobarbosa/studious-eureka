# Multi-tenant Tasks

## Execution Protocol
Implementar com tlc-spec-driven, testes derivados dos critérios, gate antes do commit
e verificador independente com sensor ao final. Quatro tarefas executadas localmente.

**Status**: Done
**Design**: `.specs/features/multi-tenant/design.md`

## Test Coverage Matrix
Diretrizes: AGENTS.md; testes existentes xUnit, Testcontainers PostgreSQL e EF InMemory.

| Code Layer | Required Test Type | Coverage Expectation | Location Pattern | Run Command |
| --- | --- | --- | --- | --- |
| Persistência e autenticação | integration | Isolamento de leitura/escrita, claims e vínculos inválidos | tests/EstoqueVegetal.Api.Tests/Tenancy | dotnet test |
| Serviço e HTTP | integration | Dois tenants, contratos, totais e rollback de débito cruzado | tests/EstoqueVegetal.Api.Tests/Tenancy | dotnet test |
| Documentação/configuração | none | Build e suíte completa | .specs/features/multi-tenant | dotnet build |

## Gate Check Commands
| Gate Level | When to Use | Command |
| --- | --- | --- |
| Full | Após alteração de comportamento | dotnet test |
| Build | Encerramento | dotnet build && dotnet test && dotnet format estoqueVegetal.slnx --verify-no-changes |

## Execution Plan
### Phase 1: Isolamento
```
T1 → T2 → T3 → T4
```

## Task Breakdown
### T1: Persistência isolada por tenant
**What**: Criar modelo de tenant, contexto scoped, filtros, proteção de escrita e schema para banco vazio; adaptar preparação das fixtures existentes sem alterar suas asserções.
**Where**: `Data/AppDbContext.cs`
**Depends on**: None
**Requirement**: TEN-07, TEN-09, TEN-13
**Tests**: integration; nova suíte TenantPersistenceTests e regressões existentes
**Gate**: Full
**Done when**:
- [x] Schema cria tenant e relações compostas; ausência de contexto fecha acesso; escritas cruzadas são rejeitadas; suítes passam.
**Commit**: feat(tenancy): isolate persistence by tenant

### T2: Autenticação com tenant validado
**What**: Emitir tenant_id e verificar vínculo ativo em cada requisição; bootstrap permite organização explícita e mantém idempotência.
**Where**: `Features/Auth/TokenService.cs`
**Depends on**: T1
**Requirement**: TEN-01, TEN-02, TEN-03, TEN-04, TEN-14, TEN-15
**Tests**: integration; TenantAuthenticationTests e regressões de autenticação/bootstrap
**Gate**: Full
**Done when**:
- [x] Token transporta tenant correto; claims ausentes/inválidas, usuário/tenant inativos e vínculos divergentes recebem 401; bootstrap repetido e concorrente não duplica tenant/admin.
**Commit**: feat(auth): validate tenant membership on requests

### T3: Operações HTTP e débito isolados
**What**: Aplicar tenant no SQL de bloqueio e provar consultas, criação e rollback entre duas organizações pelos endpoints existentes.
**Where**: `Features/Sessoes/SessaoService.cs`
**Depends on**: T2
**Requirement**: TEN-05, TEN-06, TEN-07, TEN-08, TEN-10, TEN-11, TEN-12, TEN-15
**Tests**: integration; TenantEndpointTests e teste concorrente existente
**Gate**: Full
**Done when**:
- [x] Listagens/totais e consultas não expõem outro tenant; criações usam tenant autenticado; débito misto retorna 422 sem alterar volumes ou gravar sessão/saldo.
**Commit**: feat(sessoes): enforce tenant isolation in stock debit

### T4: Operação e evidências
**What**: Documentar configuração/bootstrap, instalação em banco novo e novo login, atualizar exemplos e evidências de cobertura.
**Where**: `docs/multi-tenant.md`
**Depends on**: T3
**Requirement**: TEN-13, TEN-14, TEN-15
**Tests**: none; documentação/configuração, sem novo comportamento
**Gate**: Build
**Done when**:
- [x] Guia e .http refletem contrato vigente; build, suíte e formatação passam.
**Commit**: docs(tenancy): document tenant provisioning and verification

## Task Granularity Check
| Task | Scope | Status |
| --- | --- | --- |
| T1 | Um componente de persistência com schema e testes | OK |
| T2 | Um fluxo de autenticação e bootstrap | OK |
| T3 | Uma operação transacional e seus contratos | OK |
| T4 | Guia operacional e evidências | OK |

## Diagram-Definition Cross-Check
| Task | Depends On | Diagram Shows | Status |
| --- | --- | --- | --- |
| T1 | None | None | OK |
| T2 | T1 | T1 | OK |
| T3 | T2 | T2 | OK |
| T4 | T3 | T3 | OK |

## Test Co-location Validation
| Task | Code Layer | Matrix Requires | Task Says | Status |
| --- | --- | --- | --- | --- |
| T1 | Persistência | integration | integration | OK |
| T2 | Autenticação | integration | integration | OK |
| T3 | Serviço e HTTP | integration | integration | OK |
| T4 | Documentação/configuração | none | none | OK |
