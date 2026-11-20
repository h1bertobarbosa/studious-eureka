# Validation: cadastro-publico (backend)

**Date**: 2026-11-20
**Spec**: `.specs/features/cadastro-publico/spec.md`
**Diff range**: `a0a9c97..26306be` (commits `bd68623`, `26306be`)
**Verifier**: independent sub-agent (author ≠ verifier)

**Result**: FAIL ❌ — 2 ranked gaps (CAD-10 partial evidence; unicode-password edge case without evidence). All P1 behavior verified, 3/3 mutants killed, all gates green.

---

## Task Completion

| Task | Status | Notes |
| ---- | ------ | ----- |
| T1: ContaService | ✅ Done | 4/4 service tests; atomicity, hash, concurrency verified in PostgreSQL |
| T2: POST /api/v1/contas | ✅ Done | 19 endpoint tests; wiring, OpenAPI name, `.http`, `.env.example` present |

---

## Spec-Anchored Acceptance Criteria

| Criterion (WHEN X THEN Y) | Spec-defined outcome | `file:line` + assertion | Result |
| ------------------------- | -------------------- | ----------------------- | ------ |
| CAD-01: WHEN valid signup THEN 201 with `tenantId`/`userId` persisted and `Location: /api/v1/usuarios/{userId}` | 201 Created; body has both ids persisted; exact Location | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:31` - `Assert.Equal(HttpStatusCode.Created, response.StatusCode)`; `:39` - `Assert.Equal($"/api/v1/usuarios/{userId}", response.Headers.Location?.ToString())`; `:35-38` body fields; `:43-49` persisted tenant/user | ✅ PASS |
| CAD-02: WHEN signup succeeds THEN single transaction persists active tenant (trimmed name 1–200) + active user `IsAdmin=true`, normalized unique email, hashed password, same tenant | Tenant active/trimmed; user active/admin, `NormalizedEmail`, hash, linked | `tests/EstoqueVegetal.Api.Tests/Contas/ContaServiceTests.cs:33-40` - `Assert.Equal("Núcleo Verde", tenant.Name)`, `Assert.True(tenant.IsActive)`, `Assert.Equal("MARIA@EXAMPLE.COM", user.NormalizedEmail)`, `Assert.True(user.IsAdmin)`, `Assert.True(user.IsActive)`, `Assert.Equal(tenant.Id, user.TenantId)`; hash at `ContaServiceTests.cs:54-57` - `VerifyHashedPassword(..., Senha)` = Success; single `SaveChangesAsync` at `Features/Contas/ContaService.cs:30-34`; uniqueness via `ContaServiceTests.cs:101-102` | ✅ PASS |
| CAD-03: WHEN fresh credentials login THEN 200 with JWT `tenant_id` == created tenant | 200 + matching `tenant_id` claim | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:64` - `Assert.Equal(HttpStatusCode.OK, login.StatusCode)`; `:68-70` - `Guid.Parse(Assert.Single(jwt.Claims, claim => claim.Type == "tenant_id").Value)` equals created `tenantId` | ✅ PASS |
| CAD-04: IF field missing/empty/over-limit/invalid THEN 400 problem+json with per-field errors, nothing persisted | 400 + `application/problem+json` + `errors[field]`, no persistence | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:97-100` - status, content type, `problem.GetProperty("errors").TryGetProperty(expectedField, out _)`; 10 scenarios at `:103-115`; no persistence at `:128-129` - users count 0 | ✅ PASS (note: null-email and null-password permutations delegate to the same `IsNullOrWhiteSpace` branch covered by missing/blank organization and name; not separately enumerated) |
| CAD-05: IF normalized email exists THEN 409 detail "Não foi possível utilizar este e-mail.", no orphan tenant | 409 + exact detail + tenant count unchanged | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:143-149` - `Assert.Equal(HttpStatusCode.Conflict, ...)`, `Assert.Equal("Não foi possível utilizar este e-mail.", problem.GetProperty("detail").GetString())`, counts 1 user/2 tenants; service-level `ContaServiceTests.cs:72-78` | ✅ PASS |
| CAD-06: IF `SIGNUP_ENABLED` resolves false THEN 403 problem+json before validating/persisting | 403 for any request, body not validated, nothing persisted | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:163-170` - `Assert.Equal(HttpStatusCode.Forbidden, ...)`, problem+json, detail, counts 0/1; invalid body `(null, null, "invalid", null)` proves order at `:160-161`; `"false"` and `"not-a-boolean"` at `:153-154`; unset = enabled evidenced by `:23-50` (no flag set → 201) | ✅ PASS |
| CAD-07: WHEN same IP exceeds 5/min THEN 429 with `Retry-After` seconds | 6th request 429 + numeric `Retry-After` | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:189-191` - `Assert.Equal(HttpStatusCode.TooManyRequests, ...)`, `int.Parse(Assert.Single(values)) > 0`; first 5 each 201 at `:181-184` | ✅ PASS |
| CAD-08: IF body > 16 KiB THEN 413 without processing | 413 before body handling | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:200-203` - 17 KiB payload → `Assert.Equal(HttpStatusCode.RequestEntityTooLarge, response.StatusCode)` (a 400 would result if the filter did not preempt validation) | ✅ PASS |
| CAD-09: Existing contracts unchanged (login, `/auth/me`, `/api/v1/usuarios`) | No regression in existing suites/contracts | Diff surface `a0a9c97..26306be` touches no `Features/Auth/*`, `Features/Usuarios/*` or existing test files (only additive registrations in `Program.cs:35,93-102,135`); full suite 270/270 green; cross-contract exercise at `ContaEndpointTests.cs:61-75` (login + `/auth/me` still behave) | ✅ PASS |
| CAD-10: OpenAPI documents POST `/api/v1/contas` with request, responses 201/400/403/409/413/429, name `CreateConta` | operationId `CreateConta` AND documented request + all six responses | `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:216-217` - asserts only `Assert.Equal("CreateConta", post.GetProperty("operationId").GetString())`; the request/responses are declared in code (`Features/Contas/ContaEndpoints.cs:18-24`) but **no test asserts the documented response statuses** | ❌ GAP (partial) |
| CAD-11: `.http` contains valid signup example | POST example with valid body | `estoqueVegetal.http:87-100` - `POST {{...}}/api/v1/contas` with `{organizationName, name, email, password}` (19-char password ≥ 12) | ✅ PASS |

**Status**: ❌ Gaps present (CAD-10 partial: name asserted, documented request/responses not asserted)

---

## Discrimination Sensor

| Mutation | File:line | Description | Killed? |
| -------- | --------- | ----------- | ------- |
| B1 | `Features/Contas/ContaService.cs:22` | `IsAdmin = true` → `false` | ✅ Killed (2 tests failed: service + endpoint admin assertions) |
| B2 | `Features/Contas/ContaEndpoints.cs:49` | `if (!SignupEnabled(configuration))` → `if (SignupEnabled(configuration))` (gate inverted) | ✅ Killed (16 tests failed) |
| B3 | `Program.cs:99` | signup policy `PermitLimit = 5` → `6` | ✅ Killed (429 test failed) |

**Sensor depth**: lightweight (3 behavior-level mutations in git worktree `/tmp/opencode/verifier-scratch/ev-worktree`, removed after)
**Result**: 3/3 mutants killed ✅ — isolation verified: `git status --porcelain` empty before and after; worktree removed with `--force`.

---

## Interactive UAT Results (if performed)

Not performed — backend-only feature; automated contract tests are the applicable check per validate.md.

---

## Code Quality

| Principle | Status |
| --------- | ------ |
| Minimum code (no features beyond asked) | ✅ 49-line service, 96-line endpoint, additive `Program.cs` wiring only |
| Surgical changes (only required files) | ✅ Diff = 7 declared files + spec/tasks |
| No scope creep (no unrelated "improvements") | ✅ |
| No abstractions for single-use code | ✅ records are boundary DTOs required by AGENTS.md |
| Matches patterns (`AuthService`/`UsuarioService`/`DbInitializer`, rate limit, problem details, PT-BR messages) | ✅ |
| Senior engineer would approve | ✅ |
| Tests map to ACs, non-shallow (DB-state, JWT-claim, problem-detail assertions) | ✅ |
| Spec-anchored outcome check (asserted values match spec) | ⚠️ CAD-10 partial (see table) |
| Per-layer coverage (service 1:1 CAD-02/05; endpoint happy + 400/403/409/413/429 + login + OpenAPI) | ✅ |
| Every test maps to a spec AC / edge case / done-when (23 new tests, all mapped; none unclaimed) | ✅ |
| Documented guidelines followed: `AGENTS.md` (HTTP contract integration tests, OpenAPI + `.http` sync, Problem Details, named endpoint, validation at boundary, `CancellationToken` propagated) | ✅ |

---

## Edge Cases

- [x] Concurrent signups same email → exactly one wins, 409 to loser, no orphans: `ContaServiceTests.cs:82-105` (`Assert.Contains` 201 + 409, exactly 1 user, exactly 1 non-initial tenant)
- [x] Email with edge spaces validated/normalized after trim: `ContaServiceTests.cs:24-36` (input `"  Maria@Example.com "` → trimmed Email + `MARIA@EXAMPLE.COM`)
- [x] `SIGNUP_ENABLED` non-boolean → treated as false: `ContaEndpointTests.cs:154` (`[InlineData("not-a-boolean")]` → 403)
- [ ] Password 12–128 with any unicode content accepted without composition rules: **no evidence** — every fixture uses ASCII `"Valid-password-123!"` (digits+symbols); no test proves a composition-free/unicode password is accepted (fix task F-B2)
- [x] Tenant and user start active, no post-activation: `ContaServiceTests.cs:34,39`; `ContaEndpointTests.cs:45,48`

---

## Gate Check

- **Gate commands**: `dotnet build` ✅ (0 errors) · `dotnet test` ✅ · `dotnet format estoqueVegetal.slnx --verify-no-changes` ✅
- **Result**: 270 passed, 0 failed, 0 skipped
- **Test count before feature**: 247
- **Test count after feature**: 270
- **Delta**: +23 (4 service + 19 endpoint tests — matches exactly; no deletions or weakened assertions in existing suites per `git diff a0a9c97..26306be -- tests/`)
- **Skipped tests**: none
- **Failures**: none

---

## Fix Plans

### Fix 1 (F-B1): OpenAPI contract test asserts only `operationId` — CAD-10

- **Root cause**: `OpenApi_documents_the_public_signup_endpoint` verifies the endpoint exists and its name, but not the documented request/responses the AC enumerates.
- **Fix task**: Extend `tests/EstoqueVegetal.Api.Tests/Contas/ContaEndpointTests.cs:207-218` to assert `post.responses` contains statuses 201, 400, 403, 409, 413, 429 (and `requestBody`/`Accepts` present) from `/openapi/v1.json`.
- **Verify**: `dotnet test --filter "FullyQualifiedName~Contas"` green; mutate `Features/Contas/ContaEndpoints.cs:19-24` (remove one `.ProducesProblem`) → test fails.
- **Priority**: Minor (P2 documentation AC; declarations already present in code)

### Fix 2 (F-B2): Unicode/composition-free password acceptance untested — edge case (CAD-04)

- **Root cause**: All fixtures use `"Valid-password-123!"`; nothing proves the API imposes no composition rules on unicode content.
- **Fix task**: Add a case (service or endpoint level) signing up with a ≥12-char composition-free unicode password (e.g. `"frase secreta com acentuação"`) and asserting 201.
- **Verify**: quick gate green; new assertion fails if a composition rule were added to `ContaEndpoints.Validate`.
- **Priority**: Minor

---

## Requirement Traceability Update

| Requirement | Previous Status | New Status |
| ----------- | --------------- | ---------- |
| CAD-01..CAD-09, CAD-11 | Verified | ✅ Verified |
| CAD-10 | Verified | ❌ Needs Fix (Fix F-B1) |

---

## Summary

**Overall**: ❌ Not Ready (2 minor fix tasks; no P1 behavior gap)

**Spec-anchored check**: 10/11 ACs matched spec outcome; 1 partial gap (CAD-10)
**Sensor**: 3/3 mutations killed
**Gate**: 270 passed, 0 failed, 0 skipped; build + format green

**What works**: atomic tenant+admin provisioning (verified in PostgreSQL incl. concurrency), 201/Location contract, post-signup login with `tenant_id`, all 400 permutations + 409 + 403 (flag precedence) + 429/Retry-After + 413, existing suites untouched and green, `.http`/`.env.example` updated.

**Issues found**: CAD-10 OpenAPI test asserts name only → extend to documented responses (F-B1); unicode-password edge case has no evidence (F-B2).

**Next steps**: route F-B1/F-B2 to an implementer, then re-verify (max 3 fix→re-verify iterations).
