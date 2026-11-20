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

- **Feature**: cadastro público / estoqueVegetal/.specs/features/cadastro-publico e estoque-veg-app/.specs/features/cadastro-publico
- **Phase / Task**: Complete; Verifier PASS (rodada 2, 2026-11-20)
- **Completed**: POST /api/v1/contas provisiona tenant ativo + admin numa transação (Location /api/v1/usuarios/{id}); flag SIGNUP_ENABLED (ausente=true, false/inválido=403 antes da validação); validação por campo 400; 409 sem tenant órfão; rate limit 5/min/IP com Retry-After; 413 >16KiB; OpenAPI CreateConta + .http + .env.example. Frontend: /cadastro (publicOnly), SignUpView, createAccount, handoff pós-cadastro para /login com e-mail pré-preenchido e mensagem. 271 testes API (+24); 212 frontend (+25); sensor 7/7 morto na rodada 2; lições L-008/L-009 gravadas.
- **In-progress**: none
- **Next step**: UAT de navegador já executado nesta sessão (fluxo completo verde); remova contas de teste locais se desejar (probe@example.com, browser@teste.com)
- **Blockers**: none
- **Runtime**: API local em execução já serve o novo endpoint (verificado via POST 201); banco preservado
- **Branch**: master
- **Uncommitted files**: relatórios/traceability de fechamento (commit docs a seguir)
