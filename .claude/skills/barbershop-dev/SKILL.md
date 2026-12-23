---
name: barbershop-dev
description: This skill should be used when the user asks to "work on BarberShop", "add an endpoint", "add a feature to this project", "create a migration", "add a service", "fix a bug in the API/Web", or otherwise makes changes inside this repository (App.Api, App.Application, App.Domain, App.Persistence, App.Common, App.Web). Provides the project's layering rules, exception and error-log conventions, auth/authorization rules, audit-log rule, repository pattern, front-end conventions, and the migration workflow.
version: 2.0.0
---

# BarberShop development conventions

This skill packages the architecture rules and workflows this repository follows. The architecture follows a layered pattern (thin controllers + central error handling, JWT/AuthData, audit log and a shared front-end core). Read `.agents/resumo-app.md` first, if present, for the business-domain summary (entities, services, known limitations). This skill covers *how* to make changes consistently.

## Project layout

Six projects in `BarberShop.sln`, referenced top-down:

- `App.Domain` — `Entities/`, `DTO/` (with `DTO/Auth/AuthData.cs`, `RetornoApi.cs`, `ContextoErro.cs`), `Enums/` (incl. `TipoUsuario`), `Exceptions/`, and interfaces (`Interfaces/Application/I*Service.cs`, `Interfaces/Repositories/IRepositoryBase.cs` + `IUnitOfWork.cs`). Zero dependencies, zero implementation.
- `App.Persistence` — `AppDbContext`, `AppDbContextFactory` (design-time only), `Repositories/RepositoryBase.cs` + `Repositories/UnitOfWork.cs`, EF Core `Migrations/`.
- `App.Common` — cross-cutting utilities (`Criptografia`, `TextoHelper`, `ImagemHelper`, `JsonLog`, `NaoLogarAttribute`). Zero dependencies.
- `App.Application` — one `Services/<Domain>Service.cs` per business domain, implementing `I<Domain>Service`, plus `LoginService`, `LogService` (audit) and `LogErroService` (error log). All business rules live here. Registered as `AddTransient` in `DependencyInjectionConfig.cs`.
- `App.Api` — `Program.cs` + `Startup.cs` (generic host), `Auth/JwtIssuerOptions.cs`, `Erros/` (`ErroApi`, `LogErroActionFilter`, `MensagemConflitoAttribute`), thin `Controllers/` deriving from `BarberShopControllerBase`, `Workers/` (scheduling only; logic in services).
- `App.Web` — Razor Pages that are empty HTML shells + jQuery front-end (`wwwroot/js`). Layout split into `Pages/Shared/_Css`, `_Header`, `_JavaScripts` partials.

Naming: endpoint `X/Acao` → `XController` → `IXService`/`XService` → DTO; front `wwwroot/js/services/xService.js` with `X_Acao(...)`.

## Controllers are thin, services own the rules

A controller action only reads `ObterAuth()`/`ObterAuthOpcional()` and `ObterIp()`, calls the service and returns `Ok(RetornoApi.Sucesso(data, message))`. **No try/catch**: the global `LogErroActionFilter` sends any exception to `ErroApi.Tratar`. Use `TratarErro(e)` (from the base class) only in a catch that must continue another way.

```csharp
[HttpPost("Cadastrar")]
[Authorize(Policy = nameof(TipoUsuario.Administrador))]
[MensagemConflito("Já existe um cadastro com o nome ou telefone informado.")]
public ActionResult<RetornoApi> Cadastrar([FromBody] CadastrarFuncionarioRequestDTO request)
{
    _service.Cadastrar(request, ObterAuth(), ObterIp());
    return Ok(RetornoApi.Sucesso(message: "Funcionário cadastrado com sucesso."));
}
```

Only pure I/O glue stays in the controller (e.g. reading an `IFormFile` into `byte[]`). Validation of that data belongs in the service.

## Exceptions and the response contract

`RetornoApi` is the only response shape: `{ status, data, message, token, codigoErro }`.

| Thrown in the service | HTTP | `status` | Error log |
|---|---|---|---|
| `RegraNegocioException` (validation, not found, state that forbids the operation) | 400 | `aviso` | no |
| `NaoAutenticadoException` (bad credentials, inactive user, invalid session) | 401 | `error` | no |
| `AcessoNegadoException` (authenticated but no permission) | 403 | `acesso_negado` | no |
| unique-index violation (`DbUpdateException` 23505, race between requests) | 409 | `aviso` (text from `[MensagemConflito]`) | no |
| anything else (bug, config, infra) | 500 | `error`, generic message + `codigoErro` | **yes** (`LogErro`) |

Never throw a bare `Exception`/`InvalidOperationException` with a user message: it becomes a 500 with the generic text. In Development the real message is shown for 500s.

## Authentication and authorization

- `JwtIssuerOptions` (App.Api/Auth) issues and validates the session JWT (HMAC-SHA256 only, issuer/audience/lifetime validated). Config section `Jwt` (`Jwt__Secret`, `Jwt__Issuer`, `Jwt__Audience`, `Jwt__ExpirationMinutes`); the secret must be ≥ 32 bytes and real outside Development.
- Session (like the Portal): token in the JS cookie `BS-Token` (sent as `Authorization: Bearer`, the API never reads cookies), renewed on every authenticated `RetornoApi` by `RenovarTokenFilter` (validity `Jwt__ExpirationMinutes`, default 480) up to the cap in claim `sessao_expira` (`Jwt__SessaoMaximaHoras`, default 12h from login). User display data lives in `localStorage` (`usuario-logado`).
- Claims: `sub` = `AuthData.ToTokenSubject()` (`"{IdUsuario}.{(int)Permissao}"`, no personal data) and `Permissao` = `TipoUsuario` name. The token is issued by `LoginController` from the `AuthData` returned by `LoginService`.
- Policies: one per `TipoUsuario` (`Administrador`, `Cliente`). Admin endpoints use `[Authorize(Policy = nameof(TipoUsuario.Administrador))]`; endpoints for any logged-in user use `[Authorize]`; public ones `[AllowAnonymous]`. Every action must declare one of them.
- `OnTokenValidated` re-checks in the database that the user still exists, is active and keeps the same profile (removed/deactivated/demoted users lose access before the token expires).
- **Anti-IDOR:** the user id always comes from `AuthData` (`auth.IdUsuario`), never from the request body/query. Resources owned by a user are checked against `auth.IdUsuario` (admins bypass only where the rule allows, e.g. `HorariosFixosService.Excluir`), returning "não encontrado" to avoid id enumeration.
- Rate limiting: global per IP + `[EnableRateLimiting(Startup.PoliticaLogin)]` on login/cadastro and `Startup.PoliticaAgendamento` on the anonymous booking request.
- Security headers, CORS allowlist (`Cors:AllowedOrigins`), `Server` header off, `/health` (anonymous, checks the database) are configured in `Startup`.

## Logs (mandatory)

- **Audit (`LogOperacoes`)** — every operation that writes, deletes or exposes personal data calls `_logService.InsereLog(auth, descricao, ip, usuarioAlvoId?, antes?, depois?)` **at the end of the service method, after the operation succeeded** (after `Insert`/`Update`/transaction). The description says what and on which record (e.g. `"Cancelou o agendamento 42."`). Pass `usuarioAlvoId` when acting on another user; for changes pass `antes`/`depois` built with `JsonLog.Serializar(...)` (never serialize entities directly: `JsonLog` masks secrets, honors `[NaoLogar]` and truncates long text such as base64 photos).
- **Errors (`LogErro`)** — written only by `ErroApi`/`LogErroService` for real errors; the code returned to the user lets support find the row. A catch that handles an error without rethrowing calls `ILogErroService.RegistrarInterno(ex, auth)`.
- Both log services write in their own DI scope and never throw (a failed log never breaks the operation). Consequence: they do not save pending changes of the request context.

## Repository pattern

`IRepositoryBase<TEntity>.FindById(int id)` returns `TEntity?` (tracked) — handle not-found explicitly with a `RegraNegocioException`. `Query(predicate)` is `AsNoTracking()`; when an entity read through `Query` is attached to a new graph, load the tracked instance with `FindById` first (otherwise EF tries to insert it again). `Insert`/`Update`/`Remove` save immediately; use `IUnitOfWork.ExecuteInTransaction` (+ `AcquireBookingLock`/`AcquireKeyLock`) when several writes must be atomic or concurrent bookings must be serialized. Predictable duplicates are validated in the service; the unique index stays as the last line of defense (409 via `[MensagemConflito]`). On rollback `ExecuteInTransaction` clears the ChangeTracker, so a loop that catches per-item failures (e.g. the weekly fixed-schedule routine) keeps working with the same context.

Queries: filter, order and project in the database (DTO via `Select`), never `IEnumerable<object>` or "load everything and filter in JS". Date filters use ranges (`>= dia && < dia+1`), not `.Date ==` (index-friendly). Never project `Usuarios.FotoPerfil` (base64) into lists: return `ClienteTemFoto`/`UsuarioId` and let the page fetch each photo once (`Usuarios/FotoPerfil/{id}`, cached in a `Map` in `admin.js`).

## Adding a new domain end-to-end

1. Entity in `App.Domain/Entities/`, DTOs in `App.Domain/DTO/`, interface in `App.Domain/Interfaces/Application/I<Domain>Service.cs` (methods that act for a user receive `AuthData auth, string? ip`).
2. Non-default relationships/indexes configured in `AppDbContext.OnModelCreating`.
3. Service in `App.Application/Services/<Domain>Service.cs` (constructor with `private readonly` fields, no primary constructor), registered with `AddTransient`. Throw the domain exceptions above and call `ILogService.InsereLog` after each successful write.
4. Thin controller deriving from `BarberShopControllerBase`, `[Route("[controller]")]`, explicit auth attribute on every action, `[MensagemConflito]` where a unique index can race.
5. Migration if the schema changed (below).
6. Front-end: `wwwroot/js/services/<domain>Service.js` (one function per endpoint, `<Domain>_<Action>`, using `Get`/`Post`/`Put`/`Delete`/`PostFile` + `extrairDadosRetorno`), registered in `Pages/Shared/_JavaScripts.cshtml` if site-wide or in the page's `Scripts` section if page-scoped.
7. Tests in `App.Tests` (xUnit + NSubstitute): service rules, log called only on success, and the security attribute checks in `Security/ControllersSecurityAndRetornoApiTests.cs`.
8. Update `.agents/resumo-app.md` if it exists.

## Agenda opening (per professional)

`Funcionarios.AgendaModo` (`SempreAberta`, `Semanal` = opening weekday/time + last weekday released, `JanelaMovel` = next N days). Rules live in `AberturaAgenda` (App.Application); `AgendamentosService` hides/blocks dates after `UltimoDiaLiberado` for clients only — administrators (manual booking) and the fixed-schedule routine are not limited. Admin configures it in the Funcionários tab (`Funcionarios/ConfigurarAgenda`, preview via `Funcionarios/SimularAgenda`); `/agendar` limits the calendar with `agenda.abertaAte` and shows `textoSituacaoAgenda`.

## CI

`.github/workflows/deploy.yml` runs build, tests and `migrations has-pending-model-changes` on every push/PR; image build and VPS deploy only run after they pass (same gate as the Portal do Servidor).

## Migrations

`dotnet-ef` is a local tool (`dotnet-tools.json` at the root): run `dotnet tool restore` once after cloning.

```
dotnet tool run dotnet-ef migrations add <DescriptiveName> --project App.Persistence --startup-project App.Api
dotnet tool run dotnet-ef migrations has-pending-model-changes --project App.Persistence --startup-project App.Api
```

`AppDbContextFactory` lets these run without appsettings or a database. Always read the generated `.cs` before applying (nullability, cascade/set-null, unique indexes). `Program.Main` runs `Database.Migrate()` at boot, so a model change without a migration breaks the API start. Prefer nullable columns when adding to tables with data. The local dev connection string goes in `App.Api/appsettings.Development.json` (git-ignored).

Before building, check whether an `App.Api.exe` is running (it locks the DLLs: `MSB3027`/`MSB3021`). Ask before killing it.

## Front-end conventions

- Razor Pages have empty `OnGet()`; logic lives in `wwwroot/js/pages/<page>.js`.
- `core/requester.js` is the only way to call the API: attaches `Authorization`, saves `RetornoApi.token` (login) in `sessionStorage`, clears the session on 401 (except login routes) and, on 403 `acesso_negado`, calls `acessoNaoAutorizado` (alert + back to `/`). `extrairDadosRetorno(resp)` returns `resp.data`; `extrairRetornoErro(err)` returns `{ status, mensagem }` with "(Código: X)" appended for logged errors.
- Alerts: `alertaRetorno(resp)` for success responses, `alertaRetornoErro(err)` in catch blocks (`aviso` → warning, otherwise error). Generic helpers live in `core/functions.js`; search there before adding a page helper.
- Session: the logged-in user is stored by `salvarSessaoUsuario` in `sessionStorage` (no token inside). `isAdmin` on the client only drives what is shown; the API authorizes every call by the signed JWT.
- Text coming from the API goes into the DOM with `.text()` or `escapeHtml`.
- Searches triggered by filters or timers: `criarSequenciaBuscas()` (`core/functions.js`) discards out-of-order responses; auto-refresh (`setInterval`) skips a tick while the previous one is still running.
- Writes that the user submits end with visible feedback of what was saved (e.g. `/agendar`: review dialog before sending and a success screen with protocol + summary returned by the API).
- Third-party JS libraries are vendored under `wwwroot/lib/<name>/` — never load from a CDN.
- Reuse existing CSS component classes (e.g. `.servico-card`) instead of adding new ones; scope `.active` toggling per card group.
