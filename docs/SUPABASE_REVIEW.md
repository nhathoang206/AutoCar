# Báo cáo chuyển đổi Supabase Cloud

**Cập nhật vận hành 19/12/2026:** đã xác nhận dữ liệu cũ có đầy đủ trên Supabase thật bằng đối chiếu 21 bảng; đã kiểm tra Storage thật, đăng nhập MVC, JWT dùng chung, tạo một xe bằng REST API và đọc qua hai tiến trình độc lập. Bộ test hiện đạt 40/40 với PostgreSQL thử nghiệm cục bộ. Chi tiết và giới hạn kiểm tra máy khác ở [SUPABASE_DEMO.md](SUPABASE_DEMO.md). Các kết quả/giới hạn bên dưới là báo cáo tại thời điểm phát triển Cloud ban đầu.

Phần tích hợp được phát triển trên nhánh feature/supabase-cloud và được đưa vào bản cập nhật toàn bộ dự án cho nhánh master. Không có migration/copy/xóa/reset dữ liệu thật trên AutoCar-VN hoặc SQL Server trong quá trình cập nhật mã nguồn.

## Kết quả triển khai

Đã bổ sung provider PostgreSQL và migration riêng trong schema autocar, giữ migration SQL Server cũ. Identity, DTO, giao diện, CSS và nghiệp vụ tiếp tục dùng như hiện tại. RowVersion Base64 được giữ bằng bytea và trigger. Cloud không chạy seed demo, không reset mật khẩu và không tự migrate lúc API khởi động.

API upload ảnh bằng Secret Key sb_secret_ trong header apikey. Đường dẫn logic ảnh vẫn là /uploads/... và được ánh xạ tới public bucket car-images. API ghi/xóa ảnh yêu cầu Admin. Không có policy anon upload/delete hoặc mở truy cập trực tiếp bảng nhạy cảm.

Lệnh cloud-import-plan/cloud-import hỗ trợ copy 21 bảng vào đích trống, giữ ID, hashes, stamps, FK, số tiền và giá trị nghiệp vụ. Lệnh cloud-images-plan/cloud-images copy ảnh được tham chiếu, giữ file gốc và không overwrite đối tượng đã có. Mọi thao tác copy cần cờ xác nhận do người vận hành truyền vào sau phê duyệt.

## Kết quả kiểm thử

Lần kiểm tra trước khi cập nhật toàn bộ dự án: build thành công với 0 warnings và 0 errors; xUnit đạt 36 bài, bỏ qua 1 bài cần PostgreSQL kiểm thử cục bộ; bộ console API đạt 23/23 và Web đạt 12/12. Bảng dưới đây ghi lại kết quả kiểm thử của đợt phát triển Cloud trước đó, bao gồm lần có PostgreSQL cục bộ.

| Kiểm tra | Kết quả |
| --- | --- |
| dotnet restore AutoCar.sln | Đạt, 5 project |
| dotnet build AutoCar.sln --no-restore | Đạt, 0 warnings, 0 errors |
| dotnet test AutoCar.sln, có PostgreSQL kiểm thử cục bộ | 18/18 đạt, 0 skip |
| dotnet run --project AutoCar.Tests | 23/23 kiểm tra console đạt |
| dotnet run --project AutoCar.Web.Tests | 12/12 kiểm tra console đạt |
| SQL Server migration/schema generation cũ | Đạt, migration cũ không thay đổi |
| PostgreSQL migration và SQL script ngoại tuyến | Đạt |
| Smoke HTTP API với cấu hình Cloud ngoại tuyến | Đạt startup không auto-seed/migrate, anonymous upload 401, ảnh redirect đúng bucket, health 503 không lộ bí mật |
| PostgreSQL 17.9 trên localhost riêng | Đạt migration lặp, khóa bảo trì, seed giữ password đã đổi, concurrency hai DbContext, bulk update, Unicode, UTC, decimal, stock constraints, rollback, đơn/thanh toán, health |
| Đường copy scalar trên PostgreSQL thật với nguồn DbDataReader giả lập | Đạt bảo toàn ID/password hash/stamps/UTC và nâng sequence |
| Storage HTTP giả lập | Đạt header sb_secret_, MIME, xử lý lỗi an toàn và phân quyền |
| Kiểm tra Git secrets và git diff --check | Không phát hiện khóa Cloud thật trong các file được quản lý, diff hợp lệ |

Database kiểm thử mới có tên autocar_test_<GUID> nằm trong tmp/pgtest/data. Không xóa database thử nghiệm. Server tạm được dừng sau công việc. Khi thành viên chạy dotnet test mà không cấu hình AUTOCAR_LOCAL_POSTGRES_TEST, bài runtime được báo skip rõ ràng, các bài ngoại tuyến vẫn chạy.

## Các giới hạn còn lại

- Chưa kết nối Supabase với Password/Secret Key thật vì bạn sẽ tự điền sau. Chưa kiểm chứng TLS/Storage trên project thật hoặc thử bằng hai máy khác mạng.
- Chưa copy từ SQL Server thật. Đã kiểm tra đường insert bảo toàn scalar trên PostgreSQL bằng dữ liệu giả lập, thứ tự FK và cơ chế sequence. Phải chạy plan rồi kiểm tra dữ liệu nguồn trước khi phê duyệt copy thật.
- Copy database là một lần vào toàn bộ bảng trống, không có merge hoặc checkpoint từng bảng. Database lớn cần thử trên bản sao và lên lịch bảo trì.
- Đã chọn schema autocar và ICU und-x-icu. PostgreSQL kiểm thử có collation này. Nếu server đích thiếu ICU tương ứng, cần xử lý khả năng hỗ trợ collation trước khi migration.
- Ứng dụng giữ giới hạn ảnh 4 MB như trước dù bucket cho phép 20 MB. Ảnh catalog demo tiếp tục nằm trong Git. Ảnh upload cũ phải được copy từ máy gốc/backup.
- Realtime chưa bật. Đã đề xuất polling REST API hoặc Broadcast/outbox có kiểm soát, không mở bảng Identity/đơn/thanh toán cho trình duyệt.
- Xóa đối tượng ảnh là thao tác Admin riêng sau khi gỡ tham chiếu. Database và Storage không cùng giao dịch phân tán, tránh xóa file đồng thời với người khác thêm ảnh đó vào xe. Thay ảnh thông thường giữ file cũ.
- Quay lại SqlServer chỉ đổi nguồn dữ liệu. Không tự copy ngược thay đổi/ảnh Cloud về database local.
- Nhóm phát triển đang dùng tài khoản postgres do bạn chỉ định. Khi triển khai production tập trung, nên tạo role runtime ít quyền hơn và quản lý phiên Web nếu có nhiều Web instance.

## Các file thay đổi cho Cloud

- .gitignore
- AutoCar.Api/AutoCar.Api.csproj
- AutoCar.Api/Controllers/BrandsController.cs
- AutoCar.Api/Controllers/ManagementController.cs
- AutoCar.Api/Controllers/OrdersController.cs
- AutoCar.Api/Data/AppDbContext.cs
- AutoCar.Api/Data/CloudMaintenance.cs
- AutoCar.Api/Data/CloudOperationException.cs
- AutoCar.Api/Data/DatabaseConfiguration.cs
- AutoCar.Api/Data/DevelopmentAdminDefaults.cs
- AutoCar.Api/Data/DevelopmentDatabase.cs
- AutoCar.Api/Data/LocalImageTransfer.cs
- AutoCar.Api/Data/PostgresDbContext.cs
- AutoCar.Api/Data/PostgresInfrastructure.cs
- AutoCar.Api/Data/SeedData.cs
- AutoCar.Api/Data/SqlServerDataTransfer.cs
- AutoCar.Api/Middleware/ErrorMiddleware.cs
- AutoCar.Api/Migrations/PostgreSQL/20261216155532_InitialPostgres.Designer.cs
- AutoCar.Api/Migrations/PostgreSQL/20261216155532_InitialPostgres.cs
- AutoCar.Api/Migrations/PostgreSQL/PostgresDbContextModelSnapshot.cs
- AutoCar.Api/Program.cs
- AutoCar.Api/Services/CarService.cs
- AutoCar.Api/Services/DatabaseStatus.cs
- AutoCar.Api/Services/ImageStorage.cs
- AutoCar.Api/Services/SearchPattern.cs
- AutoCar.Api/appsettings.Local.example.json
- AutoCar.Api/appsettings.json
- AutoCar.Tests/AutoCar.Tests.csproj
- AutoCar.Tests/CloudTests.cs
- AutoCar.Tests/PostgresRuntimeTests.cs
- AutoCar.Tests/Program.cs
- AutoCar.Tests/Scaffolding.cs
- AutoCar.Tests/SqlScriptWriter.cs
- AutoCar.sln
- README.md
- SUPABASE_SETUP.md
- database/scripts/AutoCar.Supabase.sql
- docs/SUPABASE_REVIEW.md

## Các file giao diện đã có thay đổi trước công việc Cloud

- AutoCar.Web/Views/Home/Detail.cshtml
- AutoCar.Web/Views/Shared/_Layout.cshtml
- AutoCar.Web/wwwroot/css/detail.css
- AutoCar.Web/wwwroot/js/detail.js

Bốn file trên đã được giữ nguyên trong lượt chuyển Cloud. AutoCar.Shared không bị sửa. File appsettings.Local.json thật và các giá trị bí mật không bị ghi đè.

## Trình tự vận hành tiếp theo

Xem SUPABASE_SETUP.md và appsettings.Local.example.json. Tự điền cấu hình local/User Secrets, khởi tạo schema bằng cloud-migrate ở máy quản trị, xem import-plan, phê duyệt copy nếu cần, seed role còn thiếu, xem images-plan và copy ảnh được phê duyệt. Sau đó khởi động API/Web trên hai máy, kiểm tra health và thực hiện kịch bản đồng bộ trong phần 11 của tài liệu. Thành viên thường giữ MaintenanceEnabled=false.
