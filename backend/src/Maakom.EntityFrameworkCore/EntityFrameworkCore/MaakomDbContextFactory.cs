using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace Maakom.EntityFrameworkCore;

/// <summary>
/// Design-time factory used by "dotnet ef" to create migrations. Migration generation does not open a database
/// connection, so no credentials are needed; set MAAKOM_DESIGN_CONNECTION to point at a real database if required.
/// </summary>
public class MaakomDbContextFactory : IDesignTimeDbContextFactory<MaakomDbContext>
{
    public MaakomDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("MAAKOM_DESIGN_CONNECTION")
                         ?? new NpgsqlConnectionStringBuilder { Host = "localhost", Port = 5433, Database = "maakom", Username = "maakom" }.ConnectionString;
        var builder = new DbContextOptionsBuilder<MaakomDbContext>()
            .UseNpgsql(connection, o => o.UseNetTopologySuite());
        return new MaakomDbContext(builder.Options);
    }
}
