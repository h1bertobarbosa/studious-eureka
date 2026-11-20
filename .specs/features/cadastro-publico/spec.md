# Cadastro Público de Contas Specification

## Problem Statement

A criação de organizações (tenants) e de seu primeiro administrador hoje depende do
bootstrap por variáveis de ambiente na inicialização ou de procedimento administrativo
manual. Não existe forma de um novo visitante criar sua própria organização pelo sistema,
o que impede a adoção autônoma do produto.

## Goals

- [ ] Expor um endpoint público que provisiona tenant e usuário administrador em uma
  única operação atômica.
- [ ] Controlar a disponibilidade do cadastro por configuração (`SIGNUP_ENABLED`).
- [ ] Proteger o endpoint público com validação rigorosa e rate limiting por IP.
- [ ] Manter os contratos existentes intactos (login, `/auth/me`, usuários).

## Out of Scope

| Feature | Reason |
| --- | --- |
| Login automático após o cadastro | Decisão do responsável: redirecionar à tela de login existente. |
| Verificação/confirmação de e-mail | Fluxo novo de produto, não solicitado; fora desta entrega. |
| CAPTCHA ou prova humana | Sem requisito; rate limiting cobre a proteção inicial. |
| Convite de usuários, cobrança, painel de superadministrador | Fluxos novos além do autoprovisionamento. |
| Exclusão, transferência ou renome de tenants | Ciclo de vida de tenant fora do escopo (igual à spec multi-tenant). |
| Unicidade de nome de organização | Nomes de exibição podem se repetir; apenas o e-mail é chave global. |

---

## Assumptions & Open Questions

| Assumption / decision | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Rota e corpo | `POST /api/v1/contas` com `{ organizationName, name, email, password }` | Substantivo plural, versionado, cria a "conta" (tenant + admin) como um recurso; camelCase como os contratos existentes. | n |
| Valor padrão da flag | `SIGNUP_ENABLED` ausente = habilitado; `"false"` (case-insensitive) = desabilitado | A funcionalidade foi solicitada e deve funcionar sem configuração extra; a flag existe como interruptor operacional. | n |
| Comportamento com flag desligada | 403 Forbidden com problem+json, verificado antes da validação do corpo | 403 expressa recusa por política, não entrada inválida (400). | n |
| Location do 201 | `/api/v1/usuarios/{userId}` | Rota real de recurso já existente; não existe GET público de contas e um Location inexistente violaria a diretriz de Location válido. | n |
| Rate limiting | Política própria de janela fixa: 5 requisições/minuto por IP, sem fila | Mesmo rigor do login para um endpoint público de criação. | n |
| Mensagem de e-mail duplicado | 409 com "Não foi possível utilizar este e-mail." | Reutiliza a mensagem genérica já usada em `POST /api/v1/usuarios`, sem enumerar contas. | n |
| Limite de corpo | 413 quando o corpo excede 16 KiB | Mesmo limite já aplicado nos grupos de auth e usuários. | n |
| Persistência | Tenant novo (`Guid.NewGuid()`, ativo, nome trimado 1–200) + usuário ativo `IsAdmin=true` com hash de senha, na mesma transação; conflito de e-mail não deixa tenant órfão | Atomicidade exigida por diretriz de falha/estado parcial; segue o padrão do `DbInitializer` com `TenantContext.Initialize`. | n |

**Open questions:** none - todas resolvidas ou registradas acima.

---

## User Stories

### P1: Provisionamento público de conta ⭐ MVP

**User Story**: Como visitante sem conta, quero cadastrar minha organização e meu usuário
administrador em um único formulário público, para começar a usar o sistema sem
intervenção manual.

**Why P1**: É a entrega central da solicitação; sem o endpoint público não existe tela de
cadastro funcional.

**Acceptance Criteria** (each line is one EARS pattern):

1. WHEN a requisição apresenta nome de organização, nome, e-mail e senha válidos THEN the API SHALL retornar `201 Created` com corpo contendo `tenantId` e `userId` persistidos e cabeçalho `Location` igual a `/api/v1/usuarios/{userId}`. (CAD-01)
2. WHEN o cadastro é bem-sucedido THEN the sistema SHALL persistir, em uma única transação, um tenant ativo com nome trimado de 1 a 200 caracteres e um usuário ativo com `IsAdmin = true`, e-mail normalizado, `NormalizedEmail` único e senha armazenada como hash, ambos vinculados ao mesmo tenant. (CAD-02)
3. WHEN credenciais recém-cadastradas são usadas em `POST /api/v1/auth/login` THEN the API SHALL retornar `200` com JWT contendo `tenant_id` igual ao `tenantId` criado. (CAD-03)
4. IF qualquer campo está ausente, vazio, excede os limites (organização/nome > 200, e-mail > 320, senha fora de 12–128) ou tem formato inválido THEN the API SHALL retornar `400` com `application/problem+json` e erros por campo (`organizationName`, `name`, `email`, `password`) sem persistir tenant nem usuário. (CAD-04)
5. IF o e-mail normalizado já pertence a outro usuário THEN the API SHALL retornar `409` com detail "Não foi possível utilizar este e-mail." e o sistema SHALL não persistir tenant órfão. (CAD-05)
6. IF `SIGNUP_ENABLED` resolve para `false` THEN the API SHALL retornar `403` com problem+json para qualquer requisição a `POST /api/v1/contas`, antes de validar ou persistir o corpo. (CAD-06)
7. WHEN o mesmo IP excede 5 requisições de cadastro em 1 minuto THEN the API SHALL retornar `429` com cabeçalho `Retry-After` em segundos. (CAD-07)
8. IF o corpo da requisição excede 16 KiB THEN the API SHALL retornar `413` sem processar o conteúdo. (CAD-08)
9. The API SHALL manter inalterados os contratos existentes de login, `/auth/me` e `/api/v1/usuarios` após a adição do endpoint. (CAD-09)

**Independent Test**: `POST /api/v1/contas` com corpo válido cria tenant e admin; login
com as credenciais novas emite JWT com o tenant criado; repetir o e-mail retorna 409 sem
tenant residual no banco.

---

### P2: Documentação do contrato

**User Story**: Como consumidor da API, quero o OpenAPI e o arquivo `.http` atualizados
com o novo endpoint, para integrar sem ler código.

**Why P2**: Não bloqueia o funcionamento, mas a diretriz do repositório exige manter
OpenAPI e `.http` em sincronia com o contrato.

**Acceptance Criteria**:

1. WHEN o projeto é executado em ambiente de desenvolvimento THEN the API SHALL expor no OpenAPI o endpoint `POST /api/v1/contas` com request, respostas 201/400/403/409/413/429 documentadas e nome `CreateConta`. (CAD-10)
2. WHEN o contrato muda THEN o arquivo `estoqueVegetal.http` SHALL conter exemplo de requisição de cadastro com corpo válido. (CAD-11)

---

## Edge Cases

- IF dois cadastros concorrentes usam o mesmo e-mail THEN the API SHALL aceitar exatamente um e retornar `409` ao perdedor, sem tenants órfãos (índice único de `normalized_email` decide). (CAD-05)
- IF o e-mail contém espaços nas bordas THEN the API SHALL validar e normalizar após trim, igual ao endpoint de usuários. (CAD-04)
- IF `SIGNUP_ENABLED` contém valor não booleano THEN the API SHALL tratar como `false`. (CAD-06)
- IF a senha contém 12 a 128 caracteres com qualquer conteúdo unicode THEN the API SHALL aceitar sem regras extras de composição, igual ao endpoint de usuários. (CAD-04)
- WHEN o cadastro é criado THEN o tenant SHALL iniciar ativo e o usuário SHALL iniciar ativo, sem necessidade de ativação posterior. (CAD-02)

## Requirement Traceability

| Requirement ID | Story | Phase | Status |
| -------------- | ----- | ----- | ------ |
| CAD-01 | P1: Provisionamento | Implement | Verified |
| CAD-02 | P1: Provisionamento | Implement | Verified |
| CAD-03 | P1: Provisionamento | Implement | Verified |
| CAD-04 | P1: Provisionamento | Implement | Verified |
| CAD-05 | P1: Provisionamento | Implement | Verified |
| CAD-06 | P1: Provisionamento | Implement | Verified |
| CAD-07 | P1: Provisionamento | Implement | Verified |
| CAD-08 | P1: Provisionamento | Implement | Verified |
| CAD-09 | P1: Provisionamento | Implement | Verified |
| CAD-10 | P2: Documentação | Implement | Needs Fix |
| CAD-11 | P2: Documentação | Implement | Verified |

**Coverage:** 11 total, 11 mapped to tasks, 0 unmapped

---

## Success Criteria

- [ ] Visitante cria conta pelo endpoint público e loga com as credenciais criadas na
  primeira tentativa.
- [ ] `dotnet build`, `dotnet test` e `dotnet format --verify-no-changes` passam.
- [ ] Nenhum contrato existente muda (suítes de auth, tenancy e usuários verdes).
