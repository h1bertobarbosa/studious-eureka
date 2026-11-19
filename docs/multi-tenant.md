# Multi-tenant operation

Each tenant represents an organization or nucleus. Each user belongs to one tenant.
Users in the same tenant share stocks and sessions. Email addresses remain globally
unique, so login still requires only an email address and password.

## Start with an empty database

This release targets a fresh development database. It does not migrate, backfill,
or preserve existing business data. The application does not delete a database
or its Docker volume automatically. Point `ConnectionStrings__Default` at an empty
PostgreSQL database before starting the updated application.

The existing EF Core migration chain creates the schema. The new migration adds
mandatory `tenant_id` columns, tenant indexes, and composite foreign keys. Applying
it over populated legacy tables is unsupported. Schema migrations and data
migration are separate concerns: the schema migrations are still required.

## Provision an organization and administrator

For the initial organization, use the bootstrap credentials in `.env.example`.
The initial tenant UUID is `11111111-1111-4111-8111-111111111111`.

To provision another organization, configure these values for application startup:

```dotenv
BOOTSTRAP_TENANT_ID=22222222-2222-4222-8222-222222222222
BOOTSTRAP_TENANT_NAME=Example organization
BOOTSTRAP_ADMIN_EMAIL=admin@example.org
BOOTSTRAP_ADMIN_PASSWORD=replace-with-a-strong-password
```

Use a new non-empty UUID and a name containing 1 to 200 characters. Supply a strong
password through your local environment or secret configuration. Keep real
credentials out of source control.

Start the API with its connection string and JWT configuration available:

```sh
dotnet run
```

For Docker Compose, copy the example configuration to your local `.env`, set the
values, and start the services:

```sh
docker compose up --build
```

Compose reads `.env`. For `dotnet run`, provide the variables through the process
environment or another ASP.NET configuration provider; the API does not load
`.env` files directly.

Bootstrap creates the configured tenant when absent and creates its administrator.
Repeat startup with the same tenant and email to reuse them. It does not reset an
existing password, reactivate a tenant, rename a tenant, or transfer a user to
another tenant. An email that already belongs to another tenant prevents startup.
To add a user to an existing tenant, use that tenant UUID and a different email in
the bootstrap configuration. Existing organizations and accounts remain present.

There is no public registration, invitation, organization selector, or tenant
administration endpoint in this release. These operations use trusted startup
configuration.

## Authenticate and call the API

Use the requests in [estoqueVegetal.http](../estoqueVegetal.http). The login
response keeps `accessToken`, `tokenType`, and `expiresIn`. The signed access token
contains `sub` and `tenant_id`. The current-user endpoint keeps `id` and `email`.

Sign in again after updating the API: older tokens without `tenant_id` receive
401. Every protected request checks that the user exists, is active, belongs to
the token's tenant, and that the tenant is active. Deactivating a user or tenant
therefore rejects subsequent requests even before the token expires.

The API derives the tenant from the validated identity. Do not send a tenant
selector in a header, query parameter, or request body. Such values cannot change
the authorized organization.

| Operation | Isolation behavior |
| --- | --- |
| List stocks or sessions | Items and pagination totals include only the authenticated tenant. |
| Read a stock or session by UUID | A resource owned by another tenant returns 404, like a missing resource. |
| Create a stock or session | Every created record uses the authenticated tenant. |
| Register a session with foreign stock | Returns 422 with the existing missing-stock error; no stock, session, item, or balance changes persist. |
| Call a protected endpoint without valid membership | Returns 401. |

## Maintain isolation in future changes

Use the scoped `AppDbContext` for business queries. Its global filters partition
stocks, sessions, and session items. `SaveChanges` stamps new records and rejects
cross-tenant writes. Tenant concurrency tokens protect updates and deletes of
attached records. Composite foreign keys prevent cross-tenant stock/session links.

The session debit query includes an explicit tenant predicate before acquiring
stock locks. Any future raw SQL must include the tenant predicate too. Bulk SQL,
`IgnoreQueryFilters`, and direct database access are trusted administrative paths;
they must not be exposed to HTTP callers.

User lookup before login and bootstrap are intentionally global and internal.
A business context without a tenant returns no resources and rejects writes.
Background work must receive an explicitly authorized tenant context.

Run the backend checks from the API directory:

```sh
dotnet build
dotnet test
dotnet format estoqueVegetal.slnx --verify-no-changes
```

Integration tests use isolated PostgreSQL containers and require Docker. The
frontend contracts remain unchanged; its Vitest suite also verifies compatibility.

## Administração de usuários

A migration `AddUserAdministration` preserva os registros e promove a conta ativa mais antiga de cada organização a administrador, com desempate pelo ID. Novas contas criadas pelo bootstrap são administradores. Contas existentes não são promovidas novamente a cada inicialização.

O menu Usuários administra somente a organização autenticada. O administrador pode cadastrar, editar e-mail/perfil, ativar/desativar e redefinir senhas. Não pode desativar a própria conta nem remover o próprio perfil administrativo. A desativação preserva históricos e invalida tokens, mesmo após reativação. Trocar ou redefinir senha também invalida os tokens anteriores; todos podem trocar a própria senha informando a atual. Senhas novas têm de 12 a 128 caracteres.

As respostas de usuários incluem `version`; alterações administrativas exigem `If-Match: "<version>"`. Sem versão, a API retorna 428; versão desatualizada retorna 412. A interface pede atualização em caso de conflito. `/api/v1/auth/me` mantém `id` e `email` e acrescenta `isAdmin`. Permissões são lidas do banco em cada requisição, independentemente do JWT antigo.

### Nome da pessoa

`name` identifica a pessoa e é retornado em usuários e `/auth/me`. O formulário exige de 1 a 200 caracteres após remover espaços externos. Para compatibilidade com clientes anteriores, a API aceita nome omitido/null; na edição, isso preserva o nome existente. Valores não nulos vazios ou maiores que 200 são rejeitados com 400. A migration `AddUserName` acrescenta uma coluna nullable e mantém as contas anteriores sem nome até edição manual, sem alterar credenciais ou permissões.
