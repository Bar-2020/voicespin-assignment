using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TicketEvents.Api.Contracts;
using TicketEvents.Api.Data;

namespace TicketEvents.Tests;

public sealed class TicketEventsTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public TicketEventsTests() => _client = _factory.CreateClient();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Same_event_id_twice_changes_the_ticket_only_once()
    {
        await PostAsync(Created("evt-1"));
        Assert.Equal("Processed", await PostAsync(StatusChanged("evt-2", "InProgress", "2026-10-20T11:00:00Z")));

        // Different content and a later time: only the eventId can block this one.
        Assert.Equal("Duplicate", await PostAsync(StatusChanged("evt-2", "Resolved", "2026-10-20T12:00:00Z")));

        await AssertTicketAsync("InProgress", "2026-10-20T11:00:00Z");
        Assert.Equal(["evt-1", "evt-2"], await SavedEventIdsAsync());
    }

    [Fact]
    public async Task Same_event_id_in_parallel_is_processed_once()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => PostAsync(Created("evt-1"))));

        Assert.Single(results, "Processed");
        Assert.Equal(9, results.Count(r => r == "Duplicate"));
        Assert.Equal(["evt-1"], await SavedEventIdsAsync());
    }

    [Theory]
    [InlineData("Created", "eventId", null)]
    [InlineData("Created", "ticketId", " ")]
    [InlineData("Created", "eventId", "evt-2\nfake log line")]
    [InlineData("Created", "ticketId", "T/1")]
    [InlineData("Created", "customerId", null)]
    [InlineData("Created", "subject", null)]
    [InlineData("Created", "occurredAt", null)]
    [InlineData("Created", "occurredAt", "yesterday")]
    [InlineData("StatusChanged", "occurredAt", "2026-10-20T11:00:00")]
    [InlineData("Created", "type", null)]
    [InlineData("Created", "type", "Deleted")]
    [InlineData("Created", "status", "InProgress")]
    [InlineData("StatusChanged", "status", null)]
    [InlineData("StatusChanged", "status", "Closed")]
    [InlineData("StatusChanged", "status", "Open")]
    [InlineData("StatusChanged", "status", 1)]
    [InlineData("StatusChanged", "status", "Open, InProgress")]
    public async Task Invalid_event_is_rejected_and_not_saved(string type, string field, object? value)
    {
        await PostAsync(Created("evt-1"));
        var invalid = type == "Created"
            ? Created("evt-2")
            : StatusChanged("evt-2", "InProgress", "2026-10-20T11:00:00Z");
        invalid[field] = JsonSerializer.SerializeToNode(value);

        var response = await _client.PostAsJsonAsync("/api/ticket-events", invalid);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertTicketAsync("Open", "2026-10-20T10:30:00Z");
        Assert.Equal(["evt-1"], await SavedEventIdsAsync());
    }

    [Fact]
    public async Task Older_event_is_saved_but_does_not_overwrite_a_newer_status()
    {
        await PostAsync(Created("evt-1"));
        await PostAsync(StatusChanged("evt-3", "Resolved", "2026-10-20T12:00:00Z"));

        Assert.Equal("Stale", await PostAsync(StatusChanged("evt-2", "InProgress", "2026-10-20T11:00:00Z")));

        await AssertTicketAsync("Resolved", "2026-10-20T12:00:00Z");
        Assert.Equal(["evt-1", "evt-2", "evt-3"], await SavedEventIdsAsync());
    }

    [Fact]
    public async Task Status_change_at_the_same_moment_as_the_creation_is_applied()
    {
        await PostAsync(Created("evt-1"));

        // 13:30+03:00 is the same moment as 10:30Z.
        Assert.Equal("Processed", await PostAsync(StatusChanged("evt-2", "InProgress", "2026-10-20T13:30:00+03:00")));

        await AssertTicketAsync("InProgress", "2026-10-20T10:30:00Z");
    }

    [Fact]
    public async Task Status_change_for_a_missing_ticket_can_be_sent_again_later()
    {
        var statusChanged = StatusChanged("evt-2", "InProgress", "2026-10-20T11:00:00Z");

        var response = await _client.PostAsJsonAsync("/api/ticket-events", statusChanged);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await SavedEventIdsAsync());

        await PostAsync(Created("evt-1"));
        Assert.Equal("Processed", await PostAsync(statusChanged));
    }

    [Fact]
    public async Task Second_created_event_does_not_reset_an_existing_ticket()
    {
        await PostAsync(Created("evt-1"));
        await PostAsync(StatusChanged("evt-2", "Resolved", "2026-10-20T11:00:00Z"));

        var response = await _client.PostAsJsonAsync("/api/ticket-events", Created("evt-3"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        await AssertTicketAsync("Resolved", "2026-10-20T11:00:00Z");
        Assert.Equal(["evt-1", "evt-2"], await SavedEventIdsAsync());
    }

    [Fact]
    public async Task Unknown_ticket_returns_not_found()
    {
        var response = await _client.GetAsync("/api/tickets/T-404");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static JsonObject Created(string eventId) => new()
    {
        ["eventId"] = eventId,
        ["ticketId"] = "T-501",
        ["customerId"] = "C-100",
        ["type"] = "Created",
        ["status"] = "Open",
        ["subject"] = "Customer cannot log in",
        ["occurredAt"] = "2026-10-20T10:30:00Z"
    };

    private static JsonObject StatusChanged(string eventId, string status, string occurredAt) => new()
    {
        ["eventId"] = eventId,
        ["ticketId"] = "T-501",
        ["type"] = "StatusChanged",
        ["status"] = status,
        ["occurredAt"] = occurredAt
    };

    private async Task<string?> PostAsync(JsonObject ticketEvent)
    {
        var response = await _client.PostAsJsonAsync("/api/ticket-events", ticketEvent);
        response.EnsureSuccessStatusCode();
        return (string?)(await response.Content.ReadFromJsonAsync<JsonObject>())!["result"];
    }

    private async Task AssertTicketAsync(string status, string updatedAt) => Assert.Equal(
        new TicketResponse("T-501", "C-100", "Customer cannot log in", status, DateTimeOffset.Parse(updatedAt)),
        await _client.GetFromJsonAsync<TicketResponse>("/api/tickets/T-501"));

    private async Task<List<string>> SavedEventIdsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await db.Database
            .SqlQuery<string>($"SELECT EventId AS Value FROM TicketEvents ORDER BY EventId")
            .ToListAsync();
    }
}
