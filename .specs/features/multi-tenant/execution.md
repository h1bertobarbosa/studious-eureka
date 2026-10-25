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
