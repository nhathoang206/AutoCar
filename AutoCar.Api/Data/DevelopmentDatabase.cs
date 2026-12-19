using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AutoCar.Api.Data;

public static class DevelopmentDatabase
{
    public static async Task Initialize(IServiceProvider services, IConfiguration config,
        IHostEnvironment environment, string webRoot)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("Demo database initialization requires Development.");

        var db = services.GetRequiredService<AppDbContext>();
        if (!db.Database.IsSqlServer())
            throw new InvalidOperationException("Development demo initialization is SQL Server only. Use explicit Cloud maintenance commands for PostgreSQL.");
        var connection = new SqlConnectionStringBuilder(db.Database.GetConnectionString());
        if (string.IsNullOrWhiteSpace(connection.DataSource) || string.IsNullOrWhiteSpace(connection.InitialCatalog))
            throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection with a server and database.");

        // EF Core 8 needs a lock before migrating, including when the target database is absent.
        var lockName = $"AutoCar:Initialize:{connection.InitialCatalog.ToUpperInvariant()}";
        connection.InitialCatalog = "master";
        connection.Pooling = false;
        connection.ConnectRetryCount = 0;
        await using var lockConnection = new SqlConnection(connection.ConnectionString);
        await lockConnection.OpenAsync();
        await using var command = lockConnection.CreateCommand();
        command.CommandTimeout = 65;
        command.CommandText = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = @name, @LockMode = 'Exclusive',
                @LockOwner = 'Session', @LockTimeout = 60000;
            SELECT @result;
            """;
        command.Parameters.Add("@name", SqlDbType.NVarChar, 255).Value = lockName;
        if (await command.ExecuteScalarAsync() is not int result || result < 0)
            throw new InvalidOperationException("Could not acquire the AutoCar database initialization lock.");

        await db.Database.MigrateAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await SeedData.Run(services, config);
        await AutoCar.Api.Services.OrderDocumentRecords.BackfillMissing(db);
        await ModelPhotoSeed.Run(db, webRoot);
        await transaction.CommitAsync();
    }
}
