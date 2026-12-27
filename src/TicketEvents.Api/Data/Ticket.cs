namespace TicketEvents.Api.Data;

internal sealed class Ticket
{
    public required string TicketId { get; init; }
    public required string CustomerId { get; init; }
    public required string Subject { get; init; }
    public TicketStatus Status { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
