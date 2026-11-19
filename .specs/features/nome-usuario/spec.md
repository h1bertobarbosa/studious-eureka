# Nome do usuário Specification

## Problem Statement
A manutenção de usuários identifica contas somente por e-mail. O usuário solicitou acrescentar o nome.

## Out of Scope
Busca por nome, alteração de login, mudanças de permissões e preenchimento inventado de nomes existentes.

## Assumptions & Open Questions
| Assumption / decision | Chosen default | Rationale | Confirmed? |
| --- | --- | --- | --- |
| Nome | 1 a 200 caracteres após trim, obrigatório na interface | Identificação humana com limite concreto | no |
| Compatibilidade | API aceita omissão/null para clientes anteriores; em PUT preserva o nome existente; valor não nulo deve ser válido | Evitar quebrar clientes e operações de estado existentes |
| Dados existentes | Coluna nullable, sem inventar nome; interface mostra Nome não informado | Preservar dados legados |
| Nome do logado | /auth/me acrescenta name; sidebar mostra nome e mantém e-mail | Identificação consistente |

**Open questions:** none, resolved or logged above.

## User Stories
### P1: Identificar pessoas pelo nome
**Acceptance Criteria**:
1. WHEN administrador cadastra ou edita nome válido THEN the system SHALL persistir o nome sem espaços externos e retorná-lo em cadastro, edição, detalhe, listagem e /auth/me (NAME-01).
2. IF nome informado está vazio/apenas espaços ou tem mais de 200 caracteres após trim THEN the system SHALL responder 400; a interface SHALL bloquear envio sem nome e exibir erro com limite de 200 (NAME-02).
3. WHEN contas anteriores não têm nome THEN the system SHALL preservar e-mail, credenciais e permissões e exibir Nome não informado na listagem; nomes omitidos/null em atualizações legadas SHALL preservar o valor atual (NAME-03).
4. WHEN o administrador ativa/desativa uma conta THEN the system SHALL preservar o nome; edição/cadastro SHALL enviar o nome, e a navegação SHALL mostrar nome e e-mail da pessoa autenticada quando há nome (NAME-04).

## Requirement Traceability
| Requirement ID | Story | Phase | Status |
| --- | --- | --- | --- |
| NAME-01 | P1 | Execute | Verified |
| NAME-02 | P1 | Execute | Verified |
| NAME-03 | P1 | Execute | Verified |
| NAME-04 | P1 | Execute | Verified |
