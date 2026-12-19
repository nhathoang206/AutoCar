# Tự cập nhật danh mục xe từ Supabase về SQL Server để xem trong SSMS

## Dữ liệu đi theo chiều nào?

Khi `Database.Provider=PostgreSQL`, Web và Swagger cùng gọi `AutoCar.Api` và lưu dữ liệu chính trong Supabase. Có thể bật thêm bản sao danh mục trên SQL Server. API chạy nền đối chiếu toàn bộ danh mục mặc định mỗi 15 giây, gồm cả lần đầu khởi động. Vì đọc lại trạng thái mới nhất, các thay đổi trong lúc SQL Server mất kết nối sẽ được cập nhật bù khi kết nối phục hồi.

```text
Web / Swagger → AutoCar.Api → Supabase PostgreSQL (dữ liệu chính)
                                  ↓ đọc định kỳ
                         SQL Server AutoCarDB → SSMS
```

Đây là đồng bộ một chiều và có độ trễ. Không ghi đồng thời hai database trong request thêm/sửa xe. Khi SQL Server mất kết nối, thao tác trên Supabase vẫn có thể thành công; trạng thái mirror chuyển sang `retrying`. Cần giữ ít nhất một API có bật mirror đang chạy và kết nối được cả Supabase lẫn SQL Server. Khi API dừng, mirror cũng dừng; lần chạy lại sẽ đối chiếu bù.

## Phạm vi

Đồng bộ 5 bảng: `Brands`, `CarModels`, `CarVariants`, `CarInventories`, `CarImages`. ID nguồn được giữ nguyên để liên kết đúng hãng, dòng xe, tồn kho và ảnh. Bản ghi đã có được cập nhật theo ID, không thêm trùng khi chạy lại. SQL Server sinh `RowVersion` riêng, không chép token concurrency của PostgreSQL.

- Sửa tên, mã, giá, thông số xe, tồn kho, ảnh hoặc ẩn/hiện trên Web/API sẽ được phản ánh vào SQL Server.
- Gỡ/thay ảnh của xe trên Supabase sẽ gỡ/thay bản ghi ảnh tương ứng trong bản sao SQL Server. File ảnh vẫn ở Supabase Storage; SQL chỉ lưu đường dẫn `/uploads/...`.
- Không đồng bộ tài khoản, mật khẩu, quyền, phiên đăng nhập, đơn hàng, thanh toán hoặc các bảng khác.
- Không xóa xe/hãng/dòng xe chỉ vì chúng vắng trong nguồn. DELETE xe xóa hẳn ở Supabase, nhưng bản ghi cũ trong SQL Server vẫn được giữ lại. Muốn ẩn ở cả nguồn và bản sao, dùng PUT `IsVisible=false`; trạng thái này được đồng bộ. Các bản ghi riêng chỉ có ở SQL Server được giữ lại.
- Supabase là nguồn quyết định cho các ID danh mục đang có trên Cloud. Không sửa những bản ghi đó trực tiếp trong SSMS: chu kỳ kế tiếp sẽ cập nhật lại theo Supabase. Đây không phải cơ chế đồng bộ hai chiều, sao lưu đầy đủ hoặc lịch sử mọi lần thay đổi.

Mỗi chu kỳ dùng một snapshot đọc nhất quán trên Supabase và một transaction ghi trên SQL Server. Nếu một bước lỗi, transaction SQL Server được rollback. Khóa ứng dụng SQL Server ngăn hai API ghi cùng bản sao đồng thời; nguồn chỉ được đọc sau khi lấy khóa để tránh bản cũ ghi đè bản mới. Khối lượng đọc tăng theo kích thước danh mục, vì vậy điều chỉnh chu kỳ nếu dữ liệu lớn.

## Bật trên máy cần xem SSMS

1. Kết nối SSMS tới đúng SQL Server và database `AutoCarDB`. Database đích phải đã có cấu trúc bảng SQL Server của AutoCar. Worker không tự tạo database, chạy migration hay seed.
2. Dừng API. Hợp nhất các khóa sau vào `AutoCar.Api/appsettings.Local.json`; giữ nguyên các khóa Cloud và bí mật khác:

```json
{
  "Database": { "Provider": "PostgreSQL", "Initialize": false },
  "ConnectionStrings": {
    "SqlServerMirror": "Server=YOUR_SQL_SERVER;Database=AutoCarDB;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;"
  },
  "SqlServerMirror": {
    "Enabled": true,
    "IntervalSeconds": 15
  }
}
```

Thay server và xác thực theo kết nối SSMS. Nếu dùng SQL login, điền username/password trên máy hoặc trong User Secrets. Với server có chứng chỉ hợp lệ, dùng `TrustServerCertificate=False`. Chuỗi kết nối của ví dụ là cấu hình cục bộ; không tắt mã hóa để sửa lỗi kết nối. Login cần đọc, thêm, sửa các bảng danh mục và xóa bản ghi `CarImages` bị gỡ, cùng quyền dùng application lock của SQL Server.

Kết nối đích bắt buộc là `ConnectionStrings.SqlServerMirror`; không tự lấy `DefaultConnection` hoặc `SqlServerSource` để tránh ghi nhầm database. Không chép đè file local của người khác. Bản mẫu trong Git để `Enabled=false`, vì máy khác có thể chưa có SQL Server hoặc dùng server riêng. Các database hệ thống `master`, `model`, `msdb`, `tempdb` không được chấp nhận làm đích.

Có thể dùng biến môi trường `SqlServerMirror__Enabled=true`, `SqlServerMirror__IntervalSeconds=15` và `ConnectionStrings__SqlServerMirror` thay cho file local. Chu kỳ được giới hạn từ 5 đến 300 giây. Khởi động lại API sau khi đổi cấu hình.

3. Build và chạy API + Web như bình thường. Supabase Data API vẫn tắt, `Database.Provider` vẫn là `PostgreSQL`.
4. Sau lần đối chiếu đầu, kiểm tra dữ liệu bằng câu SQL dưới đây.

## Xem xe vừa thêm trong SSMS

Chọn đúng database `AutoCarDB` trong SSMS rồi mở **New Query**:

```sql
SELECT TOP (20)
    c.Id, c.Code, c.Name, c.Price, c.IsVisible,
    b.Name AS Brand, m.Name AS Model, i.Stock
FROM dbo.CarVariants AS c
JOIN dbo.CarModels AS m ON m.Id = c.CarModelId
JOIN dbo.Brands AS b ON b.Id = m.BrandId
LEFT JOIN dbo.CarInventories AS i ON i.CarVariantId = c.Id
ORDER BY c.Id DESC;
```

Hoặc tìm đúng mã xe vừa tạo, thay chuỗi mẫu bằng mã của bạn:

```sql
SELECT * FROM dbo.CarVariants WHERE Code = N'API-TEST-20261219-01';

SELECT img.*
FROM dbo.CarImages AS img
JOIN dbo.CarVariants AS c ON c.Id = img.CarVariantId
WHERE c.Code = N'API-TEST-20261219-01'
ORDER BY img.SortOrder;
```

Đối chiếu cùng mã trong Supabase **SQL Editor**:

```sql
SELECT "Id", "Code", "Name", "Price", "IsVisible"
FROM autocar."CarVariants"
WHERE "Code" = 'API-TEST-20261219-01';
```

SSMS hiển thị cả xe ẩn vì đây là truy vấn bảng trực tiếp. Website khách chỉ hiển thị xe có `IsVisible=true` và hãng đang hoạt động. Muốn xem ảnh trên Web, cần upload thành công, bấm lưu xe và bật hiển thị showroom nếu cần.

## Kiểm tra trạng thái và xử lý lỗi

Trong Swagger, đăng nhập Admin, **Authorize**, rồi gọi `GET /api/catalog-mirror/status`:

```json
{
  "enabled": true,
  "state": "synced",
  "lastSuccess": "thời điểm UTC của lần thành công gần nhất",
  "cars": 82,
  "errorCode": null
}
```

`cars` là số xe của snapshot nguồn ở lần thành công gần nhất; 82 chỉ là ví dụ. `disabled` nghĩa là chưa bật; `waiting` là chưa hoàn tất lần đầu; `retrying` là đang chờ thử lại. `lastSuccess` cũ không chứng minh dữ liệu đã theo kịp thay đổi mới: cần xem cả `state` và thời gian. Endpoint chỉ dành cho Admin và không trả connection string hoặc thông tin đăng nhập.

Nếu `sqlserver_unavailable_or_conflict`: kiểm tra dịch vụ SQL Server, đúng server/database, tài khoản, quyền ghi, bảng đã được tạo, ràng buộc khóa ngoại và các mã/tên trùng trong dữ liệu riêng ở đích. Nếu `catalog_sync_failed`: kiểm tra thêm kết nối nguồn Supabase. Log chỉ ghi mã lỗi và loại exception để tránh lộ dữ liệu/bí mật. Worker tự thử lại và không làm dừng host khi một chu kỳ lỗi.

Chỉ muốn dừng mirror: đặt `SqlServerMirror.Enabled=false` và khởi động lại API. Dữ liệu SQL Server đã sao chép được giữ lại.

## Kiểm thử dành cho người phát triển

Ngày 19/12/2026 đã bật mirror trên máy quản trị và kiểm tra xe `API-TEST-20261219-01` (ID 82) có trong SQL Server, khớp phản hồi API về tên, mã, giá, hiển thị, tồn kho và một ảnh. Thay đổi lượt xem từ API cũng đã cập nhật ở chu kỳ kế tiếp. Cấu hình thật nằm trong file local bị Git bỏ qua; máy khác phải tự điền kết nối và bật mirror nếu cần. Xem [kết quả kiểm thử](TEST_CASES.md) để biết phạm vi xác nhận.

`dotnet test AutoCar.Tests` kiểm tra cấu hình opt-in, chặn database hệ thống và lỗi worker không làm dừng ứng dụng. Bài kiểm thử SQL Server thực tế chỉ chạy khi có `AUTOCAR_SQLSERVER_MIRROR_TEST`, là connection string tới `master` trên SQL Server cục bộ. Giữ bí mật trong môi trường tiến trình; không đưa giá trị vào Git hoặc chat.

Test thực tế tự tạo database riêng `autocar_mirror_test_<GUID>`, áp dụng migration SQL Server và kiểm tra giữ ID, Unicode, giá, tồn kho, ẩn/hiện, thay ảnh, lặp lại không trùng, không chép RowVersion nguồn, giữ tài khoản, rollback khi lỗi và khóa giữa nhiều worker. Nó chỉ xóa database tạm do chính nó tạo; không chạy các kiểm thử ghi lên `AutoCarDB` hoặc Supabase thật.

Nếu Visual Studio dừng debug khi đóng hộp chọn ảnh, bỏ chọn **Tools → Options → Projects and Solutions → Web Projects → Stop debugger when browser window is closed, close browser when debugging stops**. Web đã chuyển tiếp multipart từ form được MVC đọc, thay vì gửi lại request stream đã hết. Chạy `dotnet run --project AutoCar.Web.Tests` để kiểm tra trường hợp này và bảo đảm cập nhật JSON vẫn đi qua gateway.
