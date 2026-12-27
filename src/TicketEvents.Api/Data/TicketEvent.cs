using System.ComponentModel.DataAnnotations;

namespace TicketEvents.Api.Data;

internal sealed class TicketEvent
{
    // The primary key is what blocks duplicate events.
    [Key]
    public required string EventId { get; init; }
    public required string TicketId { get; init; }
    public string? CustomerId { get; init; }
    public EventType Type { get; init; }
    public TicketStatus Status { get; init; }
    public string? Subject { get; init; }
    public DateTimeOffset OccurredAt { get; init; }
}
