namespace TicketEvents.Api.Contracts;

public sealed record TicketResponse(
    string TicketId,
    string CustomerId,
    string Subject,
    string Status,
    DateTimeOffset UpdatedAt);
