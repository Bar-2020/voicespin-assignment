using Microsoft.AspNetCore.Mvc;
using TicketEvents.Api.Contracts;
using TicketEvents.Api.Data;

namespace TicketEvents.Api.Controllers;

[ApiController]
[Route("api/tickets")]
public sealed class TicketsController(AppDbContext db) : ControllerBase
{
    [HttpGet("{ticketId}")]
    public async Task<ActionResult<TicketResponse>> Get(string ticketId, CancellationToken ct)
    {
        var ticket = await db.Tickets.FindAsync([ticketId], ct);
        if (ticket is null)
            return NotFound();

        return new TicketResponse(
            ticket.TicketId, ticket.CustomerId, ticket.Subject, ticket.Status.ToString(), ticket.UpdatedAt);
    }
}
