using System.Data.Common;
using System.Security.Claims;
using System.Text.Json;
using AutoCar.Api.Controllers;
using AutoCar.Api.Data;
using AutoCar.Api.Models;
using AutoCar.Api.Services;
using AutoCar.Shared.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Xunit;

namespace AutoCar.Tests;

public class StaffOrderNotificationTests
{
    [LocalMirrorSqlServerFact]
    public async Task NewOrdersNotifyAdminsAndChangedAssignmentsNotifyOnlyTheAssignedSales()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("AUTOCAR_SQLSERVER_MIRROR_TEST"));
        Assert.Equal("master", connection.InitialCatalog, ignoreCase: true);
        Assert.Contains(connection.DataSource.ToLowerInvariant(), new[] { ".", "localhost", Environment.MachineName.ToLowerInvariant(), "(localdb)\\mssqllocaldb" });
        var database = "autocar_notify_test_" + Guid.NewGuid().ToString("N");
        connection.InitialCatalog = database;
        AppDbContext Open(bool failNotifications = false)
        {
            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection.ConnectionString);
            if (failNotifications) options.AddInterceptors(new FailNotificationInsert());
            return new AppDbContext(options.Options);
        }
        try
        {
            int carId;
            await using (var setup = Open())
            {
                await setup.Database.MigrateAsync();
                foreach (var (id, role) in new[] { ("admin-a", "Admin"), ("admin-b", "Admin"), ("sales-a", "Sales"), ("sales-b", "Sales"), ("customer", "Customer") })
                {
                    setup.Users.Add(new AppUser { Id = id, FullName = id });
                    setup.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = role });
                }
                setup.Roles.AddRange(new[] { "Admin", "Sales", "Customer" }.Select(role => new IdentityRole { Id = role, Name = role, NormalizedName = role.ToUpperInvariant() }));
                var model = new CarModel { Name = "Notification model", Brand = new Brand { Name = "Notification brand" } };
                setup.CarModels.Add(model);
                await setup.SaveChangesAsync();
                var car = await new CarService(setup).Create(new CarInput { CarModelId = model.Id, Code = "NOTIFICATION-CAR", Name = "Notification car", Price = 650000000, Stock = 1 });
                carId = car.Id;
            }

            int orderId;
            await using (var create = Open()) orderId = (await new OrderService(create).Create("customer", new OrderInput(carId, 1, null))).Id;
            await using (var verify = Open())
            {
                var notices = await verify.Notifications.OrderBy(x => x.UserId).ToListAsync();
                Assert.Equal(new[] { "admin-a", "admin-b" }, notices.Select(x => x.UserId));
                Assert.All(notices, x => { Assert.StartsWith(StaffOrderNotifications.NewOrderPrefix + orderId + ".", x.Message); Assert.False(x.IsRead); });
                Assert.Equal("Pending", (await verify.Orders.SingleAsync()).Status);
                Assert.Equal(1, (await verify.CarInventories.SingleAsync()).Stock);
            }

            await using (var assign = Open()) await new OrderService(assign).Change(orderId, new StatusInput("Pending", null, "sales-a"), "admin-a", true);
            await using (var assignAgain = Open()) await new OrderService(assignAgain).Change(orderId, new StatusInput("Pending", "Same assignee", "sales-a"), "admin-a", true);
            await using (var verify = Open())
            {
                Assert.Equal(1, await verify.Notifications.CountAsync(x => x.UserId == "sales-a"));
                Assert.Equal(0, await verify.Notifications.CountAsync(x => x.UserId == "sales-b"));
                Assert.StartsWith(StaffOrderNotifications.AssignedOrderPrefix + orderId + ".", (await verify.Notifications.SingleAsync(x => x.UserId == "sales-a")).Message);
            }
            await using (var reassign = Open()) await new OrderService(reassign).Change(orderId, new StatusInput("Pending", null, "sales-b"), "admin-a", true);
            await using (var invalid = Open())
                await Assert.ThrowsAsync<BusinessException>(() => new OrderService(invalid).Change(orderId, new StatusInput("Completed", null, "sales-a"), "admin-a", true));
            await using (var verify = Open())
            {
                Assert.Equal("sales-b", (await verify.Orders.SingleAsync()).AssignedSalesId);
                Assert.Equal(1, await verify.Notifications.CountAsync(x => x.UserId == "sales-a"));
                Assert.Equal(1, await verify.Notifications.CountAsync(x => x.UserId == "sales-b"));
                verify.Notifications.Add(new Notification { UserId = "admin-a", Message = "Unrelated profile notification" });
                await verify.SaveChangesAsync();
                NotificationsController Controller(string userId) => new(verify)
                {
                    ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "test")) } }
                };
                var admin = Controller("admin-a");
                var rows = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(await admin.StaffOrders()).Value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                Assert.Equal(1, rows.GetArrayLength());
                var ownId = rows[0].GetProperty("id").GetInt32();
                var otherId = await verify.Notifications.Where(x => x.UserId == "admin-b").Select(x => x.Id).SingleAsync();
                Assert.IsType<NotFoundResult>(await admin.Read(otherId));
                Assert.IsType<NoContentResult>(await admin.Read(ownId));
                rows = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(await admin.StaffOrders()).Value);
                Assert.Equal(0, rows.GetArrayLength());
                rows = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(await Controller("sales-b").StaffOrders()).Value);
                Assert.Equal(1, rows.GetArrayLength());
                rows = JsonSerializer.SerializeToElement(Assert.IsType<OkObjectResult>(await Controller("customer").StaffOrders()).Value);
                Assert.Equal(0, rows.GetArrayLength());
            }

            int notificationCount;
            int historyCount;
            await using (var before = Open())
            {
                notificationCount = await before.Notifications.CountAsync();
                historyCount = await before.OrderHistories.CountAsync();
            }
            await using (var invalid = Open())
                await Assert.ThrowsAsync<BusinessException>(() => new OrderService(invalid).Create("customer", new OrderInput(carId, 2, null)));
            await using (var failed = Open(failNotifications: true))
                await Assert.ThrowsAsync<DbUpdateException>(() => new OrderService(failed).Create("customer", new OrderInput(carId, 1, null)));
            await using (var verify = Open())
            {
                Assert.Equal(1, await verify.Orders.CountAsync());
                Assert.Equal(1, await verify.OrderItems.CountAsync());
                Assert.Equal(historyCount, await verify.OrderHistories.CountAsync());
                Assert.Equal(notificationCount, await verify.Notifications.CountAsync());
            }
        }
        finally
        {
            Assert.Matches("^autocar_notify_test_[a-f0-9]{32}$", database);
            await using var cleanup = Open();
            await cleanup.Database.EnsureDeletedAsync();
        }
    }

    private sealed class FailNotificationInsert : DbCommandInterceptor
    {
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("[Notifications]", StringComparison.Ordinal) && command.CommandText.Contains("INSERT", StringComparison.Ordinal))
                throw new InvalidOperationException("Simulated notification storage outage.");
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
