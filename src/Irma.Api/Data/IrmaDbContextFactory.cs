using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Irma.Api.Data;

/// <summary>Used by dotnet-ef and the migration bundle; the connection string is overridable.</summary>
internal sealed class IrmaDbContextFactory : IDesignTimeDbContextFactory<IrmaDbContext>
{
    public IrmaDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__irma")
            ?? "Server=(localdb)\\MSSQLLocalDB;Database=irma;Trusted_Connection=True;TrustServerCertificate=True";

        var options = new DbContextOptionsBuilder<IrmaDbContext>()
            .UseSqlServer(connectionString, sql => sql.UseNetTopologySuite())
            .Options;

        return new IrmaDbContext(options);
    }
}
