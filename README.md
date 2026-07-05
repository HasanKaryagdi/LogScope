# LogScope

LogScope is a local-first fintech observability sandbox. It simulates structured application logs from common fintech services, ingests them through a .NET 8 API, stores them in PostgreSQL, and visualizes operational health in a React dashboard.

The project is designed as a portfolio-grade backend/full-stack case study: it demonstrates API ingestion, structured logging, PostgreSQL querying, service health aggregation, synthetic incident generation, Docker Compose orchestration, and a dashboard-oriented frontend.

## Key Constraint

LogScope must not connect to production. It is intentionally synthetic and local-only.

- No production integrations are configured.
- Docker Compose uses local containers and local networking.
- Generated transactions, users, correlation IDs, messages, incidents, and raw payloads are fake.
- The API and generator reject `prod` and `production` environment values.

## Features

- Synthetic fintech log generation for:
  - `payment-service`
  - `wallet-service`
  - `auth-service`
  - `card-service`
  - `notification-service`
- Periodic ingestion through `POST /api/logs/ingest`.
- PostgreSQL persistence with indexed query fields.
- Realistic log fields:
  - `timestamp`
  - `level`
  - `service`
  - `message`
  - `transactionId`
  - `userId`
  - `correlationId`
  - `environment`
  - `rawJson`
- Dashboard metrics:
  - total logs
  - logs in the last five minutes
  - high-severity count
  - error rate
  - active service count
  - service health
  - critical event stream
- Correlation-based trace filtering from the UI.
- Swagger/OpenAPI support for API inspection.

## Architecture

```mermaid
flowchart LR
    Generator["LogScope.Generator<br/>.NET Worker Service"] -->|POST /api/logs/ingest| API["LogScope.Api<br/>.NET 8 Minimal API"]
    UI["React Dashboard<br/>Vite + TypeScript"] -->|GET /api/logs<br/>GET /api/logs/summary| API
    API -->|SQL + Dapper| DB[("PostgreSQL<br/>logs table")]
```

## Technology Stack

| Layer | Technology |
| --- | --- |
| API | .NET 8 Web API, Minimal APIs |
| Data access | Dapper, Npgsql |
| Database | PostgreSQL 16 |
| Generator | .NET 8 Worker Service |
| Frontend | React, TypeScript, Vite |
| UI icons | Lucide React |
| Runtime orchestration | Docker Compose |

## Repository Structure

```text
.
├── docker-compose.yml
├── LogScope.sln
├── README.md
├── src
│   ├── LogScope.Api
│   │   ├── Data
│   │   ├── Models
│   │   ├── Dockerfile
│   │   └── Program.cs
│   └── LogScope.Generator
│       ├── Dockerfile
│       ├── FintechLogFactory.cs
│       ├── LogGeneratorWorker.cs
│       └── Program.cs
└── frontend
    ├── src
    │   ├── main.tsx
    │   └── styles.css
    ├── Dockerfile
    └── package.json
```

## Data Model

The API creates the `logs` table on startup if it does not exist.

```sql
create table if not exists logs (
    id bigserial primary key,
    timestamp timestamptz not null,
    level text not null,
    service text not null,
    message text not null,
    transaction_id text null,
    user_id text null,
    correlation_id text not null,
    environment text not null,
    raw_json jsonb not null,
    created_at timestamptz not null default now()
);
```

Indexes are created for the fields most commonly used by the dashboard and API filters:

```sql
create index if not exists ix_logs_timestamp on logs (timestamp desc);
create index if not exists ix_logs_service on logs (service);
create index if not exists ix_logs_level on logs (level);
create index if not exists ix_logs_correlation_id on logs (correlation_id);
```

## API Design

### `POST /api/logs/ingest`

Accepts one structured log entry and stores it in PostgreSQL.

Production-like environments are blocked:

- `prod`
- `production`

### `GET /api/logs`

Returns recent logs with optional filters.

Query parameters:

| Parameter | Description |
| --- | --- |
| `service` | Filter by service name |
| `level` | Filter by severity level |
| `environment` | Filter by environment |
| `take` | Limit result count, clamped between 1 and 500 |

### `GET /api/logs/{id}`

Returns a single log by ID.

### `GET /api/logs/correlation/{correlationId}`

Returns logs that share the same correlation ID. This is useful for trace-style debugging across service boundaries.

### `GET /api/logs/summary`

Returns aggregate operational data:

- total log count
- last-five-minute volume
- high-severity count
- warning count
- critical count
- active service count
- error rate percentage
- count by level
- count by service
- count by environment
- per-service health status

Service health is calculated from the last 15 minutes:

| Status | Rule |
| --- | --- |
| `critical` | at least one CRITICAL event |
| `degraded` | error rate is 15% or higher |
| `watch` | warning count is 5 or higher |
| `healthy` | none of the above |

## Fake Log Generator

`LogScope.Generator` is a .NET Worker Service. It periodically creates batches of synthetic fintech logs and writes them through the API ingestion endpoint by default.

The generator creates realistic operational attributes inside `rawJson`, including:

- `channel`
- `merchantId`
- `amount`
- `currency`
- `latencyMs`
- `httpStatus`
- `riskScore`
- `cardNetwork`
- `scenario`
- `incidentId`
- `retryAttempt`
- `region`
- `synthetic`
- `source`

### Incident Scenarios

Most logs represent baseline traffic, but the generator periodically emits incident-like patterns:

| Scenario | Service | Behavior |
| --- | --- | --- |
| `issuer-timeout-spike` | `payment-service` | elevated issuer timeout errors |
| `wallet-reconciliation-delay` | `wallet-service` | ledger reconciliation delays |
| `otp-failure-burst` | `auth-service` | increased OTP validation failures |
| `card-tokenization-degradation` | `card-service` | card network tokenization failures |
| `notification-provider-lag` | `notification-service` | notification delivery latency |

Incident logs increase WARN, ERROR, and CRITICAL probabilities and generate higher latency values.

## Dashboard

The React dashboard is intentionally operational rather than marketing-focused.

It includes:

- summary metric cards
- service, level, and environment filters
- free-text search across messages, transaction IDs, user IDs, correlation IDs, and raw JSON
- service health cards
- level and service distribution bars
- critical event stream
- recent log table
- raw JSON expansion
- correlation trace button

## Running The Project

Start the full stack:

```powershell
docker compose up --build
```

Open:

- Dashboard: http://localhost:5173
- Swagger: http://localhost:5080/swagger
- Health check: http://localhost:5080/health

Run in detached mode:

```powershell
docker compose up --build -d
```

Stop containers:

```powershell
docker compose down
```

View logs:

```powershell
docker compose logs -f
```

## Local Development Without Docker

You need a local PostgreSQL instance with a `logscope` database.

Run the API:

```powershell
dotnet run --project src/LogScope.Api/LogScope.Api.csproj
```

Run the generator:

```powershell
dotnet run --project src/LogScope.Generator/LogScope.Generator.csproj
```

Run the frontend:

```powershell
cd frontend
npm install
npm run dev
```

## Configuration

Important environment variables:

| Variable | Used by | Description |
| --- | --- | --- |
| `ConnectionStrings__Postgres` | API, generator | PostgreSQL connection string |
| `Generator__Mode` | generator | `Api` or `Postgres` |
| `Generator__ApiBaseUrl` | generator | API base URL |
| `Generator__IntervalSeconds` | generator | delay between batches |
| `Generator__BatchSize` | generator | generated logs per interval |
| `Generator__Environment` | generator | fake environment value |
| `Cors__AllowedOrigins__0` | API | allowed frontend origin |

## Validation

The project has been validated with:

```powershell
dotnet build .\LogScope.sln
```

and:

```powershell
cd frontend
pnpm run build
```

## Troubleshooting

### Docker command is not recognized

Install Docker Desktop and open a new terminal after installation.

### Docker Engine does not start

Docker Desktop on Windows requires WSL2. Run:

```powershell
wsl --install
```

Then restart Windows and start Docker Desktop again.

### Dashboard shows `API returned an unsuccessful response`

Check API logs:

```powershell
docker compose logs api --tail=120
```

Useful direct checks:

```text
http://localhost:5080/health
http://localhost:5080/api/logs
http://localhost:5080/api/logs/summary
```

### Frontend still shows an old version

Rebuild without cache:

```powershell
docker compose down
docker compose build --no-cache frontend
docker compose up
```

## Portfolio Notes

This project is intentionally scoped as a compact observability system rather than a generic CRUD app. The main engineering focus is:

- ingesting structured events
- preserving raw payloads
- querying logs efficiently
- exposing service-level health
- simulating realistic fintech incidents
- presenting operational state clearly in a dashboard

It can be extended with authentication, alert rules, pagination, OpenTelemetry traces, message queue ingestion, or long-term retention policies.
