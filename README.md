# finpulse

real-time financial analysis and forecasting for smes, built entirely on the .net ecosystem.

> 🚧 in development · graduation project, çomü computer engineering

## what it does

working today:

- exchange rates from the central bank of türkiye (tcmb evds) with history charts, refreshed in the background and cached in redis
- income / expense records with filtering, paging and per-transaction exchange rates
- fx liability and receivable positions valued in try
- period summaries (day / week / month) and category breakdowns
- cash planning inputs: opening balance and minimum cash buffer, recurring or one-off planned payments and collections
- monthly budgets per expense category with usage tracking
- customers, suppliers and invoices with payment delay statistics
- manager dashboard; manager and viewer roles

planned:

- cash flow forecasts for the next 30 / 60 / 90 days, and a daily cash calendar with a crunch-date warning
- what-if scenarios (currency shocks, new recurring costs, late collections) and rule-based suggestions
- anomaly detection on daily cash flow
- live updates over signalr
- inflation-adjusted (real) reports
- ask questions about your finances in plain language

## research question

can a .net shop run these analyses without leaving its own ecosystem and still get results close to python? ml.net models (ssa and a calendar-aware regression) are compared against prophet on real daily cash flow data from 54 smes.

## tech stack

- backend: .net 10 · asp.net core minimal apis · clean architecture · ef core · postgresql · redis · jwt with refresh tokens · fluentvalidation · serilog
- frontend: angular 21 · echarts
- planned: signalr · ml.net · microsoft agent framework
- testing and comparison: xunit · testcontainers · python + prophet
- infrastructure: docker

## repository structure

- `src/` – .net solution
  - `FinPulse.Domain` – entities and business rules
  - `FinPulse.Application` – use cases (commands, queries, validators)
  - `FinPulse.Infrastructure` – ef core, tcmb evds client, redis cache, background jobs
  - `FinPulse.Api` – http endpoints
  - `FinPulse.DemoData` – deterministic demo data generator and seeder
- `tests/` – unit tests and integration tests (real postgresql in testcontainers)
- `client/` – angular frontend
- `ml-python/` – python / prophet baseline for the forecast comparison
- `experiments/` – small learning projects (ml.net sandbox)
- `docs/` – design decisions and report notes

## running locally

requirements: .net 10 sdk, node.js, docker.

1. start postgresql and redis:

   ```sh
   cp .env.example .env    # then set POSTGRES_PASSWORD
   docker compose up -d
   ```

2. set the api secrets. they live in user-secrets, never in the repo:

   ```sh
   cd src/FinPulse.Api
   dotnet user-secrets set "ConnectionStrings:FinPulse" "Host=localhost;Port=5432;Database=finpulse;Username=finpulse;Password=<your password>"
   dotnet user-secrets set "Jwt:SigningKey" "<base64 string of at least 32 random bytes>"
   dotnet user-secrets set "Evds:ApiKey" "<your tcmb evds key>"   # optional in development
   cd ../..
   ```

   development uses simulated exchange rates. the evds key is only needed for real tcmb data.

3. create the database:

   ```sh
   dotnet tool restore
   dotnet ef database update --project src/FinPulse.Infrastructure --startup-project src/FinPulse.Api
   ```

4. optionally load the demo company. it prints the demo users' passwords once:

   ```sh
   DOTNET_ENVIRONMENT=Development dotnet run --project src/FinPulse.DemoData
   ```

5. run the api (http://localhost:5282, interactive api reference at `/scalar` in development) and the frontend (http://localhost:4200, proxies `/api` to the api):

   ```sh
   dotnet run --project src/FinPulse.Api
   cd client && npm install && npm start
   ```

## tests

```sh
dotnet test tests/FinPulse.UnitTests
dotnet test tests/FinPulse.IntegrationTests   # needs docker running
cd client && npx ng test --watch=false
```
