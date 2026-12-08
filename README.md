# WebForum API

A forum API organized as **Category → Topic → Post → Comment**, using .NET 11, ASP.NET Core Identity, Entity Framework Core 11 and PostgreSQL. Each topic can contain multiple posts, and each post can contain multiple comments.

## Modernization assessment

The starting application targeted .NET 8, while the README and excluded test project still described .NET Core 3.1. Authentication had been removed from the running pipeline. Other problems included conflicting DbContext registrations, unrestricted mutations, duplicate domain and persistence models, repeated CRUD implementations, one-to-one post/comment relationships, and a placeholder CI pipeline. The old tests referenced deleted classes and could not validate the current API.

The modernization includes the following changes:

| Area | Change |
| --- | --- |
| Runtime | The six application/test projects target `net11.0`; the build analyzer targets `netstandard2.0` for compiler compatibility. Use an installed .NET 11 SDK or a later compatible SDK; no `global.json` is required. ASP.NET Core, EF Core, Npgsql and the Docker images use version 11. |
| Solution and async policy | `WebForum/WebForum.slnx` is the XML solution. The root `.editorconfig` makes missing `ConfigureAwait(false)` a build error across application and test code. |
| Dependencies | NuGet Central Package Management keeps all project package versions in the repository-root `Directory.Packages.props`; project references do not carry versions or overrides. |
| Architecture | Domain entities are persisted directly through EF configuration. Application owns the repository contract and has no Infrastructure dependency. Built-in dependency injection replaces Autofac. |
| Reuse | One `CrudService<T>`, `EfRepository<T>` and `CrudController<T,TInput,TResponse>` handle common behavior. A reusable parent-existence rule handles relationships. Mapperly generates response DTO mappings; domain rules retain resource-specific fields and limits. |
| Persistence | Each write uses one atomic `SaveChangesAsync`; the redundant transaction/unit-of-work wrapper and AutoMapper models are removed. Updates use tracked entities and preserve creation time and authorship. |
| Security | Identity password hashing, strong passwords, account lockout, short-lived protected bearer tokens, refresh validation, authentication rate limits, roles and ownership authorization. |
| API | Resource routes, input/output DTOs, strict JSON fields, validation, stable bounded pagination, cancellation and centralized Problem Details errors. |
| Operations | Explicit migrations and administrator bootstrap, database health endpoint, non-root containers, persisted protection keys, and an Azure pipeline that builds, tests and publishes. |

.NET 11 is the requested target and is an STS release. .NET 10 is the LTS alternative if long-term release cadence is preferred. Check Microsoft's [release and support information](https://dotnet.microsoft.com/en-us/download/dotnet) and [Npgsql 11 package](https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/11.0.0) before updating pins. The migration keeps PostgreSQL; introducing another production database provider would require separate migrations and provider tests.

## Getting started with Docker

Install Docker Desktop or Docker Engine with Compose v2. From the repository root:

```sh
cd WebForum
cp .env.example .env
```

Generate a local database password with `openssl rand -hex 24` and put it in `.env` as `POSTGRES_PASSWORD`. The file is ignored by Git. Then run:

```sh
docker compose up --build -d
docker compose ps -a
```

Compose waits for PostgreSQL, runs the migration service once, then starts the API. The API listens at `http://localhost:8080`; PostgreSQL is only accessible inside the Compose network. Check `http://localhost:8080/health`. Development mode exposes the OpenAPI document at `http://localhost:8080/openapi/v1.json`. The old Swagger UI and screenshots do not represent the new API.

Create the initial administrator through an explicit maintenance command. Supply these environment variables through your shell or secret manager; no default administrator or password is included:

```sh
export BootstrapAdmin__Email='your-admin@example.com'
read -r -s BootstrapAdmin__Password
export BootstrapAdmin__Password
docker compose run --rm --no-deps \
  -e BootstrapAdmin__Email -e BootstrapAdmin__Password \
  webforumapi --bootstrap-admin
unset BootstrapAdmin__Password
```

The command creates the `Admin` and `Moderator` roles and the configured administrator. An existing account can be promoted only when its password matches. It does not expose a public role-assignment endpoint. Log in again after provisioning to receive the new role claims.

Stop the application with `docker compose down`. The named database and protection-key volumes remain available for the next start.

## Running with the SDK

Install the [.NET 11 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/11.0) or a later compatible SDK, start a PostgreSQL 17 server, and create an application database. The CLI uses the SDK selected from your installed SDKs without a repository SDK pin. An older SDK cannot compile the `net11.0` target; Docker includes its own .NET 11 SDK. Run these commands from the repository root:

```sh
export ConnectionStrings__Forum='Host=localhost;Port=5432;Database=webforum;Username=your-user;Password=your-password'
dotnet restore WebForum/WebForum.slnx
dotnet build WebForum/WebForum.slnx -c Release
dotnet run --project WebForum/WebForum -- --migrate
# Set BootstrapAdmin__Email and BootstrapAdmin__Password as above, then:
dotnet run --project WebForum/WebForum -- --bootstrap-admin
dotnet run --project WebForum/WebForum
```

The development launch profile listens at `http://localhost:5000`. `DATABASE_CONN` remains a compatibility alias when `ConnectionStrings__Forum` is absent. There is no silent fallback to a volatile in-memory database.

To inspect migrations or generate a deployment script, install the optional .NET 11 EF CLI:

```sh
dotnet tool install --global dotnet-ef --version '11.*'
dotnet ef migrations has-pending-model-changes \
  --project WebForum/Infrastructure --startup-project WebForum/WebForum
dotnet ef migrations script --idempotent \
  --project WebForum/Infrastructure --startup-project WebForum/WebForum \
  --output /tmp/webforum-migration.sql
```

If the tool is already installed, use `dotnet tool update --global dotnet-ef --version '11.*'` to update it. The application migration command (`--migrate`) does not require the EF CLI.

The running API does not apply schema changes automatically. Use a migration identity with schema permissions for maintenance and a restricted database identity for normal traffic.

## Authentication and permissions

Register and log in using JSON bodies:

```http
POST /api/auth/register
Content-Type: application/json

{"email":"member@example.com","password":"ChooseAStrong!Password42"}
```

```http
POST /api/auth/login
Content-Type: application/json

{"email":"member@example.com","password":"ChooseAStrong!Password42"}
```

Registration returns `201`. Passwords require 12–128 characters, upper and lower case, a number, a symbol and at least four distinct characters. Five failed password checks lock the account for 15 minutes. Registration, login and refresh share a limit of 10 requests per minute per remote IP (`Authentication__PermitLimit` configures it).

Login returns `tokenType`, `accessToken`, `expiresIn` and `refreshToken`. Send `Authorization: Bearer <accessToken>` to authenticated endpoints. Tokens are ASP.NET Core Identity protected tokens, **not JWTs**, and cannot be consumed as third-party OAuth/OIDC tokens. This uses the framework's [bearer token protection](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/identity-api-authorization), rather than a custom JWT signing implementation.

| Endpoint | Behavior |
| --- | --- |
| `POST /api/auth/refresh` | Accepts `{"refreshToken":"..."}`. Validates expiry, security stamp, lockout and second-factor status; reloads current role claims and issues new tokens. |
| `POST /api/auth/logout` | Authenticated. Changes the account security stamp, invalidating all its refresh tokens. Clients should discard both tokens. |
| `GET /api/auth/me` | Returns the current account ID, email and roles; never a password hash. |

Access tokens expire after 15 minutes; refresh tokens expire after seven days. Logout does not immediately revoke an already-issued access token. Refresh tokens follow the framework's reusable-token behavior; one-time rotation and replay detection are proposed below. Accounts with two-factor authentication enabled cannot use this password-only login or refresh flow until a second-factor flow is implemented.

| Action | Anonymous | Member | Author | Moderator / Admin |
| --- | --- | --- | --- | --- |
| Read forum resources | 401 | Allowed | Allowed | Allowed |
| Create/update/delete categories or topics | 401 | 403 | 403 | Allowed |
| Create posts and comments | 401 | Allowed | Allowed | Allowed |
| Update/delete posts and comments | 401 | 403 for another author | Own content | All content |

Authorship comes from the authenticated identity. Requests cannot set `id`, `authorId`, timestamps, `userId` or roles. Unknown JSON fields are rejected. Content without an author, including migrated content, can only be modified by a moderator or administrator.

## Forum endpoints

The following routes use the same CRUD behavior:

| Resource | Collection | Request fields |
| --- | --- | --- |
| Category | `/api/categories` | `name` (1–255 characters) |
| Topic | `/api/topics` | `name` (1–255), positive `categoryId` |
| Post | `/api/posts` | `title` (1–255), `content` (1–20,000), positive `topicId` |
| Comment | `/api/comments` | `content` (1–10,000), positive `postId` |

- `GET <collection>?page=1&pageSize=20`: ID-ordered JSON array. Page size is 1–100 and page is 1–1,000,000; empty pages return `200 []`.
- `GET <collection>/{id}`: returns the resource or `404`.
- `POST <collection>`: creates a resource and returns `201`, its representation and a resolvable `Location` header.
- `PUT <collection>/{id}`: replaces editable fields and returns `204`; ID comes from the route.
- `DELETE <collection>/{id}`: returns `204`, or `404` if absent.

Missing parent references or invalid input return `400`; authorization failures return `401` or `403`; database relationship/uniqueness conflicts return `409`. Unexpected failures return `500` without exposing internal exception details. Error responses use Problem Details. Each response DTO includes its ID and UTC creation/update times; posts and comments also include `authorId`.

Deleting a category cascades through its topics, posts and comments; deleting a topic or post cascades through its descendants. This retains the original deletion behavior. A moderation archive and recovery workflow should replace permanent deletion before enabling destructive moderation in a larger community.

## Upgrading an existing database

1. Back up the database and rehearse the upgrade against a restored copy. Inventory clients using the old action-based endpoints and JWT assumptions.
2. Check the existing migration history. The old source registered DbContext twice with different options, so deployed instances may have used either `webforum._MigrationHistory` or EF's default `public.__EFMigrationsHistory`. The new default is `webforum._MigrationHistory`. For an existing default history, set `Database__MigrationsHistoryTable=__EFMigrationsHistory` and `Database__MigrationsHistorySchema=public` consistently for maintenance, application and EF commands. Do not initialize a second history over existing tables.
3. Review the idempotent SQL script, stop writes and run `--migrate` using the correct history settings.
4. Provision the administrator, migrate clients to the resource routes and register user accounts. The starting .NET 8 schema had no user table or ownership links, so the upgrade cannot infer historical authors.
5. Run the tests and smoke-test login, authorized editing and health before switching traffic.

The original migration is retained. The additive migration creates Identity tables and nullable author foreign keys, replaces the two unique child indexes with nonunique indexes, backfills null Category timestamps, and gives null Topic names `Untitled topic <id>`. It preserves IDs, existing content and existing non-null dates. Database `text` columns remain unbounded to preserve old long content; current input limits apply to new edits and creations.

Downgrading removes Identity data and author links. It explicitly refuses to proceed if multiple posts per topic or comments per post would violate the old schema. For a live deployment, restoring the backup together with the old application is the reliable rollback path.

This is a breaking API change: routes such as `POST /api/Category/GetAllCategories` become `GET /api/categories`; creation/update bodies no longer carry IDs. Consumers expecting JWTs or anonymous writes must be updated. No compatibility alias bypasses the new authorization rules.

## Tests

Unit tests run without infrastructure:

```sh
dotnet test WebForum/ForumTest -c Release
```

Integration tests use `WebApplicationFactory` with real routing, JSON validation, dependency injection, Identity, authorization, EF Core and PostgreSQL. No mocked repositories or in-memory database provider are used. Start a disposable PostgreSQL instance:

```sh
docker run --name webforum-integration --rm -d \
  -e POSTGRES_PASSWORD=integration-only -p 127.0.0.1:55432:5432 postgres:17-alpine
docker exec webforum-integration pg_isready -U postgres
export WEBFORUM_TEST_CONNECTION='Host=127.0.0.1;Port=55432;Database=postgres;Username=postgres;Password=integration-only'
dotnet test WebForum/WebForum.slnx -c Release --logger trx
docker stop webforum-integration
```

Wait for `pg_isready` to report that it accepts connections before starting tests. The test connection must allow `CREATE DATABASE`; each fixture creates and drops its own randomly named `webforum_test_<guid>` database. Use a disposable server, not an application database. Tests first apply the original migration and seed legacy rows, then apply the modernization migration. Test protection keys stay in memory.

Coverage includes password hashing and validation, lockout, token tampering and expiry, refresh/logout, roles and ownership, denied writes, mass-assignment prevention, all resource CRUD paths, multiple child rows, foreign keys/cascades, metadata preservation, pagination bounds, rate limiting, OpenAPI/health, migration consistency, legacy data preservation and guarded downgrade/reapply.

The Azure pipeline installs the latest SDK in the .NET 11.0 line, runs the unit and PostgreSQL integration suites, publishes TRX results and publishes the API artifact.

## Package versions and object mapping

All project dependencies use [NuGet Central Package Management](https://learn.microsoft.com/en-us/nuget/consume-packages/central-package-management). Edit `Directory.Packages.props` to update a package version, and add a versionless `PackageReference` only to projects that use it. Per-project version overrides are disabled so each package has one shared version. The Docker restore stage copies the central file before restoring. The EF CLI is an optional developer tool installed separately; application migrations run through `--migrate` without it.

[Mapperly](https://mapperly.riok.app/) is the selected free AutoMapper alternative. It is [Apache 2.0 licensed](https://github.com/riok/mapperly/blob/main/LICENSE). Its source generator creates the four entity-to-response mappings declared in `WebForum/WebForum/Mapping/ForumMapper.cs` during compilation. `Riok.Mapperly` is a private build dependency with runtime assets excluded, so the API needs no runtime mapper registration or mapping license key. Unmapped source or target properties produce diagnostics, which fail the build under the existing warnings-as-errors policy.

Request DTOs still use explicit domain constructors and update methods. Generated reverse mappings would bypass that intentional validation and ownership boundary. Persistence uses the domain entities directly, so the old duplicate persistence models and AutoMapper profiles remain removed.

## Build-time async policy

Every explicit `await`, `await using`, and `await foreach` must use `ConfigureAwait(false)`. The root `.editorconfig` sets the local analyzer's `WF0001` diagnostic to `error`, so violations fail compilation even when warnings-as-errors is disabled. `ConfigureAwait(true)` and a nonconstant configuration flag also fail. This is stricter than the SDK's [CA2007 rule](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/quality-rules/ca2007), which also accepts `true`.

The analyzer is referenced as build tooling by all application and test projects. It is not a runtime dependency. The same policy applies to xUnit tests, with the conflicting `xUnit1030` recommendation disabled only for the test source files. For async disposal, retain the resource's original type and configure its disposal separately:

```csharp
var connection = new NpgsqlConnection(connectionString);
await using var connectionLifetime = connection.ConfigureAwait(false);
await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
```

After building the solution, run `python3 eng/verify-async-policy.py` to compile valid and invalid examples against the actual analyzer and `.editorconfig`. These checks cover Task/ValueTask awaits, async disposal, async enumeration, cancellation and deconstruction, and rejection of `ConfigureAwait(true)`. The Azure pipeline runs them before the test suites.

## Deployment configuration

| Setting | Purpose |
| --- | --- |
| `ConnectionStrings__Forum` | Required PostgreSQL connection; `DATABASE_CONN` is the fallback alias. |
| `DataProtection__KeyPath` | Persistent token-protection keys. Docker uses `/app/keys` on a named volume. Share this key ring across replicas of the same application. |
| `ASPNETCORE_ENVIRONMENT` | `Development` exposes OpenAPI. The container defaults to `Production`; the local example selects Development. |
| `Authentication__PermitLimit` | Authentication requests per remote IP per minute; default 10. |
| `Database__MigrationsHistoryTable`, `Database__MigrationsHistorySchema` | Match the migration history of an existing installation. |
| `BootstrapAdmin__Email`, `BootstrapAdmin__Password` | Only read by the explicit administrator bootstrap command. Remove the password afterward. |

Terminate TLS at a trusted reverse proxy or configure HTTPS directly before exposing the API beyond localhost. Configure trusted forwarded headers and rate limits at the proxy: the built-in limiter uses the socket's remote IP and does not trust arbitrary forwarded headers. Persist and protect the key ring at rest; deleting it invalidates issued tokens. PostgreSQL backups must include the Identity tables. The local Compose stack provides development credentials and database privileges; provision separate least-privilege runtime and migration identities for deployment.

The current registration flow does not verify email ownership and there are no email recovery, MFA enrollment or external-login endpoints. Keep those product limitations in mind when choosing the initial audience; the next proposed work addresses them.

## Proposed next features

| Priority | Feature | Delivery and acceptance criteria |
| --- | --- | --- |
| 1 | Verified accounts and recovery | Add email delivery, confirmation and expiring reset links; enforce confirmed accounts; test token expiry and account enumeration behavior. |
| 1 | MFA and external identity | Add a complete second-factor/passkey flow or use a maintained OIDC provider. Preserve account IDs and test identity linking, lockout and recovery. |
| 1 | Session management | Add refresh-token rotation, hashed session records, replay detection and session revocation. Test stolen-token reuse and concurrent refresh. |
| 1 | Moderation and audit | Reports, soft deletion/archive, reasoned moderation actions, role administration and an audit log. Verify permission boundaries and recovery of deleted threads. |
| 2 | Search and filtering | PostgreSQL full-text search, topic/post filters and cursor pagination, with query indexes and realistic performance tests. |
| 2 | Editing conflicts | Add optimistic concurrency tokens and `If-Match` handling so concurrent edits return `409`/`412` instead of silently overwriting each other. |
| 2 | Subscriptions and notifications | Follow topics and notify on replies using an outbox and background delivery; verify retry/idempotency behavior. |
| 2 | Anti-abuse controls | Add write throttles, spam signals and configurable registration limits, with trusted proxy configuration and load tests. |
| 3 | Community features | Reactions, accepted answers, tags and user profiles, each with explicit ownership rules and bounded list endpoints. |
| 3 | Observability | OpenTelemetry traces/metrics, separate liveness/readiness endpoints and tested backup restoration, followed by service-level targets. |
