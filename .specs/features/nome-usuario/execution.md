# Execução
Seguir tlc-spec-driven. Design inline: coluna users.name nullable até 200 caracteres, contratos name opcionais para compatibilidade, formulário exige nome, exibição em listagem e sidebar.

1. [x] Persistência e contrato: User, AppDbContext, migration, UsuarioService/Endpoints e AuthEndpoints; testes HTTP de persistência/leitura, validação, legado e estado. Gate dotnet test + build + format. Commit feat(users): persist user display names.
2. [x] Interface: tipos, UsersView, AppShell, testes de componentes/contratos e documentação. Gate Vitest + build/type-check + lint. Frontend sem Git.
3. Verificador independente obrigatório, sensor isolado e validate_state. Atualizar API Docker local após gates, preservando banco.

## Gates e adequação
247 testes API aprovados (6 novos), build e format --verify-no-changes aprovados. Frontend: suíte de 186 aprovada antes do último teste adicional; 19 casos UsersView aprovados após esse acréscimo (total esperado 187), type-check/lint e build aprovados. Nenhum teste removido ou ignorado; expectativas de /auth/me ganham name=null, preservando id/e-mail/perfil. Frontend sem Git, fontes locais.

| Critério | Evidência e asserção | Resultado / mapeamento reverso |
| --- | --- | --- |
| NAME-01 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserNameTests.cs:25 `Assert.Equal("Ana Silva", saved.GetProperty("name").GetString());` | Conforme AC; manter |
| NAME-02 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserNameTests.cs:68 `Assert.Equal(HttpStatusCode.BadRequest, created.StatusCode);` | Conforme AC; manter |
| NAME-03 | tests/EstoqueVegetal.Api.Tests/Usuarios/UserNameTests.cs:40 `Assert.Equal("Humberto Barbosa", (await client.GetFromJsonAsync<JsonElement>(ownPath)).GetProperty("name").GetString());` | Conforme AC; manter |
| NAME-04 | ../estoque-veg-app/src/layouts/__tests__/AppShell.spec.ts:27 `expect(wrapper.get('[data-testid="user-name"]').text()).toBe('Ana Silva')` | Conforme AC; manter |

Asserções verificam nome persistido/retornado, valores limite, preservação nas operações legadas, validação e DOM. Testes seguem os AGENTS de cada projeto. Verificador independente pendente.

## Fechamento
Verificação independente: PASS, 4/4 critérios, sensor 3/3 mutantes mortos (persistência do nome no cadastro, validação no formulário e preservação em PUT legado). Gates independentes: 187 testes frontend, 6 casos HTTP de nome, builds, formatação e lint. Suíte API completa do autor: 247 testes aprovados. validation.md reúne as evidências.

API Docker local reconstruída/recriada após backup privado em /tmp/estoque-before-user-name-1F3v0g.dump. AddUserName aplicada; coluna nullable varchar200 confirmada. Conta atual continua ativa/administradora; nenhum nome foi inventado. O usuário foi orientado a recarregar e editar seu cadastro. Fontes preservadas pelo sensor; único artefato gerado removido pelo lint independente: .eslintcache, sem impacto no código.
