# Thiết lập Supabase Cloud cho AutoCar

**Đồng bộ về SSMS:** có thể bật [bản sao danh mục xe trên SQL Server](docs/SQL_SERVER_MIRROR.md) để tự cập nhật xe thêm/sửa trên Cloud. Đây là tính năng tùy chọn, một chiều, mặc định tắt; khi bật chỉ ghi 5 bảng danh mục vào kết nối đích riêng `SqlServerMirror`. Quy trình import SQL Server → Supabase bên dưới vẫn là thao tác riêng.

**Cập nhật 19/12/2026:** đã kết nối project thật và đối chiếu đầy đủ dữ liệu SQL Server cũ trên 21 bảng; đã thử đăng nhập, tạo xe ID 81 bằng REST API và đọc lại qua hai tiến trình API cùng Supabase. Xem [hướng dẫn thực hành và kết quả mới](docs/SUPABASE_DEMO.md), gồm cách kiểm tra tiếp trên máy tính khác và lệnh `--cloud-verify`. Các phần mô tả “chưa chạy trên AutoCar-VN” bên dưới ghi lại trạng thái tại thời điểm chuẩn bị ban đầu.

Tài liệu áp dụng cho nhánh `master`, ASP.NET Core .NET 8 và EF Core 8. Mã nguồn đã được chuẩn bị để chạy chung PostgreSQL và ảnh Supabase. Việc điền bí mật, khởi tạo schema và chuyển dữ liệu thật phải do người quản trị thực hiện sau khi xem xét kế hoạch. Các thao tác này chưa được chạy trên AutoCar-VN.

## 1. Kiến trúc và phạm vi thay đổi

- `AutoCar.Api` giữ REST API, Identity, JWT, phân quyền Admin/Sales/Customer, nghiệp vụ đặt xe và thanh toán. API kết nối PostgreSQL bằng Npgsql qua Session pooler. Data API của Supabase tiếp tục tắt.
- `AutoCar.Web` tiếp tục là MVC, dùng cookie và gọi API qua HTTP. Giao diện, CSS, DTO và các URL hiện tại được giữ nguyên.
- `AutoCar.Shared` giữ nguyên contracts và validation.
- `AutoCar.Tests` giữ chương trình kiểm tra console, bổ sung xUnit để `dotnet test` thực sự chạy bài kiểm tra Cloud. `AutoCar.Web.Tests` đã được thêm vào solution và tiếp tục chạy bằng `dotnet run`.
- `AutoCar.sln` là solution sử dụng. Project `AutoCar` chứa WeatherForecast và các tài nguyên mẫu cũ ngoài solution không tham gia ứng dụng thực tế.
- Migration SQL Server trong `AutoCar.Api/Migrations` giữ nguyên. Migration PostgreSQL nằm riêng trong `AutoCar.Api/Migrations/PostgreSQL`, gắn với `PostgresDbContext`.
- Schema Cloud là `autocar`, bao gồm 21 bảng Identity và nghiệp vụ. EF history cũng nằm trong schema này. Các bảng `auth`, `storage` và dữ liệu hệ thống Supabase không bị sửa.

Các máy có thể chạy API/Web riêng trên localhost rồi cùng kết nối Cloud qua Internet. Máy B không gọi `localhost` của máy A. Mỗi máy đọc database và bucket chung của AutoCar-VN. Việc thay dữ liệu không cần commit hoặc push GitHub.

Nếu triển khai website tập trung sau này, Web gọi API đã triển khai. Với nhiều API instance, dùng chung PostgreSQL, Storage và `Jwt:Key`. Web hiện giữ phiên bằng `SessionVault` trong RAM. Nếu một website chạy nhiều Web instance sau load balancer, cần sticky sessions hoặc chuyển kho phiên và Data Protection keys sang kho chung. Các máy tự chạy localhost không cần thay kho phiên.

## 2. Thông số dự án Cloud

| Mục | Giá trị |
| --- | --- |
| Project | AutoCar-VN |
| Project ID | `ilcvnxjlyigzucllvakq` |
| Region | South Asia, Mumbai |
| Provider | PostgreSQL |
| Connection | Session pooler |
| Host | `aws-0-ap-south-1.pooler.supabase.com` |
| Port | `5432` |
| Database | `postgres` |
| Username | `postgres.ilcvnxjlyigzucllvakq` |
| SSL | Require |
| Storage origin | `https://ilcvnxjlyigzucllvakq.supabase.co` |
| Bucket | `car-images`, public |
| Bucket limit | 20 MB |
| MIME | `image/jpeg`, `image/png`, `image/webp` |
| Data API | Disabled |

Ứng dụng tiếp tục giới hạn 4 MB mỗi ảnh và tối đa 12 ảnh trên một xe để giữ validation và giao diện hiện tại. Giới hạn 20 MB của bucket là trần phía dịch vụ, không tự thay giới hạn của ứng dụng.

## 3. Chuẩn bị và bảo toàn cấu hình hiện có

Cài Visual Studio 2022 với ASP.NET and web development và .NET 8 SDK/runtime. Mở terminal ở thư mục chứa `AutoCar.sln`.

```powershell
git clone https://github.com/nhathoang206/AutoCar.git
cd AutoCar
dotnet restore AutoCar.sln
dotnet build AutoCar.sln --no-restore
```

Nếu đã clone trước đó, kiểm tra thay đổi riêng bằng `git status`, chuyển sang nhánh `master` khi working tree cho phép rồi chạy `git pull --ff-only origin master`. Sau đó restore và build như trên. Không ghi đè các thay đổi riêng hoặc file cấu hình local khi cập nhật.

Nếu chưa có `AutoCar.Api/appsettings.Local.json`, tạo từ file mẫu.

```powershell
if (-not (Test-Path AutoCar.Api/appsettings.Local.json)) {
    Copy-Item AutoCar.Api/appsettings.Local.example.json AutoCar.Api/appsettings.Local.json
}
```

Nếu file đã có, mở và hợp nhất các mục Cloud từ file mẫu. Giữ lại `DefaultConnection` cũ để có thể quay lại SQL Server. Không chép đè file local đang chứa cấu hình riêng của bạn.

## 4. Điền bí mật trên máy quản trị

Có thể điền trực tiếp vào file local đã được Git bỏ qua. Thay các placeholder sau bằng giá trị thật trên máy của bạn.

- `ConnectionStrings.SupabaseConnection` chứa Database Password của project, username Session pooler và thông số kết nối trong bảng trên. Đây là mật khẩu PostgreSQL, không phải Secret Key.
- `Supabase.SecretKey` chứa khóa `sb_secret_...` dành riêng cho backend.
- `Jwt.Key` chứa chuỗi ngẫu nhiên dài ít nhất 32 ký tự, dùng chung cho các API instance cùng môi trường. Đây là khóa của AutoCar, tách biệt với khóa Supabase.
- `Seed.Cloud.AdminEmail` và `Seed.Cloud.AdminPassword` chỉ cần khi tạo Admin mới trên database trống. Không dùng email demo `@autocar.local` cho tài khoản triển khai thật.

Để sinh khóa JWT, chạy lệnh sau ở máy quản trị rồi lưu giá trị được in ra vào kho bí mật của nhóm. Không đưa giá trị đó vào chat hoặc Git.

```powershell
$jwtBytes = New-Object byte[] 64
$jwtGenerator = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$jwtGenerator.GetBytes($jwtBytes)
[Convert]::ToBase64String($jwtBytes)
$jwtGenerator.Dispose()
```

Bạn cũng có thể dùng **Manage User Secrets** khi bấm chuột phải vào project `AutoCar.Api` trong Visual Studio. UserSecretsId là `AutoCar.Api.Development`. Ví dụ cấu trúc trong secrets.json như sau, tự thay các placeholder trên máy của bạn.

```json
{
  "ConnectionStrings": {
    "SupabaseConnection": "Host=aws-0-ap-south-1.pooler.supabase.com;Port=5432;Database=postgres;Username=postgres.ilcvnxjlyigzucllvakq;Password=YOUR_DATABASE_PASSWORD;SSL Mode=Require;"
  },
  "Supabase": {
    "SecretKey": "YOUR_SB_SECRET_KEY"
  },
  "Jwt": {
    "Key": "YOUR_SHARED_RANDOM_JWT_KEY_AT_LEAST_32_CHARACTERS"
  }
}
```

Các mục không bí mật trong file local cần có các giá trị sau.

```json
{
  "Database": {
    "Provider": "PostgreSQL",
    "Initialize": false,
    "MaxPoolSize": 5
  },
  "Storage": {
    "Provider": "Supabase"
  },
  "Cloud": {
    "MaintenanceEnabled": false
  }
}
```

Trong Development, thứ tự ưu tiên từ thấp lên cao là appsettings chung, appsettings.Development, file local, User Secrets, biến môi trường, tham số dòng lệnh. Khi thay bí mật, khởi động lại API.

Trong Production, không đọc file local hoặc User Secrets. Cấp bí mật qua kho cấu hình triển khai hoặc biến môi trường `ConnectionStrings__SupabaseConnection`, `Supabase__SecretKey`, `Jwt__Key`. Đặt `Database__Provider=PostgreSQL`, `Storage__Provider=Supabase`, `Cloud__MaintenanceEnabled=false` và `AllowedHosts` theo host API thực tế.

Nếu mật khẩu PostgreSQL chứa dấu chấm phẩy hoặc dấu ngoặc kép, phải quote theo cú pháp Npgsql connection string và escape thêm theo JSON. Có thể dùng `NpgsqlConnectionStringBuilder` trong công cụ quản trị để tạo chuỗi kết nối. Không nối chuỗi từ giá trị người dùng hoặc ghi chuỗi kết nối ra log.

Publishable Key không cần cho luồng hiện tại. Trình duyệt không gọi Data API, không nhận Secret Key và không truy cập trực tiếp các bảng Identity. Không dùng Publishable Key làm mật khẩu database hoặc thay cho Secret Key.

## 5. Quyền và kết nối

API dùng `Npgsql.EntityFrameworkCore.PostgreSQL` 8.0.11 với EF Core 8.0.31 và Npgsql 8.0.9. `UseSqlServer` vẫn được dùng khi provider là SqlServer.

Npgsql bắt buộc SSL Mode Require, VerifyCA hoặc VerifyFull. Chế độ Require đáp ứng cấu hình bạn cung cấp và mã hóa đường truyền. Nếu cần xác minh danh tính server, dùng VerifyFull cùng CA phù hợp từ Supabase và giữ nguyên hostname Session pooler. Không dùng Disable để khắc phục lỗi Cloud.

Mỗi API instance mặc định tối đa 5 kết nối PostgreSQL, tối thiểu 0. Cấu hình chấp nhận từ 1 đến 20, giá trị quá lớn bị giới hạn về 20. Tính ngân sách tổng bằng số instance nhân MaxPoolSize, cộng một kết nối riêng của tiến trình bảo trì. Nhóm nhiều máy có thể đặt MaxPoolSize bằng 2. Session pooler giữ kết nối backend theo phiên nên cần kiểm tra giới hạn thực tế của project.

Các tài khoản và role AutoCar vẫn nằm trong `autocar.AspNetUsers`, `AspNetRoles`, `AspNetUserRoles`, không tự chuyển thành Supabase Auth users. PasswordHash, SecurityStamp, ConcurrencyStamp và ID được giữ khi copy. JWT kiểm tra phiên và role từ database chung. Các tài khoản demo cũ vẫn chịu quy tắc chặn đăng nhập ngoài Development như trước.

Migration bật RLS cho các bảng nghiệp vụ, thu hồi quyền schema/table/sequence của PUBLIC và các role Supabase `anon`, `authenticated` nếu tồn tại. Không tạo policy mở quyền đọc Identity hoặc ghi dữ liệu nhạy cảm. Tài khoản postgres do bạn cung cấp có quyền owner/bypass cần thiết. Nếu triển khai với một role runtime ít quyền hơn, phải cấp quyền schema/table/sequence và policy backend riêng trước khi đổi connection. Việc tạo role runtime chưa được thực hiện.

## 6. Khởi tạo schema Cloud lần đầu

Chỉ một máy quản trị chạy các lệnh này. Người chạy API thông thường để MaintenanceEnabled bằng false. Dù Development đang có Database.Initialize=true, API PostgreSQL vẫn không tự migrate hoặc seed.

Có thể xem SQL được tạo ngoại tuyến trước khi áp dụng.

```powershell
dotnet run --project AutoCar.Tests -- --postgres-script
```

Script để xem xét nằm ở `database/scripts/AutoCar.Supabase.sql`. Script không chứa mật khẩu và không tự chạy khi mở Visual Studio. Cách áp dụng chuẩn là lệnh bảo trì dưới đây để có khóa chống chạy đồng thời.

```powershell
$env:ASPNETCORE_ENVIRONMENT = 'Development'
$env:DOTNET_ENVIRONMENT = 'Development'
$env:Cloud__MaintenanceEnabled = 'true'
dotnet run --project AutoCar.Api --no-launch-profile -- --cloud-migrate
```

Lệnh chỉ áp dụng migration tiến, tạo schema/bảng/index/trigger cần thiết, không tự seed demo. Một advisory lock trên một Session pooler connection riêng bảo vệ toàn bộ lệnh bảo trì. Tiến trình thứ hai sẽ dừng thay vì cùng thay schema hoặc seed. Tắt các API ghi dữ liệu trước lần chuyển đổi đầu tiên. Khóa bảo trì không tự chặn request của API đang chạy.

Nếu cần giữ dữ liệu SQL Server, làm phần 7 trước khi chạy seed. Đích copy phải trống ở cả 21 bảng, bao gồm bảng roles. Không seed trước rồi cố copy chồng lên Cloud.

Nếu bắt đầu database mới hoàn toàn, tự điền Seed.Cloud.AdminEmail và AdminPassword rồi chạy seed.

```powershell
dotnet run --project AutoCar.Api --no-launch-profile -- --cloud-seed
```

Seed chỉ tạo các role còn thiếu và Admin mới khi email chưa tồn tại. Admin đã tồn tại sẽ giữ nguyên mật khẩu, username và trạng thái khóa. Email trùng với người dùng không phải Admin làm lệnh dừng, không tự nâng quyền. Không có seed xe demo hoặc tự cập nhật giá/tồn kho trên Cloud. Nhóm có thể tạo hãng, dòng và xe bằng các API Admin hiện tại.

Sau khi hoàn tất bảo trì, xóa biến môi trường trên terminal quản trị.

```powershell
Remove-Item Env:Cloud__MaintenanceEnabled -ErrorAction SilentlyContinue
```

## 7. Kế hoạch chuyển dữ liệu SQL Server hiện có

Quy trình này chưa được chạy trên dữ liệu thật. Chỉ chạy lệnh có `--confirm-cloud-copy` sau khi bạn xem kế hoạch và xác nhận thực hiện. Mã không merge, truncate, upsert, reset hoặc ghi đè database đích đang có dữ liệu.

1. Sao lưu database SQL Server bằng công cụ của bạn, đồng thời sao lưu thư mục ảnh gốc ở phần 8. Giữ các bản sao đến khi xác minh xong.
2. Dừng các API đang ghi SQL Server để dữ liệu và ảnh ổn định trong suốt quá trình copy.
3. Điền `ConnectionStrings.SqlServerSource` trong file local/User Secrets bằng kết nối database nguồn. Login nguồn chỉ cần quyền SELECT. Không thay `DefaultConnection` hoặc database cũ trong SSMS.
4. Chạy `--cloud-migrate` như phần 6 để tạo schema PostgreSQL trống. Không chạy seed trước copy.
5. Bật MaintenanceEnabled tạm thời trên máy quản trị và xem kế hoạch.

```powershell
$env:Cloud__MaintenanceEnabled = 'true'
dotnet run --project AutoCar.Api --no-launch-profile -- --cloud-import-plan
```

Kế hoạch đọc số lượng từng bảng nguồn và đích. Dừng nếu bất kỳ bảng đích nào đã có dữ liệu. Kiểm tra đầu ra trước khi cho phép copy.

Sau khi tự xác nhận kế hoạch, chạy đúng lệnh sau.

```powershell
dotnet run --project AutoCar.Api --no-launch-profile -- --cloud-import --confirm-cloud-copy
```

Công cụ thực hiện SELECT trên SQL Server trong giao dịch đọc Serializable và INSERT theo thứ tự khóa ngoại vào một giao dịch PostgreSQL. Nó bảo toàn toàn bộ scalar fields, bao gồm ID dạng số và chuỗi, password hash, role links, giá, tồn kho, lịch sử, thanh toán, thông báo và refresh sessions. Không copy bảng migration history từ SQL Server. Sau copy, số lượng từng bảng được đối chiếu và sequence ID của PostgreSQL được đưa lên sau ID lớn nhất để tránh trùng khi thêm mới.

RowVersion được tạo mới bởi trigger PostgreSQL. Token chỉnh sửa đang giữ từ SQL Server cần được tải lại. Các thời điểm có offset được chuyển về UTC, PostgreSQL giữ độ chính xác microsecond. Hash mật khẩu và ID không bị thay theo thay đổi token hoặc độ chính xác thời gian.

Nếu vi phạm khóa, ràng buộc hoặc số lượng không khớp, giao dịch dữ liệu PostgreSQL chưa commit sẽ rollback. Cơ chế này không xóa hoặc sửa dữ liệu nguồn. Đây là copy một lần vào đích trống. Nếu đích đã có nghiệp vụ thật, cần một kế hoạch merge riêng được xem xét, không dùng lệnh này.

Sau copy, có thể chạy `--cloud-seed` để thêm role thiếu. Nếu cấu hình AdminEmail trỏ đến Admin đã nhập, seed giữ nguyên password hash hiện có. Không đặt AdminEmail sang một người dùng Customer/Sales để tránh xung đột quyền.

Công cụ hiện copy từng bản ghi trong giao dịch để kiểm tra rõ ràng và bảo toàn quan hệ. Database lớn cần ước lượng thời gian, thực hiện trong khoảng bảo trì và thử trên bản sao trước. Không có checkpoint giữa các bảng vì tất cả dữ liệu đích cùng commit. Chuyển đổi collation có thể phát hiện trùng khóa do cách viết hoa/thường. Không tự loại bỏ bản ghi trùng.

## 8. Chuyển ảnh cũ và luồng ảnh mới

Ảnh upload mới qua `POST /api/uploads` luôn vào `car-images` khi dùng Cloud. Endpoint yêu cầu JWT Admin. API kiểm tra kích thước, phần mở rộng và chữ ký JPEG/PNG/WebP trước khi upload. Secret Key được gửi trong header `apikey`, không gửi dưới dạng Bearer JWT.

Database giữ đường dẫn logic như `/uploads/40_KY_TU_HEX.jpg` với tên thực tế ngẫu nhiên gồm 40 ký tự hex viết hoa. API ánh xạ đường dẫn này sang public URL của bucket. Web vẫn dùng `/media/uploads/...` như trước, vì vậy không cần thay DTO, Razor hoặc CSS.

Để chuyển ảnh cũ, chạy trên máy đang giữ đủ `AutoCar.Api/wwwroot/uploads`, hoặc bản sao thư mục đó. Điền `Cloud.LocalUploadDirectory` bằng đường dẫn tuyệt đối nếu thư mục ở nơi khác.

```powershell
$env:Cloud__MaintenanceEnabled = 'true'
dotnet run --project AutoCar.Api --no-launch-profile -- --cloud-images-plan
```

Kế hoạch đọc các đường dẫn ảnh đang được xe hoặc logo hãng tham chiếu, kiểm tra đối tượng đã có trên Storage và file còn ở máy gốc. Nó không upload hoặc sửa database.

Sau khi xem kế hoạch và tự xác nhận, chạy lệnh copy.

```powershell
dotnet run --project AutoCar.Api --no-launch-profile -- --cloud-images --confirm-cloud-copy
Remove-Item Env:Cloud__MaintenanceEnabled -ErrorAction SilentlyContinue
```

Tên đối tượng giữ nguyên nên đường dẫn trong database không đổi. Đối tượng đã có sẽ được bỏ qua. Upload không dùng upsert nên không ghi đè ảnh trên bucket. File gốc không bị xóa. Nếu bị gián đoạn, có thể chạy lại để tiếp tục các file còn thiếu. Phải khôi phục file thiếu từ máy gốc/backup trước khi xác nhận chuyển đổi hoàn tất. Ảnh orphan không còn được database tham chiếu vẫn được giữ trong backup local, không tự upload hoặc xóa.

Các ảnh `/catalog/...` là ảnh demo đã có trong Git và được phục vụ từ mỗi API như trước. Chúng không phải ảnh upload riêng trên một máy và không cần copy để thành viên khác thấy. Bucket Cloud chứa ảnh upload mới và ảnh upload cũ đã chuyển.

Sửa ảnh bằng cách upload đối tượng mới, sau đó cập nhật `CarInput.Images` hoặc `BrandInput.LogoUrl` qua API Admin. Việc thay danh sách ảnh không tự xóa file cũ. `DELETE /api/uploads/{name}` là endpoint Admin mới dành cho đối tượng đã gỡ tham chiếu. Endpoint trả 409 nếu ảnh còn được xe hoặc hãng sử dụng tại thời điểm kiểm tra. Do database và Storage là hai hệ thống riêng, tránh chỉnh sửa danh sách ảnh đồng thời với việc xóa file, và không dùng endpoint xóa cho quy trình chuyển ảnh. Không có cơ chế xóa ảnh hàng loạt tự động.

Không tạo policy Storage cho anon được INSERT, UPDATE hoặc DELETE. Public bucket chỉ phục vụ nhu cầu xem ảnh công khai. Các ảnh giấy tờ khách hàng, thông tin thanh toán hoặc tài liệu riêng tư không được upload vào bucket ảnh xe công khai này.

## 9. Cấu hình máy thành viên sau khi clone

Mỗi thành viên thực hiện một lần.

1. Nhận mã nguồn nhánh đã được chia sẻ theo quy trình Git của nhóm và mở AutoCar.sln.
2. Restore các package .NET.
3. Tạo file local từ mẫu nếu chưa có.
4. Điền connection Cloud và Secret Key bằng kênh chia sẻ bí mật của nhóm. Nhóm phát triển chạy API trực tiếp sẽ cần bí mật backend trên máy của mình. Người dùng website thông thường không nhận các khóa này.
5. Dùng chung Jwt.Key của cùng môi trường và giữ MaintenanceEnabled=false, Database.Initialize=false.
6. Chạy API và Web. Thành viên không chạy migration, seed hoặc import khi bắt đầu làm việc hằng ngày.

Tất cả thành viên phải chọn Database.Provider=PostgreSQL và Storage.Provider=Supabase. Nếu một máy còn chọn SqlServer, máy đó vẫn đọc dữ liệu local riêng.

## 10. Chạy API và Web đồng thời

Trong Visual Studio chọn cấu hình **AutoCar API + Web** ở cạnh nút Start, dùng profile loại **Project** của cả hai project. Launch profiles đặt Development và các cổng dưới đây.

Có thể mở hai terminal tại thư mục solution.

```powershell
dotnet run --project AutoCar.Api --launch-profile AutoCar.Api
```

```powershell
dotnet run --project AutoCar.Web --launch-profile AutoCar.Web
```

| Địa chỉ | Công dụng |
| --- | --- |
| `http://localhost:5080` | Website |
| `http://localhost:5180/swagger` | Thử REST API ở Development |
| `http://localhost:5180/health/database` | Kiểm tra PostgreSQL và schema |

Web mặc định gọi `http://localhost:5180/`. Nếu API dùng cổng khác, cấu hình `Api.BaseUrl` trong `AutoCar.Web/appsettings.Local.json`. Nếu Web dùng origin khác, chỉnh `WebOrigin` phía API. Các địa chỉ localhost của mỗi máy có thể giống nhau vì mỗi máy chạy tiến trình riêng.

## 11. Kiểm tra đồng bộ hai máy qua Internet

Thực hiện sau khi người quản trị đã khởi tạo Cloud, chuyển dữ liệu và ảnh được phê duyệt.

1. Máy A và B dùng Internet khác nhau, cùng cấu hình project Cloud và không trỏ về LocalDB. Mở `/health/database` trên cả hai máy, kỳ vọng HTTP 200 với `status=connected`, `provider=PostgreSQL`.
2. Máy A đăng nhập Admin, upload ảnh mới bằng giao diện quản trị hoặc POST /api/uploads. Tạo xe có IsVisible=true, thuộc hãng IsActive=true và dùng đúng đường dẫn ảnh vừa trả về.
3. Máy B tải lại `/xe`, chọn sắp xếp mới nhất và bỏ bộ lọc không phù hợp. Xe và ảnh mới phải xuất hiện. Mở chi tiết để kiểm tra đầy đủ thông số.
4. Máy A sửa giá. Máy B tải lại chi tiết và kiểm tra giá mới.
5. Hai máy cùng mở form sửa một xe. Máy A lưu trước. Máy B lưu từ dữ liệu cũ phải nhận 409 hoặc thông báo yêu cầu tải lại. Kiểm tra tương tự khi tồn kho vừa thay đổi.
6. Máy A đăng ký một tài khoản Customer. Máy B dùng thông tin tài khoản đó để đăng nhập. Hồ sơ và roles phải được đọc từ database chung.
7. Kiểm tra Customer/Sales không upload hoặc xóa ảnh qua API. Thiếu JWT nhận 401, role không phù hợp nhận 403.
8. Khởi động lại API trên một máy. Dữ liệu, giá và password hash phải giữ nguyên. Không xuất hiện log chạy demo seed Cloud.
9. Kiểm tra phân quyền đơn hàng, xác nhận tồn kho và ghi nhận thanh toán như kịch bản nghiệp vụ hiện tại.

Khác biệt phân trang/bộ lọc hoặc xe bị ẩn không phải mất đồng bộ. Phiên đăng nhập cookie và danh sách so sánh của trình duyệt vẫn thuộc phiên máy đó. Các bản ghi được lưu trong database chung mới là phần chia sẻ giữa các máy.

## 12. Tự cập nhật và Supabase Realtime

Bản tích hợp này đáp ứng nhìn thấy dữ liệu sau khi tải lại trang. Mỗi request danh sách hoặc chi tiết đều truy vấn PostgreSQL chung, không dùng cache danh mục trong RAM của từng API instance.

Chưa bật Supabase Realtime và chưa thêm JavaScript tự refresh, nhằm giữ nguyên hành vi và giao diện theo yêu cầu. Phương án phù hợp để triển khai tiếp là polling GET của REST API hiện tại từ Web, định kỳ khoảng 15 đến 30 giây khi tab đang hiển thị, giữ nguyên bộ lọc và phân trang. Cách này hoạt động với nhiều API instance vì mọi instance cùng đọc PostgreSQL. Khi quay lại tab hoặc mất kết nối rồi kết nối lại, tải lại dữ liệu một lần.

Nếu cần WebSocket, có thể bổ sung một bảng phiên bản danh mục hoặc outbox trong database và dùng Supabase Broadcast riêng cho sự kiện công khai. Trình duyệt nhận tín hiệu thay đổi rồi gọi API để lấy dữ liệu được phép. Cần cấu hình quyền kênh và đối chiếu hệ thống Identity/JWT hiện tại với Supabase trước khi triển khai.

Không subscribe toàn bộ `autocar.AspNetUsers`, Orders, Payments hoặc RefreshSessions từ trình duyệt. Không bật Data API, thêm anon SELECT policy hoặc mở schema autocar chỉ để có Realtime. SignalR chỉ phát sự kiện trong RAM của một API instance cũng chưa đủ cho mô hình nhiều instance nếu không có backplane/outbox chung.

## 13. Khác biệt SQL Server và PostgreSQL đã xử lý

| Nội dung | Cách xử lý |
| --- | --- |
| Provider | Chọn bằng Database.Provider, dùng DbContext PostgreSQL riêng |
| Chuỗi/text | Unicode PostgreSQL, collation ICU xác định `und-x-icu` để xử lý chữ hoa/thường ổn định giữa các locale server |
| Uniqueness | Giữ index hiện có, bổ sung unique index lower cho tên hãng, dòng theo hãng, mã xe, email, reference thanh toán |
| Tìm kiếm | ILIKE và escape ký tự `%`, `_`, `\` ở các tìm kiếm người dùng khi chạy PostgreSQL |
| Check constraints | Cột dùng dấu nháy kép trên PostgreSQL, dấu ngoặc vuông trên SQL Server |
| RowVersion | bytea 16 byte, BEFORE INSERT/UPDATE trigger và default DB. API vẫn trả token Base64 |
| Identity | GENERATED BY DEFAULT AS IDENTITY cho phép copy ID cũ, sequence được điều chỉnh sau copy |
| Thời gian | DateTimeOffset được chuẩn hóa UTC và lưu timestamptz. Hiển thị giờ địa phương vẫn ở Web |
| Số tiền | numeric(18,2), giữ precision/scale từ EF model |
| Giá trị mặc định | Giá trị nghiệp vụ hiện có được tạo bởi entities như trước, token có default phía DB |
| FK và xóa | Giữ DeleteBehavior.Restrict và các quan hệ Identity/nghiệp vụ |
| Migration | Lịch sử riêng trong autocar, không áp migration SQL Server lên PostgreSQL |
| Transactions | Giữ giao dịch Serializable cho đổi trạng thái đơn và thanh toán, PostgreSQL 40001/40P01 trả 409 để tải lại/thử lại toàn thao tác |
| Seed lock | Dedicated session advisory lock, chỉ lệnh bảo trì được chỉ định |
| SQL đặc thù | sp_getapplock và script SSMS chỉ dùng ở nhánh SqlServer. Cloud dùng SQL PostgreSQL riêng |

PostgreSQL timestamptz không giữ offset gốc và có độ chính xác microsecond. Giá trị thời điểm tuyệt đối vẫn được bảo toàn. Các khóa uniqueness dựa vào lower giữ phân biệt dấu. Nếu SQL Server nguồn dùng collation bỏ dấu hoặc quy tắc khoảng trắng khác, cần xem kết quả kiểm tra khóa và chuẩn hóa theo nghiệp vụ trước copy, không tự sửa dữ liệu nguồn.

## 14. Health và xử lý lỗi

Cloud health không trả số lượng tài khoản, connection string, host, password hash hoặc nội dung lỗi có thông tin bản ghi. HTTP 200 xác nhận schema dùng được và có đủ ba roles. Thiếu migration hoặc roles trả 503 needs-initialization. Lỗi kết nối trả 503 unavailable với gợi ý an toàn.

| Hiện tượng | Kiểm tra |
| --- | --- |
| 28P01/28000 | Database Password, username `postgres.ilcvnxjlyigzucllvakq`, không dùng email Supabase để đăng nhập PostgreSQL |
| Timeout/DNS | Project có hoạt động, Internet, firewall cho outbound 5432, đúng host Session pooler. Máy chỉ có IPv4 vẫn dùng Session pooler |
| TLS | Npgsql/native TLS, hostname, thời gian hệ thống, CA nếu dùng VerifyFull. Giữ Require tối thiểu |
| needs-initialization | Chỉ quản trị chạy cloud-migrate và cloud-seed, hoặc hoàn tất import trước seed |
| 42501 | Quyền kết nối và schema autocar, role backend phù hợp với RLS |
| 53300 | Hạ MaxPoolSize trên từng máy, dừng API instance không dùng, xem giới hạn project |
| Invalid JWT khi Storage | Đúng `sb_secret_` trong Supabase.SecretKey, chỉ header apikey. AutoCar JWT không phải Supabase JWT |
| 401/403 Storage | Khóa backend đang có hiệu lực, đúng project, không dùng Publishable Key hoặc legacy key ở cấu hình mới |
| 404 Storage/ảnh | Đúng bucket, đã chạy copy ảnh cũ, giữ nguyên tên 40 ký tự, file tham chiếu có trên Storage |
| 413/validation ảnh | Ứng dụng giữ giới hạn 4 MB và kiểm tra nội dung thực tế, bucket 20 MB không thay validation |
| 409 khi lưu | Tải lại form vì RowVersion/tồn kho đã đổi hoặc vi phạm unique/FK. Không cố ghi đè dữ liệu mới |
| Ảnh cũ chỉ máy A thấy | Chuyển toàn bộ ảnh được tham chiếu từ wwwroot/uploads gốc lên bucket |
| Máy B không thấy xe | Cùng provider/project, tải lại danh sách, kiểm tra bộ lọc, IsVisible và hãng IsActive |
| Login giữa API instance lỗi | Các instance dùng chung Jwt.Key, issuer/audience và cùng database |
| Chế độ bảo trì bị từ chối | Chỉ bật Cloud__MaintenanceEnabled=true ở terminal người vận hành. Không bật trên mọi máy |

Không chép exception dump chứa mật khẩu/khóa vào GitHub. Cloud tắt log EF chi tiết, tắt Include Error Detail, không bật sensitive data logging và che header apikey/Authorization của HTTP client.

## 15. Quay lại SQL Server cục bộ

Dừng API và Web. Trong cấu hình local/User Secrets đang có hiệu lực, đặt các mục sau và giữ DefaultConnection cũ.

```json
{
  "Database": { "Provider": "SqlServer", "Initialize": false },
  "Storage": { "Provider": "Local" },
  "Cloud": { "MaintenanceEnabled": false }
}
```

Xóa hoặc đổi các biến môi trường provider nếu chúng đang ghi đè file local. Chạy lại hai project. Database và ảnh gốc trong SSMS/wwwroot/uploads vẫn còn vì công cụ chuyển đổi không sửa nguồn hoặc xóa file. Nếu muốn seed demo trên một database SQL Server thử nghiệm mới, dùng hướng dẫn cục bộ trong README.md và Database.Initialize=true ở Development.

Quay lại provider không copy ngược các thay đổi vừa phát sinh trên Cloud về SQL Server. Các ảnh chỉ upload mới trên Cloud cũng không tự tải ngược về máy. Giữ backup và chuẩn bị kế hoạch đồng bộ ngược riêng nếu cần tiếp tục nghiệp vụ local. Không chạy Down của migration Cloud. Migration PostgreSQL mới chủ động chặn rollback tự động để bảo vệ dữ liệu.

## 16. Kiểm thử và giới hạn xác minh

```powershell
dotnet restore AutoCar.sln
dotnet build AutoCar.sln --no-restore
dotnet test AutoCar.sln --no-build --no-restore
dotnet run --project AutoCar.Tests --no-build --no-restore
dotnet run --project AutoCar.Web.Tests --no-build --no-restore
```

Các kiểm tra mới bao gồm migration/schema của hai provider, kiểu dữ liệu, UTC, trigger concurrency, thứ tự import FK, giới hạn kết nối, TLS, định dạng khóa sb_secret_, upload MIME, đường dẫn ảnh, phân quyền và việc che bí mật khi lỗi.

Bài kiểm thử runtime PostgreSQL chỉ chạy khi có biến AUTOCAR_LOCAL_POSTGRES_TEST. Nó bắt buộc host localhost/127.0.0.1, username autocar_test, database quản trị postgres và tự tạo database tên autocar_test_<GUID>. Nó không chấp nhận host Cloud và không xóa database. Có thể đặt biến này bằng connection string của một server kiểm thử cục bộ riêng trước khi chạy dotnet test. Không dùng connection thật của AutoCar-VN cho bài test.

Khi không có biến, bài runtime được báo Skip rõ ràng. Các bài không cần server vẫn chạy. Bài runtime kiểm tra migration lặp lại, khóa bảo trì, health, Unicode uniqueness, seed không reset mật khẩu đã đổi, truy cập từ hai DbContext, stale token, cập nhật bulk, UTC, ràng buộc tồn kho, rollback và quy trình xác nhận đơn/thanh toán. Đường copy scalar dùng cùng hàm với SqlDataReader đã được kiểm tra trên PostgreSQL thật với dữ liệu nguồn giả lập, gồm password hash, ID, stamps và sequence.

Việc kiểm tra trên Supabase thật, upload với Secret Key thật, chuyển dữ liệu SQL Server thật và hai máy dùng Internet khác nhau vẫn cần hoàn tất sau khi bạn tự điền cấu hình và phê duyệt copy. Không có bí mật thật được yêu cầu trong prompt và không có migration hoặc copy nào được tự động chạy lên Cloud.

## 17. Các file cần xem khi review

- Khởi động/cấu hình trong AutoCar.Api/Program.cs, AutoCar.Api.csproj, appsettings.json, appsettings.Local.example.json và .gitignore.
- Provider/model trong Data/DatabaseConfiguration.cs, PostgresDbContext.cs và AppDbContext.cs.
- Migration trong Migrations/PostgreSQL cùng Data/PostgresInfrastructure.cs và database/scripts/AutoCar.Supabase.sql.
- Lệnh vận hành trong Data/CloudMaintenance.cs, SqlServerDataTransfer.cs, LocalImageTransfer.cs và CloudOperationException.cs.
- Bảo vệ seed cũ trong Data/DevelopmentDatabase.cs, DevelopmentAdminDefaults.cs, SeedData.cs.
- Storage trong Services/ImageStorage.cs và Controllers/ManagementController.cs.
- Tìm kiếm tương thích trong Services/SearchPattern.cs, CarService.cs và các controller Brands/Orders/Management.
- Health và lỗi giao dịch trong Services/DatabaseStatus.cs, Middleware/ErrorMiddleware.cs.
- Kiểm thử trong AutoCar.Tests/CloudTests.cs, PostgresRuntimeTests.cs, Program.cs, Scaffolding.cs, SqlScriptWriter.cs, AutoCar.Tests.csproj và AutoCar.sln.
- README.md dẫn tới tài liệu này. AutoCar.Shared và mã giao diện AutoCar.Web không bị chỉnh thêm trong công việc Cloud.

## Nguồn đối chiếu kỹ thuật

- [Kết nối PostgreSQL và Session pooler](https://supabase.com/docs/guides/database/connecting-to-postgres).
- [Khóa Publishable và Secret](https://supabase.com/docs/guides/getting-started/api-keys).
- [Chuyển sang định dạng khóa mới và header apikey](https://supabase.com/docs/guides/getting-started/migrating-to-new-api-keys).
- [Supabase Storage API](https://supabase.github.io/storage/).
- [Ngày giờ và UTC của Npgsql](https://www.npgsql.org/doc/types/datetime.html).
- [Concurrency token trong PostgreSQL](https://www.npgsql.org/efcore/modeling/concurrency.html). AutoCar dùng bytea với trigger để giữ nguyên contract Base64.
- [Supabase Realtime Postgres Changes](https://supabase.com/docs/guides/realtime/postgres-changes).
