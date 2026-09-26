# Sessões (saída de estoque) Validation

**Date**: 2026-09-26 (re-verificação, iteração 2 de 3)
**Spec**: `.specs/features/sessoes/spec.md`
**Diff range**: `78ad64c..HEAD` (fd4dff9, 9e602c7, 15473fb, cbe9d51, 03d3160, 6ee3303)
**Verifier**: independent sub-agent (author ≠ verifier)

---

## Histórico de verificação

| Iteração | Veredito | Motivo |
| -------- | -------- | ------ |
| 1 (validation.md anterior) | ❌ FAIL | SES-11/SES-12 com condições enumeradas sem asserção; mutante `FOR UPDATE` sobrevivente; minors (volume-0, tipoSessao 101, leituraDocumento 1001, trim de dirigente) |
| 2 (este relatório) | ✅ PASS | FIX-1/FIX-2 aplicados em `6ee3303` (somente testes + docs de spec); todos os gaps fechados e 3/3 mutações mortas, incluindo a do `FOR UPDATE` |

Confirmação dos fixes por leitura do diff `git show 6ee3303`: o commit não toca código de produção — apenas `CreateSessaoEndpointTests.cs` (+118), `SessaoServiceTests.cs` (+28) e arquivos de spec.

---

## Task Completion

| Task | Status | Notes |
| ---- | ------ | ----- |
| T1 | ✅ Done | Entidades + mapeamento + migrations `AddSessoes`/`AddSessaoEstoqueSaldoId` conferidas |
| T2 | ✅ Done | 8 testes de serviço (7 + concorrente); done-when da concorrência agora com discriminação real |
| T3 | ✅ Done | 36 casos POST; todos os casos de validação citados no done-when agora com asserção |
| T4 | ✅ Done | 4 testes GET + `estoqueVegetal.http` atualizado |
| FIX-1 | ✅ Done | `tasks.md:186-191` — conditions SES-11/SES-12 + minors cobertas |
| FIX-2 | ✅ Done | `tasks.md:193-198` — teste concorrente mata o mutante do `FOR UPDATE` |

---

## Spec-Anchored Acceptance Criteria

| Criterion (WHEN X THEN Y) | Spec-defined outcome | `file:line` + assertion | Result |
| ------------------------- | -------------------- | ----------------------- | ------ |
| SES-01 WHEN POST válido THEN 201 + Location + corpo | `201`, Location `/api/v1/sessoes/{id}`, filtrada = soma (20), consumida = usada − saldo (15), vegetal em litros | `tests/EstoqueVegetal.Api.Tests/Sessoes/CreateSessaoEndpointTests.cs:36` - `Assert.Equal(HttpStatusCode.Created, ...)`; `:47` `Assert.Equal(20m, payload.QuantidadeFiltradaLitros)`; `:49` `Assert.Equal(15m, payload.QuantidadeConsumidaLitros)`; `:51-52` itens 10m; `:54-55` Location; `:57-58` estoques 10000 ml | ✅ PASS |
| SES-02 WHEN sessão criada THEN débito ml exato, recipientes mantidos, transação única | 10 L → 10000 ml; recipientes = 10; rollback total em falha | `SessaoServiceTests.cs:40-41` - `Assert.Equal(10000, ....VolumeMl)`; `:42` `Assert.Equal(10, ....QuantidadeRecipientes)`; código transacional `Features/Sessoes/SessaoService.cs:43-44,135-136`; atomicidade `SessaoServiceTests.cs:96-99,119-123` | ✅ PASS |
| SES-03 IF estoqueId inexistente THEN 422 sem alterar estoque | `422` Problem Details apontando o item; nada persistido | `CreateSessaoEndpointTests.cs:111-115` + `problem.GetProperty("estoqueId")`; `:116-117` estoque 20000 intacto, 0 sessões; `SessaoServiceTests.cs:96-99` | ✅ PASS |
| SES-04 IF volume > disponível THEN 422 sem alterar estoque | `422` apontando o item; nada persistido | `CreateSessaoEndpointTests.cs:131-135`; `SessaoServiceTests.cs:119-123`; edge volume-0: `CreateSessaoEndpointTests.cs:404-414` | ✅ PASS |
| SES-05 IF usada ≠ soma dos itens THEN 400 apontando quantidadeUsadaLitros | `400` com erro em `quantidadeUsadaLitros` | `CreateSessaoEndpointTests.cs:160-164` - `AssertFieldErrorAsync(response, "quantidadeUsadaLitros")` (8 vs 10) | ✅ PASS |
| SES-06 IF saldo < 0 ou > usada THEN 400 apontando saldoLitros | `400` com erro em `saldoLitros` | `CreateSessaoEndpointTests.cs:174-178` (−1); `:188-192` (11 > 10) | ✅ PASS |
| SES-07 WHEN saldo > 0 THEN estoque de saldo criado + estoqueSaldoId no corpo | obs `Saldo {sessao} M {dirigente}`, 5000 ml, 1 pet, mestre = dirigente, local = sessão, id no corpo | `SessaoServiceTests.cs:44-52` (`Assert.Equal("Saldo Sessão 42 M João Pereira", saldo.Observacoes)`, `Assert.Equal(TipoRecipiente.Pet, ...)`, `Assert.Equal(1, saldo.QuantidadeRecipientes)`); `CreateSessaoEndpointTests.cs:60-64` `Assert.NotNull(payload.EstoqueSaldoId)` | ✅ PASS |
| SES-08 WHEN saldo = 0 THEN sem estoque de saldo, estoqueSaldoId null | `estoqueSaldoId` null; contagem inalterada | `SessaoServiceTests.cs:72-76`; `CreateSessaoEndpointTests.cs:93-96` | ✅ PASS |
| SES-09 WHEN estoque totalmente debitado THEN permanece com 0 | `volume_ml = 0` | `SessaoServiceTests.cs:142-143`; `CreateSessaoEndpointTests.cs:149-150` | ✅ PASS |
| SES-10 IF campos obrigatórios ausentes ou acima do limite THEN 400 apontando o campo | `400` por campo: sessão/tipo 100, dirigente/mestre/auxiliar 200 | `CreateSessaoEndpointTests.cs:223-244` (sessão null/""/"  "/101); `:247-258` (data null); `:261-284` (tipoSessao null, dirigente "", mestre "   ", auxiliar 201); **novo** `:375-386` tipoSessao 101 — branch própria `SessaoEndpoints.cs:170` agora exercitada | ✅ PASS com nota: limite 200 de dirigente/mestre não afirmado individualmente (mesma branch do loop `SessaoEndpoints.cs:182`, exercitada por auxiliar 201 e pelos casos null/blank de dirigente/mestre) |
| SES-11 IF copos ausente, negativo ou > 100000 THEN 400 apontando copos | `400` com erro em `copos` | `CreateSessaoEndpointTests.cs:287-301` - theory `[InlineData(null)] [-1] [100001]`, parâmetro `int?`, `AssertFieldErrorAsync(response, "copos")`; código `SessaoEndpoints.cs:200` | ✅ PASS (gap da iteração 1 fechado) |
| SES-12 IF vegetal ausente/vazio, >50 itens, volume ausente/≤0/>100000/>3 casas THEN 400 apontando vegetal | `400` com erro em `vegetal` | `CreateSessaoEndpointTests.cs:304-315` (`Vegetal = null` → assert "vegetal"); `:318-336` (51 itens); `:339-354` (`SessaoVegetalItemRequest(estoque.Id, null)`); `:357-372` (100001m); `:417-438` (vazio, volume 0, sem estoqueId); `:195-206` (10.0005, 4 casas) | ✅ PASS (gap da iteração 1 fechado: 4 condições agora com asserção) |
| SES-13 IF mesmo estoqueId repetido THEN 400 apontando vegetal | `400` com erro em `vegetal` | `CreateSessaoEndpointTests.cs:209-220` - item duplicado | ✅ PASS |
| SES-14 IF explanacao/leitura > 1000 THEN 400; WHEN ausentes THEN null | `400`; ausente → aceito e persistido null | `CreateSessaoEndpointTests.cs:441-452` (explanacao 1001); **novo** `:389-400` (leituraDocumento 1001, `AssertFieldErrorAsync(response, "leituraDocumento")`); `:456-476` branco → null (`Assert.Null(payload.LeituraDocumento)` :476) | ✅ PASS com nota: "ausente→null" com entrada `null` é exercitado nos caminhos 201 (`ValidRequest` usa `Explanacao/LeituraDocumento = null`) sem asserção explícita do campo ecoado; a branch de persistência é a mesma coberta por branco→null (`SessaoService.cs:85-90`) |
| SES-15 IF sem bearer token THEN 401 no POST | `401 Unauthorized` | `CreateSessaoEndpointTests.cs:479-489` - `Assert.Equal(HttpStatusCode.Unauthorized, ...)` + problem+json | ✅ PASS |
| SES-16 WHEN criada THEN registrado_por = usuário do token, criado_em UTC µs | `registrado_por` = sub do JWT; ticks % 10 == 0 | `CreateSessaoEndpointTests.cs:70` - `Assert.Equal(userId, sessao.RegistradoPor)`; `SessaoServiceTests.cs:37-38` - `Assert.Equal(0, ...Ticks % TimeSpan.TicksPerMicrosecond)`; UTC por código `SessaoService.cs:70-73` (`GetUtcNow`) | ✅ PASS (UTC por evidência de código) |
| SES-17 WHEN GET id existente THEN 200 com mesma representação do POST | `200` com corpo idêntico em litros | `GetSessaoEndpointTests.cs:26-45` - campo a campo, incluindo `Assert.Equal(criada.CriadoEm, payload.CriadoEm)` (:45, L-001) e vegetal 10m | ✅ PASS |
| SES-18 IF id não GUID THEN 400; IF inexistente THEN 404 Problem Details | `400` ValidationProblem; `404` | `GetSessaoEndpointTests.cs:49-61` (not-a-guid → 400 com "id"); `:63-76` (404 + "Not Found") | ✅ PASS |
| SES-19 IF sem bearer token THEN 401 no GET | `401` | `GetSessaoEndpointTests.cs:79-87` | ✅ PASS |

**Status**: ✅ All ACs covered (19/19 com evidência file:linha + asserção espec-anchored; 3 notas de precisão residuais de baixo risco em SES-10/SES-14/SES-16, todas com branch equivalente coberta)

---

## Discrimination Sensor

Baseline `git status --porcelain`: vazio. Scratch: `git worktree add /tmp/opencode/verifier-scratch4 HEAD`; comando por mutação: `dotnet test tests/EstoqueVegetal.Api.Tests --filter "FullyQualifiedName~Sessoes"` (48 casos). Isolamento pós-limpeza (`git worktree remove --force` + porcelain): idêntico ao baseline (vazio).

| Mutation | File:line | Description | Killed? |
| -------- | --------- | ----------- | ------- |
| 1 | `Features/Sessoes/SessaoService.cs:49` | Removido `FOR UPDATE` do SQL de bloqueio de linha | ✅ Killed (1 falha: `Concurrent_debits_beyond_available_allow_only_the_available_volume` — mutante da iteração 1 agora morto) |
| 2 | `Features/Sessoes/SessaoService.cs:62` | `>` → `>=` na checagem de disponibilidade (débito igual ao disponível passaria a falhar) | ✅ Killed (3 falhas: Register_fully_debited + Concurrent_debits + endpoint Fully_debited) |
| 3 | `Features/Sessoes/SessaoService.cs:132` | Removida atribuição `sessao.EstoqueSaldoId = estoqueSaldo.Id` | ✅ Killed (2 falhas: service GetById + GET endpoint) |

**Sensor depth**: P0/data-integrity (feature manipula saldo de estoque); 6 mutações na iteração 1 + as 3 re-checadas nesta iteração.
**Result**: 3/3 killed nesta iteração (mutante sobrevivente anterior morto) → PASS ✅

**Estabilidade do teste concorrente**: `dotnet test --filter "FullyQualifiedName~Concurrent_debits"` executado 3 vezes — 3/3 passou (1/1 caso, ~1 s cada), sem flakiness observado.

---

## Interactive UAT Results

Não realizado: feature backend-only, sem UI (checklist §7 permite checagem automatizada).

---

## Code Quality

| Principle | Status |
| --------- | ------ |
| Minimum code | ✅ (fix commit não adiciona código de produção; serviço 161 linhas, endpoint 299, sem abstrações especulativas) |
| Surgical changes | ✅ (diff 78ad64c..HEAD: produção só nas 5 features da sessão; 6ee3303 toca apenas testes + spec; Program.cs +3 linhas) |
| No scope creep | ✅ (sem listagem/estorno/saldo por estoque, respeitando Out of Scope) |
| Matches patterns | ✅ (filtro 413 de 16 KB, ValidationProblem, Results.Created, MapGroup `/api/v1`, WithName e Produces idênticos a `EstoqueLiquidoEndpoints.cs`; theories estendidas no padrão existente) |
| Spec-anchored outcome check | ✅ com 3 notas residuais de baixo risco (SES-10, SES-14, SES-16) |
| Per-layer Coverage Expectation | ✅ domínio 1:1 com SES-02..09 + concorrência; rotas cobrem happy + todos os 400/422/401/404 enumerados na spec |
| Every test maps to a spec requirement | ✅ (48/48 casos Sessoes mapeados; nenhum órfão) |
| Documented guidelines followed: `AGENTS.md` | ✅ (testes de integração do contrato HTTP por endpoint, cobrindo validação, ausência, autorização e limites) |

Lições candidatas respeitadas: L-001 (truncagem µs antes de persistir em `SessaoService.cs:70-73`; asserção de igualdade POST/GET exata em `GetSessaoEndpointTests.cs:45`); L-002 (conversor lowercase existente reutilizado em `Data/AppDbContext.cs`; estoque de saldo usa `TipoRecipiente.Pet` em `SessaoService.cs:121`). Nota L-002 mantida: o teste lê o enum via conversor `ignoreCase`, não a coluna bruta `'pet'` por SQL (`SessaoServiceTests.cs:48`).

**Test Integrity Check**: 112 → 121 casos (+9: 8 facts novos + 1 InlineData null em copos); nenhum teste removido; nenhuma asserção enfraquecida (diff de 6ee3303 é aditivo).

---

## Edge Cases

- [x] Falha em um item aborta a transação inteira: `SessaoServiceTests.cs:79-100` (outro estoque permanece 20000; 0 sessões)
- [x] Concorrência no mesmo estoque: `SessaoServiceTests.cs:175-201` — 10 débitos paralelos de 5000 ml sobre 20000 ml com contexts separados; exatamente 4 sucesso (`:197`), 6 falha (`:198`), volume final 0 (`:199`), 4 sessões persistidas (`:200`); discriminação confirmada pela mutação 1 (remoção do `FOR UPDATE` → teste falha)
- [x] volumeLitros > 3 casas → 400 sem arredondar: `CreateSessaoEndpointTests.cs:195-206` (10.0005)
- [x] Estoque com volume disponível 0 → 422: `CreateSessaoEndpointTests.cs:403-414` (novo; `Assert.Equal(HttpStatusCode.UnprocessableEntity, ...)` + `estoqueId` no Problem Details)
- [x] Espaços nas bordas removidos antes de validar e persistir: `CreateSessaoEndpointTests.cs:456-476` — agora inclui obrigatório (`Dirigente = "  João Pereira  "` → `Assert.Equal("João Pereira", payload.Dirigente)` :466/:474) além dos opcionais; validação pré-trim exercitada (`SessaoEndpoints.cs:182` usa `.Trim().Length`); nota: um campo obrigatório representa o grupo (mesma branch e mesmo padrão `.Trim()` em `SessaoService.cs:79-84`)

---

## Gate Check

- **Gate command**: `dotnet build && dotnet format estoqueVegetal.slnx --verify-no-changes && dotnet test tests/EstoqueVegetal.Api.Tests`
- **Result**: 121 passed, 0 failed, 0 skipped (build 0 warnings/0 erros; format limpo)
- **Test count before feature**: 73
- **Test count previous iteration**: 112
- **Test count after feature**: 121
- **Delta**: +9 nesta iteração (8 facts + 1 theory case); +48 no total da feature (8 serviço + 36 POST + 4 GET)
- **Skipped tests**: nenhum
- **Failures**: nenhuma

---

## Fix Plans

Nenhum — os fixes da iteração 1 foram verificados e fechados:

### Fix 1 (iteração 1): Casos de validação sem asserção — ✅ Verificado fechado

- `Invalid_copos_returns_400` theory com `[InlineData(null)]` (`CreateSessaoEndpointTests.cs:287-291`); `Null_vegetal_array_returns_400` (:304-315); `Vegetal_above_fifty_items_returns_400` (:318-336); `Item_with_null_volume_returns_400` (:339-354); `Item_volume_above_100000_returns_400` (:357-372); `Oversized_tipo_sessao_returns_400` (:375-386); `Oversized_leitura_documento_returns_400` (:389-400); `Debit_from_zero_volume_stock_returns_422` (:403-414); trim de dirigente (:466, :474).

### Fix 2 (iteração 1): Concorrência sem discriminação — ✅ Verificado fechado

- `Concurrent_debits_beyond_available_allow_only_the_available_volume` (`SessaoServiceTests.cs:175-201`); mutação "remover `FOR UPDATE`" re-injetada no scratch e morta por este teste (1 falha).

---

## Requirement Traceability Update

| Requirement | Previous Status | New Status |
| ----------- | --------------- | ---------- |
| SES-11 | ❌ Needs Fix (iteração 1) | ✅ Verified |
| SES-12 | ❌ Needs Fix (iteração 1) | ✅ Verified |
| SES-01..SES-10, SES-13..SES-19 | ✅ Verified | ✅ Verified (mantidos; notas residuais em SES-10/SES-14/SES-16) |

Tabela em `spec.md` atualizada: 19/19 Verified, 0 lacunas.

---

## Summary

**Overall**: ✅ Ready

**Spec-anchored check**: 19/19 ACs com evidência file:linha + asserção correspondente ao outcome da spec; 0 gaps; 3 notas de precisão residuais de baixo risco (SES-10 limite 200 por campo individual, SES-14 null→null ecoado, SES-16 UTC por código)
**Sensor**: 3/3 mutações mortas nesta iteração (incluindo o `FOR UPDATE` sobrevivente da iteração 1); teste concorrente estável 3/3 execuções
**Gate**: 121 passed, 0 failed, 0 skipped; build 0w/0e; format limpo

**What works**: contrato 201/GET fiel à spec em litros; débito ml exato transacional com atomicidade verificada; 422 de existência/disponibilidade (incluindo estoque com volume 0) sem estado parcial; concorrência protegida por `FOR UPDATE` com discriminação empírica; estoque de saldo `Saldo {sessao} M {dirigente}` correto; saldo zero sem estoque; zerado mantido; todas as condições de validação enumeradas em SES-10..SES-14 agora com asserção (incluindo copos null, vegetal null, 51 itens, volume null e >100000, tipoSessao 101, leituraDocumento 1001); trim de obrigatórios e opcionais asserado; 401/400/404/413 de contrato; lições L-001 e L-002 respeitadas; padrões do projeto seguidos sem scope creep.

**Issues found**: nenhum bloqueador. Notas residuais de precisão documentadas acima (baixo risco, branch equivalente coberta).

**Next steps**: feature pronta; distillation de lições desta iteração: PASS limpo (fixes confirmados) → nada a destilar pelo checklist §10.
