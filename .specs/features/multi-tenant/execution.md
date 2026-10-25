# Evidências por tarefa

## T1: Persistência
Premissa: banco novo, um tenant por usuário. Arquivos: AppDbContext, entidades,
TenantContext, registro DI, migration de estrutura, inicializador e fixtures.
As asserções existentes foram preservadas; uma fixture de item passou a criar o
estoque referenciado para cumprir a nova integridade referencial.

| Critério | Evidência (testes em tests/EstoqueVegetal.Api.Tests/Tenancy) | Resultado definido |
| --- | --- | --- |
| TEN-13 | TenantPersistenceTests.cs:19 `Assert.Equal(Tenant.InitialId, tenant.Id)` e :23 `Assert.False(...IsNullable)` | Tenant inicial e coluna obrigatória |
| Sem contexto | TenantPersistenceTests.cs:35 `Assert.Empty(await db.EstoquesLiquidos.ToListAsync())`, :36, :37 e :39 `Assert.ThrowsAsync<InvalidOperationException>` | Zero dados; save rejeitado |
| TEN-07 | TenantPersistenceTests.cs:56 `Assert.Equal(Tenant.InitialId, a.TenantId)` e :57 `Assert.Equal(other, foreign.TenantId)` | Tenant explícito de cada contexto |
| TEN-09 | TenantPersistenceTests.cs:89 `Assert.Throws<InvalidOperationException>` e :93 versão async; :96 `Assert.Equal(10000, ...VolumeMl)` | Add/update/delete cruzados rejeitados, volume preservado |
| TEN-09 anexação | TenantPersistenceTests.cs:116 `Assert.ThrowsAsync<DbUpdateConcurrencyException>` e :117 volume | IDs estrangeiros forjados não atualizam nem excluem |
| Relações compostas | TenantPersistenceTests.cs:154 `Assert.Equal("23503", ...SqlState)` | FK rejeita estoque, sessão ou saldo de outro tenant |

Mapeamento reverso: todas as asserções acima pertencem aos critérios indicados;
listagens particionadas :58/:59 pertencem a TEN-05. Sem testes sem requisito.
Diretriz: AGENTS.md, xUnit e PostgreSQL; nenhum teste pulado ou removido.

Gate T1: `dotnet test --no-restore --verbosity quiet`: 191 passaram, zero falhas, zero skips. Build: zero avisos/erros. Adequação: critérios cobertos, asserções de estado e resultado; sem enfraquecer testes existentes.

## T2: Autenticação
Premissa: JWT continua local com assinatura simétrica; e-mail globalmente único.
Arquivos: TokenService, AuthService, TenantTokenValidator, DbInitializer, Program,
ApiFactory, fixtures de token e testes TenantAuthenticationTests/TenantTestEnvironment.

| Critério | Evidência em TenantAuthenticationTests.cs | Resultado definido |
| --- | --- | --- |
| TEN-01 | :35 `Assert.Equal(user.TenantId.ToString(), ...Value)` | Claim igual ao tenant persistido |
| TEN-02, TEN-03 | :96 e :101 `Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode)` | 401 em sete operações para 12 cenários de identidade inválida |
| TEN-04 | :120 `Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode)` e :123 `Assert.Equal("Invalid email or password.", ...GetString())` | Falha genérica para usuário/tenant inativos |
| TEN-14 | :140 `Assert.Single(await assertion.Users.ToListAsync())`, :141 vínculo e :142 total de tenants | Repetição não duplica tenant ou administrador |
| Configuração inválida | :155 `Assert.ThrowsAsync<InvalidOperationException>` e :156 `Assert.Empty(...)` | Não cria usuário com configuração inválida |
| Não transferir usuário | :165 exceção, :166 `Assert.Equal(original.TenantId, ...TenantId)` e :167 tenant único | Bootstrap não move conta nem cria organização quando já há conflito |
| TEN-15 | :30 três campos do login, :31 Bearer, :32 3600 segundos, :40 dois campos de me, :41/:42 ID/e-mail | Contratos preservados |

Mapeamento reverso: cada teste novo corresponde a uma linha acima. Diretriz AGENTS.md,
PostgreSQL e contratos HTTP. Sem remoção ou alteração de asserções anteriores.

Gate T2: 211 testes backend passaram; zero falhas/skips. Frontend: 150 testes passaram. Adequação: resultados concretos de status, claims, vínculos e contratos; nenhum teste especulativo.

## T3: Contratos HTTP e débito
Premissa: o tenant vem da identidade validada; parâmetros extras nunca alteram esse
contexto. Arquivos: SessaoService e TenantEndpointTests. Reutilizar os endpoints,
DTOs, erros, transação e teste concorrente existentes.

| Critério | Evidência em TenantEndpointTests.cs | Resultado definido |
| --- | --- | --- |
| TEN-05 | :35 `Assert.Equal(2, ...totalCount)`; :36 totalPages; :38/:39 inclusão/exclusão; :45 total B igual a 3 | Paginação, filtros e totais particionados em ambos os recursos |
| TEN-06 | :63 `Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode)`, :67 igualdade de detail e :69 sucesso do dono | UUID estrangeiro indistinguível de ausente |
| TEN-07 estoque | :98 `Assert.Equal(a.TenantId, stock.TenantId)` e :99 autor | Persistência no tenant/usuário autenticado |
| TEN-07 sessão/itens/saldo | :122 tenant sessão, :126 tenant item, :131 tenant saldo; :127/:128 relações e :129/:132 volumes | Todos os registros no tenant correto |
| TEN-08 | :98, :122, :126, :131 após body/query/header de B | Entrada não substitui tenant autenticado |
| TEN-10 | :157 `Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode)` e :159 mensagem exata | 422 com erro de estoque ausente |
| TEN-11 | :163/:164 volume original 10000; :165..:168 coleções vazias | Rollback de débito misto e estrangeiro |
| TEN-12 | SessaoServiceTests.cs:197 `Assert.Equal(4, resultados.Count(resultado => resultado.Sucesso))` e :199 `Assert.Equal(0, ...VolumeMl)` | Concorrência real preservada, sem volume negativo |
| Bloqueio estrangeiro | :184 `Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode)` sob lock de B | Rejeição sem aguardar lock de outro tenant |
| Cancelamento | :202 `Assert.ThrowsAnyAsync<OperationCanceledException>` e :204 volume 10000; :205/:206 vazios | Cancelamento durante save não persiste débito/sessão/saldo |
| TEN-15 | :94/:118 Location, :91/:115 201 e :136 detalhe 200 | Contratos existentes preservados |

Mapeamento reverso: todos os testes e asserções novos pertencem às linhas acima.
Asserções de valores por campo cobrem o payload persistido; sem testes tautológicos.
Diretriz: AGENTS.md; contratos HTTP reais e PostgreSQL, sem E2E frontend.

Gate T3: 221 testes backend passaram; zero falhas/skips. Adequação: filtros, valores persistidos, integridade, erros, cancelamento e concorrência têm asserções concretas.

## T4: Operação e evidências
Premissa: nenhuma operação destrutiva ou remota autorizada. Arquivos: guia em
`docs/multi-tenant.md`, `.env.example`, `compose.yaml`, `.http`, descrições OpenAPI,
STATE e artefatos da feature. Nenhum banco local foi apagado.

Gate: build zero avisos/erros, 221 testes backend passaram (baseline 177), zero
skips/falhas, formatação da solução sem alterações, `docker compose config --quiet`
válido e `dotnet-ef migrations has-pending-model-changes` sem divergências.
Frontend: 150 testes Vitest passaram. A matriz dispensa novos testes para a tarefa
de documentação/configuração; a suíte completa confirma os contratos existentes.

Revisão: configurações correspondem ao DbInitializer, links relativos existem,
exemplos preservam os contratos e explicam a distinção entre schema e dados legados.

## Encerramento
Verificador independente: PASS, 15/15 critérios com evidências em validation.md.
Gate reexecutado pelo verificador: build, 221 testes backend e formatação passam.
Sensor: seis mutações comportamentais mortas; uma tentativa redundante documentada
foi excluída da contagem e substituída. Worktree removida, árvore real preservada.
Frontend: 150 testes e `npm run build` (inclui type-check) passaram. Sem alterações
no código frontend. Nenhum banco local foi apagado ou dados legados migrados.
