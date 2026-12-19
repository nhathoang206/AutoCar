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

    private static CatalogMirrorSnapshot Snapshot() => new(
        [new Brand { Id = 42, Name = "Hãng thử", IsActive = true }],
        [new CarModel { Id = 57, BrandId = 42, Name = "Dòng thử" }],
        [new CarVariant { Id = 99, CarModelId = 57, Code = "MIRROR-TEST", Name = "Xe thử", Year = 2026,
            Price = 600000000, Seats = 5, Fuel = "Xăng", Transmission = "Tự động", BodyStyle = "Sedan",
            CreatedAt = new DateTimeOffset(2026, 12, 19, 0, 0, 0, TimeSpan.Zero), RowVersion = new byte[16] }],
        [new CarInventory { Id = 88, CarVariantId = 99, Stock = 1, RowVersion = new byte[16] }],
        [new CarImage { Id = 200, CarVariantId = 99, Url = "/uploads/" + new string('A', 40) + ".webp", SortOrder = 0 }]);
}
