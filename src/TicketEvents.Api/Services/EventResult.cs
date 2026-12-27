namespace TicketEvents.Api.Services;

internal enum EventResult
{
    Processed,
    Duplicate,
    Stale,
    TicketNotFound,
    TicketAlreadyExists
}
