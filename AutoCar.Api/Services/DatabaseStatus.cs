using AutoCar.Api.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace AutoCar.Api.Services;

public sealed class DatabaseStatus
{
    public string? InitializationError { get; set; }

    public static string Explain(Exception exception)
    {
        var sql = exception as SqlException ?? exception.InnerException as SqlException;
        return sql?.Number switch
        {
            18456 => "SQL Server từ chối đăng nhập. Kiểm tra Windows Authentication hoặc SQL login và quyền kết nối.",
            4060 => "Không mở được database. Kiểm tra tên và quyền truy cập database của tài khoản kết nối.",
            262 => "Tài khoản kết nối thiếu quyền tạo database. Nhờ quản trị viên tạo database và cấp quyền migration.",
            20 => "Kết nối gặp lỗi TLS/SChannel trước khi đăng nhập. Đây chưa phải bằng chứng mật khẩu sai.",
            26 or 40 or 53 => "Không tìm thấy SQL Server. Kiểm tra server/instance hoặc địa chỉ TCP và cổng.",
            2714 => "Schema đã có bảng nhưng migration history chưa khớp. Chạy toàn bộ database/scripts/AutoCarDB.sql đã cập nhật trong SSMS.",
            _ when exception is InvalidOperationException => exception.Message,
            _ => "Kiểm tra chi tiết lỗi khởi tạo trong console AutoCar.Api."
        };
    }

    public async Task<IResult> Check(AppDbContext db, IWebHostEnvironment environment)
    {
        var connection = new SqlConnectionStringBuilder();
        try
        {
            connection.ConnectionString = db.Database.GetConnectionString() ?? "";
            await db.Database.OpenConnectionAsync();
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
            if (!environment.IsDevelopment())
                return pending.Length == 0 ? Results.Ok(new { status = "connected" })
                    : Results.Json(new { status = "needs-initialization" }, statusCode: 503);

            if (InitializationError != null || pending.Length > 0)
                return Results.Json(new { status = "needs-initialization", server = connection.DataSource, database = connection.InitialCatalog, pendingMigrations = pending, detail = InitializationError }, statusCode: 503);
            return Results.Ok(new
            {
                status = "connected",
                server = connection.DataSource,
                database = connection.InitialCatalog,
                brands = await db.Brands.CountAsync(),
                cars = await db.CarVariants.CountAsync(),
                images = await db.CarImages.CountAsync(),
                users = await db.Users.CountAsync(),
                roles = await db.Roles.CountAsync(),
                userRoles = await db.UserRoles.CountAsync()
            });
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException or ArgumentException)
        {
            if (!environment.IsDevelopment())
                return Results.Json(new { status = "unavailable" }, statusCode: 503);

            var sql = ex as SqlException ?? ex.InnerException as SqlException;
            return Results.Json(new { status = "unavailable", server = connection.DataSource, database = connection.InitialCatalog, errorNumber = sql?.Number, hint = Explain(ex), detail = sql?.Message ?? ex.Message }, statusCode: 503);
        }
    }
}
