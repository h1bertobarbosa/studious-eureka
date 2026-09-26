# estoque-liquido Validation

**Date**: 2026-09-26 (re-verificação, iteração 2)
**Spec**: `.specs/features/estoque-liquido/spec.md`
**Diff range**: `4d27b69..HEAD` (506402f, 71e8600, 2ec093c, a3e0778, b7f2024, c3539b6 FIX-1, ea30f46 FIX-2)
**Verifier**: independent sub-agent (author ≠ verifier); read-only over the real tree; mutations only in scratch worktree `/tmp/opencode/verifier-scratch2` (added, tested, removed; porcelain identical to baseline before/after)

---

## Validation Verdict

**Result**: PASS ✅ — 14/14 ACs verified with evidence; 4/4 edge cases handled; gate determinístico (build ✅, format ✅, 73/73 testes); sensor 3/3 mutações mortas. Os dois gaps da iteração 1 foram corrigidos e re-verificados com evidência.

### Histórico da re-verificação

| Iteração | Veredito | Gaps |
| -------- | -------- | ---- |
| 1 (verificação inicial) | FAIL ❌ | [Major] EST-12: flap por ticks (100 ns) vs `timestamptz` (µs) — `Existing_id_returns_200...` falhava em ~87% das execuções; [Minor] coluna bruta `tipo_recipiente` persistia `Pet` (PascalCase), violando edge case de normalização e done-when de T1 |
| 2 (esta) | PASS ✅ | nenhum |

**Confirmação dos fixes por leitura do diff + árvore real:**

- **FIX-1 (c3539b6, EST-12)**: `Features/Estoque/EstoqueLiquidoService.cs:18` captura `GetUtcNow()` e `:29-31` constrói `CriadoEm` truncado para µs (`criadoEm.Ticks - criadoEm.Ticks % TimeSpan.TicksPerMicrosecond`). Teste unitário novo `EstoqueLiquidoServiceTests.cs:131-150` (`Create_truncates_creation_time_to_microsecond_precision`) com asserções `:148` - `Assert.Equal(0, estoque.CriadoEm.Ticks % TimeSpan.TicksPerMicrosecond)` e `:149` - `Assert.Equal(agora.AddTicks(-7), estoque.CriadoEm)` (1234567 ticks → trunca exatamente 7). Estabilidade comprovada: 4 execuções verdes consecutivas de `Existing_id_returns_200_with_the_same_payload_in_liters` (3 filtradas + 1 no gate full), contra 7/8 falhas antes do fix.
- **FIX-2 (ea30f46, edge case casing)**: `Data/AppDbContext.cs:41-43` substitui `HasConversion<string>()` default por conversor explícito `tipo => tipo.ToString().ToLowerInvariant()` / `valor => Enum.Parse<TipoRecipiente>(valor, ignoreCase: true)`. Asserção de coluna bruta nova em `CreateEstoqueLiquidoEndpointTests.cs:99-101` - `Assert.Equal("pet", await FindTipoRecipienteColumnAsync(factory, payload.Id))`, com helper `:356-363` que lê `SELECT tipo_recipiente` via `SqlQueryRaw` (bypassa a conversão de enum). A mutação do conversor sem lowercase é morta exatamente por essa asserção (ver Sensor, mutação 3).

---

## Task Completion

| Task | Status | Notes |
| ---- | ------ | ----- |
| T1 | ✅ Done | Entity + mapping + migration; `tipo_recipiente` agora persiste `pet`/`vidro` minúsculo (FIX-2), evidenciado por leitura de coluna bruta |
| T2 | ✅ Done | 10 unit tests pass (9 originais + `Create_truncates_creation_time_to_microsecond_precision` do FIX-1); conversão L→ml verificada incl. 20→20000, 20.5→20500 |
| T3 | ✅ Done | 27 integration cases pass (tasks.md documenta "22 casos" na entrega, 27 real — mais cobertura que o documentado) |
| T4 | ✅ Done | 4 integration cases pass de forma determinística; o flap do EST-12 foi eliminado pelo FIX-1 |

Fix tasks do Verifier (iteração 1): FIX-1 ✅ Done, FIX-2 ✅ Done (registrados em `tasks.md`).

---

## Spec-Anchored Acceptance Criteria

### P1: Lançar estoque de líquido (POST)

| Criterion (WHEN X THEN Y) | Spec-defined outcome | `file:line` + assertion expression | Result |
| ------------------------- | -------------------- | ----------------------- | ------ |
| EST-01: WHEN POST com pet/10/20/mestre/local THEN 201 + Location + corpo | `201 Created`; `Location` = `/api/v1/estoques-liquidos/{id}`; corpo com id, tipoRecipiente, quantidadeRecipientes, volumeLitros=20, mestrePreparo, localPreparo, observacoes, criadoEm | `tests/EstoqueVegetal.Api.Tests/Estoque/CreateEstoqueLiquidoEndpointTests.cs:43` - `Assert.Equal(HttpStatusCode.Created, response.StatusCode)`; `:55-59` - `Assert.Equal($"{Rota}/{payload.Id}", response.Headers.Location.AbsolutePath, ignoreCase: true)`; `:46-53` - `Assert.Equal(volumeLitros, payload.VolumeLitros)` + demais campos | ✅ PASS |
| EST-02: WHEN criado THEN persistir inteiro em ml na coluna `volume_ml` (20 L → 20000), nunca litros | `volume_ml` integer = 20000 (e 20.5 → 20500) | `EstoqueLiquidoServiceTests.cs:33,37` - `Assert.Equal(volumeMlEsperado, estoque.VolumeMl)` / `persistido.VolumeMl` (theory 20→20000, 20.5→20500, 0.25→250, 0.001→1); `CreateEstoqueLiquidoEndpointTests.cs:63` - `Assert.Equal(volumeMlEsperado, persistido.VolumeMl)`; impl `Features/Estoque/EstoqueLiquidoService.cs:24` - `VolumeMl = (int)(volumeLitros * 1000m)`; coluna inteira `Features/Estoque/EstoqueLiquido.cs:17` + `Data/Migrations/20260926165228_AddEstoqueLiquido.cs:21` (`volume_ml` integer) | ✅ PASS |
| EST-03: IF volumeLitros ausente/≤0/>100000/>3 casas THEN 400 apontando volumeLitros | `400 Bad Request` Validation Problem Details com campo `volumeLitros` | `CreateEstoqueLiquidoEndpointTests.cs:127-146` - theory `[null,"0","-1","100001","20.0005"]`; helper `:281-290` - `Assert.Equal(HttpStatusCode.BadRequest, ...)` + `Assert.Contains("volumeLitros", problem.Errors.Keys, ...)`; impl `EstoqueLiquidoEndpoints.cs:143-151` | ✅ PASS |
| EST-04: IF tipoRecipiente ausente/não pet-vidro (case-insensitive) THEN 400 apontando tipoRecipiente | `400` com campo `tipoRecipiente` | `CreateEstoqueLiquidoEndpointTests.cs:148-162` - theory `[null,"lata","garrafa"]` → `AssertFieldErrorAsync(response, "tipoRecipiente")`; aceitação case-insensitive `:73-104` ("PET" → 201, payload `"pet"`); impl `EstoqueLiquidoEndpoints.cs:130-135` | ✅ PASS |
| EST-05: IF quantidadeRecipientes ausente/<1/>10000 THEN 400 apontando quantidadeRecipientes | `400` com campo `quantidadeRecipientes` | `CreateEstoqueLiquidoEndpointTests.cs:164-179` - theory `[null,0,-3,10001]` → `AssertFieldErrorAsync(response, "quantidadeRecipientes")`; impl `EstoqueLiquidoEndpoints.cs:137-141` | ✅ PASS |
| EST-06: IF mestrePreparo/localPreparo ausente/vazio-após-trim/>200 chars THEN 400 apontando o campo | `400` com campo correspondente | `CreateEstoqueLiquidoEndpointTests.cs:181-203` - theory mestre `[null,"","   ",201]`; `:205-227` - theory local `[null,"","   ",201]`; impl `EstoqueLiquidoEndpoints.cs:153-165` (valida `Trim().Length > 200` e `IsNullOrWhiteSpace`) | ✅ PASS |
| EST-07: IF observacoes >1000 chars THEN 400 apontando observacoes | `400` com campo `observacoes` | `CreateEstoqueLiquidoEndpointTests.cs:229-246` - `new string('o', 1001)` → `AssertFieldErrorAsync(response, "observacoes")`; impl `EstoqueLiquidoEndpoints.cs:167-171` | ✅ PASS |
| EST-08: WHEN observacoes ausente/em branco THEN aceitar e armazenar null | `201` e `observacoes` = null (payload e persistido) | `CreateEstoqueLiquidoEndpointTests.cs:106-125` - entrada `"   "`; `:115` - `Assert.Equal(HttpStatusCode.Created, ...)`; `:118` - `Assert.Null(payload.Observacoes)`; `:122` - `Assert.Null(persistido.Observacoes)`; caso ausente `:52`; unit `EstoqueLiquidoServiceTests.cs:41-58` (`:57` - `Assert.Null(estoque.Observacoes)`); impl `EstoqueLiquidoService.cs:27` | ✅ PASS |
| EST-09: IF sem bearer token válido THEN 401 | `401 Unauthorized` | `CreateEstoqueLiquidoEndpointTests.cs:248-260` - `:258` `Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode)` + `:259` `application/problem+json`; impl `EstoqueLiquidoEndpoints.cs:23` - `.RequireAuthorization()` | ✅ PASS |
| EST-10: WHEN criado THEN gravar registrado_por = usuário do token e criado_em UTC | colunas auditadas corretamente | `CreateEstoqueLiquidoEndpointTests.cs:64` - `Assert.Equal(userId, persistido.RegistradoPor)`; unit `EstoqueLiquidoServiceTests.cs:76-77` - `Assert.Equal(registradoPor, estoque.RegistradoPor)` + `Assert.Equal(AgoraUtc, estoque.CriadoEm)` (FixedTimeProvider, offset 0 = UTC); impl `EstoqueLiquidoService.cs:28-31` | ✅ PASS |
| EST-11: IF corpo > 16 KiB THEN 413 | `413 Payload Too Large` | `CreateEstoqueLiquidoEndpointTests.cs:262-279` - observacoes 17 KiB; `:278` - `Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode)`; impl `EstoqueLiquidoEndpoints.cs:24-36` - filtro `ContentLength > MaxRequestBytes` (16*1024) | ✅ PASS |

### P1: Consultar por id (GET)

| Criterion | Spec-defined outcome | `file:line` + assertion | Result |
| --------- | -------------------- | ----------------------- | ------ |
| EST-12: WHEN GET id existente THEN 200 com a mesma representação do POST, volumeLitros derivado de volume_ml (20000→20) | `200 OK`; payload idêntico ao do POST; `volumeLitros` = 20 | `GetEstoqueLiquidoEndpointTests.cs:28-41` - `:30` `Assert.Equal(HttpStatusCode.OK, ...)`; `:36` `Assert.Equal(20m, payload.VolumeLitros)`; `:33-39` demais campos; `:40` `Assert.Equal(criado.CriadoEm, payload.CriadoEm)` — **agora determinístico**: FIX-1 trunca `CriadoEm` para µs (`EstoqueLiquidoService.cs:18,29-31`), alinhando a representação do POST à precisão do `timestamptz`; unit `EstoqueLiquidoServiceTests.cs:131-150` afirma a truncagem; 4 execuções consecutivas verdes (3 filtradas + gate full) | ✅ PASS |
| EST-13: IF id não-GUID THEN 400 Validation Problem Details; IF inexistente THEN 404 Problem Details | `400` com campo `id`; `404` problem+json | `GetEstoqueLiquidoEndpointTests.cs:43-56` - `:51` `Assert.Equal(HttpStatusCode.BadRequest, ...)`; `:55` `Assert.Contains("id", problem.Errors.Keys, ...)`; `:58-71` - `:66` `Assert.Equal(HttpStatusCode.NotFound, ...)`; `:70` `Assert.Equal("Not Found", problem.Title)`; impl `EstoqueLiquidoEndpoints.cs:97-103` / `:107-112` | ✅ PASS |
| EST-14: IF sem token THEN 401 | `401 Unauthorized` | `GetEstoqueLiquidoEndpointTests.cs:73-82` - `:81` `Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode)`; impl `EstoqueLiquidoEndpoints.cs:44` - `.RequireAuthorization()` | ✅ PASS |

**Status**: ✅ All 14 ACs covered (evidence-or-zero satisfeito para todos; nenhum criterion sem citação).

**Spec-precision observations (non-blocking):** a spec não define textos exatos de mensagem de erro — os testes afirmam a chave do campo em `Errors.Keys`, o que satisfaz "apontando o campo"; `Location` é afirmado por `AbsolutePath` (agnóstico de host), satisfazendo "apontando para `/api/v1/estoques-liquidos/{id}`". O filtro de 413 inspeciona apenas `Content-Length` (corpos chunked não detectados) — idêntico ao padrão do login, e a spec assume "limite igual ao login" (tabela de Assumptions), portanto consistente; apenas observação.

---

## Edge Cases

- [x] `volumeLitros` 20.0005 (4 casas) → `400` sem arredondar: `CreateEstoqueLiquidoEndpointTests.cs:132` (`InlineData("20.0005")`) + `:145` assert de campo; impl `EstoqueLiquidoEndpoints.cs:147` (`volumeLitros != decimal.Round(volumeLitros.Value, 3)`)
- [x] `PET`/`Vidro` aceitos e **normalizados para minúsculas antes de persistir**: `CreateEstoqueLiquidoEndpointTests.cs:81` entrada `"PET"` → `:91` payload `"pet"` → `:99-101` **coluna bruta** `Assert.Equal("pet", await FindTipoRecipienteColumnAsync(...))` via `SqlQueryRaw` (`:356-363`); impl `Data/AppDbContext.cs:41-43` (`ToString().ToLowerInvariant()` + parse case-insensitive). Gap da iteração 1 resolvido com asserção no nível do armazenamento; done-when de T1 atendido
- [x] Textos com espaços nas bordas → trim antes de validar e persistir: validação com trim (`EstoqueLiquidoEndpoints.cs:153-154,160-161`); persistência trim afirmada em `CreateEstoqueLiquidoEndpointTests.cs:84-86 → 92-94` e `EstoqueLiquidoServiceTests.cs:50-51 → 55-56`; serviço faz `Trim()` (`EstoqueLiquidoService.cs:25-26`)
- [x] Migração em banco existente cria `estoques_liquidos` sem afetar `users`: `Data/Migrations/20260926165228_AddEstoqueLiquido.cs:12-32` contém apenas `CreateTable("estoques_liquidos")` (+ `Down` com `DropTable` `:35-39`); nenhum op em `users`; testes de integração aplicam `MigrateAsync` (`CreateEstoqueLiquidoEndpointTests.cs:299-309`) e o login/users continua funcional (`:311-325`)

---

## Discrimination Sensor

| Mutation | File:line | Description | Killed? |
| -------- | --------- | ----------- | ------- |
| 1 | `Features/Estoque/EstoqueLiquidoService.cs:24` | `VolumeMl = (int)(volumeLitros * 1000m)` → `(int)volumeLitros` (remove conversão L→ml) | ✅ Killed — 8 falhas: `EstoqueLiquidoServiceTests.Create_persists_volume_as_integer_milliliters` (4 casos), `GetById_returns_the_created_entry`, `GetEstoqueLiquidoEndpointTests.Existing_id_returns_200...`, `CreateEstoqueLiquidoEndpointTests.Valid_entry_returns_201...` (2 casos) |
| 2 | `Features/Estoque/EstoqueLiquidoEndpoints.cs:147` | Neutralizada a checagem `volumeLitros != decimal.Round(volumeLitros.Value, 3)` (`false && ...`) | ✅ Killed — killer exato: `Invalid_volume_liters_returns_validation_problem(volumeLitros: "20.0005")` (1 falha) |
| 3 | `Data/AppDbContext.cs:42` | Conversor sem lowercase: `tipo => tipo.ToString()` (volta ao PascalCase `Pet` na coluna) | ✅ Killed — killer exato: `CreateEstoqueLiquidoEndpointTests.Container_type_is_case_insensitive_and_texts_are_trimmed` (1 falha), morto pela asserção de coluna bruta `:99-101` adicionada no FIX-2 — antes do fix esta mutação sobreviveria (superfície HTTP já era lowercase) |

- Comando por mutação: `dotnet test tests/EstoqueVegetal.Api.Tests --filter "FullyQualifiedName~Estoque"` no worktree scratch (73 casos; o filtro casa a suíte inteira pois o namespace contém "Estoque")
- **Sensor depth**: lightweight (3 mutações comportamentais no código de maior risco, incluindo a sugerida para validar a nova asserção de coluna bruta)
- **Outcome**: 3/3 mutations killed, 0 survived — testes discriminantes para conversão de volume, precisão decimal e casing persistido

**Isolation**: baseline `git status --porcelain` capturado antes (` M .specs/features/estoque-liquido/spec.md`, `?? .specs/features/estoque-liquido/validation.md` — estado pré-existente do próprio fluxo de validação); `git worktree add /tmp/opencode/verifier-scratch2 HEAD` → mutações → testes → `git worktree remove --force`; `git status --porcelain` re-executado e **idêntico ao baseline** (diff vazio); `git worktree list` contém apenas o repositório principal. Nota de higiene: persiste worktree órfão de execução anterior do autor (`/tmp/estoque-jwt-sensor.TvbTOv`, em 4d27b69) — fora do repo, sem efeito sobre a árvore real.

---

## Interactive UAT Results

Não realizada — feature backend-only (API HTTP sem UI); validação automatizada de contrato é suficiente (validate.md §7).

---

## Code Quality

| Check | Status |
| ----- | ------ |
| No features beyond what was asked | ✅ apenas POST + GET; sem listagem/edição/remoção (respeita Out of Scope) |
| No abstractions for single-use code | ✅ service + DTOs; sem abstrações extras |
| No unnecessary "flexibility" | ✅ |
| Only touched files required for task | ✅ diff 4d27b69..HEAD limitado aos arquivos da feature (+ spec/tasks); fixes tocaram apenas service/tests/AppDbContext |
| Didn't "improve" unrelated code | ✅ |
| Matches existing patterns/style | ✅ espelha `Features/Auth/AuthEndpoints.cs` (validação manual por campo, filtro 413 por Content-Length, MapGroup versionado, Produces*); `Program.cs` mudou 3 linhas; FIX-1 usa truncagem aritmética de ticks (sem novas dependências); FIX-2 segue padrão EF `HasConversion` com value provider/consumer |
| Would senior engineer approve? | ✅ sim — gate determinístico, precisão de timestamp alinhada ao storage, casing persistido conforme spec |
| Tests map to ACs and are non-shallow (spot-check) | ✅ ex.: EST-02 valida round-trip no banco com 4 valores; edge case 2 valida a coluna bruta no PostgreSQL (não o objeto reidratado) |
| Spec-anchored outcome check | ✅ todas as asserções alvejam o resultado definido na spec (incluindo `Assert.Equal(criado.CriadoEm, payload.CriadoEm)` do EST-12, agora determinístico) |
| Per-layer Coverage Expectation | ✅ serviço 1:1 (unit 10: EST-02/08/10 + GetById + truncagem µs); rotas: happy + todos os erros listados + 401 + 413 (POST) e 200/400/404/401 (GET) |
| Every test maps to a spec requirement — no unclaimed tests | ✅ os 41 casos da feature mapeiam para EST-01..EST-14, edge cases e fixes; nenhum órfão |
| Documented guidelines followed | ✅ `AGENTS.md`: Problem Details (`application/problem+json` afirmado nos testes), 201+Location, rotas `/api/v1` plural com `MapGroup`, validação no limite HTTP, CancellationToken propagado, testes de integração de contrato por endpoint |

---

## Gate Check

- **Gate command** (tasks.md Build): `dotnet build && dotnet format estoqueVegetal.slnx --verify-no-changes && dotnet test tests/EstoqueVegetal.Api.Tests`
  - Nota: `dotnet format` SEM o argumento `.slnx` falha (há `.slnx` e `.csproj` na raiz) — executado com o argumento, conforme o gate do tasks.md
- **Build**: ✅ `Build succeeded. 0 Warning(s) 0 Error(s)`
- **Format**: ✅ exit 0
- **Tests**: ✅ 73 passed / 0 failed / 0 skipped — determinístico (o flap anterior foi eliminado)
  - Estabilidade EST-12: `dotnet test tests/EstoqueVegetal.Api.Tests --filter "FullyQualifiedName~GetEstoqueLiquidoEndpointTests"` executado 3× após o gate → 4/4 verdes em todas (12 execuções do caso crítico nesta re-verificação, 0 falhas; iteração 1: ~87% de falha)
- **Test count before feature**: 32 (medido com `--list-tests` no commit-base 4d27b69, iteração 1)
- **Test count after feature**: 73 (medido: 10 unit `EstoqueLiquidoServiceTests` + 27 `CreateEstoqueLiquidoEndpointTests` + 4 `GetEstoqueLiquidoEndpointTests` = 41 da feature; 32 pré-existentes)
- **Delta**: +41 (40 da entrega inicial + 1 do FIX-1 `Create_truncates_creation_time_to_microsecond_precision`; FIX-2 adicionou asserções sem novo caso)
- **Skipped**: 0
- **Test integrity**: nenhum teste removido; FIX-1 alterou `FixedTimeProvider` para aceitar instante parametrizado (refactor interno do teste, sem enfraquecer asserções — pelo contrário, `Create_records_registrado_por_and_utc_creation_time` continua afirmando `AgoraUtc` exato); nenhuma asserção pré-existente enfraquecida

---

## Requirement Traceability Update

| Requirement | Previous Status | New Status |
| ----------- | --------------- | ---------- |
| EST-02 | Verified | ✅ Verified (mantido) |
| EST-12 | Needs Fix | ✅ Verified (FIX-1 confirmado) |

(Atualizado em `spec.md`; EST-01..EST-11, EST-13, EST-14 permanecem Verified e foram re-verificados com evidência acima.)

---

## Summary

**Overall**: ✅ Ready

**Spec-anchored check**: 14/14 ACs matched spec outcome; 0 spec-precision gaps bloqueantes (2 observações não-bloqueantes registradas)
**Sensor**: 3/3 mutations killed (incluindo mutação do conversor lowercase, morta pela nova asserção de coluna bruta)
**Gate**: build ✅, format ✅, 73/73 testes verdes determinísticos

**What works**: contrato POST completo (201/Location/corpo em litros, 400 por campo, 401, 413, auditoria, trim, blank→null, case-insensitive na superfície HTTP), contrato GET (200/400/404/401) com representação idêntica ao POST em precisão de µs, persistência `volume_ml` inteira, `tipo_recipiente` minúsculo no armazenamento (coluna bruta verificada), migração isolada, 41 testes mapeados aos ACs, mutantes mortos.

**Issues found**: nenhum. Gaps da iteração 1 (EST-12 Major; casing Minor) corrigidos em c3539b6 e ea30f46 e re-verificados com evidência.

**Next steps**: nenhum — feature pronta. Nada foi commitado pelo Verifier (estado do porcelain preservado).
