using System.Security.Claims;
using AutoCar.Api.Controllers;
using AutoCar.Api.Data;
using AutoCar.Api.Models;
using AutoCar.Api.Services;
using AutoCar.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace AutoCar.Tests;

public class OrderDocumentTests
{
    [Fact]
    public void WarrantyStartsAtHandoverAndUsesCalendarMonths()
    {
        var document=new OrderDocumentDto { Id=42,Total=900,Payments=[new(200,"deposit",DateTimeOffset.UtcNow)],WarrantyMonths=12 };
        Assert.Null(document.WarrantyEndsAt);
        document.CompletedAt=new DateTimeOffset(2028,2,29,10,0,0,TimeSpan.Zero);
        Assert.Equal(new DateTimeOffset(2029,2,28,10,0,0,TimeSpan.Zero),document.WarrantyEndsAt);
        Assert.Equal(200,document.Paid);
        Assert.Equal(700,document.Remaining);
        Assert.Equal("HD-000042",document.InvoiceNumber);
        Assert.Equal("HDMX-000042",document.ContractNumber);
    }

    [Theory]
    [InlineData("Completed")]
    [InlineData("Cancelled")]
    [InlineData("Rejected")]
    public void ClosedOrderTermsCannotBeRewritten(string status)
    {
        var error=Assert.Throws<BusinessException>(()=>OrderRules.ValidateTerms(new Order { Status=status },new()));
        Assert.Equal(409,error.Status);
    }

    [Fact]
    public void DatesAndWarrantyAreValidatedWithoutInventingMissingTerms()
    {
        var order=new Order { CreatedAt=new DateTimeOffset(2026,12,20,8,0,0,TimeSpan.Zero) };
        OrderRules.ValidateTerms(order,new());
        OrderRules.ValidateTerms(order,new() { PaymentDueAt=order.CreatedAt.AddDays(1),DeliveryDueAt=order.CreatedAt.AddDays(2),WarrantyMonths=0 });
        foreach(var input in new OrderTermsInput[] {
            new() { PaymentDueAt=order.CreatedAt.AddMinutes(-1) },
            new() { DeliveryDueAt=order.CreatedAt.AddMinutes(-1) },
            new() { PaymentDueAt=order.CreatedAt.AddDays(3),DeliveryDueAt=order.CreatedAt.AddDays(2) },
            new() { WarrantyMonths=-1 },new() { WarrantyMonths=121 }
        }) Assert.Equal(400,Assert.Throws<BusinessException>(()=>OrderRules.ValidateTerms(order,input)).Status);
    }

    [Fact]
    public void OnlyAdminsCanChangeTermsAndDocumentsRequireAuthentication()
    {
        var method=typeof(OrdersController).GetMethod(nameof(OrdersController.Terms))!;
        Assert.Equal("Admin",Assert.Single(method.GetCustomAttributes(typeof(AuthorizeAttribute),true).Cast<AuthorizeAttribute>()).Roles);
        Assert.NotEmpty(typeof(OrdersController).GetCustomAttributes(typeof(AuthorizeAttribute),true));
    }

    [LocalMirrorSqlServerFact]
    public async Task DocumentsRespectOwnershipAndTermsPersistWithAuditAndConcurrency()
    {
        var connection=new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("AUTOCAR_SQLSERVER_MIRROR_TEST"));
        Assert.Equal("master",connection.InitialCatalog,ignoreCase:true);
        Assert.Contains(connection.DataSource.ToLowerInvariant(),new[]{".","localhost",Environment.MachineName.ToLowerInvariant(),"(localdb)\\mssqllocaldb"});
        var database="autocar_documents_test_"+Guid.NewGuid().ToString("N");
        connection.InitialCatalog=database;
        AppDbContext Open()=>new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connection.ConnectionString).Options);
        OrdersController Controller(AppDbContext db,string id,string role)=>new(db,new OrderService(db)) {
            ControllerContext=new() { HttpContext=new DefaultHttpContext { User=new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier,id),new Claim(ClaimTypes.Role,role)],"test")) } }
        };
        try
        {
            int orderId;
            await using(var db=Open())
            {
                // Upgrade a populated old database; existing orders keep unspecified terms.
                await db.GetService<IMigrator>().MigrateAsync("20261030041022_InitialCreate");
                await db.Database.ExecuteSqlRawAsync("INSERT INTO AspNetUsers (Id,FullName,EmailConfirmed,PhoneNumberConfirmed,TwoFactorEnabled,LockoutEnabled,AccessFailedCount) VALUES ('buyer',N'Khách mua xe',0,0,0,0,0)");
                await db.Database.ExecuteSqlRawAsync("INSERT INTO Orders (UserId,Status,PaymentStatus,Total,CreatedAt) VALUES ('buyer','Pending','Unpaid',123, SYSDATETIMEOFFSET())");
                await db.Database.MigrateAsync();
                var old=await db.Orders.SingleAsync();
                Assert.Null(old.PaymentDueAt);Assert.Null(old.DeliveryDueAt);Assert.Null(old.WarrantyMonths);
                Assert.Equal(old.Id,(await db.Invoices.SingleAsync()).OrderId);
                Assert.Equal("Khách mua xe",(await db.PurchaseContracts.SingleAsync()).CustomerName);
                db.Users.AddRange(new AppUser { Id="admin",FullName="Admin" },new AppUser { Id="sales",FullName="Sales" });
                var car=new CarVariant { Code="TEST",Name="Premium",Year=2026,Price=999,Inventory=new() { Stock=3 },
                    CarModel=new CarModel { Name="Model",Brand=new Brand { Name="Brand" } } };
                var order=new Order { UserId="buyer",AssignedSalesId="sales",Total=200,
                    Items=[new() { CarVariant=car,Quantity=2,UnitPrice=100 }] };
                db.Orders.Add(order);await db.SaveChangesAsync();orderId=order.Id;
                await OrderDocumentRecords.Synchronize(db,order);await db.SaveChangesAsync();
            }
            string originalVersion;
            await using(var db=Open())
            {
                var result=Assert.IsType<OkObjectResult>(await Controller(db,"buyer","Customer").Documents(orderId));
                var document=Assert.IsType<OrderDocumentDto>(result.Value);
                Assert.Equal(200,document.Total);
                Assert.Equal(100,Assert.Single(document.Items).UnitPrice); // Stored order price, not the current catalog price.
                originalVersion=document.RowVersion;
                Assert.IsType<NotFoundResult>(await Controller(db,"another-buyer","Customer").Documents(orderId));
                Assert.IsType<NotFoundResult>(await Controller(db,"unassigned","Sales").Documents(orderId));
                Assert.IsType<OkObjectResult>(await Controller(db,"sales","Sales").Documents(orderId));
                Assert.IsType<OkObjectResult>(await Controller(db,"admin","Admin").Documents(orderId));
                Assert.IsType<NotFoundResult>(await Controller(db,"admin","Admin").Documents(int.MaxValue));
                (await db.Users.SingleAsync(x=>x.Id=="buyer")).FullName="Tên mới sau khi đặt xe";
                (await db.CarVariants.SingleAsync()).Name="Phiên bản đổi tên";
                await db.SaveChangesAsync();
                var snapshot=Assert.IsType<OrderDocumentDto>(Assert.IsType<OkObjectResult>(await Controller(db,"buyer","Customer").Invoice(orderId)).Value);
                Assert.Equal("Khách mua xe",snapshot.Customer);
                Assert.Contains("Premium",Assert.Single(snapshot.Items).Name);
            }
            var payment=DateTimeOffset.UtcNow.AddDays(10).ToOffset(TimeSpan.FromHours(7));
            await using(var db=Open())
                await new OrderService(db).UpdateTerms(orderId,new() { RowVersion=originalVersion,PaymentDueAt=payment,DeliveryDueAt=payment.AddDays(2),WarrantyMonths=36 },"admin");
            await using(var db=Open())
            {
                var document=Assert.IsType<OrderDocumentDto>(Assert.IsType<OkObjectResult>(await Controller(db,"buyer","Customer").Documents(orderId)).Value);
                Assert.Equal(payment,document.PaymentDueAt);Assert.Equal(36,document.WarrantyMonths);
                Assert.Equal(payment,(await db.PurchaseContracts.SingleAsync(x=>x.OrderId==orderId)).PaymentDueAt);
                Assert.NotEqual(originalVersion,document.RowVersion);
                Assert.Single(await db.OrderHistories.Where(x=>x.OrderId==orderId).ToListAsync());
                Assert.Single(await db.AuditLogs.Where(x=>x.Action=="OrderTerms").ToListAsync());
                Assert.Single(await db.Notifications.Where(x=>x.UserId=="buyer").ToListAsync());
                Assert.Equal(409,(await Assert.ThrowsAsync<BusinessException>(()=>new OrderService(db).UpdateTerms(orderId,new() { RowVersion=originalVersion },"admin"))).Status);
            }
            await using(var db=Open())await new OrderService(db).Change(orderId,new("Confirmed",null,null),"admin",true);
            await using(var db=Open())await new OrderService(db).Pay(orderId,new(50,"DOCUMENT-DEPOSIT"),"admin");
            await using(var db=Open())
            {
                var invoice=await db.Invoices.SingleAsync(x=>x.OrderId==orderId);
                Assert.Equal(50,invoice.PaidAmount);Assert.Equal("Partial",invoice.PaymentStatus);
            }
            await using(var db=Open())await new OrderService(db).Pay(orderId,new(150,"DOCUMENT-BALANCE"),"admin");
            await using(var db=Open())await new OrderService(db).Change(orderId,new("Completed",null,null),"admin",true);
            await using(var db=Open())
            {
                var contract=await db.PurchaseContracts.SingleAsync(x=>x.OrderId==orderId);
                Assert.Equal("Completed",contract.Status);
                Assert.Equal(contract.CompletedAt!.Value.AddMonths(36),contract.WarrantyEndsAt);
                Assert.Equal(200,(await db.Invoices.SingleAsync(x=>x.OrderId==orderId)).PaidAmount);
                await OrderDocumentRecords.BackfillMissing(db);await OrderDocumentRecords.BackfillMissing(db);
                Assert.Equal(2,await db.Invoices.CountAsync());Assert.Equal(2,await db.PurchaseContracts.CountAsync());
                Assert.Single(await db.InvoiceItems.ToListAsync());Assert.Single(await db.PurchaseContractItems.ToListAsync());
            }
        }
        finally
        {
            Assert.Matches("^autocar_documents_test_[a-f0-9]{32}$",database);
            await using var cleanup=Open();await cleanup.Database.EnsureDeletedAsync();
        }
    }
}
