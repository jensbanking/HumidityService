using HumidityService.Infrastructure.Persistence.Dwh;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HumidityService.Infrastructure.Tests.Persistence.Dwh;

// Tests in one class run one at a time, and no other test reads this environment variable.
public sealed class HumidityDwhDesignTimeContextFactoryTests : IDisposable
{
    private readonly string? _original = Environment.GetEnvironmentVariable(HumidityDwhSqlServer.ConnectionStringKey);

    public void Dispose() => Environment.SetEnvironmentVariable(HumidityDwhSqlServer.ConnectionStringKey, _original);

    [Fact]
    public void CreateDbContext_WithEnvironmentVariable_UsesIt()
    {
        Environment.SetEnvironmentVariable(HumidityDwhSqlServer.ConnectionStringKey, "Server=env;Database=Dwh;");

        using var context = new HumidityDwhDesignTimeContextFactory().CreateDbContext([]);

        var connection = new SqlConnectionStringBuilder(context.Database.GetConnectionString());
        Assert.Equal("env", connection.DataSource);
        Assert.Equal("Dwh", connection.InitialCatalog);
    }

    [Fact]
    public void CreateDbContext_WithoutEnvironmentVariable_UsesLocalServer()
    {
        Environment.SetEnvironmentVariable(HumidityDwhSqlServer.ConnectionStringKey, null);

        using var context = new HumidityDwhDesignTimeContextFactory().CreateDbContext([]);

        var connection = new SqlConnectionStringBuilder(context.Database.GetConnectionString());
        Assert.Equal("localhost", connection.DataSource);
        Assert.Equal("HumidityDwh", connection.InitialCatalog);
        Assert.True(connection.IntegratedSecurity);
    }
}
