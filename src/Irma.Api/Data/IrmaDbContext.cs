using Irma.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Data;

public class IrmaDbContext(DbContextOptions<IrmaDbContext> options) : DbContext(options)
{
    public DbSet<Person> People => Set<Person>();

    public DbSet<StatusChange> StatusChanges => Set<StatusChange>();

    public DbSet<Event> Events => Set<Event>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(IrmaDbContext).Assembly);
}
