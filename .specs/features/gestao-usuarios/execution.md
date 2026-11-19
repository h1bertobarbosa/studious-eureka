# Execução
Escopo médio, design inline e cinco entregas coesas. Aplicar tlc-spec-driven; gates por entrega e verificador independente ao final.

1. [x] API de manutenção de usuários: User, AppDbContext, migration, bootstrap, TenantTokenValidator, AuthEndpoints e Features/Usuarios, Program e testes HTTP. Validar perfil administrativo por banco a cada requisição, isolamento, paginação, validação, conflitos e concorrência. Commit feat(users): add tenant scoped user management.
2. [x] Operações de senha: serviço e endpoints de senhas, TokenService e validação de versão, testes HTTP. Verificar senha atual, redefinição, revogação e limites. Commit feat(auth): add password changes and session revocation.
3. [x] Cliente HTTP de usuários: types, index, http e testes de contrato. Verificar payloads, If-Match e tratamento de erros. Frontend sem Git, registrar desvio sem inicializar repositório.
4. [x] Tela de usuários: listagem e formulário com testes de componentes, busca, paginação, estados, confirmação e salvamento. Verificar DOM e contratos com mocks.
5. [x] Minha senha e navegação: view, router, AppShell e testes. Verificar menu por perfil e fluxo de troca com logout, build, type-check, lint e suíte completa.

Gates: API dotnet build, dotnet test, dotnet format --verify-no-changes. Front npm run test:unit -- --run; npm run build; npm run lint. Não há repositório Git no frontend; alterações permanecem locais. Não executar migrations no banco do usuário; testes usam PostgreSQL efêmero via Testcontainers.

## Entrega 1
11 testes HTTP aprovados (7 novos casos + 4 de identidade), zero falhas. Build aprovado. Contrato /auth/me ganha isAdmin; o teste anterior mantém verificações de id/e-mail e passa a verificar o terceiro campo explicitamente. Testes novos seguem AGENTS.md.

| Requisito | Evidência de asserção | Resultado definido |
| --- | --- | --- |
| USR-01 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:38 `Assert.Equal(1, list.GetProperty("totalCount").GetInt32());` | Conforme AC; manter teste |
| USR-02 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:26 `Assert.Equal(HttpStatusCode.Created, created.StatusCode);` | Conforme AC; manter teste |
| USR-03 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:44 `Assert.Equal("edited@example.com", updated.GetProperty("email").GetString());` | Conforme AC; manter teste |
| USR-04 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:71 `Assert.Equal(HttpStatusCode.Conflict, (await client.PostAsJsonAsync("/api/v1/usuarios", new { email = " ADMIN@EXAMPLE.COM ", password = Password })).StatusCode);` | Conforme AC; manter teste |
| USR-05 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:56 `Assert.Equal(expected, (await client.GetAsync("/api/v1/usuarios")).StatusCode);` | Conforme AC; manter teste |
| USR-06 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:87 `Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(path)).StatusCode);` | Conforme AC; manter teste |
| USR-07 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:100 `Assert.Equal(HttpStatusCode.Conflict, (await Update(client, path, "\"0\"", "admin@example.com", false, true)).StatusCode);` | Conforme AC; manter teste |
| USR-08 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:102 `Assert.Equal((HttpStatusCode)428, (await Update(client, path, null, "x@example.com", true, true)).StatusCode);` | Conforme AC; manter teste |
| USR-12 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:121 `Assert.True(saved.GetProperty("isActive").GetBoolean());` | Conforme AC; manter teste |

Adequação: asserções verificam valores persistidos, códigos HTTP e ausência de segredos; cada teste corresponde a USR-01..08/12. Sem testes removidos ou ignorados.

## Entregas 2 e 3
API: 6 novos casos HTTP de senha aprovados; suíte completa inicialmente 233/234, única falha foi expectativa antiga de dois campos em /auth/me. Atualizada para três campos com asserção explícita de isAdmin=false, preservando id/e-mail. Nova execução dirigida de 26 casos aprovada.
Cliente: 6 testes de contrato aprovados, cobrindo busca, criação, edição e versão, redefinição, troca própria e propagação de erros. Sem Git no frontend, nenhuma inicialização de repositório.

| Requisito | Evidência e expressão | Resultado / mapeamento reverso |
| --- | --- | --- |
| USR-09 | tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:58 `Assert.DoesNotContain(New, await response.Content.ReadAsStringAsync());` | Conforme AC; manter |
| USR-10 | tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:25 `Assert.Equal(HttpStatusCode.OK, response.StatusCode);` | Conforme AC; manter |
| USR-11 | tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:39 `Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/v1/auth/senha", new { currentPassword, password })).StatusCode);` | Conforme AC; manter |
| USR-08 | ../estoque-veg-app/src/services/api/__tests__/users.spec.ts:31 `expect(fetchMock).toHaveBeenCalledWith('/api/v1/usuarios/a%2Fb', expect.objectContaining({ method: 'PUT', body: JSON.stringify(input), headers: { Authorization: 'Bearer token', 'Content-Type': 'application/json', 'If-Match': '"2"' } }))` | Conforme AC; manter |

Adequação: todos os casos novos correspondem a USR-01..11; falhas verificam preservação do acesso e credenciais. Os comandos não expõem senhas do ambiente.

## Entrega 4
12 testes de componentes aprovados, cobrindo USR-01..04, USR-07..09 e USR-13..14. Busca, paginação, sucesso, erro, campos preservados, confirmação, estado inativo e bloqueio de duplicação verificados no DOM. Sem suíte E2E.

## Entrega 5 e revisão de concorrência
179 testes frontend aprovados, build/type-check e lint aprovados. As expectativas antigas de navegação ganharam os destinos autorizados; nenhuma rota anterior foi retirada. Perfil administrativo é revalidado após lock por organização antes de alteração de acesso, protegendo demissões concorrentes.

| Critério | Evidência + asserção | Mapeamento reverso |
| --- | --- | --- |
| USR-05 | ../estoque-veg-app/src/layouts/__tests__/AppShell.spec.ts:16 `expect(wrapper.find('[data-route="users"]').exists()).toBe(false)` | Conforme AC; manter |
| USR-10 | ../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:24 `expect(localStorage.getItem('ev.auth.token')).toBeNull()` | Conforme AC; manter |
| USR-11 | ../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:47 `expect(w.get('[role="alert"]').text()).toBe('A senha atual está incorreta.')` | Conforme AC; manter |
| USR-13 | ../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:116 `expect(createUser).toHaveBeenCalledOnce(); expect(w.get('[data-testid="save-user"]').attributes('disabled')).toBeDefined()` | Conforme AC; manter |
| USR-14 | ../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:48 `expect(w.text()).toContain('Nenhum usuário encontrado.')` | Conforme AC; manter |
| USR-07 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:143 `Assert.Equal(1, await db.Users.CountAsync(user => user.IsAdmin && user.IsActive));` | Conforme AC; manter |

Adequação: testes derivam dos ACs; valores, formulários, estados e payloads verificados. Nomes acessíveis e estado disabled no DOM. AD-001 do frontend preservado. Frontend não tem Git; seus arquivos são entregues no workspace. Verificação independente pendente.

Gate final do autor: 236/236 testes API, 179/179 frontend; build/type-check/lint frontend e dotnet format --verify-no-changes aprovados. Teste de concorrência confirma um administrador restante e 403 no ator cujo acesso foi removido.

## Correção das lacunas do verificador (iteração 1)
6. [x] Reforçar contratos HTTP de paginação e limites de senha (M6/M9): mais de uma página semeada fora de ordem, tenant estrangeiro, default 20, metadados, offset, busca e estados; cadastro/troca/reset com 12 e 128 caracteres, espaços preservados e login exato. Arquivos: UserManagementTests.cs e PasswordEndpointTests.cs.
7. [x] Provar ausência de credenciais em qualquer chave de localStorage/sessionStorage e em console, tanto no sucesso como no erro (M10). Arquivo: OwnPasswordView.spec.ts. 181 testes frontend, type-check e lint aprovados.
Nenhum comportamento de produção precisou mudar. As três lições foram registradas com lessons.py como L-005..007.

| Requisito | Evidência + asserção | Resultado / mapeamento reverso |
| --- | --- | --- |
| USR-01 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:178 `Assert.Equal(20, all.GetProperty("pageSize").GetInt32());` | Conforme AC; manter |
| USR-02 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:208 `Assert.True(saved.GetProperty("isAdmin").GetBoolean());` | Conforme AC; manter |
| USR-10 | tests/EstoqueVegetal.Api.Tests/Usuarios/PasswordEndpointTests.cs:88 `Assert.Equal(HttpStatusCode.OK, ownLogin.StatusCode);` | Conforme AC; manter |
| USR-11 | ../estoque-veg-app/src/views/usuarios/__tests__/OwnPasswordView.spec.ts:58 `expect(captured).not.toContain('new-password-456')` | Conforme AC; manter |

Adequação: testes adicionais correspondem somente às lacunas M6/M9/M10 demonstradas. Asserções originais preservadas; limites inclusivos, payloads e estado efetivo verificados. Revalidação independente pendente.

Gate da correção: 241/241 testes API aprovados; 181/181 frontend aprovados. Formatação aplicada somente aos testes novos da API. Nenhum teste ignorado/removido.

## Fechamento
Verificador independente PASS na iteração 1 de correção: 14/14 critérios demonstrados, 10/10 mutantes mortos, 241 testes API e 181 frontend aprovados. Builds, type-check, lint e formatação aprovados. validation.md contém asserções, locais e limites do UAT manual.

Ambiente local atualizado após o usuário informar ausência do menu: API Docker antiga foi reconstruída/recriada, após backup privado do banco em /tmp/estoque-before-user-admin-6dL92N.dump. Volume preservado, migration AddUserAdministration aplicada e conta informada confirmada ativa/administradora. Proxy do frontend em localhost:5173 encaminha para localhost:8080; /api/v1/usuarios retorna 401 sem autenticação. O usuário foi orientado a recarregar a sessão. Visibilidade real no navegador não foi observada; extensão Chrome requer autorização e não foi usada como gate.
