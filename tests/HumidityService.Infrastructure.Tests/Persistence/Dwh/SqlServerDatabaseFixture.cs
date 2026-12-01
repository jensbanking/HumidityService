using HumidityService.Infrastructure.Persistence.Dwh;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace HumidityService.Infrastructure.Tests.Persistence.Dwh;

/// <summary>
/// A throwaway warehouse database on a real SQL Server, created with the Danish collation and migrated, then
/// dropped after the tests. The server comes from <c>DWH_TEST_SQL</c> (a connection string without a database;
/// default: the local default instance). Without a reachable server the tests are skipped, unless
/// <c>DWH_TEST_SQL_REQUIRED=true</c> (CI), where they fail instead.
/// </summary>
public sealed class SqlServerDatabaseFixture : IAsyncLifetime
{
    private const string DefaultServer = "Server=localhost;Integrated Security=True;TrustServerCertificate=True;";

    private readonly string _serverConnectionString;
    private readonly bool _required;
    private readonly string _databaseName = $"HumidityDwhTest_{Guid.NewGuid():N}";
    private string? _unavailableReason;

    /// <summary>Initializes the fixture from the environment.</summary>
    public SqlServerDatabaseFixture()
    {
        _serverConnectionString = Environment.GetEnvironmentVariable("DWH_TEST_SQL") is { Length: > 0 } server ? server : DefaultServer;
        _required = string.Equals(Environment.GetEnvironmentVariable("DWH_TEST_SQL_REQUIRED"), "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The test database's connection string.</summary>
    public string ConnectionString => new SqlConnectionStringBuilder(_serverConnectionString) { InitialCatalog = _databaseName }.ConnectionString;

    /// <inheritdoc />
    public async ValueTask InitializeAsync()
    {
        try
        {
            await ExecuteOnMasterAsync($"CREATE DATABASE [{_databaseName}] COLLATE Danish_Norwegian_CI_AS;");
        }
        catch (SqlException ex) when (!_required)
        {
            _unavailableReason = $"No SQL Server for the warehouse tests ({ex.Message}). Set DWH_TEST_SQL to run them.";
            return;
        }

        await using var context = CreateContext();
        await context.Database.MigrateAsync();
    }

    /// <summary>Skips the calling test when no SQL Server is reachable.</summary>
    public void SkipIfUnavailable() => Assert.SkipWhen(_unavailableReason is not null, _unavailableReason ?? string.Empty);

    /// <summary>Creates a context on the test database, configured like the application's.</summary>
    public HumidityDwhContext CreateContext()
    {
        var builder = new DbContextOptionsBuilder<HumidityDwhContext>();
        HumidityDwhSqlServer.Configure(builder, ConnectionString);
        return new HumidityDwhContext(builder.Options);
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        if (_unavailableReason is null)
        {
            SqlConnection.ClearAllPools();
            await ExecuteOnMasterAsync($"ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_databaseName}];");
        }
    }

    private async Task ExecuteOnMasterAsync(string sql)
    {
        var master = new SqlConnectionStringBuilder(_serverConnectionString) { InitialCatalog = "master", ConnectTimeout = 5 };
        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync();
        await using var command = new SqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }
}
