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
