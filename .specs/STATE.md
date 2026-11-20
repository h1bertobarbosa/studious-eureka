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

- **Feature**: política de senha 6–20 / backend + frontend
- **Phase / Task**: Complete (mudança transversal; specs atualizadas: cadastro-publico CAD-04/UICAD-03 e gestao-usuarios USR-02)
- **Completed**: regra `< 6 or > 20` com mensagem "A senha deve ter entre 6 e 20 caracteres." em UsuarioEndpoints (criar/reset/própria senha) e ContaEndpoints (cadastro público); guard de senha atual em UsuarioService mantido em 128 para senhas legadas; .http atualizado; limites de teste 5/21 rejeitados e 6/20 aceitos; 271/271 + format verdes; commit 1d409b6.
- **In-progress**: none
- **Next step**: servidores locais estavam parados no fechamento; ao subir, conferir hint "Use entre 6 e 20 caracteres." nas telas
- **Blockers**: none
- **Runtime**: banco preservado; contas de teste anteriores (probe@example.com, browser@teste.com, policy probes não criados) seguem no banco local
- **Branch**: master
- **Uncommitted files**: none
