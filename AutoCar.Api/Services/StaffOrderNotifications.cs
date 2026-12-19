using AutoCar.Api.Models;

namespace AutoCar.Api.Services;

public static class StaffOrderNotifications
{
    public const string NewOrderPrefix = "Đơn đặt xe mới #";
    public const string AssignedOrderPrefix = "Bạn được giao đơn #";

    public static Notification NewOrder(string adminId, int orderId) =>
        new() { UserId = adminId, Message = $"{NewOrderPrefix}{orderId}. Khách hàng vừa đặt xe." };

    public static Notification AssignedOrder(string salesId, int orderId) =>
        new() { UserId = salesId, Message = $"{AssignedOrderPrefix}{orderId}. Admin vừa phân công bạn xử lý đơn." };
}
