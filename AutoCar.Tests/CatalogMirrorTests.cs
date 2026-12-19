using System.Text.Json;
using AutoCar.Api.Data;
using AutoCar.Api.Models;
using AutoCar.Api.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AutoCar.Tests;

public sealed class LocalMirrorSqlServerFactAttribute : FactAttribute
{
    public LocalMirrorSqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTOCAR_SQLSERVER_MIRROR_TEST")))
            Skip = "Set AUTOCAR_SQLSERVER_MIRROR_TEST to a local SQL Server master connection for an isolated test database.";
    }
}

public class CatalogMirrorTests
{
    private static IConfiguration Config(params (string Key, string Value)[] values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values.ToDictionary(x => x.Key, x => (string?)x.Value)).Build();

    [Fact]
    public void MirrorIsOptInAndNeverFallsBackToTheImportOrDefaultConnection()
    {
        Assert.False(CatalogMirrorSettings.Read(Config()).Enabled);
        Assert.Throws<CloudOperationException>(() => CatalogMirrorSettings.Read(Config(
            ("Database:Provider", "PostgreSQL"), ("SqlServerMirror:Enabled", "true"),
            ("ConnectionStrings:DefaultConnection", "Server=.;Database=Old;Integrated Security=true"))));
        Assert.Throws<CloudOperationException>(() => CatalogMirrorSettings.Read(Config(
            ("Database:Provider", "SqlServer"), ("SqlServerMirror:Enabled", "true"))));
    }

    [Theory]
    [InlineData("master")]
    [InlineData("tempdb")]
    [InlineData("model")]
    [InlineData("msdb")]
    public void MirrorRejectsSqlServerSystemDatabases(string database) =>
        Assert.Throws<CloudOperationException>(() => CatalogMirrorSettings.Read(Config(
            ("Database:Provider", "PostgreSQL"), ("SqlServerMirror:Enabled", "true"),
            ("ConnectionStrings:SqlServerMirror", $"Server=.;Database={database};Integrated Security=true"))));

    [Fact]
    public void MirrorSettingsBoundPollingAndDoNotExposeCredentialsInStatus()
    {
        var settings = CatalogMirrorSettings.Read(Config(("Database:Provider", "PostgreSQL"),
            ("SqlServerMirror:Enabled", "true"), ("SqlServerMirror:IntervalSeconds", "1"),
            ("ConnectionStrings:SqlServerMirror", "Server=.;Database=Mirror;User ID=test;Password=private-test-value")));
        Assert.Equal(5, settings.IntervalSeconds);
        Assert.Equal(5, new SqlConnectionStringBuilder(settings.ConnectionString).ConnectTimeout);
        Assert.DoesNotContain("private-test-value", JsonSerializer.Serialize(new CatalogMirrorStatus(settings).Current));
    }

    [Fact]
    public async Task WorkerFailureIsReportedWithoutTerminatingTheBackgroundService()
    {
        var services = new ServiceCollection();
        services.AddScoped<AppDbContext>(_ => throw new InvalidOperationException("private-provider-details"));
        using var provider = services.BuildServiceProvider();
        var settings = new CatalogMirrorSettings { Enabled = true, ConnectionString = "Server=.;Database=Mirror;Integrated Security=true" };
        var status = new CatalogMirrorStatus(settings);
        using var worker = new CatalogMirrorWorker(provider.GetRequiredService<IServiceScopeFactory>(), settings,
            status, NullLogger<CatalogMirrorWorker>.Instance);
        await worker.StartAsync(default);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (status.Current.State != "retrying") await Task.Delay(10, timeout.Token);
        Assert.False(worker.ExecuteTask!.IsCompleted);
        Assert.DoesNotContain("private-provider-details", JsonSerializer.Serialize(status.Current));
        await worker.StopAsync(timeout.Token);
    }

    [Fact]
    public void StatusIncludesOrderHistoryAndPaymentCounts()
    {
        var status = new CatalogMirrorStatus(new CatalogMirrorSettings { Enabled = true });
        status.Success(new CatalogMirrorResult(80, 12, Orders: 11, OrderHistories: 29, Payments: 4));
        Assert.Equal("synced", status.Current.State);
        Assert.Equal(11, status.Current.Orders);
        Assert.Equal(29, status.Current.OrderHistories);
        Assert.Equal(4, status.Current.Payments);
        Assert.Null(status.Current.ErrorCode);
    }

    [LocalMirrorSqlServerFact]
    public async Task OrdersMirrorWithNamesPaymentsHistoryAndAtomicRollbackWithoutCopyingCredentials()
    {
        var admin = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("AUTOCAR_SQLSERVER_MIRROR_TEST"));
        Assert.Equal("master", admin.InitialCatalog, ignoreCase: true);
        Assert.Contains(admin.DataSource.ToLowerInvariant(), new[] { ".", "localhost", Environment.MachineName.ToLowerInvariant(), "(localdb)\\mssqllocaldb" });
        var database = "autocar_mirror_test_" + Guid.NewGuid().ToString("N");
        var connection = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        AppDbContext Open() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection.ConnectionString).Options);
        try
        {
            await using (var setup = Open())
            {
                await setup.Database.MigrateAsync();
                setup.Users.Add(new AppUser
                {
                    Id = "existing-sales", UserName = "local-sales", NormalizedUserName = "LOCAL-SALES", Email = "local@example.test",
                    FullName = "Old name", PasswordHash = "target-password", SecurityStamp = "target-security", ConcurrencyStamp = "target-concurrency"
                });
                setup.Users.Add(new AppUser { Id = "local-only", FullName = "Keep unrelated account" });
                setup.Roles.Add(new Microsoft.AspNetCore.Identity.IdentityRole { Id = "local-role", Name = "Sales", NormalizedName = "SALES" });
                setup.UserRoles.Add(new Microsoft.AspNetCore.Identity.IdentityUserRole<string> { UserId = "existing-sales", RoleId = "local-role" });
                await setup.SaveChangesAsync();
            }
            await using (var target = Open())
            {
                var result = await SqlServerCatalogMirror.Synchronize(target, _ => Task.FromResult(OrderSnapshot()));
                Assert.Equal(1, result!.Orders);
                Assert.Equal(1, result.OrderHistories);
                Assert.Equal(0, result.Payments);
            }
            await using (var target = Open())
            {
                Assert.Equal("Pending", (await target.Orders.SingleAsync()).Status);
                Assert.Equal(601, (await target.OrderItems.SingleAsync()).Id);
                var result = await SqlServerCatalogMirror.Synchronize(target, _ => Task.FromResult(OrderSnapshot()));
                Assert.Equal(0, result!.ChangedRows);
            }

            var completed = OrderSnapshot(completed: true);
            await using (var target = Open())
                await SqlServerCatalogMirror.Synchronize(target, _ => Task.FromResult(completed));
            await using (var verify = Open())
            {
                var order = await verify.Orders.SingleAsync();
                Assert.Equal(501, order.Id);
                Assert.Equal("Completed", order.Status);
                Assert.Equal("Paid", order.PaymentStatus);
                Assert.Equal(completed.Orders[0].CompletedAt, order.CompletedAt);
                Assert.Equal(8, order.RowVersion.Length);
                Assert.Equal(99, (await verify.OrderItems.SingleAsync()).CarVariantId);
                Assert.Equal(600000000.12m, (await verify.OrderItems.SingleAsync()).UnitPrice);
                Assert.Equal(3, await verify.OrderHistories.CountAsync());
                Assert.Equal("actor-new", (await verify.OrderHistories.SingleAsync(x => x.Id == 703)).ActorId);
                var payment = await verify.Payments.SingleAsync();
                Assert.Equal(801, payment.Id);
                Assert.Equal(600000000.12m, payment.Amount);
                Assert.Equal("existing-sales", payment.ConfirmedById);
                var existing = await verify.Users.SingleAsync(x => x.Id == "existing-sales");
                Assert.Equal("Nhân viên phụ trách", existing.FullName);
                Assert.Equal("local-sales", existing.UserName);
                Assert.Equal("local@example.test", existing.Email);
                Assert.Equal("target-password", existing.PasswordHash);
                Assert.Equal("target-security", existing.SecurityStamp);
                Assert.Equal("target-concurrency", existing.ConcurrencyStamp);
                Assert.Single(await verify.UserRoles.ToListAsync());
                var customer = await verify.Users.SingleAsync(x => x.Id == "customer-new");
                Assert.Equal("Khách mua xe", customer.FullName);
                Assert.Null(customer.PasswordHash);
                Assert.Null(customer.SecurityStamp);
                Assert.Null(customer.UserName);
                Assert.Null(customer.Email);
                Assert.Equal("Keep unrelated account", (await verify.Users.SingleAsync(x => x.Id == "local-only")).FullName);
                Assert.Equal("Paid",(await verify.Invoices.SingleAsync()).PaymentStatus);
                Assert.Equal(600000000.12m,(await verify.Invoices.SingleAsync()).PaidAmount);
                Assert.Equal("HDMX-000501",(await verify.PurchaseContracts.SingleAsync()).Number);
                Assert.Equal("Xe lúc lập chứng từ",(await verify.InvoiceItems.SingleAsync()).Name);
                Assert.Equal("Xe lúc lập chứng từ",(await verify.PurchaseContractItems.SingleAsync()).Name);
            }
            await using (var target = Open())
            {
                var result = await SqlServerCatalogMirror.Synchronize(target, _ => Task.FromResult(OrderSnapshot(completed: true)));
                Assert.Equal(0, result!.ChangedRows);
            }

            // The normal snapshot path selects referenced names only, even when the source has credentials.
            await using (var source = Open())
            {
                var captured = await CatalogMirrorSnapshot.Capture(source, default);
                Assert.Equal(3, captured.Users.Count);
                Assert.DoesNotContain(captured.Users, x => x.Id == "local-only");
                Assert.All(captured.Users, x => { Assert.Null(x.PasswordHash); Assert.Null(x.SecurityStamp); Assert.Null(x.UserName); });
                Assert.Single(captured.Orders);
                Assert.Equal(3, captured.OrderHistories.Count);
                Assert.Single(captured.Payments);
                Assert.Single(captured.Invoices);Assert.Single(captured.InvoiceItems);
                Assert.Single(captured.PurchaseContracts);Assert.Single(captured.PurchaseContractItems);
            }

            // Fail at the last table, after the order/profile/history writes, to verify full rollback.
            var invalid = OrderSnapshot(completed: true);
            invalid.Users[0].FullName = "Must roll back";
            invalid.Orders[0].Note = "Must roll back";
            invalid.OrderHistories[2].Note = "Must roll back";
            invalid.Payments[0].Id = 802;
            invalid.Payments[0].Reference = "INVALID-PAYMENT";
            invalid.Payments[0].Amount = -1;
            await using (var target = Open())
                await Assert.ThrowsAsync<SqlException>(() => SqlServerCatalogMirror.Synchronize(target, _ => Task.FromResult(invalid)));
            await using (var verify = Open())
            {
                Assert.Equal("Khách mua xe", (await verify.Users.SingleAsync(x => x.Id == "customer-new")).FullName);
                Assert.Null((await verify.Orders.SingleAsync()).Note);
                Assert.NotEqual("Must roll back", (await verify.OrderHistories.SingleAsync(x => x.Id == 703)).Note);
                Assert.Equal(801, (await verify.Payments.SingleAsync()).Id);
            }
        }
        finally
        {
            Assert.Matches("^autocar_mirror_test_[a-f0-9]{32}$", database);
            await using var cleanup = Open();
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    [LocalMirrorSqlServerFact]
    public async Task SqlServerMirrorPreservesIdsRetriesAtomicallyAndSerializesWorkers()
    {
        var admin = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("AUTOCAR_SQLSERVER_MIRROR_TEST"));
        Assert.Equal("master", admin.InitialCatalog, ignoreCase: true);
        Assert.Contains(admin.DataSource.ToLowerInvariant(), new[] { ".", "localhost", Environment.MachineName.ToLowerInvariant(), "(localdb)\\mssqllocaldb" });
        var database = "autocar_mirror_test_" + Guid.NewGuid().ToString("N");
        await using (var connection = new SqlConnection(admin.ConnectionString))
        {
            await connection.OpenAsync();
            await using var create = new SqlCommand($"CREATE DATABASE [{database}]", connection);
            await create.ExecuteNonQueryAsync();
        }
        var testConnection = new SqlConnectionStringBuilder(admin.ConnectionString) { InitialCatalog = database };
        AppDbContext Open() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(testConnection.ConnectionString).Options);
        try
        {
            await using (var target = Open())
            {
                await target.Database.MigrateAsync();
                target.Users.Add(new AppUser { Id = "sentinel-user", UserName = "sentinel", Email = "sentinel@example.test", FullName = "Keep account" });
                await target.SaveChangesAsync();
            }
            var original = Snapshot();
            await using (var target = Open())
            {
                var result = await SqlServerCatalogMirror.Synchronize(target, _ => Task.FromResult(original));
                Assert.Equal(5, result!.ChangedRows);
            }
            await using (var target = Open())
            {
                var result = await SqlServerCatalogMirror.Synchronize(target, _ => Task.FromResult(Snapshot()));
                Assert.Equal(0, result!.ChangedRows);
            }

            var updated = Snapshot();
            updated.Brands[0].Name = "Hãng đã sửa";
            updated.Models[0].Name = "Dòng đã sửa";
            updated.Cars[0].Code = "MIRROR-RENAMED";
            updated.Cars[0].Name = "Xe đã sửa";
            updated.Cars[0].Price = 750000000.12m;
            updated.Cars[0].IsVisible = false;
            updated.Inventories[0].Stock = 7;
            updated.Images[0].Id = 201; // Simulate replacing an uploaded image.
            updated.Images[0].Url = "/uploads/" + new string('B', 40) + ".webp";
            await using (var target = Open())
                await SqlServerCatalogMirror.Synchronize(target, _ => Task.FromResult(updated));
            await using (var target = Open())
            {
                var car = await target.CarVariants.SingleAsync();
                Assert.Equal(99, car.Id);
                Assert.Equal("MIRROR-RENAMED", car.Code);
                Assert.Equal("Xe đã sửa", car.Name);
                Assert.Equal(750000000.12m, car.Price);
                Assert.False(car.IsVisible);
                Assert.Equal(8, car.RowVersion.Length);
                Assert.Equal(7, (await target.CarInventories.SingleAsync()).Stock);
                Assert.Equal(201, (await target.CarImages.SingleAsync()).Id);
                Assert.Equal("sentinel-user", (await target.Users.SingleAsync()).Id);
            }

            var invalid = Snapshot();
            invalid.Brands[0].Name = "Must roll back";
            invalid.Cars[0].CarModelId = 999999;
            await using (var target = Open())
                await Assert.ThrowsAsync<DbUpdateException>(() => SqlServerCatalogMirror.Synchronize(target, _ => Task.FromResult(invalid)));
            await using (var target = Open())
                Assert.Equal("Hãng đã sửa", (await target.Brands.SingleAsync()).Name);

            var captureStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var releaseCapture = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            await using var first = Open();
            var active = SqlServerCatalogMirror.Synchronize(first, async _ =>
            {
                captureStarted.SetResult();
                await releaseCapture.Task;
                return updated;
            });
            await captureStarted.Task.WaitAsync(TimeSpan.FromSeconds(10));
            try
            {
                await using var second = Open();
                var captured = false;
                Assert.Null(await SqlServerCatalogMirror.Synchronize(second, _ => { captured = true; return Task.FromResult(original); }));
                Assert.False(captured);
            }
            finally { releaseCapture.SetResult(); }
            Assert.NotNull(await active);
            await using (var target = Open())
                Assert.Equal("Xe đã sửa", (await target.CarVariants.SingleAsync()).Name);
        }
        finally
        {
            // This database was created above exclusively for this test; never delete an application database.
            Assert.Matches("^autocar_mirror_test_[a-f0-9]{32}$", database);
            await using var cleanup = Open();
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    private static CatalogMirrorSnapshot OrderSnapshot(bool completed = false)
    {
        var at = new DateTimeOffset(2026, 12, 19, 10, 0, 0, TimeSpan.Zero);
        return Snapshot() with
        {
            Users = [
                new AppUser { Id = "customer-new", FullName = "Khách mua xe", UserName = "source-customer", PasswordHash = "source-password", SecurityStamp = "source-security", Email = "source@example.test" },
                new AppUser { Id = "existing-sales", FullName = "Nhân viên phụ trách", PasswordHash = "do-not-overwrite", SecurityStamp = "do-not-overwrite" },
                new AppUser { Id = "actor-new", FullName = "Người hoàn tất đơn" }
            ],
            Orders = [new Order { Id = 501, UserId = "customer-new", AssignedSalesId = "existing-sales", Total = 600000000.12m,
                Status = completed ? "Completed" : "Pending", PaymentStatus = completed ? "Paid" : "Unpaid",
                CreatedAt = at, CompletedAt = completed ? at.AddHours(2) : null, RowVersion = new byte[16] }],
            OrderItems = [new OrderItem { Id = 601, OrderId = 501, CarVariantId = 99, Quantity = 1, UnitPrice = 600000000.12m }],
            OrderHistories = completed ? [
                new OrderHistory { Id = 701, OrderId = 501, ActorId = "customer-new", Status = "Pending", At = at },
                new OrderHistory { Id = 702, OrderId = 501, ActorId = "existing-sales", Status = "Confirmed", At = at.AddHours(1) },
                new OrderHistory { Id = 703, OrderId = 501, ActorId = "actor-new", Status = "Completed", Note = "Đã hoàn tất", At = at.AddHours(2) }
            ] : [new OrderHistory { Id = 701, OrderId = 501, ActorId = "customer-new", Status = "Pending", At = at }],
            Payments = completed ? [new Payment { Id = 801, OrderId = 501, Amount = 600000000.12m, Reference = "MIRROR-ORDER-PAYMENT", ConfirmedById = "existing-sales", At = at.AddHours(1) }] : [],
            Invoices = [new Invoice { Id=501,OrderId=501,Number="HD-000501",CreatedAt=at,CustomerName="Khách mua xe",Total=600000000.12m,
                PaidAmount=completed?600000000.12m:0,OrderStatus=completed?"Completed":"Pending",PaymentStatus=completed?"Paid":"Unpaid" }],
            PurchaseContracts = [new PurchaseContract { Id=501,OrderId=501,Number="HDMX-000501",CreatedAt=at,CustomerName="Khách mua xe",Total=600000000.12m,
                Status=completed?"Completed":"Pending",CompletedAt=completed?at.AddHours(2):null }],
            InvoiceItems = [new InvoiceItem { Id=601,InvoiceId=501,Code="TEST",Name="Xe lúc lập chứng từ",Year=2026,Quantity=1,UnitPrice=600000000.12m }],
            PurchaseContractItems = [new PurchaseContractItem { Id=601,PurchaseContractId=501,Code="TEST",Name="Xe lúc lập chứng từ",Year=2026,Quantity=1,UnitPrice=600000000.12m }]
        };
    }

    private static CatalogMirrorSnapshot Snapshot() => new(
        [new Brand { Id = 42, Name = "Hãng thử", IsActive = true }],
        [new CarModel { Id = 57, BrandId = 42, Name = "Dòng thử" }],
        [new CarVariant { Id = 99, CarModelId = 57, Code = "MIRROR-TEST", Name = "Xe thử", Year = 2026,
            Price = 600000000, Seats = 5, Fuel = "Xăng", Transmission = "Tự động", BodyStyle = "Sedan",
            CreatedAt = new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero), RowVersion = new byte[16] }],
        [new CarInventory { Id = 88, CarVariantId = 99, Stock = 1, RowVersion = new byte[16] }],
        [new CarImage { Id = 200, CarVariantId = 99, Url = "/uploads/" + new string('A', 40) + ".webp", SortOrder = 0 }]);
}
