# Multi-tenant Specification

Status: Em implementação; escopo ajustado em 2026-10-24 após orientação do responsável.

## Problem Statement

A API autentica usuários com JWT, mas usuários, estoques e sessões não possuem
particionamento por organização. Uma credencial válida permite consultar os
registros globais e registrar sessões que debitam qualquer estoque conhecido.

## Goals

- [ ] Isolar leituras, escritas e consumo de estoque por organização/núcleo.
- [ ] Manter o fluxo de login por e-mail e senha, usando instalação nova do banco.
- [ ] Provar isolamento com dois tenants nos testes de integração PostgreSQL.

## Out of Scope

| Feature | Reason |
| --- | --- |
| Preservação, backfill e migração de dados legados | Responsável confirmou que o sistema está em desenvolvimento e não possui usuários. |
| Usuário em vários tenants e seletor de organização | Modelo inicial assumido é um tenant por usuário. |
| Cadastro público, convites, cobrança e painel de superadministrador | São fluxos novos, além do isolamento dos recursos existentes. |
| Bancos ou schemas separados por tenant | O isolamento proposto usa o PostgreSQL existente com identificador de tenant. |
| Push, deploy e migração de produção | Não autorizados por esta especificação. |

## Assumptions & Open Questions

| Assumption / decision | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Significado do tenant | Organização/núcleo independente | Estoques e sessões são compartilhados dentro de uma organização. | Premissa registrada. |
| Vínculo de usuário | Exatamente um tenant por usuário; e-mail continua globalmente único | Preserva o contrato de login sem introduzir escolha de organização. | Premissa registrada. |
| Dados legados | Não preservar nem migrar dados existentes; validar schema em banco novo | Sistema em desenvolvimento, sem usuários, conforme orientação explícita. | Sim, 2026-10-24. |
| Provisionamento inicial | Schema cria o tenant inicial; bootstrap vincula o administrador a ele; outras organizações e usuários são provisionados por procedimento administrativo documentado | Entrega isolamento sem inventar um novo sistema de administração. | Premissa registrada. |
| Contratos públicos | Preservar corpos e rotas existentes, inclusive os dois campos de /auth/me; incluir tenant_id apenas no JWT | O frontend atual pode continuar usando os contratos existentes. | Premissa registrada. |
| Sessões autenticadas existentes | Exigir novo login após a atualização | Tokens antigos não possuem tenant autenticado e não podem receber um tenant implícito. | Premissa registrada. |
| Exclusão e transferência | Não oferecer exclusão nem transferência de tenants nesta entrega | Evita alterar o ciclo de vida de dados sem requisito de produto. | Premissa registrada. |

**Open questions:** none; decisões não discutidas usam as premissas registradas acima.

## User Stories

### P1: Autenticação vinculada à organização

**User Story**: Como usuário, quero entrar com minhas credenciais e operar somente na minha organização.

**Acceptance Criteria**:

1. WHEN um usuário ativo de um tenant ativo efetua login válido THEN the API SHALL emitir JWT assinado com claim `tenant_id` igual ao tenant persistido desse usuário. (TEN-01)
2. IF uma requisição protegida não apresenta JWT válido com `sub` e `tenant_id` contendo UUIDs não vazios THEN the API SHALL retornar 401 sem acessar recursos de negócio. (TEN-02)
3. IF o usuário não existe, está inativo, pertence a outro tenant ou seu tenant está inativo THEN the API SHALL rejeitar a requisição protegida com 401. (TEN-03)
4. IF o login usa credenciais inválidas ou pertence a usuário ou tenant inativo THEN the API SHALL retornar 401 com a mesma resposta genérica de autenticação inválida. (TEN-04)

**Independent Test**: Autenticar usuários de duas organizações, inspecionar claims e testar token antigo, tenant adulterado, usuário e tenant inativos.

### P1: Consulta e criação isoladas

**User Story**: Como usuário, quero consultar e cadastrar estoques e sessões sem expor dados de outra organização.

**Acceptance Criteria**:

1. WHEN um usuário lista estoques ou sessões THEN the API SHALL retornar itens e totais calculados exclusivamente para seu tenant, respeitando os filtros e a paginação existentes. (TEN-05)
2. WHEN um usuário consulta o UUID de estoque ou sessão de outro tenant THEN the API SHALL retornar 404, como para um recurso inexistente. (TEN-06)
3. WHEN uma operação cria estoque, sessão, item de sessão ou estoque de saldo THEN the API SHALL persistir o tenant autenticado em cada registro criado. (TEN-07)
4. IF cabeçalhos, query strings ou campos extras no JSON especificam outro tenant THEN the API SHALL manter o tenant derivado da identidade autenticada. (TEN-08)
5. IF uma escrita pelo contexto de persistência tenta modificar, excluir ou vincular registros de outro tenant THEN the sistema SHALL rejeitar a operação sem persistir alterações. (TEN-09)

**Independent Test**: Criar registros em A e B; comparar listagens, totais, consultas por UUID e registros persistidos.

### P1: Débito de estoque dentro da organização

**User Story**: Como usuário, quero registrar uma sessão consumindo apenas o estoque da minha organização.

**Acceptance Criteria**:

1. IF o registro de sessão referencia qualquer estoque de outro tenant THEN the API SHALL retornar 422 com o mesmo contrato usado para estoque inexistente. (TEN-10)
2. IF uma sessão contém estoques locais e de outro tenant THEN the sistema SHALL preservar todos os volumes originais e não persistir sessão, itens ou saldo. (TEN-11)
3. WHEN sessões concorrentes debitam estoque do mesmo tenant THEN the sistema SHALL manter o controle transacional existente e impedir volume negativo. (TEN-12)

**Independent Test**: Tentar débito cruzado e misto; verificar rollback e executar teste concorrente sobre estoque local.

### P1: Instalação e contratos

**User Story**: Como operador, quero iniciar a aplicação com o schema multi-tenant em um banco novo.

**Acceptance Criteria**:

1. WHEN o schema é aplicado em banco novo THEN the sistema SHALL criar as tabelas com tenant obrigatório e um tenant inicial ativo, sem executar backfill de dados legados. (TEN-13)
2. WHEN a inicialização é repetida THEN the sistema SHALL manter um único tenant inicial e não duplicar o administrador bootstrap. (TEN-14)
3. The API SHALL preservar rotas e formatos públicos existentes de login, usuário atual, estoques e sessões. (TEN-15)

**Independent Test**: Aplicar o schema em banco vazio; repetir inicialização e executar a suíte de contratos.

## Edge Cases

- IF o tenant autenticado está ausente THEN the sistema SHALL negar acesso sem assumir o tenant inicial.
- IF uma relação de sessão referencia estoque de outro tenant THEN the banco SHALL rejeitar a relação por restrição que inclua o tenant.
- IF uma requisição é cancelada durante registro de sessão THEN the sistema SHALL preservar o rollback transacional existente.

## Implicit Requirements

| Dimension | Resolution |
| --- | --- |
| Input validation & bounds | TEN-02; preservar validadores e limites de domínio existentes. |
| Failure / partial-failure states | TEN-09, TEN-11 e rollback no cancelamento. |
| Idempotency / retry / duplicate handling | TEN-14 para bootstrap; novas chaves de idempotência fora do escopo. |
| Auth boundaries & rate limits | TEN-01 a TEN-04 e TEN-08; preservar limite de login existente. |
| Concurrency / ordering | TEN-12; preservar transação e bloqueio de estoque. |
| Data lifecycle / expiry | TEN-13 para instalação nova; preservar expiração do JWT; transferência e exclusão fora do escopo. |
| Observability | Preservar logs existentes sem adicionar credenciais ou tokens aos registros. |
| External-dependency failure | PostgreSQL mantém comportamento transacional; nenhum serviço externo novo. |
| State-transition integrity | TEN-03, TEN-07, TEN-09 e TEN-11. |
| Cache | N/A porque a API não possui cache compartilhado de recursos neste escopo. |

## Requirement Traceability

| Requirement ID | Story | Phase | Status |
| --- | --- | --- | --- |
| TEN-01 | Autenticação | Execute | Implementing |
| TEN-02 | Autenticação | Execute | Implementing |
| TEN-03 | Autenticação | Execute | Implementing |
| TEN-04 | Autenticação | Execute | Implementing |
| TEN-05 | Consulta e criação | Execute | Implementing |
| TEN-06 | Consulta e criação | Execute | Implementing |
| TEN-07 | Consulta e criação | Execute | Implementing |
| TEN-08 | Consulta e criação | Execute | Implementing |
| TEN-09 | Consulta e criação | Execute | Implementing |
| TEN-10 | Débito | Execute | Implementing |
| TEN-11 | Débito | Execute | Implementing |
| TEN-12 | Débito | Execute | Implementing |
| TEN-13 | Instalação | Execute | Implementing |
| TEN-14 | Atualização | Execute | Implementing |
| TEN-15 | Atualização | Execute | Implementing |

## Success Criteria

- [ ] Testes de integração comprovam isolamento entre dois tenants, incluindo totais e débito cruzado.
- [ ] Teste em banco novo comprova schema com tenant obrigatório e bootstrap idempotente.
- [ ] Build, testes aplicáveis e verificação de formatação passam.
- [ ] Verificador independente registra evidências por critério e sensor de discriminação em validation.md.
