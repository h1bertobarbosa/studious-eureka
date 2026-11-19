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

- **Feature**: nome do usuário / estoqueVegetal/.specs/features/nome-usuario
- **Phase / Task**: Complete; Verifier PASS
- **Completed**: nome no cadastro, edição, listagem e identidade logada; formulário exige 1..200 caracteres após trim; API mantém compatibilidade com omissão/null e preserva nomes em alterações legadas. Contas anteriores permanecem sem nome até edição. 247 testes API completos do autor; 187 frontend; verificador independente com 6 HTTP de nome, builds, lint, format, 4/4 ACs e sensor 3/3.
- **In-progress**: none
- **Next step**: recarregar a página e editar o cadastro para preencher o nome; UAT visual manual opcional conforme regras do frontend
- **Blockers**: none
- **Runtime**: API Docker local atualizada e AddUserName aplicada; banco/contas/permissões preservados, backup privado em /tmp
- **Branch**: master
- **Uncommitted files**: none após commit de fechamento
