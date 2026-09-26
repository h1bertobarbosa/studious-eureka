# Sessões (saída de estoque) Validation

**Date**: 2026-09-26
**Spec**: `.specs/features/sessoes/spec.md`
**Diff range**: `78ad64c..HEAD` (fd4dff9, 9e602c7, 15473fb, cbe9d51, 03d3160)
**Verifier**: independent sub-agent (author ≠ verifier)

---

## Task Completion

| Task | Status | Notes |
| ---- | ------ | ----- |
| T1 | ✅ Done | Entidades + mapeamento + migrations `AddSessoes`/`AddSessaoEstoqueSaldoId` conferidas |
| T2 | ✅ Done | 7 testes de serviço; todos os done-when verificados |
| T3 | ⚠️ Parcial | Comportamento correto, mas done-when cita casos de validação sem teste correspondente (vegetal ausente, >50 itens, volume >100000, copos ausente) |
| T4 | ✅ Done | 4 testes GET + `estoqueVegetal.http` atualizado |

---

## Spec-Anchored Acceptance Criteria

| Criterion (WHEN X THEN Y) | Spec-defined outcome | `file:line` + assertion | Result |
| ------------------------- | -------------------- | ----------------------- | ------ |
| SES-01 WHEN POST válido THEN 201 + Location + corpo | `201`, Location `/api/v1/sessoes/{id}`, filtrada = soma (20), consumida = usada − saldo (15), vegetal em litros | `tests/EstoqueVegetal.Api.Tests/Sessoes/CreateSessaoEndpointTests.cs:36` - `Assert.Equal(HttpStatusCode.Created, response.StatusCode)`; `:47` `Assert.Equal(20m, payload.QuantidadeFiltradaLitros)`; `:49` `Assert.Equal(15m, payload.QuantidadeConsumidaLitros)`; `:51-52` itens 10m; `:54-55` Location | ✅ PASS |
| SES-02 WHEN sessão criada THEN débito ml exato, recipientes mantidos, transação única | 10 L → 10000 ml debitado; recipientes = 10; rollback total em falha | `SessaoServiceTests.cs:40-41` - `Assert.Equal(10000, ....VolumeMl)`; `:42` `Assert.Equal(10, ....QuantidadeRecipientes)`; código transacional `Features/Sessoes/SessaoService.cs:43-44,135-136`; atomicidade `SessaoServiceTests.cs:98-99,121-123` | ✅ PASS |
| SES-03 IF estoqueId inexistente THEN 422 sem alterar estoque | `422` Problem Details apontando o item; nada persistido | `CreateSessaoEndpointTests.cs:111-115` - `Assert.Equal(HttpStatusCode.UnprocessableEntity, ...)` + `problem.GetProperty("estoqueId")`; `:116-117` estoque 20000 intacto, 0 sessões; `SessaoServiceTests.cs:96-99` | ✅ PASS |
| SES-04 IF volume > disponível THEN 422 sem alterar estoque | `422` apontando o item; nada persistido | `CreateSessaoEndpointTests.cs:131-135`; `SessaoServiceTests.cs:119-123` - `Assert.Equal(estoqueB.Id, resultado.EstoqueIdRejeitado)` + estoques intactos | ✅ PASS |
| SES-05 IF usada ≠ soma dos itens THEN 400 apontando quantidadeUsadaLitros | `400` com erro em `quantidadeUsadaLitros` | `CreateSessaoEndpointTests.cs:162-164` - `AssertFieldErrorAsync(response, "quantidadeUsadaLitros")` (usada 8 vs soma 10) | ✅ PASS (mutação 3 morta por este teste) |
| SES-06 IF saldo < 0 ou > usada THEN 400 apontando saldoLitros | `400` com erro em `saldoLitros` | `CreateSessaoEndpointTests.cs:176-178` (−1); `:190-192` (11 > 10) - `AssertFieldErrorAsync(response, "saldoLitros")` | ✅ PASS |
| SES-07 WHEN saldo > 0 THEN estoque de saldo criado + estoqueSaldoId no corpo | obs `Saldo {sessao} M {dirigente}`, 5000 ml, 1 pet, mestre = dirigente, local = sessão, id no corpo | `SessaoServiceTests.cs:44-52` - `Assert.Equal("Saldo Sessão 42 M João Pereira", saldo.Observacoes)`, `Assert.Equal(TipoRecipiente.Pet, ...)`, `Assert.Equal(1, saldo.QuantidadeRecipientes)`; `CreateSessaoEndpointTests.cs:60-64` `Assert.NotNull(payload.EstoqueSaldoId)` | ✅ PASS |
| SES-08 WHEN saldo = 0 THEN sem estoque de saldo, estoqueSaldoId null | `estoqueSaldoId` null; contagem de estoques inalterada | `SessaoServiceTests.cs:73-76` - `Assert.Null(resultado.EstoqueSaldoId)` + contagem; `CreateSessaoEndpointTests.cs:93-96` | ✅ PASS |
| SES-09 WHEN estoque totalmente debitado THEN permanece com 0 | `volume_ml = 0` | `SessaoServiceTests.cs:143` - `Assert.Equal(0, ....VolumeMl)`; `CreateSessaoEndpointTests.cs:150` | ✅ PASS |
| SES-10 IF campos obrigatórios ausentes ou acima do limite THEN 400 apontando o campo | `400` por campo: sessão/tipo 100, dirigente/mestre/auxiliar 200 | `CreateSessaoEndpointTests.cs:223-245` (sessão null/""/"  "/101); `:248-259` (data null); `:261-285` (tipoSessao null, dirigente "", mestre "   ", auxiliar 201) | ⚠️ PASS com nota: limite >100 de tipoSessao e >200 de dirigente/mestre não afirmados individualmente (mesmos ramos exercitados por sessao-101 e auxiliar-201; branch própria de tipoSessao em `SessaoEndpoints.cs:170` não exercitada) |
| SES-11 IF copos ausente, negativo ou > 100000 THEN 400 apontando copos | `400` com erro em `copos` | `CreateSessaoEndpointTests.cs:287-301` - cobre −1 e 100001 com `AssertFieldErrorAsync(response, "copos")` | ❌ GAP parcial: condição "ausente" (null) sem asserção; código existe em `SessaoEndpoints.cs:200` (`is null or < 0 or > 100000`) |
| SES-12 IF vegetal ausente/vazio, >50 itens, volume ausente/≤0/>100000/>3 casas THEN 400 apontando vegetal | `400` com erro em `vegetal` | `CreateSessaoEndpointTests.cs:303-325` (vazio, volume 0, sem estoqueId); `:196-207` (4 casas); `:210-221` (duplicidade SES-13) | ❌ GAP parcial: 4 condições sem asserção: array ausente (null), >50 itens, volumeLitros ausente (null), volume > 100000. Código existe em `SessaoEndpoints.cs:206-209` e `:260-262`; "≤ 0" coberto via volume 0 |
| SES-13 IF mesmo estoqueId repetido THEN 400 apontando vegetal | `400` com erro em `vegetal` | `CreateSessaoEndpointTests.cs:216-220` - `AssertFieldErrorAsync(response, "vegetal")` com item duplicado | ✅ PASS |
| SES-14 IF explanacao/leitura > 1000 THEN 400; WHEN ausentes THEN null | `400`; ausente → aceito e persistido null | `CreateSessaoEndpointTests.cs:328-339` (explanacao 1001); `:342-361` branco → null | ⚠️ PASS com nota: leituraDocumento 1001 não afirmado individualmente (mesmo loop `SessaoEndpoints.cs:188-198`); ausente→null não afirmado explicitamente (só branco→null) |
| SES-15 IF sem bearer token THEN 401 no POST | `401 Unauthorized` | `CreateSessaoEndpointTests.cs:364-374` - `Assert.Equal(HttpStatusCode.Unauthorized, ...)` + problem+json | ✅ PASS |
| SES-16 WHEN criada THEN registrado_por = usuário do token, criado_em UTC µs | `registrado_por` = sub do JWT; ticks % 10 == 0 | `CreateSessaoEndpointTests.cs:70` - `Assert.Equal(userId, sessao.RegistradoPor)`; `SessaoServiceTests.cs:37,38` - `Assert.Equal(0, ...Ticks % TimeSpan.TicksPerMicrosecond)`; UTC por código `SessaoService.cs:70` (`GetUtcNow`) | ✅ PASS (UTC por evidência de código) |
| SES-17 WHEN GET id existente THEN 200 com mesma representação do POST | `200` com corpo idêntico em litros | `GetSessaoEndpointTests.cs:26-45` - campo a campo, incluindo `Assert.Equal(criada.CriadoEm, payload.CriadoEm)` (L-001 respeitada) e vegetal 10m | ✅ PASS |
| SES-18 IF id não GUID THEN 400; IF inexistente THEN 404 Problem Details | `400` ValidationProblem; `404` | `GetSessaoEndpointTests.cs:49-61` (not-a-guid → 400 com "id"); `:64-76` (404 + "Not Found") | ✅ PASS |
| SES-19 IF sem bearer token THEN 401 no GET | `401` | `GetSessaoEndpointTests.cs:79-87` - `Assert.Equal(HttpStatusCode.Unauthorized, ...)` | ✅ PASS |

**Status**: ❌ Gaps present (SES-11 e SES-12 com condições enumeradas sem asserção; detalhe em Fix Plans)

---

## Discrimination Sensor

Baseline `git status --porcelain`: vazio. Scratch: `git worktree add /tmp/opencode/verifier-scratch3 HEAD`; comando por mutação: `dotnet test tests/EstoqueVegetal.Api.Tests --filter "FullyQualifiedName~Sessoes"` (39 casos). Isolamento pós-limpeza: porcelain idêntico ao baseline.

| Mutation | File:line | Description | Killed? |
| -------- | --------- | ----------- | ------- |
| 1 | `Features/Sessoes/SessaoService.cs:62` | `>` → `>=` na checagem de disponibilidade (débito igual ao disponível passaria a falhar) | ✅ Killed (2 falhas) |
| 2 | `Features/Sessoes/SessaoService.cs:132` | Removida atribuição `sessao.EstoqueSaldoId = estoqueSaldo.Id` | ✅ Killed (2 falhas: service GetById + GET endpoint) |
| 3 | `Features/Sessoes/SessaoEndpoints.cs:240` | Removida checagem de fechamento `QuantidadeUsadaLitros != Sum` (`else if (false && ...)`) | ✅ Killed (1 falha: divergência 8 vs 10 deixaria de dar 400) |
| 4 | `Features/Sessoes/SessaoService.cs:93` | Cálculo embaçado: `QuantidadeUsadaMl - SaldoMl` → `QuantidadeUsadaMl` | ✅ Killed (3 falhas) |
| 5 | `Features/Sessoes/SessaoService.cs:116` | `SaldoMl > 0` → `>= 0` (saldo zero criaria estoque de saldo) | ✅ Killed (2 falhas) |
| 6 | `Features/Sessoes/SessaoService.cs:49` | Removido `FOR UPDATE` do SQL de bloqueio | ❌ Survived (39/39 passaram) |

**Sensor depth**: P0/data-integrity (feature manipula saldo de estoque): 6 mutações manuais além do mínimo.
**Result**: 5/6 killed, 1 survived → FAIL para o sensor. O sobrevivente confirma empiricamente que o teste `Sequential_debits_beyond_available_fail_on_second` (sequencial) não discrimina a ausência do bloqueio de linha exigido pelo edge case de concorrência da spec.

---

## Interactive UAT Results

Não realizado: feature backend-only, sem UI (checklist §7 permite checagem automatizada).

---

## Code Quality

| Principle | Status |
| --------- | ------ |
| Minimum code | ✅ (serviço 161 linhas, endpoint 299, sem abstrações especulativas) |
| Surgical changes | ✅ (diff 78ad64c..HEAD só adiciona; Program.cs +3 linhas; nada não relacionado tocado) |
| No scope creep | ✅ (sem listagem/estorno/saldo por estoque, respeitando Out of Scope) |
| Matches patterns | ✅ (filtro 413 de 16 KB, ValidationProblem, Results.Created, MapGroup `/api/v1`, WithName e Produces idênticos a `EstoqueLiquidoEndpoints.cs`) |
| Spec-anchored outcome check | ✅ com 2 notas (SES-10, SES-14) e 2 gaps (SES-11, SES-12) |
| Per-layer Coverage Expectation | ⚠️ domínio 1:1 com SES-02..09; rotas cobrem happy + maioria de erro, mas não todos os 400 enumerados |
| Every test maps to a spec requirement | ✅ (39/39 mapeados; nenhum órfão) |
| Documented guidelines followed: `AGENTS.md` | ⚠️ "Cubra cada novo endpoint com testes de integração do contrato HTTP... validação" parcialmente atendido (condições de validação sem caso de teste) |

Lições candidatas respeitadas: L-001 (truncagem µs antes de persistir em `SessaoService.cs:70-73`; asserção de igualdade POST/GET exata em `GetSessaoEndpointTests.cs:45`); L-002 (conversor lowercase existente reutilizado em `Data/AppDbContext.cs:44-49`; o estoque de saldo usa `TipoRecipiente.Pet` em `SessaoService.cs:121`). Nota L-002: o teste lê o enum via conversor `ignoreCase`, portanto não assera a coluna bruta `'pet'` por SQL como a lição recomenda (`SessaoServiceTests.cs:48`).

---

## Edge Cases

- [x] Falha em um item aborta a transação inteira: `SessaoServiceTests.cs:88-100` (outro estoque permanece 20000; 0 sessões)
- [ ] Concorrência no mesmo estoque: **não discriminada**. Teste apenas sequencial (`SessaoServiceTests.cs:146-173`); mutação 6 (remoção do `FOR UPDATE`) sobreviveu. A decisão "sequencial no teste" está registrada em `tasks.md:108`, mas a spec exige bloqueio de linha e a suíte não o protege contra regressão
- [x] volumeLitros > 3 casas → 400 sem arredondar: `CreateSessaoEndpointTests.cs:196-207` (10.0005)
- [ ] Estoque com volume disponível 0: sem teste direto (mesma branch de SES-04 exercitada via 30000 > 5000 e 10000 > 5000; código `SessaoService.cs:62` cobre por construção)
- [ ] Espaços nas bordas: opcionais testados (`CreateSessaoEndpointTests.cs:342-361`, trim + branco→null); campos obrigatórios só por código (`SessaoService.cs:79-84`, validação sobre `.Trim().Length` em `SessaoEndpoints.cs:160-186`)

---

## Gate Check

- **Gate command**: `dotnet build && dotnet format estoqueVegetal.slnx --verify-no-changes && dotnet test tests/EstoqueVegetal.Api.Tests`
- **Result**: 112 passed, 0 failed, 0 skipped (build 0 warnings/0 erros; format limpo)
- **Test count before feature**: 73
- **Test count after feature**: 112
- **Delta**: +39 (7 serviço + 28 POST + 4 GET)
- **Skipped tests**: nenhum
- **Failures**: nenhuma

---

## Fix Plans

### Fix 1: Casos de validação do POST sem asserção (SES-11, SES-12, SES-10, SES-14)

- **Root cause**: as theories de validação em `CreateSessaoEndpointTests.cs` cobriram uma amostra das condições enumeradas na spec, não todas; o done-when de T3 (`tasks.md:133`) cita casos ("vegetal ausente/>50 itens/volume > 100000", "copos 0→ok") sem teste correspondente.
- **Fix task**: estender as theories existentes: `Invalid_copos_returns_400` + `[InlineData]` null (mudar parâmetro para `int?`); novo theory para vegetal: array null, 51 itens, `volumeLitros` null, `volumeLitros` 100001, `volumeLitros` −5; opcionalmente `tipoSessao` 101, `dirigente` 201, `leituraDocumento` 1001 e um caso copos = 0 aceito (201). Where: `tests/EstoqueVegetal.Api.Tests/Sessoes/CreateSessaoEndpointTests.cs`.
- **Verify**: nova contagem de casos; todas as mutações equivalentes nessas condições mortas.
- **Priority**: Major

### Fix 2: Concorrência sem discriminação (mutante 6 sobrevivente, edge case da spec)

- **Root cause**: `Sequential_debits_beyond_available_fail_on_second` executa os dois débitos em série, então o `FOR UPDATE` (`SessaoService.cs:49`) nunca é exercitado sob contenção; removê-lo não quebra nenhum teste.
- **Fix task**: teste concorrente real: duas tasks em paralelo com contexts separados debitando além do disponível do mesmo estoque; assert exatamente um sucesso + um 422 e volume final consistente. Where: `tests/EstoqueVegetal.Api.Tests/Sessoes/SessaoServiceTests.cs`.
- **Verify**: mutação "remover FOR UPDATE" passa a ser morta.
- **Priority**: Major

### Fix 3 (opcional, minor): edge cases de volume 0 e trim de obrigatórios

- **Fix task**: seed de estoque com volume 0 + débito qualquer → 422; POST com campos obrigatórios com espaços nas bordas → 201 persistindo trimmed.
- **Priority**: Minor

---

## Requirement Traceability Update

| Requirement | Previous Status | New Status |
| ----------- | --------------- | ---------- |
| SES-11 | Verified | ❌ Needs Fix (condição "ausente" sem asserção) |
| SES-12 | Verified | ❌ Needs Fix (4 condições sem asserção) |
| SES-01..SES-10, SES-13..SES-19 | Verified | ✅ Verified (mantidos; SES-10 e SES-14 com notas) |

---

## Summary

**Overall**: ❌ Not Ready

**Spec-anchored check**: 19/19 ACs com evidência file:linha para o WHEN/THEN principal; 2 ACs com condições enumeradas sem asserção (SES-11, SES-12); 2 notas de precisão (SES-10, SES-14)
**Sensor**: 5/6 mutações mortas; 1 sobrevivente (remoção de `FOR UPDATE`)
**Gate**: 112 passed, 0 failed

**What works**: contrato 201/GET fiel à spec em litros; débito ml exato transacional com atomicidade verificada; 422 de existência/disponibilidade sem estado parcial; estoque de saldo `Saldo {sessao} M {dirigente}` correto; saldo zero sem estoque; zerado mantido; todas as validações de fechamento, saldo, duplicidade e 4 casas; 401/400/404 de contrato; lições L-001 e L-002 respeitadas; padrões do projeto seguidos sem scope creep.

**Issues found**: cobertura de teste incompleta nas condições de validação enumeradas (Fix 1) e concorrência não discriminada (Fix 2). Nenhum defeito comportamental encontrado nos caminhos testados.

**Next steps**: executar Fix 1 e Fix 2, depois re-verificar (iteração 2 de 3).

**Nota de processo**: distillation de lições (checklist §10) não executado neste ciclo por escopo definido pelo orquestrador (apenas validation.md e spec.md); há sinal registrável (AC parcial + mutante sobrevivente) caso o orquestrador opte por destilar.
