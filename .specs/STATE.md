# STATE

## Decisions

### AD-001

- **Decision**: Usar PostgreSQL com EF Core e o provider Npgsql para persistência.
- **Reason**: O produto exige PostgreSQL 18 e migrations; o provider oferece a
  integração oficial do ecossistema .NET com EF Core.
- **Trade-off**: O projeto assume dependência do EF Core e do provider Npgsql.
- **Scope**: Persistência de dados de toda a API.
- **Date**: 2026-09-26
- **Status**: active

### AD-002

- **Decision**: Emitir e validar JWT bearer localmente com chave simétrica
  fornecida por configuração externa.
- **Reason**: A entrega requer autenticação JWT sem provedor de identidade ou
  federação.
- **Trade-off**: A aplicação passa a ser responsável por proteger e rotacionar
  a chave de assinatura.
- **Scope**: Autenticação e endpoints protegidos da API.
- **Date**: 2026-09-26
- **Status**: active

### AD-003

- **Decision**: Isolar organizações por tenant_id no PostgreSQL compartilhado;
  cada usuário pertence a um tenant, e-mail permanece globalmente único.
  Derivar o contexto scoped do JWT após validar o vínculo ativo em cada requisição.
  Recursos de negócio usam filtros globais, proteção de escrita e FKs compostas.
- **Reason**: Atender isolamento de estoques, sessões e débito sem novos serviços
  nem mudança nos contratos do frontend.
- **Trade-off**: SQL administrativo e consultas globais de autenticação exigem
  contexto de confiança explícito; novo código de negócio não deve ignorar filtros.
- **Scope**: Autenticação, persistência e operações de toda a API.
- **Date**: 2026-10-24
- **Status**: active

## Handoff

- **Feature**: multi-tenant / `.specs/features/multi-tenant`
- **Phase / Task**: Complete; Verifier PASS, 15/15 critérios
- **Completed**: tenant obrigatório, JWT com vínculo ativo por requisição, filtros
  e escrita protegidos, FKs compostas, bootstrap por organização e débito isolado;
  guia operacional, exemplos HTTP e OpenAPI atualizados. 221 testes backend e
  150 frontend passam; build dos dois projetos, type-check e formatação passam.
  Sensor: 6/6 mutações comportamentais mortas, worktree removida, árvore preservada.
- **In-progress**: none
- **Next step**: iniciar ambiente de desenvolvimento com banco novo e configurar
  BOOTSTRAP_TENANT_ID/BOOTSTRAP_TENANT_NAME; sem preservação de dados legados,
  conforme orientação explícita do responsável
- **Blockers**: none
- **Uncommitted files**: none após commit final de evidências
- **Branch**: master
