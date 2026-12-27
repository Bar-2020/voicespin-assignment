# Ticket Events API

An ASP.NET Core service that receives ticket events from a CRM, blocks duplicates and keeps the current state of each ticket in SQLite.

## Run

You only need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```shell
dotnet run --project src/TicketEvents.Api
```

The API starts on `http://localhost:5039` and creates its database by itself.

## Test

```shell
dotnet test
```

To try it by hand, send the ready-made requests in [TicketEvents.http](src/TicketEvents.Api/TicketEvents.http) from Visual Studio, Rider, or VS Code with the REST Client extension.

## API

`GET /api/tickets/{ticketId}` returns the ticket, or 404.

`POST /api/ticket-events` takes one event:

```json
{
  "eventId": "evt-1001",
  "ticketId": "T-501",
  "customerId": "C-100",
  "type": "Created",
  "status": "Open",
  "subject": "Customer cannot log in",
  "occurredAt": "2026-10-20T10:30:00Z"
}
```

| Response | When |
|---|---|
| 200 `Processed` | The event was saved and the ticket was created or updated |
| 200 `Duplicate` | This `eventId` was already processed, nothing changed |
| 200 `Stale` | The event is older than the last update: saved, but the ticket did not change |
| 400 | A field is missing or has an invalid value |
| 404 | A status change for a ticket that does not exist |
| 409 | A second `Created` for the same ticket |

## What was completed

- Part A: [ANSWERS.md](ANSWERS.md) (in Hebrew)
- Part B: all requirements, with 24 integration tests
- Part C: [AI_USAGE.md](AI_USAGE.md) (in Hebrew)

## Decisions

- **Duplicates:** `EventId` is the primary key. The event is inserted first and the database rejects a repeat, so there is no gap between checking and saving, even with parallel requests.
- **One transaction:** the event and the ticket are saved together or not at all. After a 404 or 409 nothing is saved, so the event can be sent again.
- **Late events:** the brief only promises that `Created` comes first, so an old status change must not overwrite a newer one.
- **Strict input:** `type` and `status` must match exactly, and `occurredAt` must include a time zone.
- **SQLite:** nothing to install. It runs one write at a time, so another database would also need a concurrency token on the ticket.
- **No queue:** the work is done inside the request, so the API returns 200. The design in Part A uses a queue and returns 202.
- **Real tests:** they send HTTP requests to the real API with a real SQLite file, because a mock would not prove that the database blocks duplicates.

## My calls while working with AI

- **Private first:** every class is `internal` unless something requires it to be `public`. I had the .NET analyzers check this before each code commit.
- **Keep it small:** a `.http` file instead of Swagger or Postman, and no extra ID rules or tests for values a CRM would not send.
- **Part B on its own terms:** I questioned the assumption that the code must copy the Part A design, and an unneeded field was dropped.
- **Late events:** I chose to keep this check, although the brief does not ask for it.

## Limits

- No authentication.
- The database is created with `EnsureCreated`, without migrations.
- An event dated far in the future blocks later updates to that ticket.
