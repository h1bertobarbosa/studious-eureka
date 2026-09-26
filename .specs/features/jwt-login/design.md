# Design do login JWT

**Spec:** `.specs/features/jwt-login/spec.md`
**Status:** Draft

## Architecture Overview

A API permanece em Minimal APIs e ganha uma organização por funcionalidade.
EF Core acessa PostgreSQL pelo provider Npgsql. `PasswordHasher<User>` produz e
verifica hashes compatíveis com o ASP.NET Core. Um serviço pequeno emite JWTs,
enquanto o handler JWT Bearer padrão valida tokens no pipeline.

```mermaid
flowchart LR
    C[Cliente] -->|POST login| E[Auth endpoints]
    E --> A[Auth service]
    A -->|consulta normalizada| D[(PostgreSQL 18)]
    A --> P[PasswordHasher]
    A --> J[JWT token service]
    C -->|Bearer token| M[GET auth/me]
    M --> B[JWT Bearer middleware]
    B --> M
    S[Startup] --> G[Migrate and bootstrap]
    G --> D
```

## Code Reuse Analysis

### Existing Components to Leverage

| Componente | Local | Uso |
| ---------- | ----- | --- |
| Minimal API host | `Program.cs` | Configurar DI, middleware e endpoints. |
| OpenAPI nativo | `Program.cs` | Documentar login, bearer e `/me`. |
| Configuração | `appsettings*.json` | Valores não secretos de JWT e banco. |
| HTTP examples | `estoqueVegetal.http` | Exemplos de login e uso do token. |

### Integration Points

| Sistema | Integração |
| ------- | ---------- |
| PostgreSQL | `Npgsql.EntityFrameworkCore.PostgreSQL` via `AppDbContext`. |
| JWT Bearer | `Microsoft.AspNetCore.Authentication.JwtBearer`. |
| Docker | Serviço `db` com `postgres:18-alpine` e health check. |

## Components

### Host composition

- **Purpose:** Registrar configurações, banco, autenticação, rate limiting,
  Problem Details e endpoints.
- **Location:** `Program.cs`.
- **Interfaces:** `public partial class Program` para testes de integração.
- **Dependencies:** Todos os serviços da aplicação.
- **Reuses:** Host Minimal API existente.

### Persistence

- **Purpose:** Mapear usuários, aplicar migrations e fornecer consultas.
- **Location:** `Data/AppDbContext.cs`, `Data/DbInitializer.cs` e
  `Data/Migrations/`.
- **Interfaces:** `DbSet<User> Users`; `InitializeAsync(CancellationToken)`.
- **Dependencies:** EF Core, Npgsql e `PasswordHasher<User>`.
- **Reuses:** Injeção de dependência do ASP.NET Core.

### Authentication feature

- **Purpose:** Validar credenciais, emitir JWT e expor login e identidade.
- **Location:** `Features/Auth/`.
- **Interfaces:**
  - `AuthService.LoginAsync(LoginRequest, CancellationToken)`.
  - `TokenService.Create(User)`.
  - `AuthEndpoints.MapAuthEndpoints(IEndpointRouteBuilder)`.
- **Dependencies:** `AppDbContext`, `IPasswordHasher<User>`, JWT options e clock.
- **Reuses:** Resultados tipados, Problem Details e JWT Bearer do ASP.NET Core.

### Test host

- **Purpose:** Executar o contrato HTTP contra PostgreSQL real e configuração
  JWT isolada.
- **Location:** `tests/EstoqueVegetal.Api.Tests/`.
- **Interfaces:** `WebApplicationFactory<Program>` customizada.
- **Dependencies:** xUnit, `Microsoft.AspNetCore.Mvc.Testing` e Testcontainers.
- **Reuses:** Aplicação e migrations de produção.

## Data Models

### User

```csharp
public sealed class User
{
    public Guid Id { get; set; }
    public required string Email { get; set; }
    public required string NormalizedEmail { get; set; }
    public required string PasswordHash { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}
```

- `Id` é a chave primária gerada pela aplicação.
- `NormalizedEmail` recebe `Trim().ToUpperInvariant()` e possui índice único.
- `Email` preserva a forma de exibição validada.
- `PasswordHash` nunca é serializado ou registrado.

### Login contract

```csharp
public sealed record LoginRequest(string Email, string Password);

public sealed record LoginResponse(
    string AccessToken,
    string TokenType,
    int ExpiresIn);

public sealed record CurrentUserResponse(Guid Id, string Email);
```

### JWT options

```csharp
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";
    public required string Issuer { get; init; }
    public required string Audience { get; init; }
    public required string Key { get; init; }
    public int ExpirationMinutes { get; init; } = 60;
}
```

`Key` vem de `Jwt__Key`; arquivos versionados contêm somente issuer, audience e
duração. A validação de options rejeita chave UTF-8 menor que 32 bytes.

## Request Flows

### Startup

1. Validar opções JWT e connection string.
2. Abrir um escopo de DI.
3. Executar `Database.MigrateAsync`.
4. Se ambas as credenciais de bootstrap existirem, consultar o e-mail
   normalizado e criar o usuário ausente com hash.
5. Tratar violação de unicidade concorrente consultando novamente; propagar
   qualquer outro erro para impedir readiness falsa.
6. Iniciar o listener HTTP.

### Login

1. O rate limiter adquire uma permissão da partição por IP.
2. O endpoint valida JSON, media type, e-mail e senha obrigatória.
3. O serviço normaliza o e-mail e busca o usuário sem rastreamento.
4. O serviço executa uma verificação de hash mesmo quando o usuário não existe,
   usando um hash sentinela para reduzir diferenças óbvias de tempo.
5. Credenciais inválidas produzem o mesmo `401` em Problem Details.
6. Credenciais válidas produzem JWT e resposta com `expiresIn: 3600`.

### Current user

1. JWT Bearer valida assinatura, issuer, audience e lifetime.
2. O endpoint exige autorização.
3. O endpoint lê `sub` e `email` das claims e retorna somente esses valores.

## Error Handling Strategy

| Cenário | Tratamento | Resultado HTTP |
| ------- | ---------- | -------------- |
| JSON ou campos inválidos | Validation Problem Details | `400` |
| Credenciais inválidas | Problem Details genérico | `401` |
| Bearer ausente ou inválido | Challenge JWT Bearer | `401` |
| Limite excedido | Problem Details com `Retry-After` | `429` |
| Media type incorreto | Pipeline HTTP | `415` |
| Segredo/config inválido | Falhar startup | Processo não fica pronto |
| PostgreSQL indisponível | Falhar migration/startup | Processo não fica pronto |

Nenhum erro inclui senha, hash, token, segredo ou indicação de existência do
e-mail.

## Test Strategy

- Usar PostgreSQL real em container para migrations, unicidade e consultas.
- Usar `WebApplicationFactory` para validar status, Problem Details e payloads.
- Decodificar o JWT e validar assinatura, issuer, audience, claims e expiração.
- Criar usuários diretamente pelo `AppDbContext` de teste com
  `PasswordHasher<User>`.
- Isolar a política de rate limit por IP e validar a sexta tentativa.
- Testar seed ausente, idempotente e concorrente no nível de integração.

## Risks & Concerns

| Concern | Location | Impact | Mitigation |
| ------- | -------- | ------ | ---------- |
| Projeto sem testes | Repositório | Regressões de segurança | Criar projeto de integração com PostgreSQL real. |
| Todos os endpoints estão em um arquivo | `Program.cs:1` | Crescimento acopla composição e handlers | Mover auth para `Features/Auth`. |
| Migration automática em múltiplas réplicas | Startup | Corrida durante deploy | Migrations EF são registradas; documentar execução única em produção. |
| Rate limit local | Nova política | Instâncias não compartilham contadores | Documentar limite distribuído no gateway para escala horizontal. |
| Segredo simétrico | JWT config | Vazamento permite forjar tokens | Exigir ambiente, mínimo de 32 bytes e nunca registrar o valor. |

## Tech Decisions

| Decision | Choice | Rationale |
| -------- | ------ | --------- |
| Organização | Vertical slice em `Features/Auth` | Mantém contrato e lógica próximos sem criar camadas vazias. |
| Senha | `PasswordHasher<User>` | Usa formato e algoritmo mantidos pelo ASP.NET Core. |
| Persistência | EF Core com Npgsql | Abordagem aprovada e migrations integradas. |
| Testes de banco | Testcontainers PostgreSQL 18 | Testa comportamento real sem emular o provider. |
| Rate limit | Fixed window por IP | Corresponde a cinco tentativas por minuto. |
| Token | JWT HMAC SHA-256 | Atende emissão local com chave simétrica configurada. |
