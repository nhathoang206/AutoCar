using AutoCar.Api.Models;
using AutoCar.Api.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AutoCar.Api.Data;

public static class CloudMaintenance
{
    public const long LockId = 7369412081627;

    public static async Task Run(IServiceProvider services, IConfiguration config, string[] args, IHostEnvironment environment)
    {
        var commands = args.Where(x => x.StartsWith("--cloud-", StringComparison.Ordinal)).ToArray();
        if (commands.Length != 1 || !new[] { "--cloud-migrate", "--cloud-migrate-mirror", "--cloud-seed", "--cloud-import-plan", "--cloud-import", "--cloud-verify", "--cloud-images-plan", "--cloud-images" }.Contains(commands[0]))
            throw new CloudOperationException("Choose one documented --cloud-* maintenance command.");
        if (!DatabaseConfiguration.IsPostgres(config) || !config.GetValue<bool>("Cloud:MaintenanceEnabled"))
            throw new CloudOperationException("Cloud maintenance requires Database:Provider=PostgreSQL and Cloud:MaintenanceEnabled=true on the designated operator process.");
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<PostgresDbContext>();
        // Session pooler is required. A dedicated non-pooled session holds the lock through migration/seed/import.
        var connection = new NpgsqlConnectionStringBuilder(DatabaseConfiguration.PostgresConnection(config)) { Pooling = false };
        await using var guard = new NpgsqlConnection(connection.ConnectionString);
        await guard.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(@id)", guard);
        command.Parameters.AddWithValue("id", LockId);
        if (await command.ExecuteScalarAsync() is not true)
            throw new CloudOperationException("Another Cloud maintenance process is running. Wait for it to finish.");
        try
        {
            switch (commands[0])
            {
                case "--cloud-verify":
                    await CloudDataVerification.Run(config, db, args.Contains("--ignore-view-counts"));
                    break;
                case "--cloud-migrate":
                    // Forward migration only. Never EnsureDeleted, EnsureCreated or a target downgrade.
                    await db.Database.MigrateAsync();
                    await OrderDocumentRecords.BackfillMissing(db);
                    Console.WriteLine("Cloud schema is up to date. No demo data was seeded.");
                    Console.WriteLine($"Orders: {await db.Orders.CountAsync()}; invoices: {await db.Invoices.CountAsync()}; contracts: {await db.PurchaseContracts.CountAsync()}; invoice items: {await db.InvoiceItems.CountAsync()}; contract items: {await db.PurchaseContractItems.CountAsync()}.");
                    break;
                case "--cloud-migrate-mirror":
                    var mirror=CatalogMirrorSettings.Read(config);
                    if(!mirror.Enabled)throw new CloudOperationException("Enable the explicitly configured SQL Server mirror before migrating its schema.");
                    if((await db.Database.GetPendingMigrationsAsync()).Any())
                        throw new CloudOperationException("Apply --cloud-migrate to the primary database before updating the SQL Server mirror.");
                    await using(var target=new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(mirror.ConnectionString).Options))
                    {
                        await target.Database.MigrateAsync();
                        var result=await SqlServerCatalogMirror.Synchronize(target,token=>CatalogMirrorSnapshot.Capture(db,token));
                        if(result==null)throw new CloudOperationException("Another mirror worker is active. Retry this maintenance command after it finishes.");
                        Console.WriteLine($"SQL Server mirror updated. Invoices: {await target.Invoices.CountAsync()}; contracts: {await target.PurchaseContracts.CountAsync()}; invoice items: {await target.InvoiceItems.CountAsync()}; contract items: {await target.PurchaseContractItems.CountAsync()}.");
                    }
                    break;
                case "--cloud-seed":
                    await Seed(scope.ServiceProvider, config, db);
                    break;
                case "--cloud-import-plan":
                case "--cloud-import":
                    await SqlServerDataTransfer.Run(config, db, apply: commands[0] == "--cloud-import" && Confirm(args));
                    break;
                case "--cloud-images-plan":
                case "--cloud-images":
                    await LocalImageTransfer.Run(scope.ServiceProvider, config, db, environment,
                        apply: commands[0] == "--cloud-images" && Confirm(args));
                    break;
            }
        }
        finally
        {
            await using var release = new NpgsqlCommand("SELECT pg_advisory_unlock(@id)", guard);
            release.Parameters.AddWithValue("id", LockId);
            await release.ExecuteScalarAsync();
        }
    }

    private static bool Confirm(string[] args) => args.Contains("--confirm-cloud-copy")
        ? true : throw new CloudOperationException("Review the corresponding plan, obtain approval, then add --confirm-cloud-copy to perform the copy.");

    public static async Task Seed(IServiceProvider services, IConfiguration config, PostgresDbContext db)
    {
        await using var tx = await db.Database.BeginTransactionAsync();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<AppUser>>();
        foreach (var name in new[] { "Admin", "Sales", "Customer" })
            if (!await roles.RoleExistsAsync(name)) Check(await roles.CreateAsync(new(name)));
        var email = config["Seed:Cloud:AdminEmail"];
        if (!string.IsNullOrWhiteSpace(email))
        {
            var existing = await users.FindByEmailAsync(email.Trim());
            if (existing != null)
            {
                if (!await users.IsInRoleAsync(existing, "Admin"))
                    throw new CloudOperationException("Cloud seed email is already used by a non-Admin account. Resolve this explicitly without changing its password or role.");
                // Existing accounts are never adopted, renamed, unlocked or rehashed.
            }
            else
            {
                var password = config["Seed:Cloud:AdminPassword"];
                if (string.IsNullOrWhiteSpace(password) || password.Contains("YOUR_", StringComparison.Ordinal))
                    throw new CloudOperationException("Configure Seed:Cloud:AdminPassword locally to create the initial Cloud Admin.");
                var user = new AppUser { UserName=email.Trim(), Email=email.Trim(), FullName="Quản trị AutoCar", LockoutEnabled=true };
                Check(await users.CreateAsync(user, password));
                Check(await users.AddToRoleAsync(user, "Admin"));
            }
        }
        await tx.CommitAsync();
        Console.WriteLine("Missing roles and optional initial Admin were created. Existing accounts, passwords and business data were preserved.");
    }

    private static void Check(IdentityResult result)
    {
        if (!result.Succeeded) throw new CloudOperationException("Cloud seed failed Identity validation. Check the configured admin email/password requirements. No account values were logged.");
    }
}
