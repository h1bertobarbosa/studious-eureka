# Validation: Gestão de usuários - PASS

**Verdict: PASS.** Os 14 critérios estão demonstrados. As três lacunas iniciais foram corrigidas com testes específicos; os três mutantes antes sobreviventes agora falham. Nenhuma mudança no código de produção foi necessária.

**Date:** 2026-11-18 (America/Sao_Paulo). **Verifier:** independent sub-agent, author ≠ verifier. **Spec:** `.specs/features/gestao-usuarios/spec.md`, decisões em `context.md`. **Backend diff:** `47f3f51^..84d2702` (base `598e26c`). **Frontend:** arquivos locais indicados em `execution.md`; não há repositório Git, portanto não há diff histórico, contagem anterior confiável nem commits possíveis nesse projeto. Prefixo `../estoque-veg-app/` abaixo é relativo à raiz backend.

## Entregas e gates independentes

As cinco entregas de `execution.md` estão marcadas completas. O frontend sem Git é uma limitação pré-existente e documentada, não um gate novo. Gates executados em worktree backend de `84d2702` e cópia frontend com dependências instaladas compartilhadas, sem alterar fontes reais:

| Gate | Resultado |
| --- | --- |
| `dotnet build` | PASS, exit 0 |
| `dotnet test` | PASS, 241 aprovados, 0 falhas, 0 ignorados |
| `dotnet format estoqueVegetal.slnx --verify-no-changes` | PASS, exit 0 |
| `npm run test:unit -- --run` | PASS, 181 testes em 21 arquivos, 0 falhas/ignorados |
| `npm run build` | PASS, inclui vue-tsc e Vite |
| `npm run lint` | PASS, oxlint/eslint, executado só na cópia |

O comando literal `dotnet format --verify-no-changes` retornou exit 1 por ambiguidade entre `.csproj` e `.slnx`. A execução explícita da solução resolveu a seleção e aprovou a formatação. Não houve falha de formatação nem alteração de testes para aprovar gates.

Integridade: `dotnet test --list-tests` na base independente descobriu 221 casos; agora são 241 (+20). O diff não remove testes nem enfraquece asserções anteriores: os dois testes `/auth/me` mantêm id/e-mail e acrescentam `isAdmin=false` ao contrato de três campos. Contagem anterior à feature no frontend indisponível sem histórico Git; nesta reverificação a suíte passou de 179 para 181 (+2), sem remover casos. As novas asserções de componentes, cliente e navegação correspondem a USR-01..14; atualização de expectativas de rotas preserva os destinos anteriores.

## Critérios ancorados na especificação

Cada linha indica resultado esperado e a expressão efetivamente verificada. Os resultados incorporam a reverificação independente da iteração 1. Não foram encontrados critérios com resultado indeterminado na especificação.

| AC | Resultado definido | Evidência `file:line` + asserção | Resultado |
| --- | --- | --- | --- |
| USR-01 | Tenant exclusivo, e-mail/perfil/estado, página de 20, busca e filtro | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:83` `Assert.Equal(1, list.GetProperty("totalCount").GetInt32())`, com conta estrangeira; `:38` total=1 após busca NEW/ativo. `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:28` tabela contém e-mail; `:29-30` contém Ativo/Usuário; `:34` query contém email/isActive/page=1/pageSize=20; `:40` page=2 com mesma query. | PASS: `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:178` pageSize=20; `:179-181` total=24/páginas=2/20 itens; `:185-188` e-mails exatos de duas páginas sem sobreposição, busca e metadados; `:191-194` filtro inativo=1/ativo=22, conta estrangeira excluída. M6 morto. |
| USR-02 | Cadastro no tenant autenticado, senha válida 12..128, 201 + Location, nenhum segredo | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:26` status Created; `:28-32` e-mail/perfil/ativo e ausência passwordHash/password; `:33-36` GET no Location retorna OK/ETag 0. Tenant é atribuído por `Data/AppDbContext.cs:181-183`. | PASS: `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:198-206` senha exata 12/128 retorna Created; `:208-213` isAdmin=true/login OK/acesso administrativo OK. `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:77-97` troca/reset exatos 12/128 com espaços, login exato OK e senha aparada Unauthorized. M9 morto. |
| USR-03 | Editar e-mail/perfil/estado, 200 e nova versão; preservar conta | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:41-45` OK, ETag 1, e-mail editado e isAdmin=true; `:115`, `:118-121` desativação/reativação OK e mesmo id/ativo. `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:83`, `:93`, `:99` payloads de edição/estado conferidos por valor. | PASS. Histórico: atualização altera somente conta, sem remoção em `Features/Usuarios/UsuarioService.cs:57-63`; não há exclusão no contrato. |
| USR-04 | 400 em e-mail/senha/paginação inválidos e 409 global sem revelar outra conta | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:67-73` BadRequest para short/129, e-mail inválido/>320 e páginas inválidas; `:71` Conflict para e-mail normalizado duplicado; `:153-158` inválido/duplicado não altera e-mail/versão. `Features/Usuarios/UsuarioService.cs:90-92` conflito genérico. | PASS: rejeições e aceitação dos limites cobertas; evidência adicional em USR-02. |
| USR-05 | 401 anônimo, 403 comum, menu só administrador | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:49-59` expected Unauthorized/Forbidden em GET/POST/PUT; `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:52`, `:72-73` reset comum=403/anônimo=401. `../estoque-veg-app/src/layouts/__tests__/AppShell.spec.ts:16`, `:21` users ausente/presente; `../estoque-veg-app/src/router/__tests__/router.spec.ts:25-27` bloqueia comum/permite admin. | PASS |
| USR-06 | ID estrangeiro/inexistente recebe 404 em leitura e alterações | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:84-88` NotFound para GET/PUT nos dois IDs; `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:63-64` reset NotFound para ambos. | PASS |
| USR-07 | Autodesativação/autorrebaixamento 409 sem persistir; administrador ativo preservado em concorrência | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:100-104` Conflict nos dois caminhos e e-mail original; `:139-143` concorrentes produzem OK e Forbidden, count admin ativo=1. `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:125-127` controles próprios disabled. | PASS |
| USR-08 | Ausência If-Match=428, versão antiga=412 sem sobrescrever | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:102-104` 428/PreconditionFailed/e-mail preservado; `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:53-54` reset 428/412. `../estoque-veg-app/src/services/api/__tests__/users.spec.ts:31` payload completo e header If-Match literal 2; `:46` propagação 412. | PASS |
| USR-09 | Reset confirmado, somente hash, tokens anteriores inválidos | `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:106-109` sem chamada antes de confirmar, chamada correta e sucesso depois; `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:57-61` OK, senha ausente da resposta, token/senha antiga Unauthorized, nova senha OK. Hash obrigatório para login, produzido em `Features/Usuarios/UsuarioService.cs:73`; DTO em `:100-102` exclui segredo. | PASS |
| USR-10 | Trocar somente própria senha correta, 200 e novo login | `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:25-28` OK, token antigo/senha antiga Unauthorized, nova senha OK; `../estoque-veg-app/src/services/api/__tests__/users.spec.ts:42` URL autenticada própria e somente currentPassword/password; `../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:23-27` argumentos exatos, token/user apagados, replace login com feedback e campo limpo. | PASS |
| USR-11 | Senha atual incorreta=400 sem mudar credenciais; segredo fora de logs/armazenamento navegador | `tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:39-41` BadRequest, sessão e senha antiga continuam OK; `../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:69-72` erro exato, sessão preservada e segredo limpo. `../estoque-veg-app/src/services/api/__tests__/users.spec.ts:37` testa somente chave localStorage 'password' no reset. Inspeção de Program/serviço não encontrou logs de corpo/senha. | PASS: `../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:44-58` sucesso e erro capturam todas as escritas Storage.setItem, todas as entradas local/sessionStorage e console log/info/warn/error/debug; `expect(captured).not.toContain` para senha atual e nova. M10 morto. |
| USR-12 | Inativo sem login/token, token antigo permanece negado após reativação | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:116-117` Unauthorized para token/login inativo; `:118-122` reativa com OK e token antigo continua Unauthorized. | PASS |
| USR-13 | Bloquear reenvio, validar confirmação, sucesso/erro e manter dados não secretos | `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:59-61` payload/sucesso/segredo removido; `:67-70` inválido não chama API e mostra confirmação; `:116-120` uma chamada/disabled, erro, e-mail preservado e senha limpa. `../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:31-34`, `:78-82` validação, uma chamada/disabled, erro e retry liberado. | PASS |
| USR-14 | Loading, erro com retry, vazio; Minha senha a todos e Usuários só admin | `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:45-54` erro, clique retry, vazio, role=status durante pendência e tabela depois; `../estoque-veg-app/src/layouts/__tests__/AppShell.spec.ts:16-22` destinos por perfil. `../estoque-veg-app/src/views/__tests__/LoginView.spec.ts:22` mensagem exata de novo login. | PASS |

Resultado: 14/14 critérios integralmente demonstrados; nenhuma lacuna de precisão ou de comportamento permanece nesta revisão. Os cenários de duplicação, isolamento, autoacesso, reativação, erros de transporte e submissão pendente foram examinados. Não há pedido de ampliação de escopo.

## Sensor de discriminação

Profundidade crítica: 10 mutantes manuais independentes. Histórico: no primeiro ciclo, 7 mortos e 3 sobreviventes. Na iteração 1 os três sobreviventes foram reexecutados e mortos. Os sete mortos anteriores são reaproveitados: o diff confirma que produção backend não mudou, e os hashes frontend confirmam que apenas OwnPasswordView.spec.ts e cache de lint mudaram desde a auditoria inicial. Cada mutação foi aplicada e revertida apenas na worktree/cópia temporária, com compilação e teste efetivamente executados. Nenhum resultado decorre de erro de compilação. Os cinco primeiros cobrem isolamento, autorização, senha atual, revogação e concorrência otimista.

| ID | Mutação | Testes e resultado observado | Resultado |
| --- | --- | --- | --- |
| M1 | `Features/Usuarios/UsuarioService.cs:11` remover filtro TenantId | `Foreign_tenant_users`: esperado total=1, recebido 2; exit 1 | KILLED |
| M2 | `Features/Tenancy/TenantTokenValidator.cs:38` emitir can_manage_users para todo usuário | `All_administrative_routes_require_admin`: esperado Forbidden, recebido OK; exit 1 | KILLED |
| M3 | `Features/Usuarios/UsuarioService.cs:70` desabilitar verificação senha atual | `Invalid_current_or_new_password`: esperado BadRequest, recebido OK; 2 falhas; exit 1 | KILLED |
| M4 | `Features/Usuarios/UsuarioService.cs:74` remover AuthVersion++ após senha | `PasswordEndpointTests`: esperado Unauthorized, recebido OK no reset e troca própria; 2 falhas; exit 1 | KILLED |
| M5 | `Features/Usuarios/UsuarioEndpoints.cs:103` ignorar If-Match antigo | `Self_lockout_is_blocked...`: esperado PreconditionFailed, recebido OK; exit 1 | KILLED |
| M6 | `Features/Usuarios/UsuarioEndpoints.cs:66` default pageSize 20→19 | Reexecutado em 84d2702: Default_pagination_sorts falha, esperado pageSize=20, recebido 19; exit 1 | KILLED (antes SURVIVED) |
| M7 | `../estoque-veg-app/src/views/usuarios/UsersView.vue:55` remover validação da confirmação | `UsersView.spec.ts`: mensagem 'As senhas não coincidem.' ausente; 1 falha/13 passes; exit 1 | KILLED |
| M8 | `../estoque-veg-app/src/views/usuarios/UsersView.vue:67` pular confirmação administrativa | `UsersView.spec.ts`: chamada de reset antes da confirmação, esperado nenhuma; 1 falha/13 passes; exit 1 | KILLED |
| M9 | `Features/Usuarios/UsuarioEndpoints.cs:126` mínimo aceito 12→13 | Reexecutado em 84d2702: casos Create e Own_change com length=12 falham, esperado sucesso, recebido BadRequest; exit 1 | KILLED (antes SURVIVED) |
| M10 | `../estoque-veg-app/src/views/usuarios/OwnPasswordView.vue:23` inserir `sessionStorage.setItem('ev.lastPassword', form.password)` antes da API | Reexecutado: dois casos de ausência de segredos falham ao detectar new-password-456 no armazenamento/escritas; exit 1 | KILLED (antes SURVIVED) |

**Resultado: PASS, 10/10 mortos cumulativos, 0 sobreviventes atuais.** Logs iniciais: `/tmp/verify-users-077lhvei/`; reverificação: `/tmp/reverify-users-xbgnf5bb/`. Logs temporários não são dependência do relatório persistido.

## Histórico das correções

Iteração 1 concluída. USR-01 ganhou paginação HTTP real com mais de 20 registros; USR-02 ganhou aceitação exata de 12/128 no cadastro, troca própria e reset, com espaços preservados; USR-11 ganhou verificações abrangentes de armazenamento/log no frontend. Asserções novas conferem os valores definidos na especificação; não alteram resultados esperados anteriores. Os três mutantes comprovaram a eficácia das novas verificações. Nenhum item de correção permanece aberto.

## Qualidade, UAT e isolamento

Mudanças coerentes com Minimal APIs/EF e cliente Vue existente, DTOs sem segredos, escopo administrativo explícito e operações locais. Sem abstração genérica nova ou refatoração alheia identificada. Asserções conferem payloads/estado/status reais e os mutantes críticos demonstram sua eficácia; cobertura por camada atende aos critérios examinados após os três reparos. Diretrizes observadas: backend `AGENTS.md` e frontend `../estoque-veg-app/AGENTS.md`.

Sem browser/E2E por regra explícita do frontend. Geometria/overflow/contraste visual continuam UAT manual fora do gate automatizado; não são alegados como verificados.

Antes de gravar este relatório, o porcelain backend permaneceu exatamente igual ao baseline (vazio), e os hashes SHA-256 de todos os arquivos frontend fora de node_modules/dist/.git foram iguais. Nenhuma fonte/teste real foi alterada; nenhuma operação stash foi executada. A única alteração permitida no backend é este relatório. Worktrees e cópias serão descartadas após registrar evidências.

## Lições e fechamento

As três lições candidatas dos sobreviventes iniciais (L-005..L-007) já foram persistidas pelo orquestrador usando o script oficial. Esta reverificação não cria duplicatas: não houve novo sinal de falha. Os 14 requisitos podem ser marcados Verified pelo orquestrador. O frontend permanece sem Git e seus arquivos são entregues no workspace.

Completion gate: `validate_state.py gestao-usuarios --root estoqueVegetal` executado após gravar este relatório final, exit 0.
