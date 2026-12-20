# TributaFlow

Municipal tax management platform: bills, late-payment surcharges, citizen claims and an AI agent that proposes but never decides.

**C# · .NET 10 · ASP.NET Core · EF Core · Oracle · PL/SQL · React · TypeScript · xUnit · Docker · GitHub Actions**

> Demo project. The town (Vallmar), the people and the payments are invented. No real money moves.

![Bill with surcharge](docs/bill.png)

## What it does

| Role | Can do |
|---|---|
| Citizen | See and pay bills, open claims, upload documents |
| Agent | Take a claim, classify it, ask for documents, send it to a supervisor |
| Supervisor | Approve or reject, see the debt by phase, run the overdue batch |

## Business rules

- **Surcharges** of 5%, 10% or 20%, based on art. 28 and 62.5 of the Spanish General Tax Law. Simplified: no late-payment interest and no public holidays.
- **Four eyes:** the person who sends a claim cannot approve it.
- **No double refunds:** earlier refunds for the same bill are subtracted.
- **Closed claims cannot change.** The C# code checks it, and an Oracle trigger checks it again.
- **Optimistic concurrency:** if two people change the same data, the second one gets a 409.

## AI agent with human approval

![Assistant](docs/assistant.png)

1. The agent reads the claim and uses three **read-only tools**: bill, payments and documents.
2. It proposes a category, a next step and a draft reply.
3. C# rules check the proposal and correct it if a document is missing.
4. A person edits, approves or rejects it. Every proposal and decision is saved.

The tools accept no ids, so the model cannot ask for another citizen's data. The model never calculates money.

By default the app uses a free keyword engine, which is **not AI**. Set `AGENT_PROVIDER=Anthropic` and `AGENT_API_KEY` in `.env` to use a real model. This sends the claim text to the provider, so use invented data only.

## Run it

**With Docker and Oracle**

```bash
docker compose up --build
```

Open http://localhost:8080. The first start takes a few minutes.

**Quick mode with SQLite** (needs .NET 10 and Node 22)

```bash
cd web && npm ci && npm run build && cd ..
dotnet run --project src/TributaFlow.Api
```

Open http://localhost:5080.

| Demo user | Role |
|---|---|
| lucia@vallmar.test, marc@vallmar.test | Citizen |
| nora@vallmar.test, ivan@vallmar.test | Agent |
| tomas@vallmar.test | Supervisor |

Password for all of them: `Demo1234!`. Do not publish the app with these users without resetting the data often.

## Tests

```bash
dotnet test tests/TributaFlow.Tests
```

Service tests use a real SQLite database in memory. Oracle tests run when `ORACLE_TEST_CONNECTION` is set, as in GitHub Actions. One of them compares the C# and PL/SQL surcharge for many dates.

## Structure

```text
db/                     Oracle tables, PL/SQL package, triggers, example queries
src/TributaFlow.Api/
  Domain/               Business rules, without database or HTTP
  Services/             Use cases
  Agent/                AI agent and its tools
  Data/                 EF Core
  Controllers/          REST API
tests/                  xUnit
web/                    React + TypeScript
```
