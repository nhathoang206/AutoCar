using AutoCar.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace AutoCar.Api.Data;

internal static class DemoBusinessData
{
    private const string DemoPhone = "0900000000";
    private const string PendingOrder = "[DEMO] Yêu cầu đặt xe chờ xác nhận";
    private const string PaidOrder = "[DEMO] Đơn xe đã thanh toán và bàn giao";
    private const string PaymentReference = "AUTOCAR-DEMO-PAYMENT-001";
    private const string BookingNote = "[DEMO] Lịch lái thử tại showroom";
    private const string QuoteMessage = "[DEMO] Tư vấn chi phí lăn bánh";
    private const string WelcomeMessage = "[DEMO] Chào mừng bạn tới showroom AutoCar.";

    public static async Task Seed(AppDbContext db, CarVariant pendingCar, CarVariant soldCar,
        AppUser admin, AppUser sales, AppUser customer)
    {
        var now = DateTimeOffset.UtcNow;
        if (!await db.Orders.AnyAsync(o => o.UserId == customer.Id && o.Note == PendingOrder))
            db.Orders.Add(new Order
            {
                UserId = customer.Id, AssignedSalesId = sales.Id, Total = pendingCar.Price,
                Note = PendingOrder, CreatedAt = now,
                Items = [new OrderItem { CarVariantId = pendingCar.Id, Quantity = 1, UnitPrice = pendingCar.Price }],
                History = [new OrderHistory { ActorId = customer.Id, Status = "Pending", At = now }]
            });

        if (!await db.Payments.AnyAsync(p => p.Reference == PaymentReference) &&
            soldCar.Inventory.Stock > 0 && soldCar.Price > 0)
        {
            var orderedAt = now.AddDays(-2);
            var paidAt = orderedAt.AddHours(2);
            var completedAt = now.AddDays(-1);
            soldCar.Inventory.Stock--;
            soldCar.Inventory.Sold++;
            db.Orders.Add(new Order
            {
                UserId = customer.Id, AssignedSalesId = sales.Id, Total = soldCar.Price,
                Note = PaidOrder, Status = "Completed", PaymentStatus = "Paid",
                CreatedAt = orderedAt, CompletedAt = completedAt,
                Items = [new OrderItem { CarVariantId = soldCar.Id, Quantity = 1, UnitPrice = soldCar.Price }],
                History =
                [
                    new OrderHistory { ActorId = customer.Id, Status = "Pending", At = orderedAt },
                    new OrderHistory { ActorId = sales.Id, Status = "Confirmed", At = orderedAt.AddHours(1) },
                    new OrderHistory { ActorId = admin.Id, Status = "Confirmed", Note = "Xác nhận thanh toán demo.", At = paidAt },
                    new OrderHistory { ActorId = sales.Id, Status = "Completed", At = completedAt }
                ],
                Payments =
                [
                    new Payment { Amount = soldCar.Price, Reference = PaymentReference, ConfirmedById = admin.Id, At = paidAt }
                ]
            });

            if (!await db.Reviews.AnyAsync(r => r.UserId == customer.Id && r.CarVariantId == soldCar.Id))
                db.Reviews.Add(new Review
                {
                    UserId = customer.Id, CarVariantId = soldCar.Id, Rating = 5,
                    Comment = "[DEMO] Nhân viên tư vấn rõ ràng, giao xe đúng hẹn."
                });
        }

        if (!await db.TestDriveBookings.AnyAsync(b =>
                b.UserId == customer.Id && b.CarVariantId == pendingCar.Id && b.Phone == DemoPhone))
            db.TestDriveBookings.Add(new TestDriveBooking
            {
                UserId = customer.Id, AssignedSalesId = sales.Id, CarVariantId = pendingCar.Id,
                ScheduledAt = now.AddDays(7), Phone = DemoPhone, Note = BookingNote
            });
        if (!await db.QuoteRequests.AnyAsync(q => q.UserId == customer.Id && q.Message == QuoteMessage))
            db.QuoteRequests.Add(new QuoteRequest
            {
                UserId = customer.Id, AssignedSalesId = sales.Id, CarVariantId = pendingCar.Id,
                Phone = DemoPhone, Message = QuoteMessage
            });
        if (!await db.Favorites.AnyAsync(f => f.UserId == customer.Id && f.CarVariantId == pendingCar.Id))
            db.Favorites.Add(new Favorite { UserId = customer.Id, CarVariantId = pendingCar.Id });
        if (!await db.Notifications.AnyAsync(n => n.UserId == customer.Id && n.Message == WelcomeMessage))
            db.Notifications.Add(new Notification { UserId = customer.Id, Message = WelcomeMessage });
    }
}
