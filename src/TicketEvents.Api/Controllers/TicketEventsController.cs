using Microsoft.AspNetCore.Mvc;
using TicketEvents.Api.Contracts;
using TicketEvents.Api.Services;

namespace TicketEvents.Api.Controllers;

[ApiController]
[Route("api/ticket-events")]
public sealed class TicketEventsController(TicketEventService service) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Post(TicketEventRequest request, CancellationToken ct)
    {
        var result = await service.HandleAsync(request, ct);

        return result switch
        {
            EventResult.TicketNotFound => Problem(
                statusCode: StatusCodes.Status404NotFound,
                detail: $"Ticket '{request.TicketId}' was not found."),
            EventResult.TicketAlreadyExists => Problem(
                statusCode: StatusCodes.Status409Conflict,
                detail: $"Ticket '{request.TicketId}' already exists."),
            _ => Ok(new { result = result.ToString() })
        };
    }
}
