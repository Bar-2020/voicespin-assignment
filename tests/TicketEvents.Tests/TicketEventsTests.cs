using System.Net.Http.Json;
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
