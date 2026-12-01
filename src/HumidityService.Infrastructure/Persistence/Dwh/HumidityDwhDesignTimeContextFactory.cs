using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace HumidityService.Infrastructure.Persistence.Dwh;

/// <summary>
/// Creates <see cref="HumidityDwhContext"/> for the <c>dotnet ef</c> tools, so migrations can be added
/// without starting the Function host. Adding a migration needs no database; applying one uses the
/// connection string in the <c>SqlConnectionString</c> environment variable, or a local SQL Server.
/// </summary>
public sealed class HumidityDwhDesignTimeContextFactory : IDesignTimeDbContextFactory<HumidityDwhContext>
{
    /// <summary>The connection string used when <c>SqlConnectionString</c> isn't set: the local default instance.</summary>
    public const string LocalConnectionString =
        "Server=localhost;Database=HumidityDwh;Trusted_Connection=True;TrustServerCertificate=True;";

    /// <inheritdoc />
    public HumidityDwhContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(HumidityDwhSqlServer.ConnectionStringKey);
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            connectionString = LocalConnectionString;
        }

        var builder = new DbContextOptionsBuilder<HumidityDwhContext>();
        HumidityDwhSqlServer.Configure(builder, connectionString);
        return new HumidityDwhContext(builder.Options);
    }
}
