# Gestão de usuários Specification

## Problem Statement
Administradores precisam manter contas da própria organização pela interface. Hoje só há autenticação e nenhuma manutenção de usuários.

## Goals
Entregar menu, listagem paginada, cadastro, edição, ativação/desativação, redefinição administrativa e troca da própria senha.

## Out of Scope
| Feature | Reason |
| --- | --- |
| Exclusão física, recuperação por e-mail e convite | Preservar histórico; não solicitados |
| Nome e outros dados pessoais | O cadastro atual identifica o usuário pelo e-mail |
| Gestão de organizações | Manutenção limitada à organização autenticada |

## Assumptions & Open Questions
| Assumption / decision | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Permissões | Apenas administradores mantêm contas; todos trocam a própria senha com a atual | Decisão explícita do usuário | yes |
| Primeiro administrador | Migration promove a conta ativa mais antiga de cada organização; novas contas bootstrap são administradores | Dar acesso às instalações existentes sem promover todos | no |
| Dados editáveis | E-mail, perfil administrador e estado ativo | Campos necessários ao controle de acesso | no |
| Senha | Entre 6 e 20 caracteres, sem trim; confirmação na interface | Limite claramente definido; decisão do responsável em 20/11/2026 (era 12–128) | y |
| Proteção do próprio acesso | Administrador não se desativa nem remove seu próprio perfil | Sempre preserva ao menos um administrador ativo mesmo com operações concorrentes | no |
| Sessões | Troca/redefinição de senha e alteração de estado invalidam tokens anteriores | Mudança de acesso tem efeito imediato | no |
| Concorrência | Versão em ETag/If-Match nas alterações administrativas; 428 ausente, 412 desatualizada | Evitar sobrescritas silenciosas | no |
| Interface | Usar componentes e estilo existentes, ações confirmadas e mensagens em português | Consistência com o produto | no |

**Open questions:** none, all resolved or logged above.

## User Stories
### P1: Administrar contas
**User Story**: Como administrador, mantenho usuários da minha organização.
**Acceptance Criteria**:
1. WHEN um administrador abre Usuários THEN the system SHALL listar apenas contas de sua organização com e-mail, perfil, estado e paginação de 20 itens, busca por e-mail e filtro de estado (USR-01).
2. WHEN um administrador cadastra e-mail válido e senha de 6 a 20 caracteres THEN the system SHALL criar conta no tenant autenticado com 201 e Location, sem expor hash ou senha (USR-02).
3. WHEN um administrador edita e-mail, perfil ou estado com If-Match atual THEN the system SHALL persistir a alteração com 200 e nova versão; ativar/desativar SHALL preservar a conta e os históricos (USR-03).
4. IF e-mail é inválido/maior que 320, senha sai dos limites ou paginação sai de page>=1/pageSize 1..100 THEN the system SHALL responder 400; e-mail duplicado globalmente SHALL responder 409 sem identificar a outra conta (USR-04).
5. IF uma requisição administrativa não tem autenticação válida THEN the system SHALL responder 401; usuário comum SHALL receber 403 e não visualizar o menu administrativo (USR-05).
6. IF o ID pertence a outro tenant ou não existe THEN the system SHALL responder 404 nas leituras e alterações administrativas (USR-06).
7. IF administrador tenta se desativar ou remover o próprio perfil THEN the system SHALL responder 409 sem persistir a mudança (USR-07).
8. IF If-Match está ausente ou desatualizado THEN the system SHALL responder respectivamente 428 ou 412 sem sobrescrever dados (USR-08).
9. WHEN administrador confirma redefinição de senha THEN the system SHALL salvar somente o hash e invalidar tokens antigos do usuário (USR-09).

### P1: Alterar minha senha
**User Story**: Como usuário autenticado, altero minha senha sem depender do administrador.
**Acceptance Criteria**:
1. WHEN usuário informa senha atual correta e nova senha válida THEN the system SHALL alterar somente sua própria senha, responder 200 e exigir novo login na interface (USR-10).
2. IF senha atual está incorreta THEN the system SHALL responder 400 sem alterar credenciais; a nova senha SHALL permanecer fora de logs e armazenamento do navegador (USR-11).
3. WHEN conta é desativada THEN the system SHALL negar login e tokens emitidos anteriormente, inclusive depois da reativação (USR-12).

### P1: Feedback e navegação
**Acceptance Criteria**:
1. WHEN formulários são enviados THEN the system SHALL bloquear reenvio enquanto pendente, validar confirmação de senha, mostrar sucesso ou erro e preservar campos não secretos após falha (USR-13).
2. WHEN listagem carrega, falha ou não encontra contas THEN the system SHALL mostrar respectivamente carregamento, erro com nova tentativa ou estado vazio; navegação SHALL oferecer Minha senha a todos os autenticados e Usuários apenas a administradores (USR-14).

## Edge Cases
Os critérios USR-04 a USR-08 e USR-11 a USR-14 cobrem entradas inválidas, falhas, duplicação, autorização, isolamento e transições. Nenhuma dependência externa nova; logs e persistência seguem os padrões existentes. Ordenação determinística por e-mail e ID.

## Requirement Traceability
| Requirement ID | Story | Phase | Status |
| --- | --- | --- | --- |
| USR-01 | P1 | Execute | Verified |
| USR-02 | P1 | Execute | Verified |
| USR-03 | P1 | Execute | Verified |
| USR-04 | P1 | Execute | Verified |
| USR-05 | P1 | Execute | Verified |
| USR-06 | P1 | Execute | Verified |
| USR-07 | P1 | Execute | Verified |
| USR-08 | P1 | Execute | Verified |
| USR-09 | P1 | Execute | Verified |
| USR-10 | P1 | Execute | Verified |
| USR-11 | P1 | Execute | Verified |
| USR-12 | P1 | Execute | Verified |
| USR-13 | P1 | Execute | Verified |
| USR-14 | P1 | Execute | Verified |
