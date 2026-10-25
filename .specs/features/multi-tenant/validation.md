# Multi-tenant Validation

**Verdict: PASS**. Os 15 critérios possuem evidência de resultado. O gate backend passou com 221 testes e seis mutações comportamentais foram mortas.

**Date**: 2026-10-24
**Spec**: `.specs/features/multi-tenant/spec.md`
**Diff range**: `d84426f..ee8cd82` (HEAD `ee8cd82640dd5ea40fc795836b3712ca7df7ef65`)
**Verifier**: subagente independente, autor ≠ verificador.

A revisão derivou as expectativas do spec, das tarefas e de AGENTS.md, sem usar o relato de execução do autor. Instalação nova é o escopo autorizado. Preservação ou migração de dados legados não é critério desta entrega.

## Task completion

| Task | Status | Evidência |
| --- | --- | --- |
| T1 | Done | Filtros, stamp, escrita e constraints compostas revisados; testes PostgreSQL passam. |
| T2 | Done | Emissão, validação por requisição e bootstrap revisados; testes de autenticação passam. |
| T3 | Done | Consultas HTTP, totais, criação e débito isolados; concorrência e cancelamento passam. |
| T4 | Done | Guia, configuração, exemplos HTTP e descrição OpenAPI coerentes; gate completo passa. |

## Spec-anchored acceptance criteria

Os caminhos abaixo são relativos à raiz do repositório. As abreviações `TA`, `TE`, `TP` designam respectivamente `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantAuthenticationTests.cs`, `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantEndpointTests.cs` e `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantPersistenceTests.cs`.

| Criterion | Resultado exigido pelo spec | `file:line` + assertion | Result |
| --- | --- | --- | --- |
| TEN-01 | Login ativo emite JWT assinado com tenant persistido. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantAuthenticationTests.cs:35`: `Assert.Equal(user.TenantId.ToString(), Assert.Single(jwt.Claims, item => item.Type == "tenant_id").Value)`; linha 38 exige `OK` ao usar o token. `tests/EstoqueVegetal.Api.Tests/Auth/TokenServiceTests.cs` mantém validação criptográfica existente. | PASS |
| TEN-02 | JWT inválido, claims ausentes/inválidas/vazias recebem 401. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantAuthenticationTests.cs:96` e linha 101: `Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode)` em todos os GET/POST protegidos; cenários nas linhas 46–53. Testes existentes de token inválido, expirado e ausência de token também passam. Validação precede inicialização do contexto em `Features/Tenancy/TenantTokenValidator.cs:14`. | PASS |
| TEN-03 | Usuário ausente/inativo, vínculo divergente e tenant inativo recebem 401. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantAuthenticationTests.cs:96`: `Assert.Equal(HttpStatusCode.Unauthorized, result.StatusCode)`; cenários nas linhas 54–57 alteram o estado persistido após emissão da identidade. | PASS |
| TEN-04 | Login inválido/inativo recebe 401 e erro genérico igual. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantAuthenticationTests.cs:120`: `Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode)`; linha 123: `Assert.Equal("Invalid email or password.", json.GetProperty("detail").GetString())`. `tests/EstoqueVegetal.Api.Tests/Auth/LoginEndpointTests.cs:76` e linha 81 exigem os mesmos valores para usuário ausente e senha errada. | PASS |
| TEN-05 | Itens, totais, filtros e paginação somente do tenant atual. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantEndpointTests.cs:35`: `Assert.Equal(2, first.GetProperty("totalCount").GetInt32())`; linha 36 exige duas páginas; linhas 38–43 exigem IDs locais e páginas distintas; linhas 45–47 exigem três itens e IDs exatos do segundo tenant, para estoques e sessões. | PASS |
| TEN-06 | UUID estrangeiro recebe o mesmo 404 de recurso ausente. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantEndpointTests.cs:63`: `Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode)`; linhas 64 e 67 exigem 404 e `detail` igual ao ausente; linha 69 exige `OK` para o proprietário. | PASS |
| TEN-07 | Estoque, sessão, item e saldo persistem tenant autenticado. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantEndpointTests.cs:98`: `Assert.Equal(a.TenantId, stock.TenantId)`; linhas 122, 126 e 131 exigem o mesmo tenant em sessão, item e saldo. Linhas 127–134 verificam IDs, volumes e autor persistidos. | PASS |
| TEN-08 | Header, query e JSON não substituem a identidade. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantEndpointTests.cs:98` e linhas 122/126/131 verificam tenant persistido após fornecer `X-Tenant-Id`, `tenantId` na query e `tenantId`/`tenant_id` no JSON; linhas 102 e 140–142 exigem ausência de registros no outro tenant. | PASS |
| TEN-09 | Escrita cruzada e vínculo estrangeiro são rejeitados sem persistir alteração. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantPersistenceTests.cs:89` e linha 93: `Assert.Throws[Async]<InvalidOperationException>` para add/update/delete síncrono e assíncrono; linha 96 exige volume original. Linha 116 exige `DbUpdateConcurrencyException` para ID estrangeiro com tenant local forjado; linha 117 mantém volume. Linhas 153–154 exigem `DbUpdateException` e SQLSTATE `23503` nas três relações compostas. | PASS |
| TEN-10 | Débito estrangeiro recebe 422 e contrato de estoque ausente. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantEndpointTests.cs:157`: `Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode)`; linhas 159–160 exigem mensagem `Estoque {foreign} não encontrado.` e ID exato; `tests/EstoqueVegetal.Api.Tests/Sessoes/CreateSessaoEndpointTests.cs:111` mantém o contrato de ausente. | PASS |
| TEN-11 | Débito misto preserva volumes e não cria sessão, itens ou saldo. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantEndpointTests.cs:163` e linha 164: `Assert.Equal(10000, (...SingleAsync()).VolumeMl)` nos dois tenants, impedindo também saldo extra; linhas 165–168: `Assert.Empty` para sessões/itens dos dois tenants; teoria inclui `mixed=true`. | PASS |
| TEN-12 | Concorrência local mantém transação e impede volume negativo. | `tests/EstoqueVegetal.Api.Tests/Sessoes/SessaoServiceTests.cs:197`: `Assert.Equal(4, resultados.Count(resultado => resultado.Sucesso))`; linhas 198–200 exigem seis rejeições, volume zero e quatro sessões após dez débitos de 5000 sobre estoque de 20000. | PASS |
| TEN-13 | Banco vazio cria tenant inicial ativo e colunas tenant obrigatórias. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantPersistenceTests.cs:18`: `Assert.Single(await db.Tenants.ToListAsync())`; linhas 19–20 exigem ID inicial e ativo; linha 23: `Assert.False(...FindProperty("TenantId")!.IsNullable)` após `MigrateAsync`. `Data/Migrations/20261025010330_AddMultiTenancy.cs:23` e linhas 29/35/41 declaram `nullable: false` nas quatro tabelas, incluindo users; linha 69 insere o tenant, sem backfill. | PASS |
| TEN-14 | Repetir inicialização não duplica tenant/admin. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantAuthenticationTests.cs:140`: `Assert.Single(await assertion.Users.ToListAsync())` após duas inicializações; linha 142 exige exatamente dois tenants (inicial + explícito). `tests/EstoqueVegetal.Api.Tests/Data/DbInitializerTests.cs:66` exige um usuário e linha 67 preserva senha; linha 100 exige um usuário após bootstrap concorrente. | PASS |
| TEN-15 | Rotas e formatos públicos anteriores preservados. | `tests/EstoqueVegetal.Api.Tests/Tenancy/TenantAuthenticationTests.cs:30`: três campos de login; linhas 31–32 exigem Bearer/3600; linhas 40–42 exigem exatamente id/email e valores persistidos em /me. `tests/EstoqueVegetal.Api.Tests/Estoque/GetEstoqueLiquidoEndpointTests.cs:34` e linha 36 exigem recipiente/volume em litros; `tests/EstoqueVegetal.Api.Tests/Sessoes/GetSessaoEndpointTests.cs:29` e linhas 30–45 exigem valores anteriores de sessão/itens. Suíte completa de rotas existentes passou. | PASS |

**Resultado**: 15/15 ACs com resultados verificáveis; nenhuma lacuna de precisão ou desvio do spec encontrado.

## Edge cases

- Tenant ausente: `TP:35` a `TP:39` exigem listas vazias e rejeição da escrita, sem assumir tenant inicial. `TA:96` exige 401 para token sem tenant.
- Relação sessão/estoque estrangeiro: `TP:153` a `TP:154` exigem SQLSTATE `23503` para item-stock, item-session e balance.
- Cancelamento: `TE:202` exige `OperationCanceledException`; `TE:204` exige volume original 10000 e `TE:205`/`TE:206` exigem sessões/itens vazios.
- Lock de estoque estrangeiro: `TE:184` exige 422 mesmo com lock mantido pelo outro tenant e limite de cinco segundos.
- Bootstrap inválido e tentativa de transferência: `TA:155`/`TA:165` exigem `InvalidOperationException`; `TA:156` e `TA:166`/`TA:167` verificam estado preservado.

## Gate check

| Command | Exit | Resultado |
| --- | --- | --- |
| `dotnet build` | 0 | Build succeeded; 0 warnings, 0 errors. |
| `dotnet test` | 0 | 221 passed, 0 failed, 0 skipped; PostgreSQL 18 Testcontainers. |
| `dotnet format estoqueVegetal.slnx --verify-no-changes` | 0 | Sem alterações exigidas. |
| `git diff --check d84426f..ee8cd82` | 0 | Sem erros de whitespace. |

Baseline backend informado: 177; atual reexecutado: 221; delta: +44. O diff dos testes antigos adapta fixtures ao tenant e uma relação antes órfã; nenhuma asserção antiga foi removida ou enfraquecida. Frontend não integra o gate backend desta tarefa e não foi reexecutado por este verificador.

## Discrimination sensor

Profundidade ampliada para autenticação/integridade. Scratch: `/tmp/estoque-tenant-verifier`, worktree detached em `ee8cd82`. Cada tentativa alterou somente código de produção da scratch, executou `dotnet test --filter FullyQualifiedName~<nome>` com rebuild e restaurou o arquivo antes da próxima tentativa. Nenhuma falha de compilação foi contabilizada como kill.

| ID | Local original | Mutação | Teste/falha observada | Resultado |
| --- | --- | --- | --- | --- |
| M1 | `Features/Auth/TokenService.cs:28` | Emitir tenant inicial em vez do tenant do usuário. | `Login_emits_persisted_tenant`: `TA:35`, UUID esperado difere do inicial; 1 failed. | Killed |
| M2 | `Features/Tenancy/TenantTokenValidator.cs:24` | Remover exigência de usuário ativo. | `Invalid_identity_is_rejected`, inactive-user: `TA:96`, esperado Unauthorized, obtido OK; 1 failed/11 passed. | Killed |
| M3 | `Data/AppDbContext.cs:43` | Trocar filtro de estoque por `true`. | `Filtered_lists_and_pagination_totals`: `TE:35`, esperado total 2, obtido 5; 1 failed/1 passed. | Killed |
| M4 | `Data/AppDbContext.cs:180` | Atribuir tenant inicial em vez do contexto atual. | `Added_resources_receive_current_tenant`: criação legítima no segundo tenant rejeitada em `TP:55`; 1 failed por comportamento em runtime. | Killed |
| M5 | `Data/AppDbContext.cs:186` | Omitir exceção de escrita cruzada. | `Cross_tenant_writes_are_rejected`: 6 failed; update sem exceção em `TP:93`, além de cenários síncronos/delete/add. | Killed |
| M7 | `Features/Auth/AuthService.cs:58` | Remover exigência de tenant ativo no login. | `Login_with_inactive_identity`: inactive-tenant recebe sucesso em vez de 401 em `TA:120`; 1 failed/1 passed. | Killed |

**Tentativa M6 excluída da contagem comportamental**: remover somente o predicado tenant do SQL bruto em `Features/Sessoes/SessaoService.cs:51` passou no teste de lock (exit 0, 1 passed). O SQL registrado ainda contém o filtro EF externo `WHERE ... e.tenant_id = @ef_filter__CurrentTenantId`, e a requisição estrangeira continua retornando 422 sem esperar o lock. A tentativa removeu uma defesa redundante, sem produzir a falha de isolamento/lock pretendida neste caminho. Não demonstra teste fraco para um resultado exigido pelo spec; foi substituída por M7. O predicado explícito permanece intacto na implementação real.

Logs de cada tentativa: `/tmp/estoque-tenant-M1.log` até `/tmp/estoque-tenant-M7.log`. Mutações comportamentais válidas: **6 injected, 6 killed, 0 survived**. Tentativas totais: 7, incluindo uma redundante excluída e declarada acima.

**Isolamento**: porcelain real antes do sensor = vazio; scratch restaurada com porcelain vazio; worktree temporária removida; porcelain real depois da remoção = vazio. Nenhum stash foi usado. O único arquivo criado depois dessa comparação foi este relatório.

## Code quality and coverage

O diff de 38 arquivos se limita a persistência, autenticação, débito, migração/schema, preparação de fixtures, testes e documentação da funcionalidade. O contexto scoped e ITenantOwned atendem as quatro entidades existentes; não há endpoints administrativos novos. As rotas e DTOs públicos existentes permanecem intactos. O bootstrap global é um caminho administrativo explicitamente documentado, enquanto os recursos HTTP derivam o contexto do JWT validado.

Os testes novos mapeiam para TEN-01 a TEN-14, contratos de TEN-15 e edge cases. Asserções verificam valores de tenant, IDs relacionados, autor, volumes, status HTTP, payloads de erro, totais e rollback. As suítes existentes mantêm caminhos felizes, validação, ausência, autenticação, paginação e concorrência. Diretrizes aplicadas: `AGENTS.md`, incluindo tenant autenticado, contrato HTTP e gates de conclusão.

Nenhuma lacuna classificada, tarefa corretiva ou SPEC_DEVIATION encontrada. UAT interativo não se aplica à mudança backend sem novo fluxo de interface. Nenhuma lesson registrada: o resultado é PASS e a tentativa redundante M6 não constitui falha fundamentada de implementação ou de cobertura.
