# Validation: Gestão de usuários - FAIL

**Verdict: FAIL.** A implementação atende aos fluxos examinados, mas três mutantes de comportamento sobreviveram. Faltam provas de paginação HTTP padrão, aceitação dos limites de senha e ausência de persistência de senha no navegador. Nenhum defeito funcional foi observado no código original.

**Date:** 2026-11-18 (America/Sao_Paulo). **Verifier:** independent sub-agent, author ≠ verifier. **Spec:** `.specs/features/gestao-usuarios/spec.md`, decisões em `context.md`. **Backend diff:** `47f3f51^..1776f5f` (base `598e26c`). **Frontend:** arquivos locais indicados em `execution.md`; não há repositório Git, portanto não há diff histórico, contagem anterior confiável nem commits possíveis nesse projeto. Prefixo `../estoque-veg-app/` abaixo é relativo à raiz backend.

## Entregas e gates independentes

As cinco entregas de `execution.md` estão marcadas completas. O frontend sem Git é uma limitação pré-existente e documentada, não um gate novo. Gates executados em worktree backend de `1776f5f` e cópia frontend com dependências instaladas compartilhadas, sem alterar fontes reais:

| Gate | Resultado |
| --- | --- |
| `dotnet build` | PASS, exit 0 |
| `dotnet test` | PASS, 236 aprovados, 0 falhas, 0 ignorados |
| `dotnet format estoqueVegetal.slnx --verify-no-changes` | PASS, exit 0 |
| `npm run test:unit -- --run` | PASS, 179 testes em 21 arquivos, 0 falhas/ignorados |
| `npm run build` | PASS, inclui vue-tsc e Vite |
| `npm run lint` | PASS, oxlint/eslint, executado só na cópia |

O comando literal `dotnet format --verify-no-changes` retornou exit 1 por ambiguidade entre `.csproj` e `.slnx`. A execução explícita da solução resolveu a seleção e aprovou a formatação. Não houve falha de formatação nem alteração de testes para aprovar gates.

Integridade: `dotnet test --list-tests` na base independente descobriu 221 casos; agora são 236 (+15). O diff não remove testes nem enfraquece asserções anteriores: os dois testes `/auth/me` mantêm id/e-mail e acrescentam `isAdmin=false` ao contrato de três campos. Contagem anterior frontend indisponível sem histórico Git. As novas asserções de componentes, cliente e navegação correspondem a USR-01..14; atualização de expectativas de rotas preserva os destinos anteriores.

## Critérios ancorados na especificação

Cada linha indica resultado esperado e a expressão efetivamente verificada. PASS é limitado ao critério descrito; GAP identifica a parte não demonstrada. Não foram encontrados critérios com resultado indeterminado na especificação.

| AC | Resultado definido | Evidência `file:line` + asserção | Resultado |
| --- | --- | --- | --- |
| USR-01 | Tenant exclusivo, e-mail/perfil/estado, página de 20, busca e filtro | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:83` `Assert.Equal(1, list.GetProperty("totalCount").GetInt32())`, com conta estrangeira; `:38` total=1 após busca NEW/ativo. `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:28` tabela contém e-mail; `:29-30` contém Ativo/Usuário; `:34` query contém email/isActive/page=1/pageSize=20; `:40` page=2 com mesma query. | GAP: nenhum teste HTTP verifica default 20, quantidade/offset reais ou ordem determinística. Mutante M6 sobreviveu. |
| USR-02 | Cadastro no tenant autenticado, senha válida 12..128, 201 + Location, nenhum segredo | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:26` status Created; `:28-32` e-mail/perfil/ativo e ausência passwordHash/password; `:33-36` GET no Location retorna OK/ETag 0. Tenant é atribuído por `Data/AppDbContext.cs:181-183`. | GAP: casos de sucesso só usam senha intermediária; rejeitar 12 caracteres passou despercebido (M9). |
| USR-03 | Editar e-mail/perfil/estado, 200 e nova versão; preservar conta | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:41-45` OK, ETag 1, e-mail editado e isAdmin=true; `:115`, `:118-121` desativação/reativação OK e mesmo id/ativo. `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:83`, `:93`, `:99` payloads de edição/estado conferidos por valor. | PASS. Histórico: atualização altera somente conta, sem remoção em `Features/Usuarios/UsuarioService.cs:57-63`; não há exclusão no contrato. |
| USR-04 | 400 em e-mail/senha/paginação inválidos e 409 global sem revelar outra conta | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:67-73` BadRequest para short/129, e-mail inválido/>320 e páginas inválidas; `:71` Conflict para e-mail normalizado duplicado; `:153-158` inválido/duplicado não altera e-mail/versão. `Features/Usuarios/UsuarioService.cs:90-92` conflito genérico. | PASS nas rejeições; aceitação dos limites vinculada ao GAP USR-02. |
| USR-05 | 401 anônimo, 403 comum, menu só administrador | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:49-59` expected Unauthorized/Forbidden em GET/POST/PUT; `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:52`, `:72-73` reset comum=403/anônimo=401. `../estoque-veg-app/src/layouts/__tests__/AppShell.spec.ts:16`, `:21` users ausente/presente; `../estoque-veg-app/src/router/__tests__/router.spec.ts:25-27` bloqueia comum/permite admin. | PASS |
| USR-06 | ID estrangeiro/inexistente recebe 404 em leitura e alterações | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:84-88` NotFound para GET/PUT nos dois IDs; `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:63-64` reset NotFound para ambos. | PASS |
| USR-07 | Autodesativação/autorrebaixamento 409 sem persistir; administrador ativo preservado em concorrência | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:100-104` Conflict nos dois caminhos e e-mail original; `:139-143` concorrentes produzem OK e Forbidden, count admin ativo=1. `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:125-127` controles próprios disabled. | PASS |
| USR-08 | Ausência If-Match=428, versão antiga=412 sem sobrescrever | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:102-104` 428/PreconditionFailed/e-mail preservado; `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:53-54` reset 428/412. `../estoque-veg-app/src/services/api/__tests__/users.spec.ts:31` payload completo e header If-Match literal 2; `:46` propagação 412. | PASS |
| USR-09 | Reset confirmado, somente hash, tokens anteriores inválidos | `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:106-109` sem chamada antes de confirmar, chamada correta e sucesso depois; `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:57-61` OK, senha ausente da resposta, token/senha antiga Unauthorized, nova senha OK. Hash obrigatório para login, produzido em `Features/Usuarios/UsuarioService.cs:73`; DTO em `:100-102` exclui segredo. | PASS |
| USR-10 | Trocar somente própria senha correta, 200 e novo login | `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:25-28` OK, token antigo/senha antiga Unauthorized, nova senha OK; `../estoque-veg-app/src/services/api/__tests__/users.spec.ts:42` URL autenticada própria e somente currentPassword/password; `../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:23-27` argumentos exatos, token/user apagados, replace login com feedback e campo limpo. | PASS |
| USR-11 | Senha atual incorreta=400 sem mudar credenciais; segredo fora de logs/armazenamento navegador | `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:39-41` BadRequest, sessão e senha antiga continuam OK; `../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:47-50` erro exato, sessão preservada e segredo limpo. `../estoque-veg-app/src/services/api/__tests__/users.spec.ts:37` testa somente chave localStorage 'password' no reset. Inspeção de Program/serviço não encontrou logs de corpo/senha. | GAP: persistência da nova senha em outra chave/sessionStorage não é detectada (M10). |
| USR-12 | Inativo sem login/token, token antigo permanece negado após reativação | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:116-117` Unauthorized para token/login inativo; `:118-122` reativa com OK e token antigo continua Unauthorized. | PASS |
| USR-13 | Bloquear reenvio, validar confirmação, sucesso/erro e manter dados não secretos | `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:59-61` payload/sucesso/segredo removido; `:67-70` inválido não chama API e mostra confirmação; `:116-120` uma chamada/disabled, erro, e-mail preservado e senha limpa. `../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:31-34`, `:56-60` validação, uma chamada/disabled, erro e retry liberado. | PASS |
| USR-14 | Loading, erro com retry, vazio; Minha senha a todos e Usuários só admin | `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:45-54` erro, clique retry, vazio, role=status durante pendência e tabela depois; `../estoque-veg-app/src/layouts/__tests__/AppShell.spec.ts:16-22` destinos por perfil. `../estoque-veg-app/src/views/__tests__/LoginView.spec.ts:22` mensagem exata de novo login. | PASS |

Resultado: 11/14 critérios integralmente demonstrados; USR-01, USR-02 e USR-11 têm lacunas comprovadas. USR-04 compartilha a aceitação de limites de USR-02. Os cenários de duplicação, isolamento, autoacesso, reativação, erros de transporte e submissão pendente foram examinados. Não há pedido de ampliação de escopo.

## Sensor de discriminação

Profundidade crítica: 10 mutantes manuais independentes. Cada mutação foi aplicada e revertida apenas na worktree/cópia temporária, com compilação e teste efetivamente executados. Nenhum resultado decorre de erro de compilação. Os cinco primeiros cobrem isolamento, autorização, senha atual, revogação e concorrência otimista.

| ID | Mutação | Testes e resultado observado | Resultado |
| --- | --- | --- | --- |
| M1 | `Features/Usuarios/UsuarioService.cs:11` remover filtro TenantId | `Foreign_tenant_users`: esperado total=1, recebido 2; exit 1 | KILLED |
| M2 | `Features/Tenancy/TenantTokenValidator.cs:38` emitir can_manage_users para todo usuário | `All_administrative_routes_require_admin`: esperado Forbidden, recebido OK; exit 1 | KILLED |
| M3 | `Features/Usuarios/UsuarioService.cs:70` desabilitar verificação senha atual | `Invalid_current_or_new_password`: esperado BadRequest, recebido OK; 2 falhas; exit 1 | KILLED |
| M4 | `Features/Usuarios/UsuarioService.cs:74` remover AuthVersion++ após senha | `PasswordEndpointTests`: esperado Unauthorized, recebido OK no reset e troca própria; 2 falhas; exit 1 | KILLED |
| M5 | `Features/Usuarios/UsuarioEndpoints.cs:103` ignorar If-Match antigo | `Self_lockout_is_blocked...`: esperado PreconditionFailed, recebido OK; exit 1 | KILLED |
| M6 | `Features/Usuarios/UsuarioEndpoints.cs:66` default pageSize 20→19 | `dotnet test --no-restore --filter FullyQualifiedName~Usuarios`: 15/15 aprovados; exit 0 | SURVIVED |
| M7 | `../estoque-veg-app/src/views/usuarios/UsersView.vue:55` remover validação da confirmação | `UsersView.spec.ts`: mensagem 'As senhas não coincidem.' ausente; 1 falha/13 passes; exit 1 | KILLED |
| M8 | `../estoque-veg-app/src/views/usuarios/UsersView.vue:67` pular confirmação administrativa | `UsersView.spec.ts`: chamada de reset antes da confirmação, esperado nenhuma; 1 falha/13 passes; exit 1 | KILLED |
| M9 | `Features/Usuarios/UsuarioEndpoints.cs:126` mínimo aceito 12→13 | Todos 15 testes Usuarios aprovados; exit 0 | SURVIVED |
| M10 | `../estoque-veg-app/src/views/usuarios/OwnPasswordView.vue:23` inserir `sessionStorage.setItem('ev.lastPassword', form.password)` antes da API | `OwnPasswordView.spec.ts`: 6/6 aprovados; exit 0 | SURVIVED |

**Resultado: FAIL, 7 mortos / 3 sobreviventes.** Logs brutos e scripts disponíveis nesta sessão em `/tmp/verify-users-077lhvei/`; não são dependência do relatório persistido.

## Correções requeridas, em prioridade

1. **Major, USR-11 / M10:** testar que a nova senha nunca é escrita em localStorage/sessionStorage em sucesso e erro. Interceptar `Storage.prototype.setItem` ou examinar todas as entradas dos dois armazenamentos, sem depender de uma chave específica. Usar senha exclusiva; manter assertions de sessão/erro. Acrescentar teste de ausência de senha nos logs quando houver captura de logging aplicável. Reexecutar M10 e demonstrar falha.
2. **Major, USR-02 / M9:** testar sucesso com exatamente 12 e 128 caracteres nos endpoints de cadastro/troca/reset, inclusive senha com espaços preservados conforme premissa. Verificar novo login usando a senha exata e rejeição 11/129. Reexecutar M9 e demonstrar falha.
3. **Major, USR-01 / M6:** semear >20 contas fora de ordem, chamar GET sem pageSize e conferir pageSize=20, 20 IDs ordenados, metadados, página 2 sem sobreposição e busca/filtro. Incluir conta de outro tenant. Reexecutar M6 e demonstrar falha.

A evidência aponta testes insuficientes, não necessidade de alterar o comportamento original. A implementação dos três pontos está correta por inspeção. Revalidar após correções, até o limite de três ciclos do skill.

## Qualidade, UAT e isolamento

Mudanças coerentes com Minimal APIs/EF e cliente Vue existente, DTOs sem segredos, escopo administrativo explícito e operações locais. Sem abstração genérica nova ou refatoração alheia identificada. Asserções conferem payloads/estado/status reais e os mutantes críticos demonstram sua eficácia; cobertura por camada está parcial nos três pontos acima. Diretrizes observadas: backend `AGENTS.md` e frontend `../estoque-veg-app/AGENTS.md`.

Sem browser/E2E por regra explícita do frontend. Geometria/overflow/contraste visual continuam UAT manual fora do gate automatizado; não são alegados como verificados.

Antes de gravar este relatório, o porcelain backend permaneceu exatamente igual ao baseline (vazio), e os hashes SHA-256 de todos os arquivos frontend fora de node_modules/dist/.git foram iguais. Nenhuma fonte/teste real foi alterada; nenhuma operação stash foi executada. A única alteração permitida no backend é este relatório. Worktrees e cópias serão descartadas após registrar evidências.

## Lições e fechamento

Três lições de sobreviventes foram destiladas pelo script do skill na cópia isolada, preservando o contrato de escrever apenas validation.md no projeto real. Regras: conferir paginação do banco com mais itens que uma página; provar aceitação exata nos limites inclusivos da senha; conferir ausência de segredos em ambos os armazenamentos do navegador independentemente de chave. O orquestrador deve registrar essas três candidatas no armazenamento real por `lessons.py add --feature gestao-usuarios --signal surviving_mutant --source M6|M9|M10`, após liberar o baseline. Nenhuma alteração de rastreabilidade foi feita pelo verificador; USR-01/02/11 ficam Needs Fix e os demais podem ser marcados Verified pelo orquestrador.

Completion gate: `validate_state.py gestao-usuarios --root estoqueVegetal` retornou exit 1 por verdict FAIL, como esperado; feature ainda requer correções.
