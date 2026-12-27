using System.ComponentModel.DataAnnotations;
using TicketEvents.Api.Data;

namespace TicketEvents.Api.Contracts;

public sealed class TicketEventRequest : IValidatableObject
{
    [Required]
    [RegularExpression(@"[^\p{C}]+", ErrorMessage = "EventId must not contain control characters.")]
    public string EventId { get; init; } = null!;

    [Required]
    [RegularExpression(@"[^\p{C}/]+", ErrorMessage = "TicketId must not contain control characters or '/'.")]
    public string TicketId { get; init; } = null!;

    public string? CustomerId { get; init; }

    [Required]
    public EventType? Type { get; init; }

    [Required]
    public TicketStatus? Status { get; init; }

    public string? Subject { get; init; }

    // DateTime and not DateTimeOffset, because its Kind shows whether the sender included a time zone.
    [Required]
    public DateTime? OccurredAt { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (OccurredAt is { Kind: DateTimeKind.Unspecified })
            yield return new ValidationResult(
                "OccurredAt must include a time zone, for example 2026-10-20T10:30:00Z.", [nameof(OccurredAt)]);

        if (Type == EventType.Created)
        {
            if (Status != TicketStatus.Open)
                yield return new ValidationResult("A Created event must have status Open.", [nameof(Status)]);
            if (string.IsNullOrWhiteSpace(CustomerId))
                yield return new ValidationResult("A Created event must have a customerId.", [nameof(CustomerId)]);
            if (string.IsNullOrWhiteSpace(Subject))
                yield return new ValidationResult("A Created event must have a subject.", [nameof(Subject)]);
        }
        else if (Status == TicketStatus.Open)
        {
            yield return new ValidationResult(
                "A StatusChanged event must have status InProgress or Resolved.", [nameof(Status)]);
        }
    }
}
