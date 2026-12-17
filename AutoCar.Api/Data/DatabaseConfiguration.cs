using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AutoCar.Api.Data;

public static class DatabaseConfiguration
{
    public static bool IsPostgres(IConfiguration config) => config["Database:Provider"]?.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase) == true;

    public static IServiceCollection AddAutoCarDatabase(this IServiceCollection services, IConfiguration config)
    {
        var provider = config["Database:Provider"] ?? "SqlServer";
        if (provider.Equals("PostgreSQL", StringComparison.OrdinalIgnoreCase))
        {
            var connection = PostgresConnection(config);
            services.AddDbContext<PostgresDbContext>(o => ConfigurePostgres(o, connection));
            services.AddScoped<AppDbContext>(sp => sp.GetRequiredService<PostgresDbContext>());
        }
        else if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
            services.AddDbContext<AppDbContext>(o => o.UseSqlServer(config.GetConnectionString("DefaultConnection")));
        else throw new CloudOperationException("Database:Provider must be SqlServer or PostgreSQL.");
        return services;
    }

    public static string PostgresConnection(IConfiguration config)
    {
        // Keep Cloud configuration separate so an old local SQL Server setting cannot win accidentally.
        var value = config.GetConnectionString("SupabaseConnection");
        if (string.IsNullOrWhiteSpace(value))
            throw new CloudOperationException("Configure ConnectionStrings:SupabaseConnection using local settings or User Secrets.");
        NpgsqlConnectionStringBuilder connection;
        try { connection = new(value); }
        catch (ArgumentException) { throw new CloudOperationException("SupabaseConnection is not a valid Npgsql connection string."); }
        if (string.IsNullOrWhiteSpace(connection.Host) || string.IsNullOrWhiteSpace(connection.Database) ||
            string.IsNullOrWhiteSpace(connection.Username) || string.IsNullOrWhiteSpace(connection.Password) || connection.Password.Contains("YOUR_", StringComparison.Ordinal))
            throw new CloudOperationException("Fill in SupabaseConnection locally, including the database password.");
        if (connection.SslMode is not (SslMode.Require or SslMode.VerifyCA or SslMode.VerifyFull))
            throw new CloudOperationException("PostgreSQL requires SSL Mode=Require or certificate verification.");
        connection.Pooling = true;
        connection.MinPoolSize = 0;
        connection.MaxPoolSize = Math.Clamp(config.GetValue("Database:MaxPoolSize", 5), 1, 20);
        connection.Timeout = 15;
        connection.CommandTimeout = 30;
        connection.IncludeErrorDetail = false;
        connection.PersistSecurityInfo = false;
        connection.ApplicationName = "AutoCar.Api";
        return connection.ConnectionString;
    }

    public static void ConfigurePostgres(DbContextOptionsBuilder options, string connection) =>
        // No automatic execution retries. Business transactions use Serializable and return 409 on contention.
        options.UseNpgsql(connection, pg => pg.MigrationsHistoryTable("__EFMigrationsHistory", PostgresDbContext.Schema));
}
