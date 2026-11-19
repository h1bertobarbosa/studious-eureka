# Nome do usuário: validação

**Verdict: PASS**. Os quatro critérios têm evidência de resultado; as três mutações foram detectadas.

**Date**: 2026-11-18 (America/Sao_Paulo)
**Verifier**: subagente independente, distinto do autor.
**Spec**: `.specs/features/nome-usuario/spec.md`
**Diff range**: backend `8e8576a^..8e8576a`.
**Frontend**: fontes locais sem Git; revisão limitada aos arquivos informados no handoff: `UsersView.vue`, `UsersView.spec.ts`, `types.ts`, `users.spec.ts`, `AppShell.vue`, `AppShell.spec.ts` e README. Não há diff histórico nem contagem anterior reconstituível do frontend.

## Critérios e resultados

Todos os caminhos abaixo são relativos ao backend; `../estoque-veg-app` identifica o frontend.

| Critério | Resultado exigido pela spec | Evidência exata e asserções | Resultado |
| --- | --- | --- | --- |
| NAME-01 | Criar/editar nome com trim, persistir e retornar em criação, edição, detalhe, lista e `/auth/me` | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserNameTests.cs:25`: `Assert.Equal("Ana Silva", saved.GetProperty("name").GetString())`; detalhe em `:27` e lista em `:29` com o mesmo valor; edição em `:32`: `Assert.Equal("Ana Souza", ...)`; `/auth/me` em `:38`: `Assert.Equal("Humberto Barbosa", ...)`. Os requests contêm espaços externos (`:22`, `:30`, `:37`). Leituras HTTP seguintes demonstram persistência, além da resposta imediata. | PASS |
| NAME-02 | API rejeita vazio/espaços/>200 com 400; formulário bloqueia e informa limite; 1 e 200 após trim são válidos | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserNameTests.cs:68`: `Assert.Equal(HttpStatusCode.BadRequest, created.StatusCode)`; `:69` verifica chave `name`; `:72` exige 400 também no PUT; `:73` verifica estado inalterado. Theory usa vazio, espaços e 201 (`:59`). Limites inclusivos 1/200 em `:46`, com `Created` e nome exato em `:54`/`:55`. `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:40`: `expect(createUser).not.toHaveBeenCalled()` para os mesmos três inválidos; `:41` exige `Informe o nome com até 200 caracteres.` | PASS |
| NAME-03 | Contas antigas continuam com dados existentes, mostram placeholder e PUT omitido/null conserva nome atual | `tests/EstoqueVegetal.Api.Tests/Usuarios/UserNameTests.cs:21` exige `JsonValueKind.Null` para conta legada. PUT omitido em `:39` seguido de `:40`: `Assert.Equal("Humberto Barbosa", ...)`; PUT explícito null em `:41` seguido da mesma igualdade em `:42`. `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:46` exige `Nome não informado`, e `:47` preserva e-mail. Migração `Data/Migrations/20261119004420_AddUserName.cs:15` somente acrescenta coluna nullable; não reescreve e-mail, credenciais ou permissões. Inspeção dos contratos existentes em `tests/EstoqueVegetal.Api.Tests/Usuarios/UserManagementTests.cs:28`, `:29`, `:44`, `:45`, `:210` e `:213` conserva asserções de e-mail, perfil e login legado. | PASS |
| NAME-04 | Ativar/desativar conserva nome; cadastro/edição enviam nome; navegação mostra nome e e-mail autenticados | Backend `tests/EstoqueVegetal.Api.Tests/Usuarios/UserNameTests.cs:33` desativa via atualização legada e `:34` exige `Ana Souza`. `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:114` e `:120` exigem payload de desativação/ativação com `name: member.name` e estado correto. `:72` exige cadastro com `name: 'Nova Pessoa'`; `:96` exige edição com `name: 'Ana Souza'`. `../estoque-veg-app/src/layouts/__tests__/AppShell.spec.ts:27` exige nome `Ana Silva`, `:28` e-mail `ana@example.com`; `../estoque-veg-app/src/views/usuarios/__tests__/UsersView.spec.ts:104` verifica que editar a própria conta propaga `Ana Souza` ao store, e `:105` conserva e-mail. | PASS |

**Spec-anchored check**: 4/4 ACs correspondem aos valores definidos; nenhum gap de precisão encontrado. A interface e a API verificam valores dos campos, inclusive payload completo, além de ocorrência de chamadas.

## Gates executados pelo verificador

| Comando | Resultado independente |
| --- | --- |
| `dotnet test estoqueVegetal.slnx --no-restore --filter FullyQualifiedName~UserNameTests` | 6 passaram, 0 falharam, 0 ignorados; PostgreSQL isolado via Testcontainers; migrações aplicadas pelo fixture |
| `dotnet build estoqueVegetal.slnx --no-restore` | exit 0; 0 erros/avisos |
| `dotnet format estoqueVegetal.slnx --verify-no-changes --no-restore` | exit 0 |
| Frontend `npm run test:unit -- --run` | 187 passaram em 21 arquivos; 0 falhas/ignorados |
| Frontend `npm run build` | exit 0; inclui `vue-tsc --build` e build Vite |
| Frontend `npx oxlint src` e `npx eslint src` | exit 0; sem `--fix` |

A suíte ampla de 247 testes backend foi reportada pelo autor em `execution.md`; não foi repetida pelo verificador. O verificador executou os seis testes HTTP novos, build e formatação. O diff acrescenta esses seis casos sem remover testes e somente amplia as expectativas de `/auth/me` com `name=null`, conservando id/e-mail/perfil. A suíte anterior do frontend não pode ser reconstituída sem Git; a execução atual confirmou 187 casos. Nenhum teste foi alterado pelo verificador.

## Sensor de discriminação

Profundidade leve, proporcional ao novo campo de identificação; sem alteração de regras de autenticação, permissões ou credenciais. Cada mutação foi aplicada isoladamente em cópias temporárias. O backend usou worktree detached em `8e8576a`; o frontend usou cópia própria de fontes/configuração e dependências compartilhadas por symlink.

| Mutação | Local original | Gate no scratch | Resultado |
| --- | --- | --- | --- |
| Trocar persistência de criação por `Name = null` | `Features/Usuarios/UsuarioService.cs:35` | `dotnet test estoqueVegetal.slnx --filter FullyQualifiedName~Names_round_trip` | KILLED, exit 1. `UserNameTests.cs:25`: esperado `Ana Silva`, recebido null |
| Desabilitar condição de validação de nome com `if (false)` | `../estoque-veg-app/src/views/usuarios/UsersView.vue:52` | `npm run test:unit -- --run src/views/usuarios/__tests__/UsersView.spec.ts -t 'requires a name'` | KILLED, exit 1. Os 3 casos falharam em `UsersView.spec.ts:40` porque `createUser` foi chamado; 16 demais casos excluídos pelo filtro |
| Substituir guarda de nome por `user.Name = request.Name?.Trim()`, apagando nome quando omitido/null | `Features/Usuarios/UsuarioService.cs:59` | `dotnet test estoqueVegetal.slnx --no-restore --filter FullyQualifiedName~Names_round_trip` | KILLED, exit 1. `UserNameTests.cs:34`: esperado `Ana Souza`, recebido null após atualização legada |

**Sensor**: 3 injetadas, 3 mortas, 0 sobreviventes. Falhas foram de comportamento, sem erro de compilação ou infraestrutura. Scratch removido e worktree descartada; nenhum stash utilizado.

## Isolamento, qualidade e limites

- Backend: `git status --porcelain` era vazio antes e continuou vazio depois do sensor, antes de criar este relatório.
- Frontend: os 92 arquivos de fontes/configuração/documentação mantiveram seus SHA256 individuais. Build outputs e dependências foram excluídos da comparação. O inventário inicial também continha `.eslintcache`; executar ESLint sem cache removeu esse cache gerado, única diferença externa às fontes. Nenhum código, teste ou configuração real foi modificado.
- Mudanças seguem os AGENTS de ambos os projetos, usam contratos existentes e não acrescentam abstrações ou alterações de segurança fora do campo solicitado. Migração/schema nullable, DTOs opcionais, trim/validação no limite HTTP, placeholder e identificação visual são coerentes com a spec.
- Cobertura nova mapeia para NAME-01 (round trip), NAME-02 (inválidos/limites), NAME-03 (legado) e NAME-04 (estado/payload/identidade). Nenhuma expectativa existente foi enfraquecida no diff revisado.
- UAT visual não foi executada; overflow/contraste e geometria real continuam fora do gate automatizado conforme AGENTS do frontend. Esta mudança simples foi verificada por DOM e contratos determinísticos.
- Deploy/estado do Docker local não fazem parte desta verificação de fontes. Nenhum dado da aplicação foi alterado pelo verificador; testes usam containers próprios.

## Conclusão

**Overall: PASS.** NAME-01, NAME-02, NAME-03 e NAME-04 verificados. Nenhum fix necessário; nenhum sinal de falha para destilar em lessons. A atualização de rastreabilidade no spec fica com o orquestrador, pois este verificador escreve somente `validation.md`.
