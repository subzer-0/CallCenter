# Call Center Ticket and Audit Tracker

Customers raise support tickets, agents work on them, and admins supervise the center. Every change is written to an append-only audit log, and a background service flags tickets that miss their SLA.

- `backend/`: ASP.NET Core 10 API, EF Core, SQL Server
- `frontend/`: React and Vite

## Run it with Docker

1. Copy `.env.example` to `.env` and fill in the two empty values.
2. Run `docker compose up --build`.
3. Open <http://localhost:8080> and sign in with a demo login. Swagger is at <http://localhost:5080/swagger>.

`docker compose down` stops it. Adding `-v` also deletes the database.

## Demo logins (local development only)

| Role | Username | Password |
| --- | --- | --- |
| Admin | `admin@callcenter.local` | `Local-Admin-2027` |
| Agent | `agent1@callcenter.local` | `Local-Agent1-2027` |
| Agent | `agent2@callcenter.local` | `Local-Agent2-2027` |
| Customer | `customer1@callcenter.local` | `Local-Customer1-2027` |
| Customer | `customer2@callcenter.local` | `Local-Customer2-2027` |

The passwords come from your `.env` or User Secrets, and these are the suggested values. Accounts and sample tickets are only created in Development. Never use these logins on a shared or public system. Changing a password setting does not change an account that already exists.

## Run it without Docker

You need the .NET 10 SDK, Node 22.12 or newer, and SQL Server 2022.

**API**, from `backend/`. Replace the two placeholder values:

```sh
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost,1433;Database=CallCenterDb;User Id=sa;Password=YOUR_SQL_PASSWORD;Encrypt=True;TrustServerCertificate=True" --project src/CallCenter.Api
dotnet user-secrets set "Jwt:SigningKey" "AT_LEAST_32_RANDOM_CHARACTERS" --project src/CallCenter.Api
dotnet user-secrets set "Seed:AdminPassword" "Local-Admin-2027" --project src/CallCenter.Api
dotnet user-secrets set "Seed:AgentOnePassword" "Local-Agent1-2027" --project src/CallCenter.Api
dotnet user-secrets set "Seed:AgentTwoPassword" "Local-Agent2-2027" --project src/CallCenter.Api
dotnet user-secrets set "Seed:CustomerOnePassword" "Local-Customer1-2027" --project src/CallCenter.Api
dotnet user-secrets set "Seed:CustomerTwoPassword" "Local-Customer2-2027" --project src/CallCenter.Api
dotnet run --project src/CallCenter.Api
```

It listens on <http://localhost:5080>, applies migrations and adds the demo data.

**Frontend**, from `frontend/` in a second terminal:

```sh
npm ci
npm run dev
```

Open <http://localhost:5173>. Vite forwards `/api` to port 5080; set `API_URL` in `frontend/.env` to use another address. To work on screens without the API, run `npm run mock` in its place. The mock prints its own logins.

## Configuration

Set these as environment variables or User Secrets (use `:` in place of `__`). No secrets are stored in the repository.

| Variable | Required | Meaning |
| --- | --- | --- |
| `ConnectionStrings__DefaultConnection` | Yes | SQL Server connection string |
| `Jwt__SigningKey` | Yes | Token signing key, at least 32 bytes |
| `Jwt__ExpirationMinutes` | No | Session length, default 60 |
| `Seed__AdminPassword`, `Seed__AgentOnePassword`, `Seed__AgentTwoPassword`, `Seed__CustomerOnePassword`, `Seed__CustomerTwoPassword` | Development only | Demo passwords, at least 12 characters |
| `LoginLimit__AttemptsPerAccount`, `LoginLimit__AttemptsPerAddress`, `LoginLimit__WindowSeconds` | No | Failed sign-ins and registration attempts allowed in each window, default 5 per account and address, 100 per address, 60 seconds |
| `Proxy__TrustedNetworks__0`, `__1`, … | Behind a proxy | Networks whose `X-Forwarded-For` header is believed, such as `10.0.0.0/8`. Without it, everyone behind the proxy counts as one address |
| `Sla__ScanIntervalSeconds` | No | Time between SLA checks, default 120, minimum 30 |
| `Sla__WarningBeforeMinutes` | No | When a ticket counts as approaching its deadline, default 15 |
| `Sla__CriticalHours`, `Sla__HighHours`, `Sla__MediumHours`, `Sla__LowHours` | No | Resolution targets, default 1, 4, 24 and 72 |

## Database migrations

The API applies migrations by itself only in Development. To do it by hand, from `backend/`:

```sh
dotnet tool install --global dotnet-ef --version 10.0.16

# Apply everything
dotnet ef database update --project src/CallCenter.Infrastructure --startup-project src/CallCenter.Api

# Roll back to a named migration, or to an empty database with 0 (this deletes all data)
dotnet ef database update 0 --project src/CallCenter.Infrastructure --startup-project src/CallCenter.Api

# Create a new one after changing the model
dotnet ef migrations add MigrationName --project src/CallCenter.Infrastructure --startup-project src/CallCenter.Api --output-dir Persistence/Migrations
```

Back up the database before a rollback, because removed columns and tables lose their data.

## Tests

```sh
dotnet test backend/CallCenter.sln
cd frontend && npm test
```

Without SQL Server, the API tests use an in-memory store and skip the five that need the real database: health, simultaneous claims, stale saves, the audit log trigger and migration rollback. To run them all, set `TEST_SQL_CONNECTION` to a connection string without a database name. The tests create temporary databases and delete them afterwards. CI runs everything against SQL Server.

## API

Swagger has the full list. The main routes, all under `/api`:

| Route | Who | What |
| --- | --- | --- |
| `POST /auth/register`, `POST /auth/login` | Anyone | Create a customer account, sign in |
| `GET /tickets` | All roles | Filter by `status`, `priority`, `category`, `assignedAgentId`, `sla`, `unassigned`; page with `page`, `pageSize` |
| `POST /tickets` | Customer | Create a ticket |
| `GET /tickets/{id}`, `GET /tickets/{id}/history` | All roles | Only tickets the caller may see |
| `POST /tickets/{id}/claim` | Agent | Take an unassigned ticket |
| `PUT /tickets/{id}/status`, `PUT /tickets/{id}/priority` | Assigned agent, Admin | Agents can raise priority but not lower it |
| `GET` and `POST /tickets/{id}/interactions` | Agent, Admin | Call log |
| `PUT /tickets/{id}/assignee`, `POST /tickets/{id}/reopen` | Admin | Assign, reassign, reopen |
| `GET` and `POST /agents` | Admin | Agents with their workload, add an agent |
| `POST /agents/{id}/deactivate`, `POST /agents/{id}/reactivate` | Admin | Stop or restore an agent's access |
| `GET /sla/summary`, `GET /audit-logs` | Admin | Supervision |

`GET /health` (outside `/api`) reports whether the API is running and can reach SQL Server.

## Key decisions

- **Layers.** Domain, Application, Infrastructure and Api are separate projects in one deployable service. Endpoints only translate HTTP; the rules live in `TicketService` and `TicketWorkflow`.
- **Access checks are on the server.** Every ticket query starts from what the caller may see, so another customer's ticket returns 404. The UI hides actions only for convenience.
- **Audit entries are saved together with the change they describe,** so neither can exist without the other. The API has no route to change them, the DbContext refuses updates and deletes, and a SQL Server trigger rejects them even when someone runs SQL directly. A database administrator could still disable the trigger or truncate the table, so production also needs a restricted account. They hold statuses, priorities and staff usernames, never passwords, tokens, phone numbers or note text.
- **Password guessing is slowed down.** After 5 failed sign-ins in a minute for one account from one address, the API answers 429 and says when to try again. The limit is not per address alone, because a whole call center can share one, and not per account alone, because then a stranger could lock someone out.
- **Logs can be followed by request.** Every response has an `X-Request-Id`, and server errors show it to the user. The log has one line per request, sign-in results with the reason, and every audited change. In production it is JSON. It never holds passwords, tokens, typed usernames, phone numbers or note text.
- **Simultaneous edits** are caught with a SQL Server `rowversion`. When two agents claim one ticket, the second gets 409.
- **Deactivating an agent takes effect at once.** Every request checks that the account is still active, at the cost of one small query, because a token alone would work until it expires. Their unfinished tickets return to the queue in the same save. Accounts are never deleted, so the audit log keeps its names.
- **Workflow:** Open → In Progress → Escalated or Resolved → Closed. Escalated can return to In Progress. Only an admin can reopen a closed ticket.

## Assumptions

- Customers choose the initial priority, because the brief lists it as an intake field. Agents can raise it, but only an admin can lower it. In production, staff would confirm it before the SLA target applies.
- The SLA measures time to resolution. It starts when the ticket is created and restarts when it is reopened.
- A resolved or closed ticket cannot be assigned or reprioritised. A closed one cannot get new notes.
- Customers see status history but not the internal call log.
- Anyone can register as a customer. Admins add and deactivate agents on the Team page and choose their first password. Admin accounts come only from the seed data, so the app cannot lock out its last admin.

## Before a high-availability production rollout

- Run migrations as a deployment step, with a database account that cannot update or delete `AuditLogs`.
- Run the SLA check on one instance at a time (a distributed lock or a job queue). Today two instances could try the same update; `rowversion` rejects the second, which retries on its next scan.
- Keep secrets in a vault, use managed identity for SQL Server, and rotate signing keys.
- Let staff change and reset their own passwords.
- Share the sign-in limit between instances, for example in Redis, and alert on attacks that come from many addresses. Add multi-factor sign-in for staff, and short-lived tokens with refresh and revocation.
- Put several API instances behind a load balancer with TLS, use a replicated database, and test restoring backups.
- Send logs, metrics and traces to central monitoring, with alerts on SLA breaches and failed health checks.
