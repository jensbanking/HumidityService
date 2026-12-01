using Microsoft.EntityFrameworkCore;

namespace HumidityService.Infrastructure.Persistence.Dwh;

/// <summary>
/// The SQL Server settings for <see cref="HumidityDwhContext"/>, shared by the application's DI
/// registration and the design-time factory used by <c>dotnet ef</c>.
/// </summary>
public static class HumidityDwhSqlServer
{
    /// <summary>Configuration key of the warehouse connection string (a Key Vault reference in Azure).</summary>
    public const string ConnectionStringKey = "SqlConnectionString";

    /// <summary>Name of the table recording applied migrations, kept in the warehouse schema.</summary>
    public const string MigrationsHistoryTable = "__EFMigrationsHistory";

    /// <summary>How many times a transient SQL failure is retried.</summary>
    public const int MaxRetryCount = 5;

    /// <summary>The longest wait between two retries.</summary>
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Points <paramref name="builder"/> at SQL Server with transient-failure retries (which also cover a
    /// serverless database resuming from auto-pause) and the migrations history table in the <c>dwh</c> schema.
    /// </summary>
    /// <param name="builder">The options builder to configure.</param>
    /// <param name="connectionString">The warehouse connection string.</param>
    /// <returns>The same builder.</returns>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder builder, string connectionString) =>
        builder.UseSqlServer(connectionString, sql => sql
            .EnableRetryOnFailure(MaxRetryCount, MaxRetryDelay, errorNumbersToAdd: null)
            .MigrationsHistoryTable(MigrationsHistoryTable, HumidityDwhContext.Schema));
}
