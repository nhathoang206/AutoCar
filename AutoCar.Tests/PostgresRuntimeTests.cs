using AutoCar.Api.Data;
using AutoCar.Api.Controllers;
using AutoCar.Api.Models;
using AutoCar.Api.Services;
using AutoCar.Shared.Contracts;
using System.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.FileProviders;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Xunit;

namespace AutoCar.Tests;

public sealed class LocalPostgresFactAttribute : FactAttribute
{
    public LocalPostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AUTOCAR_LOCAL_POSTGRES_TEST")))
            Skip="Set AUTOCAR_LOCAL_POSTGRES_TEST to the isolated localhost test server described in SUPABASE_SETUP.md.";
    }
}

public class PostgresRuntimeTests
{
    [LocalPostgresFact]
    public async Task LocalPostgresMigrationSeedUtcConcurrencyAndTransactions()
    {
        var connection=new NpgsqlConnectionStringBuilder(Environment.GetEnvironmentVariable("AUTOCAR_LOCAL_POSTGRES_TEST"));
        // This test cannot run against Supabase, SQL Server or an existing application database.
        Assert.Contains(connection.Host,new[]{"localhost","127.0.0.1"});
        Assert.Equal("autocar_test",connection.Username);
        Assert.Equal("postgres",connection.Database);
        var database="autocar_test_"+Guid.NewGuid().ToString("N");
        await using(var admin=new NpgsqlConnection(connection.ConnectionString))
        {
            await admin.OpenAsync();
            await using var create=new NpgsqlCommand($"CREATE DATABASE \"{database}\"",admin);
            await create.ExecuteNonQueryAsync();
        }
        connection.Database=database;
        var options=new DbContextOptionsBuilder<PostgresDbContext>();
        DatabaseConfiguration.ConfigurePostgres(options,connection.ConnectionString);
        await using var db=new PostgresDbContext(options.Options);
        await db.Database.MigrateAsync();
        await db.Database.MigrateAsync();
        Assert.Equal(db.Database.GetMigrations(),await db.Database.GetAppliedMigrationsAsync());
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());

        // Two operator sessions must not hold the maintenance lock at the same time.
        await using(var guardA=new NpgsqlConnection(connection.ConnectionString))
        await using(var guardB=new NpgsqlConnection(connection.ConnectionString))
        {
            await guardA.OpenAsync();await guardB.OpenAsync();
            await using var lockA=new NpgsqlCommand($"SELECT pg_try_advisory_lock({CloudMaintenance.LockId})",guardA);
            await using var lockB=new NpgsqlCommand($"SELECT pg_try_advisory_lock({CloudMaintenance.LockId})",guardB);
            Assert.Equal(true,await lockA.ExecuteScalarAsync());
            Assert.Equal(false,await lockB.ExecuteScalarAsync());
            await using var unlock=new NpgsqlCommand($"SELECT pg_advisory_unlock({CloudMaintenance.LockId})",guardA);
            Assert.Equal(true,await unlock.ExecuteScalarAsync());
        }

        var config=new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string,string?>{
            ["Seed:Cloud:AdminEmail"]="cloud-test@example.test",["Seed:Cloud:AdminPassword"]="TestOnly@2026!Safe"
        }).Build();
        var services=new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<AppDbContext>(db);
        services.AddIdentityCore<AppUser>(o=>{o.Password.RequiredLength=10;o.User.RequireUniqueEmail=true;})
            .AddRoles<IdentityRole>().AddUserStore<UserStore>().AddRoleStore<RoleStore>();
        await using var provider=services.BuildServiceProvider();
        await CloudMaintenance.Seed(provider,config,db);
        var users=provider.GetRequiredService<UserManager<AppUser>>();
        var user=(await users.FindByEmailAsync("cloud-test@example.test"))!;
        Assert.True((await users.ChangePasswordAsync(user,"TestOnly@2026!Safe","ChangedOnly@2026!Safe")).Succeeded);
        var hash=user.PasswordHash;
        await CloudMaintenance.Seed(provider,config,db);
        Assert.Equal(hash,user.PasswordHash);
        Assert.Equal(1,await db.Users.CountAsync());
        Assert.Equal(3,await db.Roles.CountAsync());
        Assert.True(await users.CheckPasswordAsync(user,"ChangedOnly@2026!Safe"));
        var health=await new DatabaseStatus().Check(db,new TestEnvironment());
        Assert.Equal(200,Assert.IsAssignableFrom<IStatusCodeHttpResult>(health).StatusCode);

        var brand=new Brand{Name="Hãng kiểm thử"};
        var model=new CarModel{Name="Dòng xe Unicode",Brand=brand};
        db.CarModels.Add(model);await db.SaveChangesAsync();
        var service=new CarService(db);
        var input=new CarInput{CarModelId=model.Id,Code="CLOUD-TEST",Name="Phiên bản",Year=2026,Price=1234567890.12m,Stock=2,Fuel="Điện",Seats=5,Transmission="Tự động",BodyStyle="SUV"};
        var created=await service.Create(input);
        Assert.NotEmpty(created.RowVersion!);
        Assert.NotEmpty(created.InventoryVersion!);
        Assert.Equal(1234567890.12m,created.Price);
        Assert.Equal("Hãng kiểm thử",created.Brand);

        await using (var detailDb = new PostgresDbContext(options.Options))
        {
            var controller = new CarsController(new CarService(detailDb), detailDb)
            {
                ControllerContext = new Microsoft.AspNetCore.Mvc.ControllerContext { HttpContext = new DefaultHttpContext() }
            };
            var detail = await controller.Get(created.Id);
            Assert.Equal(created.Views + 1, detail.Views);
            await using var editDb = new PostgresDbContext(options.Options);
            var stored = await editDb.CarVariants.AsNoTracking().SingleAsync(x => x.Id == created.Id);
            Assert.Equal(Convert.ToBase64String(stored.RowVersion), detail.RowVersion);
            detail.Description = "Updated immediately after reading the detail endpoint";
            await new CarService(editDb).Update(created.Id, detail);
            Assert.Equal(detail.Description, (await editDb.CarVariants.AsNoTracking().SingleAsync(x => x.Id == created.Id)).Description);
        }

        await using var first=new PostgresDbContext(options.Options);
        await using var second=new PostgresDbContext(options.Options);
        var carA=await first.CarVariants.SingleAsync();
        var carB=await second.CarVariants.SingleAsync();
        var initialVersion=carA.RowVersion.ToArray();
        carA.Price+=100;await first.SaveChangesAsync();
        Assert.False(initialVersion.SequenceEqual(carA.RowVersion));
        carB.Price+=200;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(()=>second.SaveChangesAsync());

        // ExecuteUpdate bypasses SaveChanges, so a database trigger must still invalidate the token.
        var previous=carA.RowVersion.ToArray();
        await first.CarVariants.ExecuteUpdateAsync(s=>s.SetProperty(x=>x.Views,x=>x.Views+1));
        await first.Entry(carA).ReloadAsync();
        Assert.False(previous.SequenceEqual(carA.RowVersion));

        input.RowVersion=created.RowVersion;input.InventoryVersion=created.InventoryVersion;
        await using(var stale=new PostgresDbContext(options.Options))
        {
            var failure=await Assert.ThrowsAsync<BusinessException>(()=>new CarService(stale).Update(created.Id,input));
            Assert.Equal(409,failure.Status);
        }
        var bookingDate=new DateTimeOffset(2026,12,20,15,30,0,TimeSpan.FromHours(7));
        db.TestDriveBookings.Add(new(){UserId=user.Id,CarVariantId=created.Id,ScheduledAt=bookingDate,Phone="test-only"});
        await db.SaveChangesAsync();db.ChangeTracker.Clear();
        var booking=await db.TestDriveBookings.SingleAsync();
        Assert.Equal(TimeSpan.Zero,booking.ScheduledAt.Offset);
        Assert.Equal(bookingDate.UtcDateTime,booking.ScheduledAt.UtcDateTime);

        await using(var duplicate=new PostgresDbContext(options.Options))
        {
            duplicate.Brands.Add(new(){Name=brand.Name.ToUpperInvariant()});
            await Assert.ThrowsAsync<DbUpdateException>(()=>duplicate.SaveChangesAsync());
        }
        await using(var negative=new PostgresDbContext(options.Options))
        {
            var inventory=await negative.CarInventories.SingleAsync();inventory.Stock=-1;
            await Assert.ThrowsAsync<DbUpdateException>(()=>negative.SaveChangesAsync());
        }
        await using(var rollback=new PostgresDbContext(options.Options))
        {
            await using var tx=await rollback.Database.BeginTransactionAsync();
            rollback.Contacts.Add(new(){Name="Rolled back",Email="test@example.test",Message="test"});
            await rollback.SaveChangesAsync();await tx.RollbackAsync();
        }
        Assert.Equal(0,await db.Contacts.CountAsync());

        // Business order/payment transactions remain usable with the PostgreSQL provider.
        var orders=new OrderService(db);
        var order=await orders.Create(user.Id,new(created.Id,1,null));
        await orders.Change(order.Id,new("Confirmed",null,null),user.Id,true);
        Assert.Equal(1,await db.CarInventories.Select(x=>x.Stock).SingleAsync());
        await orders.Pay(order.Id,new(order.Total,"LOCAL-TEST-PAYMENT"),user.Id);
        await orders.Change(order.Id,new("Completed",null,null),user.Id,true);
        Assert.Equal("Completed",(await db.Orders.SingleAsync()).Status);
        Assert.Equal(1,await db.CarInventories.Select(x=>x.Sold).SingleAsync());

        await db.Database.OpenConnectionAsync();
        await using var security=new NpgsqlCommand("SELECT COUNT(*) FROM pg_tables WHERE schemaname='autocar' AND rowsecurity",(NpgsqlConnection)db.Database.GetDbConnection());
        Assert.Equal(21L,await security.ExecuteScalarAsync());

        // Exercise the same scalar copy path used by SqlDataReader with synthetic source rows.
        var sourceUser=new AppUser {Id="preserved-source-id",UserName="source@example.test",NormalizedUserName="SOURCE@EXAMPLE.TEST",Email="source@example.test",NormalizedEmail="SOURCE@EXAMPLE.TEST",PasswordHash=hash,SecurityStamp="source-security-stamp",ConcurrencyStamp="source-concurrency-stamp",FullName="Tài khoản nguồn",LockoutEnd=bookingDate};
        var sourceBrand=new Brand{Id=100000,Name="Hãng nguồn",IsActive=true};
        await using(var copyTx=await db.Database.BeginTransactionAsync())
        {
            foreach(var sourceRow in new object[]{sourceUser,sourceBrand})
            {
                var entity=db.Model.FindEntityType(sourceRow.GetType())!;
                var properties=entity.GetProperties().Where(p=>p.Name!="RowVersion").ToArray();
                var table=new DataTable();
                foreach(var property in properties)table.Columns.Add(property.Name,Nullable.GetUnderlyingType(property.ClrType)??property.ClrType);
                table.Rows.Add(properties.Select(p=>p.PropertyInfo!.GetValue(sourceRow)??DBNull.Value).ToArray());
                using var reader=table.CreateDataReader();
                Assert.Equal(1,await SqlServerDataTransfer.CopyRows(entity,reader,(NpgsqlConnection)db.Database.GetDbConnection(),(NpgsqlTransaction)copyTx.GetDbTransaction()));
                await SqlServerDataTransfer.AdvanceSequence(entity,(NpgsqlConnection)db.Database.GetDbConnection(),(NpgsqlTransaction)copyTx.GetDbTransaction());
            }
            await copyTx.CommitAsync();
        }
        var copiedUser=await db.Users.AsNoTracking().SingleAsync(x=>x.Id==sourceUser.Id);
        Assert.Equal(hash,copiedUser.PasswordHash);
        Assert.Equal(sourceUser.SecurityStamp,copiedUser.SecurityStamp);
        Assert.Equal(sourceUser.ConcurrencyStamp,copiedUser.ConcurrencyStamp);
        Assert.Equal(bookingDate.UtcDateTime,copiedUser.LockoutEnd!.Value.UtcDateTime);
        var nextBrand=new Brand{Name="Hãng sau import"};db.Brands.Add(nextBrand);await db.SaveChangesAsync();
        Assert.True(nextBrand.Id>sourceBrand.Id);
        Console.WriteLine("Validated PostgreSQL runtime in isolated database "+database+". No existing database was deleted or modified.");
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string ApplicationName { get; set; }="AutoCar.Tests";
        public string EnvironmentName { get; set; }="Development";
        public string ContentRootPath { get; set; }="";
        public IFileProvider ContentRootFileProvider { get; set; }=new NullFileProvider();
        public string WebRootPath { get; set; }="";
        public IFileProvider WebRootFileProvider { get; set; }=new NullFileProvider();
    }
}
