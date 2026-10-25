# Multi-tenant Design

**Status:** Em implementação sob a autorização original, com a correção de escopo do responsável.

## Architecture Overview
Usar o PostgreSQL e EF Core existentes com coluna tenant_id. Alternativas são
schema por tenant (mais operações de schema) e banco por tenant (mais conexões e
migrações). O banco compartilhado atende o escopo sem nova infraestrutura.

JWT assinado fornece sub e tenant_id. OnTokenValidated verifica usuário ativo,
vínculo persistido e tenant ativo em cada requisição antes de preencher o contexto
scoped. Nenhum cabeçalho ou corpo seleciona tenant. Ausência de contexto retorna
zero registros nas consultas e rejeita gravação de recursos.

## Components
- Tenant e TenantContext em Features/Tenancy: organização e identidade scoped.
- AppDbContext: filtros globais para estoque, sessão e itens; proteção em SaveChanges
  síncrono e assíncrono; tenant como concurrency token para updates/deletes anexados.
- User: tenant obrigatório. Consulta global restrita aos fluxos internos de autenticação
  e bootstrap, pois login por e-mail ocorre antes de haver tenant autenticado.
- TenantTokenValidator: valida claims e vínculo persistido no evento de autenticação.
- DbInitializer: cria organização e administrador explicitamente vinculados, idempotente.
- SessaoService: predicado tenant_id explícito no SELECT FOR UPDATE além do filtro EF.

## Data Models
Tenant: Id UUID, Name (1..200), IsActive. User, EstoqueLiquido, Sessao e SessaoVegetal
implementam ITenantOwned com TenantId obrigatório e FK para Tenant. Relações de
itens com sessão e estoque usam chaves compostas (TenantId, Id); saldo de sessão
segue o mesmo padrão. Chaves originais de recursos continuam UUID.

Schema novo, sem backfill. Migration incremental cria estrutura sobre o histórico
existente em banco vazio. Não oferece compatibilidade com dados legados.

## Code Reuse Analysis
Preservar TokenService, PasswordHasher, contratos HTTP, serviços de negócio,
transação, bloqueio pessimista, ApiFactory e PostgresFixture. Fixtures anteriores
recebem contexto explícito apenas na preparação fora de requisições HTTP.

## Error Handling Strategy
JWT inválido ou vínculo revogado: 401. UUID de outro tenant: 404. Estoque estrangeiro
no registro de sessão: 422 com contrato existente e rollback integral. Escrita pelo
contexto com tenant incompatível: InvalidOperationException antes do save; tentativa
anexada de ID estrangeiro com tenant forjado: DbUpdateConcurrencyException.

## Risks & Concerns
| Concern | Location | Impact | Mitigation |
| --- | --- | --- | --- |
| SQL de bloqueio sem tenant | Features/Sessoes/SessaoService.cs:59 | Bloqueio de estoque estrangeiro | Predicado SQL explícito e teste de débito misto |
| Consultas globais atuais | Data/AppDbContext.cs:10 | Exposição entre organizações | Filtros globais e testes de paginação/totais |
| Contexto de seed ausente | tests/EstoqueVegetal.Api.Tests/Infrastructure/ApiFactory.cs:6 | Fixtures deixam de representar usuário válido | Contexto explícito apenas fora de HTTP, sem substituir validação JWT |
| Inicialização concorrente | Data/DbInitializer.cs:18 | Tenant ou admin duplicado | Inserção idempotente e teste concorrente existente |

## Tech Decisions
Sem dependências novas. Documentação oficial: https://learn.microsoft.com/en-us/ef/core/querying/filters
O modelo contém tenant_id sem valor padrão implícito para entidades de produção.
