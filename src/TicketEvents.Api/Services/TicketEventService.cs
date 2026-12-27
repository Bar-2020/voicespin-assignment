using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SQLitePCL;
using TicketEvents.Api.Contracts;
using TicketEvents.Api.Data;

namespace TicketEvents.Api.Services;

public sealed class TicketEventService(AppDbContext db, ILogger<TicketEventService> logger)
{
    internal async Task<EventResult> HandleAsync(TicketEventRequest request, CancellationToken ct)
    {
        var result = await ApplyAsync(request, ct);
        logger.LogInformation("Event {EventId} for ticket {TicketId}: {Result}",
            request.EventId, request.TicketId, result);
        return result;
    }

    private async Task<EventResult> ApplyAsync(TicketEventRequest request, CancellationToken ct)
    {
        var type = Enum.Parse<EventType>(request.Type);
        var status = Enum.Parse<TicketStatus>(request.Status);
        var occurredAt = new DateTimeOffset(request.OccurredAt!.Value.ToUniversalTime());

        // SQLite opens this with BEGIN IMMEDIATE, so writers run one at a time.
        // Another database would also need a concurrency token on Ticket.
        // Returning without a commit rolls everything back, including the event itself.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        db.TicketEvents.Add(new TicketEvent
        {
            EventId = request.EventId,
            TicketId = request.TicketId,
            CustomerId = request.CustomerId,
            Type = type,
            Status = status,
            Subject = request.Subject,
            OccurredAt = occurredAt
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqliteException { SqliteExtendedErrorCode: raw.SQLITE_CONSTRAINT_PRIMARYKEY })
        {
            return EventResult.Duplicate;
        }

        var ticket = await db.Tickets.FindAsync([request.TicketId], ct);
        var result = EventResult.Processed;

        if (type == EventType.Created)
        {
            if (ticket is not null)
                return EventResult.TicketAlreadyExists;

            db.Tickets.Add(new Ticket
            {
                TicketId = request.TicketId,
                CustomerId = request.CustomerId!,
                Subject = request.Subject!,
                Status = status,
                UpdatedAt = occurredAt
            });
        }
        else if (ticket is null)
        {
            return EventResult.TicketNotFound;
        }
        else if (occurredAt < ticket.UpdatedAt)
        {
            // A late event is recorded, but must not overwrite a newer status.
            result = EventResult.Stale;
        }
        else
        {
            ticket.Status = status;
            ticket.UpdatedAt = occurredAt;
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }
}
