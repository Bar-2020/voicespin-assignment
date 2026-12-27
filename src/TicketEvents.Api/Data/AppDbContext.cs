using Microsoft.EntityFrameworkCore;

namespace TicketEvents.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    internal DbSet<Ticket> Tickets => Set<Ticket>();
    internal DbSet<TicketEvent> TicketEvents => Set<TicketEvent>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<Enum>().HaveConversion<string>();
}
