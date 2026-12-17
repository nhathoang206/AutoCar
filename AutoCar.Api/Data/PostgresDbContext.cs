using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AutoCar.Api.Data;

public sealed class PostgresDbContext(DbContextOptions<PostgresDbContext> options) : AppDbContext(options)
{
    public const string Schema = "autocar";
    public const string VersionDefault = "decode(md5(random()::text || clock_timestamp()::text), 'hex')";

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema(Schema);
        b.UseIdentityByDefaultColumns();
        var utc = new ValueConverter<DateTimeOffset, DateTimeOffset>(v => v.ToUniversalTime(), v => v.ToUniversalTime());
        foreach (var entity in b.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                // A deterministic ICU collation keeps Unicode case handling consistent across server locales.
                if (property.ClrType == typeof(string)) property.SetCollation("und-x-icu");
                if ((Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(DateTimeOffset))
                {
                    property.SetValueConverter(utc);
                    property.SetColumnType("timestamp with time zone");
                }
                if (property.Name == "RowVersion")
                {
                    // Database triggers cover EF updates, bulk updates and changes made by other API instances.
                    property.SetColumnType("bytea");
                    property.ValueGenerated = ValueGenerated.OnAddOrUpdate;
                    property.SetDefaultValueSql(VersionDefault);
                    property.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
                    property.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);
                }
            }
        }
    }
}

// Offline scaffolding only. This factory never reads local credentials or opens a connection.
public sealed class PostgresDesignFactory : IDesignTimeDbContextFactory<PostgresDbContext>
{
    public PostgresDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<PostgresDbContext>();
        DatabaseConfiguration.ConfigurePostgres(options, "Host=localhost;Database=autocar_design;Username=design;Password=design;SSL Mode=Require");
        return new(options.Options);
    }
}
