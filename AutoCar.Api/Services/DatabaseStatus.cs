using System.Data.Common;
using AutoCar.Api.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace AutoCar.Api.Services;

public sealed class DatabaseStatus
{
    public string? InitializationError { get; set; }

    public static string Explain(Exception exception)
    {
        for (Exception? current = exception; current != null; current = current.InnerException)
        {
            if (current is CloudOperationException) return current.Message;
            if (current is PostgresException pg) return pg.SqlState switch
            {
                "28P01" or "28000" => "PostgreSQL từ chối đăng nhập. Kiểm tra username Session pooler và Database Password trong cấu hình local.",
                "3D000" => "Không tìm thấy database PostgreSQL đã cấu hình.",
                "42501" => "Tài khoản PostgreSQL thiếu quyền. Kiểm tra quyền schema autocar và quyền migration của tiến trình bảo trì.",
                "42P01" or "3F000" => "Schema Cloud chưa được khởi tạo. Chạy lệnh migration từ tiến trình bảo trì được chỉ định.",
                "53300" => "Đã đạt giới hạn kết nối PostgreSQL. Giảm Database:MaxPoolSize hoặc số API instance.",
                "23505" => "Dữ liệu trùng khóa duy nhất. Kiểm tra dữ liệu nguồn và kế hoạch chuyển đổi.",
                "23503" => "Dữ liệu vi phạm quan hệ khóa ngoại. Giao dịch chưa được hoàn tất.",
                "40001" or "40P01" => "Giao dịch đang cạnh tranh. Thử lại toàn bộ thao tác sau khi tải dữ liệu mới.",
                _ => $"PostgreSQL chưa hoàn tất thao tác (SQLSTATE {pg.SqlState}). Không ghi nội dung bản ghi hoặc mật khẩu vào log."
            };
            if (current is NpgsqlException or TimeoutException)
                return "Không kết nối được PostgreSQL. Kiểm tra DNS, Internet, Session pooler cổng 5432, SSL và trạng thái project Supabase.";
            if (current is SqlException sql) return sql.Number switch
            {
                18456 => "SQL Server từ chối đăng nhập. Kiểm tra Windows Authentication hoặc SQL login và quyền kết nối.",
                4060 => "Không mở được database SQL Server. Kiểm tra tên và quyền truy cập.",
                262 => "Tài khoản SQL Server thiếu quyền tạo database.",
                20 => "Kết nối SQL Server gặp lỗi TLS/SChannel trước khi đăng nhập.",
                26 or 40 or 53 => "Không tìm thấy SQL Server. Kiểm tra server/instance, địa chỉ TCP và cổng.",
                2714 => "Schema SQL Server đã có bảng nhưng migration history chưa khớp. Kiểm tra database/README.md.",
                _ => $"SQL Server chưa hoàn tất thao tác (error {sql.Number})."
            };
        }
        return "Thao tác database chưa hoàn tất. Kiểm tra cấu hình theo SUPABASE_SETUP.md. Không ghi cấu hình bí mật vào log.";
    }

    public async Task<IResult> Check(AppDbContext db, IWebHostEnvironment environment)
    {
        var postgres = db.Database.IsNpgsql();
        try
        {
            await db.Database.OpenConnectionAsync();
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToArray();
            if (InitializationError != null || pending.Length > 0)
                return Results.Json(new { status="needs-initialization", provider=postgres?"PostgreSQL":"SqlServer", pendingMigrations=pending }, statusCode:503);
            var brands = await db.Brands.CountAsync();
            var roles = await db.Roles.CountAsync();
            if (postgres || !environment.IsDevelopment())
                return roles < 3 ? Results.Json(new { status="needs-initialization", provider=postgres?"PostgreSQL":"SqlServer" }, statusCode:503)
                    : Results.Ok(new { status="connected", provider=postgres?"PostgreSQL":"SqlServer" });
            var connection = db.Database.GetDbConnection();
            return Results.Ok(new {
                status="connected", provider="SqlServer", server=connection.DataSource, database=connection.Database,
                brands, cars=await db.CarVariants.CountAsync(), images=await db.CarImages.CountAsync(),
                users=await db.Users.CountAsync(), roles, userRoles=await db.UserRoles.CountAsync()
            });
        }
        catch (Exception ex) when (ex is DbException or InvalidOperationException or ArgumentException or TimeoutException or IOException)
        {
            return Results.Json(new { status="unavailable", provider=postgres?"PostgreSQL":"SqlServer", hint=Explain(ex) }, statusCode:503);
        }
        finally { await db.Database.CloseConnectionAsync(); }
    }
}
