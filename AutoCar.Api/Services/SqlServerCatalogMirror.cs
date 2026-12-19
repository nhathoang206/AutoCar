using System.Data;
using AutoCar.Api.Data;
using AutoCar.Api.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AutoCar.Api.Services;

public sealed class CatalogMirrorSettings
{
    public bool Enabled { get; init; }
    public int IntervalSeconds { get; init; } = 15;
    public string ConnectionString { get; init; } = "";

    public static CatalogMirrorSettings Read(IConfiguration config)
    {
        if (!config.GetValue<bool>("SqlServerMirror:Enabled")) return new();
        if (!DatabaseConfiguration.IsPostgres(config))
            throw new CloudOperationException("SQL Server mirroring requires PostgreSQL as the primary database.");
        var connection = config.GetConnectionString("SqlServerMirror");
        if (string.IsNullOrWhiteSpace(connection))
            throw new CloudOperationException("Configure ConnectionStrings:SqlServerMirror explicitly before enabling the mirror.");
        SqlConnectionStringBuilder parsed;
        try { parsed = new(connection); }
        catch (ArgumentException) { throw new CloudOperationException("SqlServerMirror is not a valid SQL Server connection string."); }
        if (string.IsNullOrWhiteSpace(parsed.DataSource) || string.IsNullOrWhiteSpace(parsed.InitialCatalog) ||
            new[] { "master", "model", "msdb", "tempdb" }.Contains(parsed.InitialCatalog, StringComparer.OrdinalIgnoreCase))
            throw new CloudOperationException("SQL Server mirroring requires an existing application database, not a system database.");
        parsed.ConnectTimeout = 5;
        parsed.PersistSecurityInfo = false;
        parsed.ApplicationName = "AutoCar.CatalogMirror";
        return new()
        {
            Enabled = true,
            IntervalSeconds = Math.Clamp(config.GetValue("SqlServerMirror:IntervalSeconds", 15), 5, 300),
            ConnectionString = parsed.ConnectionString
        };
    }
}

public sealed record CatalogMirrorSnapshot(
    IReadOnlyList<Brand> Brands, IReadOnlyList<CarModel> Models, IReadOnlyList<CarVariant> Cars,
    IReadOnlyList<CarInventory> Inventories, IReadOnlyList<CarImage> Images)
{
    public IReadOnlyList<AppUser> Users { get; init; } = [];
    public IReadOnlyList<Order> Orders { get; init; } = [];
    public IReadOnlyList<OrderItem> OrderItems { get; init; } = [];
    public IReadOnlyList<OrderHistory> OrderHistories { get; init; } = [];
    public IReadOnlyList<Payment> Payments { get; init; } = [];
    public IReadOnlyList<Invoice> Invoices { get; init; } = [];
    public IReadOnlyList<InvoiceItem> InvoiceItems { get; init; } = [];
    public IReadOnlyList<PurchaseContract> PurchaseContracts { get; init; } = [];
    public IReadOnlyList<PurchaseContractItem> PurchaseContractItems { get; init; } = [];

    public static async Task<CatalogMirrorSnapshot> Capture(AppDbContext source, CancellationToken token)
    {
        // Catalog and order history describe one committed snapshot. The source is read-only.
        await using var transaction = await source.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, token);
        var orders = await source.Orders.AsNoTracking().ToListAsync(token);
        var histories = await source.OrderHistories.AsNoTracking().ToListAsync(token);
        var payments = await source.Payments.AsNoTracking().ToListAsync(token);
        var userIds = orders.Select(x => x.UserId)
            .Concat(orders.Where(x => x.AssignedSalesId != null).Select(x => x.AssignedSalesId!))
            .Concat(histories.Select(x => x.ActorId))
            .Concat(payments.Select(x => x.ConfirmedById)).Distinct().ToArray();
        var snapshot = new CatalogMirrorSnapshot(
            await source.Brands.AsNoTracking().ToListAsync(token),
            await source.CarModels.AsNoTracking().ToListAsync(token),
            await source.CarVariants.AsNoTracking().ToListAsync(token),
            await source.CarInventories.AsNoTracking().ToListAsync(token),
            await source.CarImages.AsNoTracking().ToListAsync(token))
        {
            Orders = orders,
            OrderItems = await source.OrderItems.AsNoTracking().ToListAsync(token),
            OrderHistories = histories,
            Payments = payments,
            Invoices = await source.Invoices.AsNoTracking().ToListAsync(token),
            InvoiceItems = await source.InvoiceItems.AsNoTracking().ToListAsync(token),
            PurchaseContracts = await source.PurchaseContracts.AsNoTracking().ToListAsync(token),
            PurchaseContractItems = await source.PurchaseContractItems.AsNoTracking().ToListAsync(token),
            // Only IDs and names are needed for the foreign keys and SSMS reports.
            Users = await source.Users.AsNoTracking().Where(x => userIds.Contains(x.Id))
                .Select(x => new AppUser { Id = x.Id, FullName = x.FullName, SecurityStamp = null }).ToListAsync(token)
        };
        await transaction.CommitAsync(token);
        return snapshot;
    }
}

public sealed record CatalogMirrorResult(int Cars, int ChangedRows, int Orders = 0, int OrderHistories = 0, int Payments = 0);

public static class SqlServerCatalogMirror
{
    public static async Task<CatalogMirrorResult?> Synchronize(AppDbContext target,
        Func<CancellationToken, Task<CatalogMirrorSnapshot>> capture, CancellationToken token = default)
    {
        if (!target.Database.IsSqlServer()) throw new InvalidOperationException("The mirror destination must be SQL Server.");
        await target.Database.OpenConnectionAsync(token);
        await using var transaction = await target.Database.BeginTransactionAsync(token);
        var connection = (SqlConnection)target.Database.GetDbConnection();
        var sqlTransaction = (SqlTransaction)transaction.GetDbTransaction();
        await using (var command = new SqlCommand("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource=N'AutoCar.CatalogMirror',
                @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=0;
            SELECT @result;
            """, connection, sqlTransaction))
        {
            var result = Convert.ToInt32(await command.ExecuteScalarAsync(token));
            if (result == -1) return null; // Another API instance is already synchronizing this destination.
            if (result < 0) throw new InvalidOperationException("Could not acquire the catalog mirror lock.");
        }

        // Capture only after acquiring the destination lock so an older worker cannot overwrite newer data.
        var snapshot = await capture(token);
        var changed = await Merge(target, snapshot.Brands, token);
        changed += await Merge(target, snapshot.Models, token);
        changed += await Merge(target, snapshot.Cars, token);
        changed += await Merge(target, snapshot.Inventories, token);

        var cloudCars = snapshot.Cars.Select(x => x.Id).ToHashSet();
        var cloudImages = snapshot.Images.Select(x => x.Id).ToHashSet();
        var oldImages = await target.CarImages.ToListAsync(token);
        target.CarImages.RemoveRange(oldImages.Where(x => cloudCars.Contains(x.CarVariantId) && !cloudImages.Contains(x.Id)));
        changed += await Merge(target, snapshot.Images, token);

        // Re-project even caller-provided snapshots so credentials are never copied.
        var users = snapshot.Users.Select(x => new AppUser { Id = x.Id, FullName = x.FullName, SecurityStamp = null }).ToArray();
        changed += await Merge(target, users, token, [nameof(AppUser.FullName)]);
        changed += await Merge(target, snapshot.Orders, token);
        changed += await Merge(target, snapshot.OrderItems, token);
        changed += await Merge(target, snapshot.OrderHistories, token);
        changed += await Merge(target, snapshot.Payments, token);
        changed += await Merge(target, snapshot.Invoices, token);
        changed += await Merge(target, snapshot.InvoiceItems, token);
        changed += await Merge(target, snapshot.PurchaseContracts, token);
        changed += await Merge(target, snapshot.PurchaseContractItems, token);
        await transaction.CommitAsync(token);
        return new(snapshot.Cars.Count, changed, snapshot.Orders.Count, snapshot.OrderHistories.Count, snapshot.Payments.Count);
    }

    private static async Task<int> Merge<T>(AppDbContext target, IReadOnlyList<T> source, CancellationToken token,
        string[]? updateProperties = null) where T : class
    {
        var metadata = target.Model.FindEntityType(typeof(T))!;
        // SQL Server generates its own rowversion. Never copy PostgreSQL's concurrency tokens.
        var properties = metadata.GetProperties().Where(p => p.Name != "RowVersion").ToArray();
        var key = metadata.FindPrimaryKey()!.Properties.Single();
        object Key(T row) => key.PropertyInfo!.GetValue(row)!;
        var existing = (await target.Set<T>().ToListAsync(token)).ToDictionary(Key);
        var insert = new List<T>();
        foreach (var row in source)
        {
            if (!existing.TryGetValue(Key(row), out var current)) { insert.Add(row); continue; }
            foreach (var property in properties.Where(p => !p.IsPrimaryKey() && (updateProperties == null || updateProperties.Contains(p.Name))))
                target.Entry(current).Property(property.Name).CurrentValue = property.PropertyInfo!.GetValue(row);
        }
        var changed = await target.SaveChangesAsync(token);
        if (insert.Count == 0) return changed;

        var table = metadata.GetTableName()!;
        var schema = metadata.GetSchema() ?? "dbo";
        var store = Microsoft.EntityFrameworkCore.Metadata.StoreObjectIdentifier.Table(table, metadata.GetSchema());
        using var rows = new DataTable();
        foreach (var property in properties)
            rows.Columns.Add(property.GetColumnName(store)!, Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType);
        foreach (var row in insert)
            rows.Rows.Add(properties.Select(p => p.PropertyInfo!.GetValue(row) ?? DBNull.Value).ToArray());
        // KeepIdentity preserves source IDs without enabling IDENTITY_INSERT on a pooled connection.
        using var copy = new SqlBulkCopy((SqlConnection)target.Database.GetDbConnection(),
            SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.CheckConstraints,
            (SqlTransaction)target.Database.CurrentTransaction!.GetDbTransaction())
        {
            DestinationTableName = $"[{schema.Replace("]", "]]")}].[{table.Replace("]", "]]")}]",
            BulkCopyTimeout = 30
        };
        foreach (DataColumn column in rows.Columns) copy.ColumnMappings.Add(column.ColumnName, column.ColumnName);
        await copy.WriteToServerAsync(rows, token);
        return changed + insert.Count;
    }
}

public sealed record CatalogMirrorState(bool Enabled, string State, DateTimeOffset? LastSuccess = null,
    int? Cars = null, string? ErrorCode = null, int? Orders = null, int? OrderHistories = null, int? Payments = null);

public sealed class CatalogMirrorStatus(CatalogMirrorSettings settings)
{
    private CatalogMirrorState state = new(settings.Enabled, settings.Enabled ? "waiting" : "disabled");
    public CatalogMirrorState Current => Volatile.Read(ref state);
    public void Success(CatalogMirrorResult result) =>
        Volatile.Write(ref state, new(true, "synced", DateTimeOffset.UtcNow, result.Cars,
            Orders: result.Orders, OrderHistories: result.OrderHistories, Payments: result.Payments));
    public void Error(string code) => Volatile.Write(ref state, Current with { State = "retrying", ErrorCode = code });
}

public sealed class CatalogMirrorWorker(IServiceScopeFactory scopes, CatalogMirrorSettings settings,
    CatalogMirrorStatus status, ILogger<CatalogMirrorWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!settings.Enabled) return;
        // Defer connection work until application startup completes.
        await Task.Yield();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.IntervalSeconds));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await using var target = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                    .UseSqlServer(settings.ConnectionString, sql => sql.CommandTimeout(30)).Options);
                var source = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var result = await SqlServerCatalogMirror.Synchronize(target,
                    token => CatalogMirrorSnapshot.Capture(source, token), stoppingToken);
                if (result != null)
                {
                    status.Success(result);
                    if (result.ChangedRows > 0)
                        logger.LogInformation("SQL Server mirror updated {Rows} rows; {Cars} cars, {Orders} orders, {Histories} history entries, {Payments} payments.",
                            result.ChangedRows, result.Cars, result.Orders, result.OrderHistories, result.Payments);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                // Do not log provider messages, credentials, connection strings or vehicle data.
                var code = error is SqlException ? "sqlserver_unavailable_or_conflict" : "catalog_sync_failed";
                status.Error(code);
                logger.LogWarning("Catalog mirror will retry. Code {Code}; error type {ErrorType}.", code, error.GetType().Name);
            }
            try { if (!await timer.WaitForNextTickAsync(stoppingToken)) return; }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
        } while (!stoppingToken.IsCancellationRequested);
    }
}
