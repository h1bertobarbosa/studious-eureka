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

- **Feature**: gestão de usuários / estoqueVegetal/.specs/features/gestao-usuarios
- **Phase / Task**: Complete; Verifier PASS após uma correção de cobertura
- **Completed**: menu administrativo, cadastro, busca/listagem paginada, edição de e-mail/perfil, ativação/desativação, redefinição e troca da própria senha; tenant e permissões por banco, versões e revogação de sessões. 241 testes API + 181 frontend; builds, type-check, lint e formatação aprovados; 14/14 ACs, 10/10 mutantes mortos.
- **In-progress**: none
- **Next step**: recarregar o frontend para buscar o perfil administrativo; UAT visual manual opcional conforme regra do frontend
- **Blockers**: none
- **Runtime**: API Docker local reconstruída, migration aplicada, conta informada pelo usuário confirmada ativa/administradora; banco preservado e backup privado em /tmp
- **Branch**: master
- **Uncommitted files**: none após commit de fechamento
