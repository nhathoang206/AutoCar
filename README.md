# AutoCar

Chức năng [hóa đơn, hợp đồng mua xe và thời hạn thanh toán / giao xe / bảo hành](docs/ORDER_DOCUMENTS.md) dành cho khách hàng và quản trị; hỗ trợ xem, in A4 và lưu PDF.

Mới bắt đầu kiểm thử API: [hướng dẫn đầy đủ 65 thao tác Swagger, giải thích tiếng Việt và ví dụ dữ liệu mới](docs/SWAGGER_FULL_TEST_GUIDE.md).

Hướng dẫn thao tác: [đăng nhập, thêm xe bằng REST API và kiểm tra Supabase trên máy khác](docs/SUPABASE_DEMO.md). Dữ liệu cũ đã được đối chiếu trên Supabase ngày 19/12/2026; xe mẫu đồng bộ có mã `SUPABASE-DEMO-01`, ID `81`.

Để xe, đơn hàng, lịch sử xử lý và thanh toán trên Web/API tự xuất hiện trong SQL Server và xem bằng SSMS, xem [hướng dẫn bật đồng bộ một chiều từ Supabase](docs/SQL_SERVER_MIRROR.md). Tính năng mặc định tắt, khi bật sẽ đối chiếu khoảng 15 giây/lần; Supabase tiếp tục là dữ liệu chính.

Để các máy dùng chung dữ liệu và ảnh qua Internet, xem [hướng dẫn Supabase Cloud](SUPABASE_SETUP.md). Nhánh `master` hỗ trợ PostgreSQL qua Session pooler, Supabase Storage và chế độ SQL Server dự phòng. Mỗi máy cần cấu hình bí mật riêng trong file local hoặc User Secrets; Git không chứa mật khẩu và khóa Cloud. Cloud không tự chạy migration hoặc seed khi thành viên mở Visual Studio. Hướng dẫn SQL Server cục bộ hiện có tiếp tục ở bên dưới.

AutoCar là website showroom và quản lý bán xe dùng ASP.NET Core .NET 8, SQL Server hoặc PostgreSQL, EF Core và ASP.NET Core Identity.

| Project | Chức năng |
| --- | --- |
| `AutoCar.Api` | REST API, danh mục xe, nghiệp vụ, kết nối SQL Server/PostgreSQL, Identity và JWT |
| `AutoCar.Web` | Giao diện MVC, đăng nhập bằng cookie và gọi API qua HTTP |
| `AutoCar.Shared` | DTO và quy tắc kiểm tra dữ liệu dùng chung |
| `AutoCar.Tests`, `AutoCar.Web.Tests` | Bộ kiểm tra chạy bằng `dotnet run` |

## 1. Cài phần mềm và tải mã nguồn

- Visual Studio 2022 với workload **ASP.NET and web development**. Dùng bản 17.12 trở lên để chọn cấu hình chạy chung có sẵn.
- .NET 8 SDK và ASP.NET Core Runtime 8. Chạy `dotnet --list-sdks` và `dotnet --list-runtimes` để kiểm tra.
- Git, SQL Server Express LocalDB hoặc một instance SQL Server có thể kết nối, và SQL Server Management Studio (SSMS).

Mở PowerShell tại thư mục bạn muốn lưu đồ án. Lần đầu chạy:

```powershell
git clone https://github.com/nhathoang206/AutoCar.git
cd AutoCar
dotnet restore AutoCar.sln
```

Nếu đã clone, dừng API và Web, mở PowerShell tại thư mục `AutoCar`, kiểm tra thay đổi riêng rồi cập nhật nhánh `master`:

```powershell
git status
git pull --ff-only origin master
dotnet restore AutoCar.sln
```

Mở **AutoCar.sln** trong Visual Studio. `AutoCar.slnx` là solution của project mẫu cũ.

## 2. Cấu hình SQL Server

Kết nối thử từ SSMS để xác nhận đúng tên server và loại xác thực. Nếu dùng LocalDB, nhập `(localdb)\MSSQLLocalDB` và chọn **Windows Authentication**. Đây cũng là cấu hình mặc định của API trong Development. Mỗi tài khoản Windows có thể có instance LocalDB riêng, vì vậy hãy mở SSMS bằng cùng tài khoản chạy Visual Studio.

Để cấu hình riêng, chạy lệnh sau một lần nếu file local chưa có:

```powershell
Copy-Item AutoCar.Api/appsettings.Local.example.json AutoCar.Api/appsettings.Local.json
```

Trong `AutoCar.Api/appsettings.Local.json`, thay giá trị `ConnectionStrings.DefaultConnection` theo kết nối SSMS của bạn. Ví dụ Windows Authentication với một named instance:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.\\YOUR_INSTANCE;Database=AutoCarDB;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;"
  }
}
```

Ví dụ SQL Server Authentication với instance bật chế độ Mixed Mode và có SQL login được cấp quyền:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost,1433;Database=AutoCarDB;User ID=YOUR_SQL_LOGIN;Password=YOUR_SQL_PASSWORD;Encrypt=True;TrustServerCertificate=True;"
  }
}
```

Thay các giá trị mẫu bằng server, cổng và thông tin đăng nhập của bạn. Trong JSON, viết `\\` cho dấu gạch chéo ngược trong tên instance. Nếu mật khẩu SQL chứa dấu chấm phẩy, bọc giá trị mật khẩu bằng dấu ngoặc kép của connection string và escape các dấu ngoặc kép trong JSON.

Lần đầu, login cần quyền kết nối `master` và tạo database. Nếu quyền tạo bị hạn chế, nhờ quản trị viên tạo `AutoCarDB` trước và cấp quyền áp dụng migration, đọc và ghi dữ liệu trong database đó. `TrustServerCertificate=True` dùng cho ví dụ cục bộ. Khi triển khai, dùng chứng chỉ SQL Server hợp lệ.

`appsettings.Local.json` được Git bỏ qua. Mật khẩu demo đọc từ mục `Seed:Demo` trong cấu hình Development dùng chung, vì vậy các khóa `Seed:Password` và `Seed:AdminPassword` cũ trong file local có thể bỏ đi. API đọc cấu hình Development, sau đó là file local, biến môi trường và tham số dòng lệnh. Có thể đặt bí mật qua `ConnectionStrings__DefaultConnection` và `Jwt__Key`. JWT key được tạo ngẫu nhiên khi chạy Development nếu bạn để trống. Ngoài Development cần cung cấp JWT key riêng từ cấu hình triển khai.

## 3. Chạy API và Web cùng lúc

1. Trong Visual Studio, chọn **AutoCar API + Web** cạnh nút Start. Nếu chưa thấy, mở **Configure Startup Projects** của solution, chọn **Multiple startup projects** và đặt **Start** cho `AutoCar.Api` và `AutoCar.Web`.
2. Chọn launch profile **AutoCar.Api** và **AutoCar.Web** loại **Project**. Hai profile này đặt môi trường `Development` và các cổng bên dưới.
3. Nhấn **F5**. API tự tạo database nếu thiếu, áp dụng migration và thêm dữ liệu demo còn thiếu. Lần đầu có thể chờ vài giây. Sau đó mở trang Web và trang chẩn đoán database.

| Địa chỉ | Mục đích |
| --- | --- |
| <http://localhost:5080> | Website |
| <http://localhost:5080/dang-nhap> | Đăng nhập |
| <http://localhost:5180/swagger> | Thử REST API |
| <http://localhost:5180/health/database> | Kiểm tra SQL, migration và dữ liệu |

Có thể mở hai cửa sổ PowerShell ở thư mục solution rồi chạy lần lượt:

```powershell
dotnet run --project AutoCar.Api --launch-profile AutoCar.Api
dotnet run --project AutoCar.Web --launch-profile AutoCar.Web
```

Nếu đổi cổng API, thêm `{"Api":{"BaseUrl":"http://localhost:CONG_API/"}}` vào `AutoCar.Web/appsettings.Local.json`, thay `CONG_API` bằng số cổng. Nếu đổi cổng Web, cập nhật `WebOrigin` trong file local của **API** bằng đúng scheme, host và cổng của Web, bỏ dấu `/` ở cuối. Sau đó khởi động lại cả hai project.

## 4. Tài khoản và dữ liệu demo

| Vai trò | Tên đăng nhập | Mật khẩu |
| --- | --- | --- |
| Admin | `admin` hoặc `admin@autocar.local` | `DemoAdmin@2026!` |
| Sales | `sales@autocar.local` | `DemoCustomer@2026!` |
| Customer | `customer1@autocar.local` đến `customer5@autocar.local` | `DemoCustomer@2026!` |

Các tài khoản trên chỉ đăng nhập được trong Development. Admin và Sales vào `/admin`. Sales có thể xem đơn hàng, lịch hẹn và yêu cầu tư vấn được phân công. Customer vào `/tai-khoan` để xem đơn, lịch hẹn, tư vấn và thông báo.

Khi khách đặt xe mới, Admin nhận thông báo ở góc dưới bên trái trang quản trị. Khi Admin giao đơn, Sales được giao nhận thông báo tương tự. Trang đang mở kiểm tra khoảng 10 giây/lần; bấm × để đóng và đánh dấu đã đọc. Thông báo chưa đọc được giữ trong database và hiện khi quay lại trang quản trị. Sau khi cập nhật mã, chạy lại API và Web rồi tải lại trang.

Database mới có 15 hãng, 39 dòng, 78 phiên bản, ảnh xe, giá minh họa, tồn kho và khuyến mãi. `customer1` có xe yêu thích, lịch lái thử, yêu cầu tư vấn, một đơn chờ xác nhận và một đơn đã thanh toán, bàn giao. Đơn đã bán có thanh toán, lịch sử và đánh giá, đồng thời ghi nhận một xe đã bán trong tồn kho phiên bản demo. Trình tự trình diễn có trong [kịch bản demo](docs/DEMO_GUIDE.md).

Khi dùng database cũ, seed giữ mã và giá của phiên bản đã có, thêm tồn kho hoặc ảnh còn thiếu và bổ sung vai trò thiếu của tài khoản demo xác định được. Tài khoản demo nhận diện được từ seed cũ chuyển sang cấu hình mới một lần và giữ nguyên ID. Tài khoản thường giữ mật khẩu hiện tại. Nếu gặp xung đột tên đăng nhập hoặc email với hồ sơ hiện có, xem lỗi trong console và dùng database demo riêng trong khi xác minh hồ sơ.

## 5. Kiểm tra trong SSMS và xử lý lỗi

Trong SSMS, kết nối đúng instance, mở **Databases**, bấm Refresh, chọn `AutoCarDB` rồi mở **New Query**. Chạy:

```sql
USE [AutoCarDB];
SELECT MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
SELECT COUNT(*) AS Cars FROM dbo.CarVariants;
SELECT COUNT(*) AS Photos FROM dbo.CarImages;
SELECT COUNT(*) AS InventoryRows FROM dbo.CarInventories;
SELECT Status, PaymentStatus, COUNT(*) AS Orders FROM dbo.Orders GROUP BY Status, PaymentStatus;
SELECT u.UserName, u.Email, r.Name AS Role
FROM dbo.AspNetUsers u
LEFT JOIN dbo.AspNetUserRoles ur ON ur.UserId = u.Id
LEFT JOIN dbo.AspNetRoles r ON r.Id = ur.RoleId
ORDER BY u.UserName, r.Name;
```

| Hiện tượng | Cách xử lý |
| --- | --- |
| `/health/database` báo `connected` nhưng `users` hoặc `userRoles` bằng 0 | Kiểm tra API chạy Development và `Database:Initialize` là `true`; mở đúng instance/database trong SSMS rồi khởi động lại API. |
| `needs-initialization` (HTTP 503) | Xem `pendingMigrations`, `detail` và console của API. Nếu đã có bảng nhưng thiếu migration history, tham khảo [quy trình kiểm tra schema bằng SQL](database/README.md). |
| `unavailable` (HTTP 503) | Xem `errorNumber` và `hint`. Xác minh SQL Server đang chạy, tên instance/cổng, thông tin xác thực, quyền truy cập và TLS. Với SQL Authentication, kiểm tra Mixed Mode và quyền login. |
| API có dữ liệu nhưng Web không kết nối | Kiểm tra cả hai project đang chạy và `Api:BaseUrl` trỏ đúng cổng. Chọn đúng profile **Project** nếu Visual Studio đang dùng IIS Express. |
| Không đăng nhập được | Dùng tài khoản trong bảng trên, kiểm tra vai trò trong SSMS và lỗi khởi tạo. Nếu tài khoản demo đã được đổi mật khẩu sau lần tạo hoặc chuyển đổi đầu tiên, dùng mật khẩu đã đổi hoặc chạy với database thử nghiệm mới. Nếu bị khóa do thử sai nhiều lần, đợi thời gian khóa kết thúc rồi thử lại. |

`/health` chỉ xác nhận tiến trình API đang chạy. Để chạy lại toàn bộ bước migration và seed chủ động trong Development, dừng API và chạy từ thư mục gốc:

```powershell
dotnet run --project AutoCar.Tests -- --database
```

Migration và seed là cách cài đặt mặc định. Repo có script SQL kiểm tra và khôi phục **schema** cho trường hợp cần dùng SSMS. Sau khi chạy script, khởi động API Development để seed dữ liệu và tài khoản. [Hướng dẫn script SQL dự phòng](database/README.md).

## 6. Kiểm thử trên database riêng

```powershell
dotnet restore AutoCar.sln
dotnet build AutoCar.sln --no-restore
dotnet test AutoCar.sln --no-build --no-restore
dotnet run --project AutoCar.Tests
dotnet run --project AutoCar.Web.Tests
```

Hai project kiểm tra là chương trình console, nên cần hai lệnh `dotnet run` để thực thi các bài kiểm tra.

1. Mở hai cửa sổ PowerShell để chạy API và Web. Trong cửa sổ API, đặt `ConnectionStrings__DefaultConnection` bằng connection string hợp lệ với `Database=AutoCarDB_TestFresh`. Dùng tên mới nếu database này đã tồn tại. Chạy API, kiểm tra `/health/database` trả `connected` với đúng tên và các số đếm dự kiến.
2. Đăng nhập cả ba vai trò ở Web. Kiểm tra Admin mở `/admin/users`, Sales xem yêu cầu tư vấn được gán và bị chặn ở trang quản lý người dùng, Customer xem `/tai-khoan` và bị chặn ở `/admin`. Trong Swagger, gọi `POST /api/auth/login` rồi dùng access token kiểm tra `GET /api/users` trả 200 cho Admin, 403 cho Sales/Customer và 401 khi thiếu token.
3. Dừng và khởi động lại API cùng connection string thử nghiệm. So sánh số lượng xe, ảnh, người dùng, liên kết vai trò, đơn và thanh toán trước/sau. Đơn đã thanh toán chỉ được ghi nhận một lần.
4. Kiểm tra kịch bản nâng cấp trên **bản sao riêng** của database đã có xe và chưa có tài khoản. Ghi lại mã, giá, tồn kho xe hiện có rồi chạy API với connection string của bản sao. Kiểm tra tài khoản và vai trò được thêm, đồng thời đối chiếu danh mục cũ.

Để kiểm thử nghiệp vụ, giữ API và Web chạy với **database thử nghiệm** rồi chạy script dưới đây trong PowerShell. Nếu dùng cổng riêng, truyền thêm `-Api` và `-Web`. Script tạo thêm dữ liệu QA và ghi kết quả vào file JSON đã chọn.

```powershell
$env:AUTOCAR_TEST_PASSWORD = 'DemoCustomer@2026!'
$env:AUTOCAR_ADMIN_PASSWORD = 'DemoAdmin@2026!'
New-Item -ItemType Directory -Path tmp -Force | Out-Null
powershell -File scripts/Test-Integration.ps1 -ResultsPath tmp/AutoCar-Integration.json
```

Tài liệu bổ sung gồm [API](docs/API_DOCUMENTATION.md), [thiết kế database](docs/DATABASE_DESIGN.md), [use case](docs/USE_CASES.md) và [kịch bản báo cáo](docs/DEMO_GUIDE.md).
