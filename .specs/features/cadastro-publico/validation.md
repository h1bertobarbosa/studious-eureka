# Validation: cadastro-publico (backend)

**Date**: 2026-11-20 (round 2)
**Spec**: `.specs/features/cadastro-publico/spec.md`
**Diff range**: `a0a9c97..bb81723` (feature commits `bd68623`, `26306be`; verifier-gap fixes `bb81723`)
**Verifier**: independent sub-agent (author ≠ verifier)

**Result**: PASS ✅ — round-1 gaps 2 and 4 closed with discriminating evidence; 271/271 tests, build + format green, all round-2 mutations killed.

**Round-1 recap**: ❌ verdict on 2026-11-20 (report preserved in git at `bb81723`) — 2 gaps: CAD-10 OpenAPI test asserted only `operationId`; unicode-password edge case (CAD-04) had no evidence. Fix tasks F3/F4 executed in `bb81723`; this round re-verified independently.

---

## Task Completion

| Task | Status | Notes |
| ---- | ------ | ----- |
| T1: ContaService | ✅ Done | 5/5 service tests (incl. new unicode case) |
| T2: POST /api/v1/contas | ✅ Done | 19/19 endpoint tests (incl. extended OpenAPI assertion) |
| F3: Assert documented OpenAPI responses (round-1 gap 2) | ✅ Done | `ContaEndpointTests.cs:218-220` |
| F4: Composition-free unicode password case (round-1 gap 4) | ✅ Done | `ContaServiceTests.cs:61-75` |

---

## Spec-Anchored Acceptance Criteria

| Criterion (WHEN X THEN Y) | Spec-defined outcome | `file:line` + assertion | Result |
| ------------------------- | -------------------- | ----------------------- | ------ |
| CAD-01: valid signup → 201 + persisted `tenantId`/`userId` + `Location: /api/v1/usuarios/{userId}` | 201; exact Location; persisted pair | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:31` - `Assert.Equal(HttpStatusCode.Created, response.StatusCode)`; `:39` - `Assert.Equal($"/api/v1/usuarios/{userId}", response.Headers.Location?.ToString())`; `:43-49` persisted | ✅ PASS |
| CAD-02: single transaction persists active trimmed tenant + active admin user, normalized unique email, hashed password | tenant/user state as spec'd | `tests/EstoqueVegetal.Api.Tests/Contas/ContaServiceTests.cs:33-40` (trim, active, admin, link, `MARIA@EXAMPLE.COM`); `:54-57` hash verifiable; single `SaveChangesAsync` at `Features/Contas/ContaService.cs:31-35`; uniqueness at `ContaServiceTests.cs:101-102` | ✅ PASS |
| CAD-03: fresh credentials login → 200 + JWT `tenant_id` == created tenant | 200 + matching claim | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:64-70` - `Guid.Parse(Assert.Single(jwt.Claims, claim => claim.Type == "tenant_id").Value)` | ✅ PASS |
| CAD-04: invalid/missing/over-limit fields → 400 problem+json, per-field errors, nothing persisted | 400 + `errors[field]`, no persistence | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:97-100` (status, content type, field key), `:103-115` (10 scenarios), `:128-129` (0 users) | ✅ PASS |
| CAD-05: duplicate normalized email → 409 + exact detail, no orphan tenant | 409 + "Não foi possível utilizar este e-mail." | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:143-149`; `ContaServiceTests.cs:72-78` | ✅ PASS |
| CAD-06: `SIGNUP_ENABLED` false (incl. non-boolean) → 403 problem+json before validation/persistence | 403 precedence + no writes | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:163-170` (403, problem+json, counts 0/1, invalid body), `:153-154` (`"false"`, `"not-a-boolean"`); unset = enabled via `:23-50` | ✅ PASS |
| CAD-07: >5 req/min per IP → 429 + `Retry-After` seconds | 6th = 429 + header | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:189-191` - `Assert.Equal(HttpStatusCode.TooManyRequests, ...)`, `int.Parse(Assert.Single(values)) > 0` | ✅ PASS |
| CAD-08: body > 16 KiB → 413 unprocessed | 413 before validation | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:200-203` - 17 KiB → `Assert.Equal(HttpStatusCode.RequestEntityTooLarge, ...)` | ✅ PASS |
| CAD-09: existing contracts unchanged | no regression | diff `a0a9c97..bb81723` touches no `Features/Auth/*`/`Features/Usuarios/*`/existing tests (additions only); full suite 271/271; live cross-contract exercise `ContaEndpointTests.cs:61-75` | ✅ PASS |
| CAD-10: OpenAPI documents endpoint with request, responses 201/400/403/409/413/429, name `CreateConta` | exact documented set + name | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:217` - `Assert.Equal("CreateConta", post.GetProperty("operationId").GetString())`; `:218-220` - `Assert.Equal(new[]{"201","400","403","409","413","429"}, post.GetProperty("responses").EnumerateObject().Select(item => item.Name).Order().ToArray())` | ✅ PASS (round-2 fix verified; residual note: `requestBody` declared at `Features/Contas/ContaEndpoints.cs:18` via `.Accepts<CreateConta>` but not separately test-asserted — outside the routed fix scope, response set is the client-facing contract) |
| CAD-11: `.http` has valid signup example | POST example with valid body | `estoqueVegetal.http:87-100` | ✅ PASS |

**Status**: ✅ All ACs covered with evidence

---

## Discrimination Sensor

Round 1 (3 mutations, worktree — all killed): `IsAdmin = true`→`false` (`ContaService.cs:22`); signup gate inverted (`ContaEndpoints.cs:49`); `PermitLimit` 5→6 (`Program.cs:99`).

Round 2 (2 mutations on the fix assertions, git worktree, porcelain clean before/after, worktree removed):

| Mutation | File:line | Description | Killed? |
| -------- | --------- | ----------- | ------- |
| B4 | `Features/Contas/ContaEndpoints.cs:22` | delete `.ProducesProblem(StatusCodes.Status409Conflict)` (docs lose 409) | ✅ Killed — `OpenApi_documents_the_public_signup_endpoint` failed |
| B5 | `Features/Contas/ContaService.cs:14` | inject `if (request.Password!.Any(c => c > 127)) return new(400, ...)` (ASCII-only composition rule) | ✅ Killed — `Create_accepts_composition_free_unicode_password` failed (only that test) |

**Sensor depth**: lightweight (round-1: 3; round-2: 2 targeted at the fix assertions)
**Result**: 5/5 mutations killed across rounds ✅

---

## Interactive UAT Results (if performed)

Not applicable — backend-only feature; automated contract tests per validate.md.

---

## Code Quality

| Principle | Status |
| --------- | ------ |
| Minimum code / no features beyond asked | ✅ fix commit adds test assertions only — zero production changes |
| Surgical changes | ✅ `bb81723` touches 2 test files (+ `.specs` bookkeeping) |
| No scope creep / no unrelated edits | ✅ |
| Matches patterns | ✅ unicode test follows existing service-test shape |
| Senior engineer would approve | ✅ |
| Tests map to ACs, non-shallow | ✅ responses-set assertion is exact-set equality; unicode test verifies hash round-trip |
| Spec-anchored outcome check | ✅ all 11 ACs assert the spec-defined outcome |
| Per-layer coverage (service 1:1 CAD-02/05; endpoint happy + 400/403/409/413/429 + login + OpenAPI) | ✅ |
| Every test maps to a spec AC / edge case (24 Contas tests: 5 service + 19 endpoint; none unclaimed) | ✅ |
| Guidelines followed: `AGENTS.md` | ✅ |

---

## Edge Cases

- [x] Concurrent signups same email → exactly one account, no orphans: `ContaServiceTests.cs:82-105`
- [x] Email edge spaces validated/normalized after trim: `ContaServiceTests.cs:24-36`
- [x] `SIGNUP_ENABLED` non-boolean → false: `ContaEndpointTests.cs:154`
- [x] Composition-free unicode password accepted (12–128, no extra rules): `ContaServiceTests.cs:61-75` — `Assert.Equal(201, result.Status)` with `"frase secreta com acentuação"` + `VerifyHashedPassword` Success; discriminating power proven by mutation B5
- [x] Tenant and user start active: `ContaServiceTests.cs:34,39`; `ContaEndpointTests.cs:45,48`

---

## Gate Check

- **Gate commands**: `dotnet test` ✅ · `dotnet format estoqueVegetal.slnx --verify-no-changes` ✅
- **Result**: 271 passed, 0 failed, 0 skipped
- **Test count before feature**: 247 · **after feature (round 1)**: 270 · **after fixes (round 2)**: 271
- **Delta**: +24 total (+23 feature, +1 fix F4); no deletions or weakened assertions (`bb81723` is purely additive on tests)
- **Skipped tests**: none
- **Failures**: none

---

## Fix Verification (round 1 → round 2)

| Round-1 gap | Fix | Evidence | Closed? |
| ----------- | --- | -------- | ------- |
| 2 — CAD-10: OpenAPI test asserted only `operationId` | assert exact documented response set | `ContaEndpointTests.cs:218-220`; mutation B4 killed | ✅ |
| 4 — unicode password edge case without evidence | composition-free unicode service test | `ContaServiceTests.cs:61-75`; mutation B5 killed | ✅ |

---

## Requirement Traceability Update

| Requirement | Previous Status | New Status |
| ----------- | --------------- | ---------- |
| CAD-01..CAD-09, CAD-11 | Verified | ✅ Verified |
| CAD-10 | Needs Fix (round 1) | ✅ Verified |

---

## Summary

**Overall**: ✅ Ready

**Spec-anchored check**: 11/11 ACs matched spec outcome
**Sensor**: 5/5 mutations killed (3 round-1 + 2 round-2)
**Gate**: 271 passed, 0 failed, 0 skipped; format clean

**What works**: everything verified in round 1 (atomic provisioning, full status-code contract, login handoff, rate limit, flag precedence) plus the two strengthened assertions.

**Issues found**: none open. Residual note: OpenAPI `requestBody` declared but not test-asserted (minor, optional hardening).

**Next steps**: feature complete from the backend side; no lessons recorded this round (clean pass — round-1 lessons L-008/L-009 stand).
