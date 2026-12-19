# Đăng nhập, thêm xe bằng REST API và kiểm tra trên máy khác

Muốn xe và đơn mới trên Cloud cũng xuất hiện trong SQL Server/SSMS, làm theo [hướng dẫn SQL Server mirror](SQL_SERVER_MIRROR.md). API dùng PostgreSQL không tự cập nhật SQL Server nếu chưa bật tính năng này. Bản sao cập nhật danh mục, đơn, chi tiết đơn, lịch sử, thanh toán và ID/tên người dùng liên quan; không đồng bộ mật khẩu, quyền hoặc phiên đăng nhập.

## Kết quả đã kiểm tra ngày 19/12/2026

Dữ liệu SQL Server cũ đã có trên Supabase AutoCar-VN. Đã đối chiếu 21 bảng theo khóa chính và từng giá trị: 9 tài khoản (gồm password hash và role), 15 hãng, 39 dòng xe, 80 xe, 78 ảnh danh mục, tồn kho, 7 đơn hàng, 2 thanh toán và các bảng còn lại đều được giữ. Độ chính xác thời gian được chuẩn hóa theo microsecond của PostgreSQL. Lượt xem ở 2 xe đã thay đổi khi sử dụng; không ghi đè lượt xem hoặc các phiên đăng nhập mới trên Cloud. Không chạy lại import vì database đích đã có dữ liệu.

Đã thêm **một** xe minh họa bằng `POST /api/cars`: ID **81**, mã **SUPABASE-DEMO-01**, dòng **Toyota Vios**, tên phiên bản **Supabase demo**, giá **600.000.000 đồng**, tồn kho **1**. Ảnh đã tải lên bucket `car-images` và gắn vào xe. Tổng số xe sau kiểm tra là **81**.

Hai tiến trình API độc lập tại cổng 5180 và 5181 đã cùng đọc đúng xe, tồn kho và đường dẫn ảnh; JWT cấp ở API thứ nhất được chấp nhận ở API thứ hai. Ảnh public Supabase trả HTTP 200. Đăng nhập MVC chuyển đến `/admin` với HTTP 200. Tạo xe khi chưa đăng nhập bị chặn HTTP 401. Đã sửa lỗi GET chi tiết trả RowVersion cũ sau khi tăng lượt xem, làm PUT ngay sau GET bị 409.

Build đạt 0 warnings/errors; xUnit đạt 40/40 khi chạy với PostgreSQL thử nghiệm cục bộ riêng; kiểm tra console API đạt 23/23 và Web đạt 12/12. Chưa trực tiếp kiểm tra trên hai máy tính/mạng khác nhau; làm bước 4 để xác nhận điều kiện này.

## 1. Chạy ứng dụng và đăng nhập

Chạy ở thư mục chứa `AutoCar.sln`, mỗi lệnh trong một terminal riêng:

```powershell
dotnet run --project AutoCar.Api
dotnet run --project AutoCar.Web
```

Mở <http://localhost:5080/dang-nhap>. Tài khoản demo Admin đã được kiểm tra thành công:

- Tên đăng nhập: `admin` (hoặc `admin@autocar.local`).
- Mật khẩu demo Development: `DemoAdmin@2026!`.
- Sau đăng nhập, giao diện chuyển tới <http://localhost:5080/admin>.

Đây là tài khoản AutoCar trong bảng `autocar.AspNetUsers`, không phải tài khoản đăng nhập dashboard Supabase. Tài khoản demo chỉ được phép đăng nhập khi API chạy Development. Tài khoản thật đã đổi mật khẩu tiếp tục dùng mật khẩu riêng.

Kiểm tra <http://localhost:5180/health/database>: cần trả `{"status":"connected","provider":"PostgreSQL"}`. Nếu provider là SqlServer thì máy đang dùng dữ liệu local.

## 2. Thêm xe bằng Swagger

1. Mở <http://localhost:5180/swagger>.
2. Gọi `POST /api/auth/login` với body bên dưới. Sao chép `accessToken` từ phản hồi.

```json
{
  "email": "admin",
  "password": "DemoAdmin@2026!"
}
```

3. Bấm **Authorize**, dán riêng giá trị `accessToken` (Swagger tự thêm `Bearer`), rồi bấm Authorize.
4. Gọi `GET /api/car-models`, lấy `id` của dòng xe muốn thêm. `carModelId` là ID dòng xe, không phải ID hãng hoặc ID xe đang bán.
5. Nếu thêm ảnh, gọi `POST /api/uploads`, chọn file JPEG/PNG/WebP tối đa 4 MB. Sao chép `url` trả về, ví dụ `/uploads/<ten-file>.webp`, vào mảng `images`.
6. Gọi `POST /api/cars` với body dưới đây. Thay `carModelId` bằng ID đã lấy ở bước 4 và dùng mã `code` chưa tồn tại.

```json
{
  "carModelId": 1,
  "code": "MY-CAR-001",
  "name": "Phiên bản mới",
  "year": 2026,
  "price": 650000000,
  "stock": 2,
  "seats": 5,
  "fuel": "Xăng",
  "transmission": "Tự động",
  "bodyStyle": "Sedan",
  "isVisible": true,
  "isFeatured": false,
  "images": []
}
```

Thành công trả **201 Created**, body có `id` của xe mới và header `Location`. Đọc lại bằng `GET /api/cars/{id}`. API thêm xe đã có sẵn và đã được kiểm tra với Supabase; không cần thêm endpoint trùng chức năng. Nếu muốn thêm một *dòng xe* chưa có, gọi `POST /api/car-models` với `{"brandId": <id hãng>, "name": "Tên dòng xe"}` trước.

## 3. Script minh họa có thể chạy lại

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Add-SampleCar.ps1
```

Script kiểm tra provider PostgreSQL, tìm mã `SUPABASE-DEMO-01` và đọc lại nếu đã tồn tại. Nếu chưa có, script hỏi tài khoản Admin, tạo xe bằng REST API rồi đăng xuất. Mật khẩu nhập ẩn, token không được in hoặc ghi vào file. Mẫu hiện đã có nên chạy lại không tạo trùng. Chỉ dùng `-Code` khác khi muốn tạo thêm xe.

Để thêm một mẫu mới kèm ảnh, dùng mã riêng:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Add-SampleCar.ps1 -Code MY-DEMO-002 -ImagePath AutoCar.Api/wwwroot/catalog/toyota-vios.webp
```

Để chỉ đọc mẫu đã có qua hai API:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Add-SampleCar.ps1 -VerifyOnly -Api http://localhost:5180 -VerifyApi http://localhost:5181
```

API 5181 phục vụ kiểm tra hai tiến trình trên cùng máy, có thể khởi động bằng `dotnet run --project AutoCar.Api --no-launch-profile -- --urls=http://localhost:5181` khi đã đặt `ASPNETCORE_ENVIRONMENT=Development` trong terminal đó. Đây không thay thế phép thử máy khác.

## 4. Kiểm tra trên máy tính B

1. Tải mã nguồn mới bằng clone hoặc `git pull --ff-only origin master`, rồi `dotnet restore AutoCar.sln`.
2. Cấu hình `AutoCar.Api/appsettings.Local.json` theo [SUPABASE_SETUP.md](../SUPABASE_SETUP.md). Dùng cùng project, `SupabaseConnection`, `Supabase.SecretKey`, bucket `car-images` và `Jwt.Key` với máy A. Đặt `Database.Provider=PostgreSQL`, `Database.Initialize=false`, `Storage.Provider=Supabase`, `Cloud.MaintenanceEnabled=false`. Cấp các bí mật qua kênh riêng; GitHub không chứa chúng. Nếu dùng User Secrets/biến môi trường thì phải kiểm tra chúng không ghi đè cấu hình sang project khác.
3. Chạy API/Web trên máy B như bước 1. `localhost` lúc này là chính máy B; không nhập `localhost` của máy A. Máy B chỉ cần Internet để truy cập cùng Supabase.
4. Trên máy B, mở `http://localhost:5180/api/cars/81` hoặc chạy:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File scripts/Add-SampleCar.ps1 -VerifyOnly
```

Kết quả cần có ID `81`, code `SUPABASE-DEMO-01`, giá `600000000`, stock `1`, ảnh `/uploads/B84941845CF05EA42E2D4777C507BA52FB0FB6BE.webp` và `Verified=True`. Mở đường dẫn ảnh qua API máy B để kiểm tra ảnh tải được.

5. Tạo xe khác trên máy A theo bước 2, ghi lại ID mới. Tải lại danh sách ở máy B hoặc gọi `GET /api/cars/{id mới}`. Khi ID, code và ảnh giống máy A thì kiểm tra đồng bộ trên máy khác đã đạt.

Dữ liệu được lưu trực tiếp vào PostgreSQL chung, không cần push/pull GitHub sau mỗi lần thêm xe. Giao diện hiện đọc qua REST API; tải lại trang để nhận dữ liệu mới.

## 5. Đối chiếu dữ liệu cũ khi cần

Chỉ chạy trên máy quản trị có cả `SqlServerSource` và cấu hình Supabase. Dừng các thao tác ghi trong lúc đối chiếu; lệnh giữ transaction đọc trên nguồn và không sửa dữ liệu.

```powershell
$env:Cloud__MaintenanceEnabled = 'true'
try {
    dotnet run --project AutoCar.Api -- --cloud-verify --ignore-view-counts
} finally {
    Remove-Item Env:Cloud__MaintenanceEnabled
}
```

`--cloud-verify` kiểm tra khóa chính và từng giá trị, chỉ in số lượng và tên cột khác nhau. Cờ `--ignore-view-counts` chỉ bỏ qua `CarVariants.Views`; bỏ cờ này để đối chiếu nghiêm ngặt cả lượt xem. `RowVersion` luôn được bỏ qua vì PostgreSQL tự sinh lại. Bản ghi bổ sung trên Cloud được báo `destination-only` và giữ nguyên. Sau khi hệ thống sử dụng lâu hơn, lượt đăng nhập hoặc nghiệp vụ có thể làm dữ liệu Cloud khác bản SQL Server cũ; xem các cột khác nhau trước khi quyết định chuyển thêm dữ liệu.
