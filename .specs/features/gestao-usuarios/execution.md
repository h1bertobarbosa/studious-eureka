# Execução
Escopo médio, design inline e cinco entregas coesas. Aplicar tlc-spec-driven; gates por entrega e verificador independente ao final.

1. [x] API de manutenção de usuários: User, AppDbContext, migration, bootstrap, TenantTokenValidator, AuthEndpoints e Features/Usuarios, Program e testes HTTP. Validar perfil administrativo por banco a cada requisição, isolamento, paginação, validação, conflitos e concorrência. Commit feat(users): add tenant scoped user management.
2. [ ] Operações de senha: serviço e endpoints de senhas, TokenService e validação de versão, testes HTTP. Verificar senha atual, redefinição, revogação e limites. Commit feat(auth): add password changes and session revocation.
3. [ ] Cliente HTTP de usuários: types, index, http e testes de contrato. Verificar payloads, If-Match e tratamento de erros. Frontend sem Git, registrar desvio sem inicializar repositório.
4. [ ] Tela de usuários: listagem e formulário com testes de componentes, busca, paginação, estados, confirmação e salvamento. Verificar DOM e contratos com mocks.
5. [ ] Minha senha e navegação: view, router, AppShell e testes. Verificar menu por perfil e fluxo de troca com logout, build, type-check, lint e suíte completa.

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
