using AutoCar.Api.Data;
using AutoCar.Api.Models;
using AutoCar.Api.Services;
using AutoCar.Shared.Contracts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace AutoCar.Tests;

public class CarDeletionTests
{
    [LocalMirrorSqlServerFact]
    public async Task SqlServerDeletesCarAndDependentsButPreservesBusinessHistory()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("AUTOCAR_SQLSERVER_MIRROR_TEST"));
        Assert.Equal("master", connection.InitialCatalog, ignoreCase: true);
        Assert.Contains(connection.DataSource.ToLowerInvariant(), new[] { ".", "localhost", Environment.MachineName.ToLowerInvariant(), "(localdb)\\mssqllocaldb" });
        connection.InitialCatalog = "autocar_delete_test_" + Guid.NewGuid().ToString("N");
        AppDbContext Open() => new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection.ConnectionString).Options);
        await using var db = Open();
        try
        {
            await db.Database.EnsureCreatedAsync();
            await VerifyDeletion(Open);
        }
        finally
        {
            Assert.Matches("^autocar_delete_test_[a-f0-9]{32}$", connection.InitialCatalog);
            await db.Database.EnsureDeletedAsync();
        }
    }

    [LocalPostgresFact]
    public async Task PostgresDeletesCarAndDependentsButPreservesBusinessHistory()
    {
        var connection = new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("AUTOCAR_LOCAL_POSTGRES_TEST"));
        Assert.Contains(connection.Host, new[] { "localhost", "127.0.0.1" });
        Assert.Equal("autocar_test", connection.Username);
        Assert.Equal("postgres", connection.Database);
        var database = "autocar_delete_test_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(connection.ConnectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", admin);
            await create.ExecuteNonQueryAsync();
        }
        connection.Database = database;
        AppDbContext Open()
        {
            var options = new DbContextOptionsBuilder<PostgresDbContext>();
            DatabaseConfiguration.ConfigurePostgres(options, connection.ConnectionString);
            return new PostgresDbContext(options.Options);
        }
        await using var db = Open();
        try
        {
            await db.Database.MigrateAsync();
            await VerifyDeletion(Open);
        }
        finally
        {
            Assert.Matches("^autocar_delete_test_[a-f0-9]{32}$", database);
            await db.Database.EnsureDeletedAsync();
        }
    }

    private static async Task VerifyDeletion(Func<AppDbContext> open)
    {
        int modelId;
        const string userId = "delete-test-customer";
        await using (var setup = open())
        {
            var model = new CarModel { Name = "Delete test model", Brand = new Brand { Name = "Delete test brand" } };
            setup.CarModels.Add(model);
            setup.Users.Add(new AppUser { Id = userId, UserName = "delete@example.test", Email = "delete@example.test", FullName = "Delete test" });
            await setup.SaveChangesAsync();
            modelId = model.Id;
        }

        async Task<int> CreateCar(string code, bool visible = true)
        {
            await using var setup = open();
            var car = await new CarService(setup).Create(new CarInput
            {
                CarModelId = modelId, Code = code, Name = "Delete test car", Stock = 2,
                Price = 600000000, IsVisible = visible, Images = ["/uploads/" + new string('A', 40) + ".webp"]
            });
            setup.Favorites.Add(new Favorite { UserId = userId, CarVariantId = car.Id });
            setup.Reviews.Add(new Review { UserId = userId, CarVariantId = car.Id, Rating = 5, Comment = "Delete test review" });
            await setup.SaveChangesAsync();
            return car.Id;
        }

        var retained = await CreateCar("RETAINED");
        foreach (var visible in new[] { true, false })
        {
            var id = await CreateCar("DELETE-" + visible, visible);
            await using (var delete = open()) await new CarService(delete).Delete(id);
            await using var verify = open();
            Assert.False(await verify.CarVariants.AnyAsync(x => x.Id == id));
            Assert.False(await verify.CarImages.AnyAsync(x => x.CarVariantId == id));
            Assert.False(await verify.CarInventories.AnyAsync(x => x.CarVariantId == id));
            Assert.False(await verify.Favorites.AnyAsync(x => x.CarVariantId == id));
            Assert.False(await verify.Reviews.AnyAsync(x => x.CarVariantId == id));
            Assert.Equal(1, await verify.CarModels.CountAsync());
            Assert.Equal(1, await verify.Brands.CountAsync());
            Assert.True(await verify.CarVariants.AnyAsync(x => x.Id == retained));
            Assert.True(await verify.CarImages.AnyAsync(x => x.CarVariantId == retained));
        }

        foreach (var relation in new[] { "order", "booking", "quote" })
        {
            var id = await CreateCar("BLOCKED-" + relation);
            await using (var setup = open())
            {
                if (relation == "order") setup.Orders.Add(new Order { UserId = userId, Items = [new OrderItem { CarVariantId = id, Quantity = 1, UnitPrice = 600000000 }], Total = 600000000 });
                if (relation == "booking") setup.TestDriveBookings.Add(new TestDriveBooking { UserId = userId, CarVariantId = id, ScheduledAt = DateTimeOffset.UtcNow.AddDays(1), Phone = "0900000000" });
                if (relation == "quote") setup.QuoteRequests.Add(new QuoteRequest { UserId = userId, CarVariantId = id, Phone = "0900000000" });
                await setup.SaveChangesAsync();
            }
            await using (var delete = open())
            {
                var error = await Assert.ThrowsAsync<BusinessException>(() => new CarService(delete).Delete(id));
                Assert.Equal(409, error.Status);
            }
            await using var verify = open();
            Assert.True(await verify.CarVariants.AnyAsync(x => x.Id == id && x.IsVisible));
            Assert.True(await verify.CarImages.AnyAsync(x => x.CarVariantId == id));
            Assert.True(await verify.CarInventories.AnyAsync(x => x.CarVariantId == id && x.Stock == 2));
            Assert.True(await verify.Favorites.AnyAsync(x => x.CarVariantId == id));
            Assert.True(await verify.Reviews.AnyAsync(x => x.CarVariantId == id));
            if (relation == "order") Assert.True(await verify.OrderItems.AnyAsync(x => x.CarVariantId == id));
            if (relation == "booking") Assert.True(await verify.TestDriveBookings.AnyAsync(x => x.CarVariantId == id));
            if (relation == "quote") Assert.True(await verify.QuoteRequests.AnyAsync(x => x.CarVariantId == id));
        }

        await using var missing = open();
        var notFound = await Assert.ThrowsAsync<BusinessException>(() => new CarService(missing).Delete(int.MaxValue));
        Assert.Equal(404, notFound.Status);
    }
}
