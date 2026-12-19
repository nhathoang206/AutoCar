# Hướng dẫn mới: kiểm thử toàn bộ API AutoCar bằng Swagger

Cập nhật ngày 19/12/2026. Đối chiếu **65 thao tác HTTP** trong OpenAPI của AutoCar.Api. Tên API luôn kèm giải thích **tiếng Việt trong ngoặc**. Các kết quả bên dưới là **kết quả mong đợi để người đọc kiểm thử**, không phải nhật ký đã chạy toàn bộ các bước.

Ví dụ sử dụng bộ dữ liệu mới `SWAGGER-FULL-20261219A`, không dùng xe Mercedes hoặc tài khoản khách hàng đang có. Nếu chạy lại, đổi hậu tố `20261219A` thành mã đợt mới trong tên hãng, mã xe, email và mã thanh toán. Đăng ký, đặt hàng, thanh toán và đổi mật khẩu trong hướng dẫn làm thay đổi dữ liệu; dùng các tài khoản và xe kiểm thử do chính đợt này tạo.

## 1. Chuẩn bị và cách bấm trên Swagger

Chạy API và Web bằng cấu hình hiện tại của dự án. Mở <http://localhost:5180/swagger>. Các endpoint bên dưới thuộc API, không dán JSON vào SQL Editor hoặc SSMS.

Mỗi lần thử một API:

1. Bấm dòng có đúng **phương thức và đường dẫn**, ví dụ `POST /api/Cars` (Thêm xe mới).
2. Bấm **Try it out**.
3. Điền ô tham số hoặc thay **toàn bộ Request body** bằng JSON ví dụ của bước đó.
4. Thay các ID/token/đường dẫn mẫu bằng giá trị thật đã ghi lại.
5. Bấm **Execute một lần** và đọc **Server response → Code, Response body**. Phần **Example Value** là mô tả mẫu của Swagger, không phải dữ liệu vừa trả về.

Swagger không tự truyền ID giữa các bước. Kết quả API thường có JSON camelCase: `id`, `carModelId`, `rowVersion`...

### Authorize (Gắn token tài khoản vào các yêu cầu)

Sau khi đăng nhập thành công, sao chép riêng giá trị `accessToken`, bỏ dấu ngoặc kép. Bấm **Authorize** ở đầu trang, dán vào **Value**, bấm **Authorize → Close**. Không thêm chữ `Bearer`: Swagger tự thêm.

Muốn đổi từ Admin sang Customer/Sales: mở **Authorize → Logout** để bỏ token đang lưu trong Swagger, sau đó dán token của vai trò mới. Nút này chỉ xóa token phía Swagger; thao tác API đăng xuất thật nằm ở phần 13. Đăng nhập trên web không tự Authorize Swagger và ngược lại.

Access token có hạn khoảng **15 phút**. Bộ kiểm thử dài có thể cần đăng nhập lại nhiều lần và Authorize bằng token mới. Nếu một API yêu cầu xác thực bất ngờ trả 401, kiểm tra hạn token và tài khoản đang dùng trước khi kết luận API hỏng. Sau bước đổi mật khẩu QA ở phần 13, dùng mật khẩu mới cho các lần login tiếp theo.

Quyền trong tài liệu:

| Vai trò | Dùng để làm gì trong đợt kiểm thử |
| --- | --- |
| Không Authorize | Kiểm tra sức khỏe, đọc danh mục công khai, đăng ký, gửi liên hệ |
| Admin | Quản lý xe/hãng/dòng/ảnh, phân công Sales, ghi nhận thanh toán, báo cáo |
| Customer A | Đặt xe, yêu thích, đặt lịch, gửi tư vấn, đánh giá xe đã mua |
| Customer B | Kiểm tra không xem/sửa dữ liệu riêng của Customer A |
| Sales kiểm thử | Xử lý đúng các đơn, lịch và tư vấn được Admin phân công |

Không đưa token, mật khẩu thật hoặc ảnh có thông tin cá nhân vào ảnh chụp kết quả. Mật khẩu trong ví dụ chỉ dành cho tài khoản QA mới.

## 2. Sổ ghi ID: bắt buộc thay trước khi chạy JSON

Các số trong cột giữa là **ví dụ**, không giả định database thật sinh đúng các số đó. Sau mỗi POST, ghi ID thực tế từ phản hồi vào cột cuối. Khi JSON dùng `1001`, thay bằng ID xe chính của bạn; tương tự với các dòng khác.

| Tên dùng trong hướng dẫn | ID minh họa trong JSON | ID/giá trị thực tế bạn ghi lại |
| --- | --- | --- |
| Hãng QA chính | `201` | ... |
| Dòng QA chính | `301` | ... |
| Xe QA chính | `1001` | ... |
| Xe tạo qua API car-variants | `1002` | ... |
| Đơn mua hoàn tất | `9001` | ... |
| Đơn khách tự hủy | `9002` | ... |
| Đơn xác nhận rồi hủy | `9003` | ... |
| Lịch lái thử | `1101` | ... |
| Yêu cầu tư vấn | `1201` | ... |
| Đánh giá | `1301` | ... |
| Thông báo | `1401` | ... |
| Customer A | `CUSTOMER_A_ID` | `user.id` khi đăng ký |
| Customer B | `CUSTOMER_B_ID` | `user.id` khi đăng ký |
| Sales kiểm thử | `SALES_USER_ID` | `user.id` khi đăng ký tài khoản Sales QA |
| Ảnh A | `IMAGE_A_URL`, `IMAGE_A_NAME` | `/uploads/...webp` và tên file phía sau `/uploads/` |
| Phiên bản dữ liệu xe | `ROW_VERSION_MOI_NHAT`, `INVENTORY_VERSION_MOI_NHAT` | lấy từ GET chi tiết xe ngay trước mỗi PUT |

ID tài khoản là **chuỗi**, không phải số. Ví dụ `"assignedSalesId": "SALES_USER_ID"` phải thay chuỗi trong dấu ngoặc kép bằng ID thật. Đường dẫn `{id}` trong Swagger là ô cần điền, không gõ cả dấu `{}`.

## 3. API kiểm tra hoạt động

### `GET /health` (Kiểm tra tiến trình API đang chạy)

Không Authorize, không có Request body. Bấm Execute. Kỳ vọng **200**:

```json
{
  "status": "running",
  "service": "AutoCar.Api"
}
```

### `GET /health/database` (Kiểm tra kết nối và bảng dữ liệu)

Không Authorize, không có Request body. Với cấu hình Supabase, kỳ vọng **200**:

```json
{
  "status": "connected",
  "provider": "PostgreSQL"
}
```

Nếu provider là `SqlServer`, API đang dùng SQL Server làm dữ liệu chính. Nếu thất bại, xử lý kết nối trước khi tiếp tục CRUD. `/health` trả 200 chỉ chứng minh tiến trình đang chạy.

## 4. Tạo tài khoản QA và kiểm tra đăng nhập

### `POST /api/Auth/register` (Đăng ký khách hàng mới)

Không Authorize. Dán JSON mới:

```json
{
  "email": "swagger.customer.a.20261219a@example.test",
  "password": "SwaggerTest@2026!A",
  "fullName": "Khách Swagger A 20261219A",
  "phone": "0900000000"
}
```

Kỳ vọng **201**, có `accessToken`, `refreshToken`, `user.id` và `user.roles` chứa `Customer`. Ghi Customer A ID và token riêng. Khách tự đăng ký luôn là Customer, không tự chọn Admin/Sales.

Đăng ký thêm hai tài khoản bằng cùng cấu trúc, thay các giá trị sau:

| Tài khoản mới | Email | Họ tên | Mật khẩu QA |
| --- | --- | --- | --- |
| Customer B | `swagger.customer.b.20261219a@example.test` | `Khách Swagger B 20261219A` | `SwaggerTest@2026!A` |
| Ứng viên Sales | `swagger.sales.20261219a@example.test` | `Sales Swagger 20261219A` | `SwaggerTest@2026!A` |

Ứng viên Sales lúc này vẫn có role Customer. Ghi `user.id` của tài khoản này thành `SALES_USER_ID`; Admin sẽ đổi quyền ở bước 5.

Thử một lần đăng ký trùng email QA: kỳ vọng **400**, không có tài khoản thứ hai cùng email. Không dùng địa chỉ demo `@autocar.local` để tạo tài khoản mới.

### `POST /api/Auth/login` (Đăng nhập và lấy token)

Đăng nhập Customer A bằng JSON:

```json
{
  "email": "swagger.customer.a.20261219a@example.test",
  "password": "SwaggerTest@2026!A"
}
```

Kỳ vọng **200**, có TokenDto. Gắn `accessToken` qua Authorize. Đăng nhập Admin bằng tài khoản quản trị đang sử dụng, không đổi mật khẩu Admin để chạy bộ hướng dẫn này.

Ví dụ tài khoản demo ban đầu trong Development, chỉ dùng nếu quản trị viên chưa đổi:

```json
{
  "email": "admin",
  "password": "DemoAdmin@2026!"
}
```

Thử sai mật khẩu một lần trên tài khoản QA: kỳ vọng **401**. Sai liên tiếp 5 lần có thể khóa tạm tài khoản 15 phút. Register/login/refresh và gửi liên hệ dùng chung nhóm giới hạn 10 yêu cầu/phút/IP; gặp **429** thì chờ cửa sổ kế tiếp.

### `GET /api/Auth/me` (Xem tài khoản đang gắn token)

Authorize Customer A, không có body. Kỳ vọng **200**, đúng email Customer A và `roles: ["Customer"]`. Bỏ token rồi thử: kỳ vọng **401**. Đây là bước kiểm tra vai trò trước khi gọi các API ở phần sau.

### `PUT /api/Auth/me` (Cập nhật hồ sơ cá nhân)

Authorize Customer A. Dán:

```json
{
  "fullName": "Khách Swagger A đã cập nhật",
  "phone": "0900000000",
  "address": "Địa chỉ minh họa cho kiểm thử Swagger"
}
```

Kỳ vọng **204**, body rỗng. Gọi lại GET hồ sơ và kiểm tra ba trường đã cập nhật. Không đổi vai trò bằng API hồ sơ này. Refresh, đăng xuất và đổi mật khẩu thực hiện ở phần 13 để không làm hết hiệu lực token giữa các bước nghiệp vụ.

## 5. API quản lý tài khoản và chuẩn bị Sales

### `GET /api/users` (Admin xem danh sách tài khoản)

Authorize **Admin**. Điền `search = swagger.sales.20261219a@example.test`, `page = 1`. Kỳ vọng **200**, có tài khoản Sales QA vừa đăng ký, ID và role Customer. Không có `pageSize` để tự nhập ở API này; mỗi trang là 20 tài khoản.

### `PUT /api/users/{id}` (Admin đổi quyền hoặc khóa tài khoản)

Điền `{id}` bằng `SALES_USER_ID` thực tế. Dán:

```json
{
  "role": "Sales",
  "locked": false
}
```

Kỳ vọng **204**. Thao tác đổi quyền/khóa thu hồi phiên của tài khoản đích, nên **đăng nhập lại Sales QA** bằng email và mật khẩu QA ở phần 4, rồi lấy token mới. GET hồ sơ với token Sales cần trả role `Sales`.

Không thử nâng tài khoản QA lên Admin: API hiện chặn thay đổi một tài khoản đã là Admin, nên sẽ không thể hạ quyền lại bằng cùng API này.

### `GET /api/users/sales` (Admin lấy danh sách nhân viên Sales)

Authorize Admin, không có body. Kỳ vọng **200**, có Sales QA, trường `id` là ID cần dùng khi phân công đơn/lịch/tư vấn.

Sau khi hoàn thành nghiệp vụ ở phần 12, thử khóa và mở lại **chính Sales QA**:

```json
{
  "role": "Sales",
  "locked": true
}
```

Kỳ vọng cập nhật **204**, Sales QA đăng nhập trả **401**. Đổi `locked` về `false`, chạy lại bằng Admin, sau đó đăng nhập Sales lại thành công. Token cũ bị thu hồi và không được dùng lại.

Kiểm tra quyền: Customer/Sales gọi GET danh sách tài khoản trả **403**; không có token trả **401**. Giá trị role ngoài `Admin`, `Sales`, `Customer` trả **400**.

## 6. API hãng xe và dòng xe: tạo dữ liệu mới

### `POST /api/Brands` (Admin tạo hãng xe QA mới)

Authorize Admin. Dán:

```json
{
  "name": "Swagger Motors 20261219A",
  "logoUrl": null,
  "isActive": true
}
```

Kỳ vọng **201**, ghi `id` làm hãng QA chính, ví dụ `201`. Đây là hãng giả lập để thử chức năng, không phải dữ liệu hãng xe thương mại.

### `GET /api/Brands` (Xem và tìm danh sách hãng xe)

Điền `search = Swagger Motors 20261219A`, `page = 1`, `pageSize = 30`, `includeHidden = false`. Kỳ vọng **200**, `items` có hãng QA. Có thể thử không Authorize vì đây là dữ liệu công khai. Sau đó gắn lại token Admin để chạy các bước ghi.

### `GET /api/Brands/{id}` (Xem chi tiết một hãng xe)

Điền ID hãng vừa tạo. Kỳ vọng **200**, đúng tên và `isActive`. ID không tồn tại trả **404**.

### `PUT /api/Brands/{id}` (Admin sửa hãng xe)

Dùng cùng ID hãng QA, dán:

```json
{
  "name": "Swagger Motors QA 20261219A",
  "logoUrl": null,
  "isActive": true
}
```

Kỳ vọng **204**. GET chi tiết để kiểm tra tên mới. Trong các bước tìm kiếm tiếp theo dùng tên đã sửa hoặc ID.

### `POST /api/car-models` (Admin tạo dòng xe thuộc hãng QA)

Thay `201` bằng ID hãng thực tế:

```json
{
  "brandId": 201,
  "name": "Touring QA 20261219A"
}
```

Kỳ vọng **201**, ghi `id` dòng xe, ví dụ `301`.

### `GET /api/car-models` (Lấy danh sách dòng xe và hãng tương ứng)

Không có body. Kỳ vọng **200**, tìm dòng vừa tạo theo `id` hoặc `name`. Phản hồi là mảng, không phải PageResult. Kiểm tra `brandId` đúng hãng QA.

### `PUT /api/car-models/{id}` (Admin sửa tên hoặc hãng của dòng xe)

Điền ID dòng QA, thay `201` bằng hãng thực tế:

```json
{
  "brandId": 201,
  "name": "Touring QA đã sửa 20261219A"
}
```

Kỳ vọng **204**. Đọc lại danh sách dòng xe để đối chiếu. Hãng không tồn tại trả **400**. API hiện không có thao tác DELETE dòng xe.

### `DELETE /api/Brands/{id}` (Admin xóa hãng trống hoặc ẩn hãng đã có dòng xe)

Để thử xóa thật mà không làm ẩn bộ dữ liệu QA đang dùng, POST thêm một hãng mới với body:

```json
{
  "name": "Swagger Empty 20261219A",
  "logoUrl": null,
  "isActive": true
}
```

Ghi ID hãng trống từ phản hồi, DELETE **ID hãng trống đó**, không có body. Kỳ vọng **204**; GET chi tiết cùng ID trả **404**. Với hãng QA chính đã có dòng xe, DELETE chỉ đặt `isActive=false`; chỉ thử nhánh này ở phần dọn dữ liệu cuối cùng.

## 7. API ảnh: upload trước, ghi lại URL được trả về

### `POST /api/uploads` (Admin tải một file ảnh lên kho ảnh)

Authorize Admin. API này dùng **multipart/form-data**, không dùng JSON:

1. Bấm Try it out → **Choose File/Chọn tệp** ở trường `file`.
2. Chọn một ảnh JPG, PNG hoặc WebP có nội dung đúng định dạng, tối đa **4 MB**. Có thể dùng ảnh demo `AutoCar.Api/wwwroot/catalog/toyota-vios.webp` trong repo cho dữ liệu QA.
3. Bấm Execute. Kỳ vọng **201**, có `url` dạng `/uploads/<40 ký tự hex>.webp`.
4. Ghi nguyên URL vào sổ làm `IMAGE_A_URL`; ghi phần tên file sau `/uploads/` làm `IMAGE_A_NAME`.

Ví dụ minh họa phản hồi, phải dùng đường dẫn thật do lần upload của bạn trả về:

```json
{
  "url": "/uploads/AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA.webp"
}
```

Chọn file không đúng định dạng hoặc lớn hơn 4 MB thường trả **400**; vượt giới hạn toàn request 5 MB có thể trả **413**. Customer/Sales upload trả **403**, chưa Authorize trả **401**.

Nếu đóng hộp chọn file làm Visual Studio tự dừng debug, bỏ chọn **Tools → Options → Projects and Solutions → Web Projects → Stop debugger when browser window is closed, close browser when debugging stops**, rồi chạy lại API.

### `GET /uploads/{name}` (Mở ảnh đã upload)

Điền `name = IMAGE_A_NAME`, chỉ có tên file, không thêm `/uploads/`. Với Supabase Storage, API chuyển hướng **302** tới ảnh public; trình duyệt có thể theo chuyển hướng và hiện ảnh **200**. Có thể mở `http://localhost:5180` nối với `IMAGE_A_URL` trong một tab để xem. Nếu Swagger gặp lỗi tải ảnh sau chuyển hướng, thử URL trực tiếp để phân biệt với lỗi upload.

### `DELETE /api/uploads/{name}` (Admin xóa file ảnh chưa được xe hoặc hãng sử dụng)

Upload thêm một ảnh QA thứ hai, ghi tên thành `IMAGE_B_NAME`. Chưa gắn ảnh B vào xe/hãng. DELETE tên file ảnh B, không có body. Kỳ vọng **204**. Ảnh A sẽ được gắn vào xe ở phần 8; thử xóa A sau khi gắn cần trả **409** vì ảnh đang được sử dụng.

## 8. API xe: thêm, tìm kiếm, sửa và kiểm tra hai đường dẫn

Phân biệt ba giá trị để tránh nhập nhầm:

| Trường | Ý nghĩa | Ví dụ của hướng dẫn |
| --- | --- | --- |
| `carModelId` | ID dòng xe đã tồn tại | `301`, thay bằng ID dòng Touring QA |
| `code` | Mã xe duy nhất để tìm kiếm | `SWAGGER-FULL-20261219A-01` |
| `name` | Tên phiên bản | `Touring bản Swagger mới` |

### `POST /api/Cars` (Admin thêm xe QA chính)

Authorize Admin, thay `301` bằng ID dòng QA:

```json
{
  "carModelId": 301,
  "code": "SWAGGER-FULL-20261219A-01",
  "name": "Touring bản Swagger mới",
  "year": 2026,
  "price": 600000000,
  "seats": 5,
  "fuel": "Xăng",
  "transmission": "Tự động",
  "bodyStyle": "Sedan",
  "origin": "Dữ liệu kiểm thử",
  "engine": "Minh họa",
  "power": "Minh họa",
  "torque": "Minh họa",
  "drivetrain": "Minh họa",
  "colors": "Trắng, Đen",
  "dimensions": "Minh họa",
  "consumption": "Minh họa",
  "description": "Xe QA mới dùng để kiểm thử toàn bộ Swagger.",
  "stock": 5,
  "isFeatured": true,
  "isVisible": true,
  "images": []
}
```

Kỳ vọng **201 Created**, có header `Location`, ghi `id` làm xe chính, ví dụ `1001`. Giá/thông số chỉ là dữ liệu kiểm thử. Không cần `rowVersion` và `inventoryVersion` khi tạo mới.

### `GET /api/Cars` (Lấy danh sách xe và tìm theo mã)

Điền `Search = SWAGGER-FULL-20261219A-01`, `Page = 1`, `PageSize = 12`, `Sort = newest`, `IncludeHidden = false`. Để trống các bộ lọc khác; `InStock`, `Featured` giữ `--`. Kỳ vọng **200**, `items` có xe mới và `total = 1` nếu mã đợt là duy nhất.

`IncludeHidden=true` chỉ có tác dụng cho Admin. Danh sách công khai cần xe hiện và hãng hoạt động. Nếu không thấy xe, kiểm tra đúng `code`, `isVisible` và hãng; HTTP 200 với `items: []` là kết quả tìm kiếm rỗng.

### `GET /api/Cars/search` (Kiểm tra API tìm kiếm xe)

Dùng cùng bộ lọc tìm mã ở trên. Kỳ vọng **200**, cùng xe và cùng tổng số với API danh sách. Thử thêm `MinPrice = 500000000`, `MaxPrice = 700000000`, `Year = 2026`, `Seats = 5`, `InStock = true` vẫn cần tìm được xe QA lúc này.

### `GET /api/Cars/featured` (Lấy tối đa sáu xe nổi bật mới nhất)

Không có body. Kỳ vọng **200**, xe QA có trong kết quả nếu nó vẫn thuộc sáu xe nổi bật mới nhất. Điều kiện là `isFeatured=true`, `isVisible=true` và hãng hoạt động.

### `GET /api/Cars/{id}` (Xem chi tiết xe và lấy phiên bản dữ liệu mới nhất)

Điền ID xe chính, ví dụ `1001`. Kỳ vọng **200**, đúng hãng/dòng/mã/giá và tồn kho. **GET chi tiết tăng `views` và làm đổi `rowVersion`**. Ghi `rowVersion`, `inventoryVersion` sau GET cuối cùng trước mỗi PUT.

Không mở lại GET chi tiết ở một tab khác giữa lúc lấy version và cập nhật; nếu đã mở, lấy version mới để tránh **409**. `inventoryVersion` cũng thay đổi khi tồn kho được cập nhật bởi đơn hàng.

### `PUT /api/Cars/{id}` (Admin sửa thông tin, tồn kho và ảnh của xe)

Điền ID xe chính. Trong body dưới đây, thay **ID dòng**, **URL ảnh A**, **hai version** bằng giá trị thật. Đây là cập nhật đầy đủ thông tin xe, không phải bản vá chỉ một trường:

```json
{
  "carModelId": 301,
  "code": "SWAGGER-FULL-20261219A-01",
  "name": "Touring Swagger đã cập nhật",
  "year": 2026,
  "price": 650000000,
  "seats": 5,
  "fuel": "Xăng",
  "transmission": "Tự động",
  "bodyStyle": "Sedan",
  "origin": "Dữ liệu kiểm thử",
  "engine": "Minh họa",
  "power": "Minh họa",
  "torque": "Minh họa",
  "drivetrain": "Minh họa",
  "colors": "Trắng, Đen",
  "dimensions": "Minh họa",
  "consumption": "Minh họa",
  "description": "Đã sửa giá, tên và thêm ảnh bằng Swagger.",
  "stock": 5,
  "isFeatured": true,
  "isVisible": true,
  "images": ["IMAGE_A_URL"],
  "rowVersion": "ROW_VERSION_MOI_NHAT",
  "inventoryVersion": "INVENTORY_VERSION_MOI_NHAT"
}
```

`IMAGE_A_URL` phải là nguyên đường dẫn `/uploads/...` được trả về khi upload, không phải tên file trên máy. Kỳ vọng **204**. GET lại để kiểm tra tên mới, giá `650000000`, stock 5 và ảnh A. Giá này sẽ là giá chụp vào đơn hàng ở phần 10.

Gửi lại body với version cũ: kỳ vọng **409**. Lấy lại GET chi tiết và thay hai version để sửa tiếp. Thử DELETE ảnh A lúc còn gắn vào xe: kỳ vọng **409**, ảnh chưa bị xóa.

### `GET /api/car-variants` (Đọc danh sách qua đường dẫn phiên bản xe)

Dùng `Search = SWAGGER-FULL-20261219A-01`, `Page = 1`, `PageSize = 12`. Kỳ vọng **200**, cùng ID và giá với API Cars. Hai đường dẫn dùng chung dữ liệu, không tạo hai bảng xe riêng.

### `POST /api/car-variants` (Admin thêm xe QA thứ hai qua đường dẫn phiên bản)

Thay ID dòng QA:

```json
{
  "carModelId": 301,
  "code": "SWAGGER-FULL-20261219A-ALIAS",
  "name": "Touring thử API car-variants",
  "year": 2026,
  "price": 700000000,
  "seats": 5,
  "fuel": "Xăng",
  "transmission": "Tự động",
  "bodyStyle": "Sedan",
  "stock": 1,
  "isFeatured": false,
  "isVisible": true,
  "images": []
}
```

Kỳ vọng **201**, ghi ID xe thứ hai, ví dụ `1002`. Đọc bằng GET chi tiết Cars để chứng minh xe này xuất hiện trong cùng nguồn dữ liệu.

### `PUT /api/car-variants/{id}` (Admin sửa xe qua đường dẫn phiên bản)

GET chi tiết **xe thứ hai** để lấy hai version mới, rồi điền ID xe thứ hai và dán:

```json
{
  "carModelId": 301,
  "code": "SWAGGER-FULL-20261219A-ALIAS",
  "name": "Touring alias đã sửa",
  "year": 2026,
  "price": 710000000,
  "seats": 5,
  "fuel": "Xăng",
  "transmission": "Tự động",
  "bodyStyle": "Sedan",
  "stock": 1,
  "isFeatured": false,
  "isVisible": true,
  "images": [],
  "rowVersion": "ROW_VERSION_MOI_NHAT",
  "inventoryVersion": "INVENTORY_VERSION_MOI_NHAT"
}
```

Kỳ vọng **204**; GET chi tiết xe thứ hai trả giá mới `710000000` và tên mới. Các số ID/version minh họa vẫn phải thay như các bước trước.

### `DELETE /api/Cars/{id}` (Admin xóa hẳn xe chưa có giao dịch)

Để kiểm tra ngay, dùng ID **xe thứ hai**. Không có body. Kỳ vọng **204**: bản ghi xe, tồn kho, liên kết ảnh, yêu thích và đánh giá được xóa khỏi database đang kết nối (Supabase khi dùng PostgreSQL). GET chi tiết trả **404** kể cả Admin; danh sách với `IncludeHidden=true` cũng không còn xe. File ảnh trong Storage không tự xóa. Xe đã có đơn hàng, lịch lái thử hoặc yêu cầu tư vấn trả **409** và giữ nguyên dữ liệu; muốn ẩn xe đó, dùng PUT với `isVisible=false` và hai version mới nhất. Giữ xe chính còn hiện cho các bước nghiệp vụ tiếp theo.

## 9. API yêu thích

### `POST /api/favorites` (Khách hàng lưu xe vào danh sách yêu thích)

Authorize Customer A, thay ID xe chính:

```json
{
  "carId": 1001
}
```

Kỳ vọng **201**. Gửi lại cùng xe vẫn trả 201 nhưng không tạo hai liên kết yêu thích giống nhau.

### `GET /api/favorites` (Xem danh sách xe yêu thích của tài khoản hiện tại)

Customer A nhận **200**, mảng có xe QA. Authorize Customer B: không được nhìn thấy mục yêu thích của A. Sales/Admin không có role Customer khi gọi nhóm này nhận **403**.

### `DELETE /api/favorites/{carId}` (Khách hàng bỏ xe khỏi danh sách yêu thích)

Authorize Customer A, điền ID xe chính vào `carId`, không có body. Kỳ vọng **204**; GET lại không còn mục yêu thích đó. Xóa lần nữa trả **404**.

## 10. API đơn hàng, phân công Sales, tồn kho và thanh toán

### `POST /api/Orders` (Khách hàng tạo đơn đặt xe)

Authorize Customer A, thay ID xe chính:

```json
{
  "carId": 1001,
  "quantity": 1,
  "note": "Đơn QA mua hoàn tất SWAGGER-FULL-20261219A"
}
```

Kỳ vọng **201**, ghi ID đơn mua hoàn tất, ví dụ `9001`; `status=Pending`, `total=650000000` nếu giá xe vẫn là giá vừa cập nhật ở phần 8. **Ghi tổng tiền thực tế từ phản hồi** để dùng cho thanh toán; không lấy giá của một xe hoặc thời điểm khác.

Đơn Pending chưa trừ tồn kho. Admin/Sales gọi API tạo đơn này nhận **403**, vì quyền tạo đơn dành cho Customer.

### `GET /api/Orders` (Xem danh sách đơn theo quyền tài khoản)

Customer A điền `page=1`, `pageSize=20`; kỳ vọng **200**, có đơn vừa tạo. Có thể dùng `status=Pending`, `search=Touring` để lọc.

Admin thấy tất cả đơn. Sales QA chưa được giao không thấy đơn mới. Customer B không thấy đơn của A. Tổng số trả về thuộc phạm vi tài khoản hiện tại, không phải toàn hệ thống cho mọi vai trò.

### `GET /api/Orders/{id}` (Xem chi tiết, lịch sử và thanh toán của một đơn)

Customer A và Admin đọc ID đơn chính nhận **200**. Customer B hoặc Sales chưa được giao nhận **404**. Kiểm tra `items`, `total`, `status`, `paymentStatus`, `history`, `payments`.

### `PUT /api/Orders/{id}/status` (Admin phân công và nhân viên cập nhật trạng thái đơn)

**Lượt 1 — Admin phân công, vẫn giữ Pending:** điền ID đơn chính và ID Sales thật:

```json
{
  "status": "Pending",
  "note": "Phân công Sales QA xử lý đơn",
  "assignedSalesId": "SALES_USER_ID"
}
```

Kỳ vọng **204**. Sales QA đọc lại danh sách/chi tiết sẽ thấy đơn được giao.

**Lượt 2 — Sales QA xác nhận đơn:** đổi Authorize sang Sales QA, giữ ID đơn và dán:

```json
{
  "status": "Confirmed",
  "note": "Sales đã liên hệ và xác nhận đơn QA"
}
```

Kỳ vọng **204**; xe chính giảm stock từ 5 xuống 4, sold tăng 1. Sales bỏ `assignedSalesId` khi chỉ cập nhật trạng thái; chỉ Admin được phân công.

**Lượt 3 — Sales thử hoàn tất khi chưa thanh toán:**

```json
{
  "status": "Completed",
  "note": "Thử điều kiện thanh toán trước khi hoàn tất"
}
```

Kỳ vọng **409**, đơn vẫn Confirmed. Tiếp tục bước thanh toán bên dưới, sau khi Paid mới chạy lại Completed và kỳ vọng **204**.

Luồng hợp lệ: Pending → Confirmed/Cancelled/Rejected; Confirmed → Completed/Cancelled. Các trạng thái Completed/Cancelled/Rejected là kết thúc. Customer gọi API đổi trạng thái quản trị nhận **403**.

### `POST /api/Orders/{id}/payments` (Admin ghi nhận thanh toán thủ công của đơn QA)

Đây là bản ghi mô phỏng trong ứng dụng, không gọi cổng thanh toán và không chuyển tiền thật. Authorize Admin, dùng đơn QA đã Confirmed. Ví dụ tổng đơn đúng `650000000`, dán lần 1:

```json
{
  "amount": 325000000,
  "reference": "SWAGGER-FULL-20261219A-PAY-01"
}
```

Kỳ vọng **201**, GET chi tiết đơn có `paymentStatus=Partial`. Sales thử ghi nhận thanh toán nhận **403**. Nếu chạy lại Completed lúc đang Partial vẫn nhận **409**.

Dán lần 2:

```json
{
  "amount": 325000000,
  "reference": "SWAGGER-FULL-20261219A-PAY-02"
}
```

Kỳ vọng **201**, tổng hai khoản bằng `total` thực tế và `paymentStatus=Paid`. Nếu tổng đơn khác 650 triệu, điều chỉnh hai số tiền theo tổng thực tế. Số tiền vượt phần còn thiếu hoặc mã tham chiếu trùng trả **409**; số tiền không dương trả **400**.

Đổi Authorize sang Sales QA và chạy lại body Completed ở bước trước: kỳ vọng **204**, đơn hoàn tất. Không xác nhận thanh toán vào đơn thật để thử chức năng.

### `POST /api/Orders/{id}/cancel` (Khách hàng tự hủy đơn đang chờ)

Authorize Customer A, tạo **một đơn QA mới** với cùng cấu trúc POST đơn, đổi note thành `Đơn QA khách tự hủy`. Ghi ID mới, ví dụ `9002`. Giữ trạng thái Pending, gọi API cancel với ID mới, **không có body**.

Kỳ vọng **204**, GET chi tiết đơn mới có `status=Cancelled`, tồn kho không đổi vì Pending chưa giữ hàng. Không dùng ID đơn mua đã hoàn tất. Khách thử tự hủy đơn Confirmed/Completed của mình sẽ nhận **409**.

**Ví dụ thêm để kiểm tra hoàn tồn:** Customer A tạo đơn thứ ba (`9003`), Admin phân công Sales QA và xác nhận bằng API trạng thái, sau đó Sales chuyển sang Cancelled. Mỗi đơn một xe: Confirmed giảm stock 4→3, Cancelled hoàn lại 3→4, sold trở về sau đơn hoàn tất đầu tiên. Nếu hủy đơn đã nhận tiền, hệ thống đánh dấu `RefundRequired`, không tự chuyển khoản hoàn tiền.

## 11. API lịch lái thử và yêu cầu tư vấn

### `POST /api/test-drive-bookings` (Khách hàng đặt lịch lái thử xe)

Authorize Customer A. Thay ID xe chính và **đổi ngày hẹn** thành một thời điểm từ 2 giờ đến 90 ngày sau hiện tại. Ví dụ nếu chạy vào 19/12/2026:

```json
{
  "carId": 1001,
  "scheduledAt": "2026-12-20T10:00:00+07:00",
  "phone": "0900000000",
  "note": "Lịch lái thử QA SWAGGER-FULL-20261219A"
}
```

Kỳ vọng **201**, ghi ID lịch, ví dụ `1101`. Ngày quá khứ, dưới 2 giờ hoặc quá 90 ngày trả **400**. Giá trị ngày ví dụ sẽ không còn hợp lệ nếu dùng tài liệu vào ngày khác.

### `GET /api/test-drive-bookings` (Xem danh sách lịch trong phạm vi tài khoản)

Customer A nhận **200**, có lịch vừa đặt; Customer B không thấy lịch của A. Admin thấy toàn bộ; Sales chỉ thấy lịch được giao. Danh sách trả tối đa 200 lịch.

### `PUT /api/test-drive-bookings/{id}` (Admin phân công, Sales cập nhật lịch lái thử)

Authorize Admin, điền ID lịch và ID Sales thật:

```json
{
  "status": "Pending",
  "note": "Giao lịch QA cho Sales",
  "assignedSalesId": "SALES_USER_ID"
}
```

Kỳ vọng **204**. Authorize Sales QA, chạy lần lượt hai body:

```json
{
  "status": "Confirmed",
  "note": "Đã gọi xác nhận lịch với khách QA"
}
```

```json
{
  "status": "Completed",
  "note": "Đã hoàn thành buổi lái thử QA"
}
```

Mỗi lần kỳ vọng **204**, GET lịch phản ánh trạng thái. Luồng: Pending → Confirmed/Cancelled; Confirmed → Completed/Cancelled. Sales không được sửa lịch chưa giao cho mình hoặc tự phân công; kỳ vọng **403**. Sau Completed, thử quay về Pending nhận **409**.

### `POST /api/quote-requests` (Khách hàng gửi yêu cầu tư vấn và báo giá)

Authorize Customer A, thay ID xe:

```json
{
  "carId": 1001,
  "phone": "0900000000",
  "message": "Tôi cần tư vấn xe QA, mã SWAGGER-FULL-20261219A-01."
}
```

Kỳ vọng **201**, ghi ID yêu cầu, ví dụ `1201`.

### `GET /api/quote-requests` (Xem danh sách yêu cầu tư vấn được phép xem)

Customer A nhận **200**, có yêu cầu mới; B không thấy yêu cầu của A. Admin xem toàn bộ, Sales chỉ xem yêu cầu được giao. Trả tối đa 200 yêu cầu.

### `PUT /api/quote-requests/{id}/status` (Admin phân công, Sales ghi phản hồi và tiến độ tư vấn)

Admin điền ID yêu cầu, dán body với ID Sales thật:

```json
{
  "status": "Pending",
  "note": "Đã tiếp nhận yêu cầu QA",
  "assignedSalesId": "SALES_USER_ID"
}
```

Kỳ vọng **204**. Sales QA chạy hai lượt sau:

```json
{
  "status": "InProgress",
  "note": "Đang tư vấn thông tin và giá minh họa cho khách QA."
}
```

```json
{
  "status": "Closed",
  "note": "Đã hoàn tất yêu cầu tư vấn QA."
}
```

Kỳ vọng mỗi lượt **204**, GET trả `response` và trạng thái mới. Luồng Pending → InProgress/Closed; InProgress → Closed. Chuyển ngược từ Closed nhận **409**; Sales chưa được giao nhận **403** khi cập nhật.

## 12. API đánh giá, thông báo, liên hệ và báo cáo

### `POST /api/reviews` (Khách đã mua xe hoàn tất tạo đánh giá)

Chỉ chạy sau khi đơn chính của **Customer A đã Completed**. Authorize A, thay ID xe:

```json
{
  "carId": 1001,
  "rating": 5,
  "comment": "Đánh giá QA: quy trình đặt xe và tư vấn hoạt động tốt."
}
```

Kỳ vọng **201**, ghi ID đánh giá, ví dụ `1301`. Customer B chưa mua xe thử tạo đánh giá nhận **403**. A tạo đánh giá thứ hai cho cùng xe nhận **409**. Rating ngoài 1–5 trả **400**.

### `GET /api/reviews` (Đọc đánh giá công khai của xe)

Điền `carId` là xe chính, không có body. Kỳ vọng **200**, có đánh giá mới. Khi token A đang dùng, đánh giá của A có `isMine=true`; không token vẫn đọc được nhưng không được coi là của mình. Bỏ `carId` sẽ đọc tối đa 50 đánh giá gần nhất của tất cả xe.

### `PUT /api/reviews/{id}` (Chủ đánh giá sửa nội dung và số sao)

Authorize Customer A, điền ID đánh giá, thay ID xe:

```json
{
  "carId": 1001,
  "rating": 4,
  "comment": "Đánh giá QA đã sửa: cần bổ sung thêm ảnh minh họa."
}
```

Kỳ vọng **204**, GET lại thấy rating 4 và nội dung mới. Customer B sửa đánh giá của A nhận **403**. Không đổi `carId` sang xe khác trong thao tác sửa.

### `DELETE /api/reviews/{id}` (Chủ đánh giá hoặc Admin xóa đánh giá)

Thử Customer B trước: kỳ vọng **403**, đánh giá vẫn còn. Sau đó Authorize A hoặc Admin, xóa ID đánh giá QA, không có body: **204**. GET danh sách đánh giá xe không còn đánh giá này.

### `GET /api/notifications` (Đọc thông báo của tài khoản hiện tại)

Authorize Customer A. Kỳ vọng **200**, có thông báo do thay đổi đơn/lịch/tư vấn ở trên, tối đa 50 thông báo mới nhất. Ghi một `id` chưa đọc, ví dụ `1401`. Tài khoản khác chỉ nhận danh sách của chính họ.

### `PUT /api/notifications/{id}/read` (Đánh dấu thông báo của mình đã đọc)

Authorize A, điền ID thông báo của A, không có body. Kỳ vọng **204**; GET lại thấy `isRead=true`. Customer B dùng ID thông báo của A nhận **404**.

**Thông báo góc màn hình cho Admin/Sales:** khách tạo đơn mới sẽ lưu thông báo cho các Admin; Admin phân công đơn sẽ lưu thông báo cho Sales được giao. Trên `/admin`, thông báo hiện ở góc dưới bên trái, kiểm tra mỗi 10 giây khi trang đang mở và đánh dấu đã đọc khi bấm ×. Endpoint hỗ trợ `GET /api/notifications/staff-orders` chỉ cho Admin/Sales, trả tối đa 20 thông báo chưa đọc của chính người gọi, cũ trước mới sau. Không có body; Customer gọi nhận **403**. Giao lại cho cùng Sales không tạo thêm thông báo. Các sự kiện trước khi bản mới chạy không được tạo lại thành thông báo.

### `POST /api/public/contacts` (Gửi một liên hệ mới từ khách truy cập)

Không cần Authorize, dán:

```json
{
  "name": "Người gửi liên hệ Swagger QA 20261219A",
  "email": "swagger.contact.20261219a@example.test",
  "message": "Liên hệ kiểm thử API, không phải yêu cầu mua xe thật."
}
```

Kỳ vọng **201**. Email không đúng định dạng hoặc thiếu nội dung nhận **400**. API này có rate limit chung với nhóm xác thực.

### `GET /api/public/contacts` (Admin xem các liên hệ đã gửi)

Authorize Admin, không có body. Kỳ vọng **200**, trong 100 liên hệ gần nhất có liên hệ QA vừa gửi. Từ `public` trong URL không có nghĩa thao tác đọc này dành cho mọi người: Customer/Sales nhận **403**.

### `GET /api/public/promotions` (Xem các chương trình ưu đãi đang còn hiệu lực)

Không cần Authorize. Kỳ vọng **200**, mảng có thể rỗng nếu không có ưu đãi trong thời gian hiện tại. Nhóm này hiện không có API tạo/sửa ưu đãi để thử trên Swagger.

### `GET /api/public/audit` (Admin xem nhật ký thao tác quản trị)

Authorize Admin, không có body. Kỳ vọng **200**, trong 100 bản ghi mới nhất có các hành động phân công/cập nhật đơn, ghi nhận thanh toán hoặc đổi quyền QA. Không yêu cầu mỗi thao tác CRUD xe đều tạo audit: kiểm tra đúng những hành động hiện được ghi trong mã nguồn.

### `GET /api/Dashboard/overview` (Admin xem số liệu tổng quan showroom)

Authorize Admin. Kỳ vọng **200**, có `cars`, `brands`, `inStock`, `sold`, `customers`, `orders`, `pendingOrders`, `upcomingBookings`, `revenue`. Tổng bao gồm cả dữ liệu cũ của hệ thống, không chỉ dữ liệu đợt QA.

### `GET /api/Dashboard/revenue` (Admin xem doanh thu theo tháng)

Điền `brandId` là hãng QA để tách kết quả đợt kiểm thử. `from`, `to` có thể để trống; nếu điền thì dùng ISO có múi giờ, ví dụ `2026-12-19T00:00:00+07:00` đến `2026-12-20T00:00:00+07:00`, thay theo ngày chạy thực tế. `to` là mốc không bao gồm.

Kỳ vọng **200**, mảng `{label, value}`. Đơn QA chính đã Paid và Completed đóng góp tổng đơn vào doanh thu. Đơn Pending/Cancelled không đóng góp. Nếu chỉ có một đơn hoàn tất cho hãng QA, kết quả tháng tương ứng là `650000000` theo ví dụ.

### `GET /api/Dashboard/orders` (Admin thống kê số đơn theo trạng thái)

Không có body. Kỳ vọng **200**, mảng `{label, value}` có các trạng thái đang tồn tại. Dữ liệu gồm toàn hệ thống, có thể có thêm các đơn cũ.

### `GET /api/Dashboard/top-cars` (Admin xem năm xe có lượt xem cao nhất)

Không có body. Kỳ vọng **200**, tối đa năm dòng. Không bắt buộc xe QA mới nằm trong top vì còn các xe cũ có nhiều lượt xem.

### `GET /api/Dashboard/top-brands` (Admin xem số xe bán và doanh thu theo hãng)

Không có body. Kỳ vọng **200**, hãng QA có thể xuất hiện sau khi đơn QA hoàn tất và đã thanh toán đủ. Kiểm tra tên hãng, số lượng và doanh thu từ đơn hoàn tất.

### `GET /api/Dashboard/export` (Admin xuất chi tiết doanh thu dạng CSV)

Dùng cùng `brandId`, `from`, `to` như truy vấn doanh thu. Kỳ vọng **200**, file `AutoCar-Revenue.csv` hoặc nội dung CSV, có mã xe QA và ID đơn chính trong khoảng đã chọn. Không có dữ liệu vẫn có thể trả CSV chỉ gồm dòng tiêu đề.

Sales/Customer gọi các API Dashboard trả **403**. Trang tổng quan Sales trên Web lấy các công việc được giao, không dùng quyền Dashboard Admin.

## 13. API vòng đời đăng nhập: thực hiện sau nghiệp vụ

Các bước dưới đây dùng **Customer A QA** để không đổi mật khẩu hoặc kết thúc phiên Admin đang dùng.

### `POST /api/Auth/refresh` (Đổi refresh token lấy phiên đăng nhập mới)

Đăng nhập A để lấy cặp token hiện tại. Request body dùng refresh token thật từ lần login mới nhất:

```json
{
  "refreshToken": "REFRESH_TOKEN_CUSTOMER_A_MOI_NHAT"
}
```

Kỳ vọng **200**, có cặp token mới. Ghi token mới và Authorize lại bằng access token mới. Refresh token cũ dùng lại trả **401**; access token của phiên cũ cũng không còn hợp lệ vì phiên đã bị thu hồi. Không dùng refresh token của lần đăng nhập trước đã bị đổi quyền/khóa/đăng xuất.

### `POST /api/Auth/logout` (Thu hồi phiên đăng nhập hiện tại)

Authorize bằng access token mới của A. Không có body. Kỳ vọng **204**. Gọi GET hồ sơ bằng đúng token đã đăng xuất: **401**. Đăng nhập lại bằng email/mật khẩu QA để tiếp tục bước đổi mật khẩu.

### `POST /api/Auth/change-password` (Đổi mật khẩu của chính tài khoản đang đăng nhập)

Authorize bằng token A vừa đăng nhập lại, dán:

```json
{
  "currentPassword": "SwaggerTest@2026!A",
  "newPassword": "SwaggerChanged@2026!B"
}
```

Kỳ vọng **204**, các phiên API của A bị thu hồi. Token cũ gọi GET hồ sơ trả **401**. Đăng nhập bằng mật khẩu cũ trả **401**, bằng mật khẩu mới trả **200**. Mật khẩu mới tối thiểu 10 ký tự và tuân thủ chính sách Identity (chữ hoa, chữ thường, số, ký tự đặc biệt).

Nếu chạy lại bộ hướng dẫn với cùng A, mật khẩu hiện tại lúc này là `SwaggerChanged@2026!B`; tốt hơn tạo đợt QA mới bằng hậu tố khác. Không đổi mật khẩu người dùng thật để thử chức năng. API đổi mật khẩu yêu cầu mật khẩu hiện tại, không phải API Admin đặt lại mật khẩu của người khác.

## 14. API mirror và đối chiếu Web, Supabase, SQL Server

### `GET /api/catalog-mirror/status` (Admin xem trạng thái đồng bộ danh mục và đơn sang SQL Server)

Authorize Admin, không có body. Kỳ vọng **200**, có `enabled`, `state`, `lastSuccess`, `cars`, `orders`, `orderHistories`, `payments`, `errorCode`.

- Nếu máy đã bật mirror và SQL Server kết nối được: chờ khoảng 15 giây, mong đợi `state=synced`, `lastSuccess` gần thời điểm hiện tại.
- Nếu chưa bật: `enabled=false`, `state=disabled` là trạng thái cấu hình, không phải lỗi CRUD Supabase.
- `retrying` cho biết chu kỳ gặp lỗi và sẽ thử lại. Thao tác lưu Supabase vẫn có thể thành công.
- Customer/Sales gọi endpoint này nhận **403**; không token nhận **401**.

Xem [cách bật SQL Server mirror](SQL_SERVER_MIRROR.md). API phải đang chạy; POST/PUT trả thành công chưa chứng minh bản sao SQL Server đã cập nhật ngay.

**Kiểm tra trên Web:** mở <http://localhost:5080/xe?Search=SWAGGER-FULL-20261219A-01>. Xe cần còn `isVisible=true` và hãng QA còn hoạt động. Trang chủ chỉ có tối đa sáu xe nổi bật mới nhất, nên không dùng trang chủ làm bằng chứng duy nhất.

**Supabase → SQL Editor:**

```sql
SELECT "Id", "Code", "Name", "Price", "IsVisible", "IsFeatured"
FROM autocar."CarVariants"
WHERE "Code" = 'SWAGGER-FULL-20261219A-01';
```

**SSMS → chọn database đích mirror, ví dụ AutoCarDB → New Query:**

```sql
SELECT c.Id, c.Code, c.Name, c.Price, c.IsVisible, c.IsFeatured, i.Stock
FROM dbo.CarVariants AS c
LEFT JOIN dbo.CarInventories AS i ON i.CarVariantId = c.Id
WHERE c.Code = N'SWAGGER-FULL-20261219A-01';
```

Đối chiếu cùng ID, mã, tên, giá, hiển thị và stock mới nhất. Mirror cũng chép `Orders`, `OrderItems`, `OrderHistories`, `Payments` và ID/tên người dùng liên quan. Chạy `SELECT * FROM dbo.OrderHistories WHERE OrderId = <ID_DON_QA>` trong SSMS sau một chu kỳ `synced` để xem lịch sử. Mật khẩu, quyền, phiên đăng nhập, đánh giá và thông báo không được đồng bộ; xem [các câu SQL xem đơn và thanh toán](SQL_SERVER_MIRROR.md#xem-đơn-và-lịch-sử-xử-lý-trong-ssms).

## 15. Kiểm thử lỗi có chủ đích và dọn dữ liệu QA

| Ví dụ kiểm thử | Kết quả mong đợi |
| --- | --- |
| Không Authorize rồi gọi API thêm xe | **401** |
| Authorize Sales hoặc Customer rồi gọi API thêm xe | **403** |
| Thêm xe với `carModelId` không tồn tại | **400** |
| Thêm lại mã `SWAGGER-FULL-20261219A-01` khi đã có | **409** |
| PUT xe bằng hai version cũ | **409**, lấy GET chi tiết mới rồi thử lại |
| Gọi danh sách xe với `Page=0` hoặc `PageSize=101` | **400** |
| Sau đơn chính, stock còn 4; Customer đặt quantity 5 | **409** vì không đủ tồn; quantity vượt 5 là **400** do validation |
| Customer B đọc chi tiết đơn của A | **404** |
| Sales cập nhật đơn chưa được giao | **403** |
| Customer A đánh giá trước khi có đơn Completed | **403** |
| Hoàn tất đơn khi chưa Paid | **409** |
| Xóa ảnh A khi xe còn sử dụng | **409** |
| Customer/Sales xem báo cáo Admin | **403** |

Đọc chi tiết lỗi trong **Server response**, không xem phần mô tả status mẫu bên dưới làm kết quả thực thi. `204` không có body là bình thường. Nếu gặp `500` hoặc `503` ngoài các trường hợp cố ý kiểm tra, ghi thời gian, endpoint và `traceId` nếu có để đối chiếu log. Không cố lặp request ghi nhiều lần khi chưa biết lần trước đã thành công hay chưa.

Sau khi đã kiểm tra Web/mirror/báo cáo:

1. Dùng Admin, GET chi tiết xe QA chính để lấy hai version mới; PUT **toàn bộ body xe đang có**, giữ nguyên tồn kho hiện tại sau các đơn hàng, chỉ thay `images=[]`. Không đặt lại stock thành 5 vì đã có đơn mua hoàn tất.
2. DELETE file ảnh A bằng tên thật, kỳ vọng **204** vì không còn xe/hãng tham chiếu. Chỉ xóa ảnh QA do đợt này upload.
3. DELETE xe QA chính: kỳ vọng **409** vì xe có đơn/lịch/tư vấn. Để ẩn, GET lấy hai version mới rồi PUT toàn bộ thông tin với `isVisible=false`, giữ tồn kho hiện tại. Xe alias đã bị xóa hẳn ở phần 8.
4. DELETE hãng QA chính: hãng đã có dòng xe nên được ẩn (`isActive=false`), không bị xóa vật lý. Admin GET chi tiết còn đọc được, danh sách công khai bỏ hãng này.
5. GET danh sách xe bằng Admin với `IncludeHidden=true`: xe QA chính vẫn còn nhưng đã ẩn; xe alias không còn. Mirror cập nhật trạng thái ẩn và thay đổi ảnh; các xe đã xóa hẳn ở Supabase có thể vẫn còn trong bản sao SQL Server vì mirror không xóa bản ghi vắng ở nguồn.
6. Đặt lại quyền tài khoản Sales QA thành `Customer` bằng API quản lý user nếu không dùng tiếp; thao tác này thu hồi phiên Sales. Các tài khoản, đơn và lịch QA không có API xóa vật lý trong bộ endpoint hiện tại; giữ lại cùng mã đợt để phân biệt lịch sử kiểm thử.

## 16. Checklist đủ 65 thao tác trong Swagger

Đánh dấu sau khi thực hiện và ghi kết quả thật. Mọi tên API dưới đây có giải thích tiếng Việt trong ngoặc; nội dung, JSON và thứ tự phụ thuộc nằm ở các phần trước.

| Xong | API đang kiểm thử (Ý nghĩa tiếng Việt) | Vai trò chính | Kết quả thành công |
| --- | --- | --- | --- |
| [ ] | `GET /health` (Kiểm tra API đang chạy) | Công khai | 200 |
| [ ] | `GET /health/database` (Kiểm tra kết nối database) | Công khai | 200 |
| [ ] | `POST /api/Auth/register` (Đăng ký tài khoản khách hàng QA) | Công khai | 201 |
| [ ] | `POST /api/Auth/login` (Đăng nhập và lấy token) | Công khai | 200 |
| [ ] | `GET /api/Auth/me` (Xem hồ sơ tài khoản hiện tại) | Đã đăng nhập | 200 |
| [ ] | `PUT /api/Auth/me` (Cập nhật hồ sơ cá nhân) | Đã đăng nhập | 204 |
| [ ] | `POST /api/Auth/refresh` (Lấy cặp token mới) | Refresh token hợp lệ | 200 |
| [ ] | `POST /api/Auth/logout` (Đăng xuất phiên hiện tại) | Đã đăng nhập | 204 |
| [ ] | `POST /api/Auth/change-password` (Đổi mật khẩu của chính mình) | Đã đăng nhập | 204 |
| [ ] | `GET /api/Brands` (Lấy danh sách hãng xe) | Công khai | 200 |
| [ ] | `POST /api/Brands` (Thêm hãng xe QA mới) | Admin | 201 |
| [ ] | `GET /api/Brands/{id}` (Xem chi tiết hãng xe) | Công khai | 200 |
| [ ] | `PUT /api/Brands/{id}` (Sửa hãng xe QA) | Admin | 204 |
| [ ] | `DELETE /api/Brands/{id}` (Xóa hãng trống hoặc ẩn hãng đã dùng) | Admin | 204 |
| [ ] | `GET /api/car-models` (Lấy danh sách dòng xe) | Công khai | 200 |
| [ ] | `POST /api/car-models` (Thêm dòng xe QA mới) | Admin | 201 |
| [ ] | `PUT /api/car-models/{id}` (Sửa dòng xe QA) | Admin | 204 |
| [ ] | `GET /api/Cars` (Lấy danh sách xe) | Công khai | 200 |
| [ ] | `GET /api/Cars/search` (Tìm xe theo các bộ lọc) | Công khai | 200 |
| [ ] | `GET /api/Cars/featured` (Lấy xe nổi bật) | Công khai | 200 |
| [ ] | `GET /api/Cars/{id}` (Xem chi tiết và version của xe) | Công khai hoặc Admin với xe ẩn | 200 |
| [ ] | `POST /api/Cars` (Thêm xe QA chính) | Admin | 201 |
| [ ] | `PUT /api/Cars/{id}` (Sửa xe, tồn kho và ảnh) | Admin | 204 |
| [ ] | `DELETE /api/Cars/{id}` (Xóa hẳn xe QA chưa có giao dịch) | Admin | 204; có giao dịch → 409 |
| [ ] | `GET /api/car-variants` (Đọc xe qua đường dẫn phiên bản) | Công khai | 200 |
| [ ] | `POST /api/car-variants` (Thêm xe QA qua đường dẫn phiên bản) | Admin | 201 |
| [ ] | `PUT /api/car-variants/{id}` (Sửa xe qua đường dẫn phiên bản) | Admin | 204 |
| [ ] | `POST /api/uploads` (Upload file ảnh QA) | Admin | 201 |
| [ ] | `GET /uploads/{name}` (Mở file ảnh đã upload) | Công khai | 302 chuyển hướng, trình duyệt có thể hiển thị 200 |
| [ ] | `DELETE /api/uploads/{name}` (Xóa file ảnh QA chưa được sử dụng) | Admin | 204 |
| [ ] | `GET /api/favorites` (Xem xe yêu thích của mình) | Customer | 200 |
| [ ] | `POST /api/favorites` (Thêm xe vào yêu thích) | Customer | 201 |
| [ ] | `DELETE /api/favorites/{carId}` (Bỏ xe khỏi yêu thích) | Customer | 204 |
| [ ] | `GET /api/Orders` (Xem danh sách đơn trong phạm vi được phép) | Đã đăng nhập | 200 |
| [ ] | `POST /api/Orders` (Tạo đơn đặt xe QA) | Customer | 201 |
| [ ] | `GET /api/Orders/{id}` (Xem chi tiết và lịch sử đơn) | Chủ đơn, Admin, Sales được giao | 200 |
| [ ] | `PUT /api/Orders/{id}/status` (Phân công và xử lý trạng thái đơn) | Admin, Sales được giao | 204 |
| [ ] | `POST /api/Orders/{id}/cancel` (Khách tự hủy đơn Pending) | Chủ đơn Customer | 204 |
| [ ] | `POST /api/Orders/{id}/payments` (Ghi nhận thanh toán mô phỏng) | Admin | 201 |
| [ ] | `GET /api/test-drive-bookings` (Xem các lịch lái thử được phép xem) | Đã đăng nhập | 200 |
| [ ] | `POST /api/test-drive-bookings` (Khách đặt lịch lái thử QA) | Customer | 201 |
| [ ] | `PUT /api/test-drive-bookings/{id}` (Phân công và cập nhật lịch lái thử) | Admin, Sales được giao | 204 |
| [ ] | `GET /api/quote-requests` (Xem yêu cầu tư vấn được phép xem) | Đã đăng nhập | 200 |
| [ ] | `POST /api/quote-requests` (Khách gửi yêu cầu tư vấn QA) | Customer | 201 |
| [ ] | `PUT /api/quote-requests/{id}/status` (Phân công, phản hồi và cập nhật tư vấn) | Admin, Sales được giao | 204 |
| [ ] | `GET /api/reviews` (Đọc đánh giá công khai) | Công khai | 200 |
| [ ] | `POST /api/reviews` (Đánh giá xe sau khi mua hoàn tất) | Customer đủ điều kiện | 201 |
| [ ] | `PUT /api/reviews/{id}` (Sửa đánh giá của mình) | Chủ đánh giá Customer | 204 |
| [ ] | `DELETE /api/reviews/{id}` (Xóa đánh giá QA) | Chủ đánh giá hoặc Admin | 204 |
| [ ] | `GET /api/notifications` (Xem thông báo của mình) | Đã đăng nhập | 200 |
| [ ] | `PUT /api/notifications/{id}/read` (Đánh dấu thông báo của mình đã đọc) | Chủ thông báo | 204 |
| [ ] | `POST /api/public/contacts` (Gửi liên hệ QA từ khách truy cập) | Công khai | 201 |
| [ ] | `GET /api/public/contacts` (Xem danh sách liên hệ) | Admin | 200 |
| [ ] | `GET /api/public/promotions` (Đọc ưu đãi đang còn hiệu lực) | Công khai | 200 |
| [ ] | `GET /api/public/audit` (Xem nhật ký quản trị) | Admin | 200 |
| [ ] | `GET /api/users` (Xem và tìm tài khoản) | Admin | 200 |
| [ ] | `GET /api/users/sales` (Lấy danh sách nhân viên Sales) | Admin | 200 |
| [ ] | `PUT /api/users/{id}` (Đổi quyền hoặc khóa tài khoản QA) | Admin | 204 |
| [ ] | `GET /api/Dashboard/overview` (Xem số liệu tổng quan) | Admin | 200 |
| [ ] | `GET /api/Dashboard/revenue` (Xem doanh thu theo tháng) | Admin | 200 |
| [ ] | `GET /api/Dashboard/orders` (Thống kê số đơn theo trạng thái) | Admin | 200 |
| [ ] | `GET /api/Dashboard/top-cars` (Xem xe có lượt xem cao nhất) | Admin | 200 |
| [ ] | `GET /api/Dashboard/top-brands` (Xem doanh số và doanh thu theo hãng) | Admin | 200 |
| [ ] | `GET /api/Dashboard/export` (Tải báo cáo doanh thu CSV) | Admin | 200 |
| [ ] | `GET /api/catalog-mirror/status` (Xem trạng thái đồng bộ sang SQL Server) | Admin | 200 |

## 17. Mẫu ghi kết quả cho từng API

Không đánh dấu đạt chỉ vì Swagger có dòng mô tả 200. Ghi status/body của lần Execute thực tế:

| API (Ý nghĩa tiếng Việt) | Vai trò | Input/ID của đợt | Kỳ vọng | Thực tế | Đạt/chưa đạt |
| --- | --- | --- | --- | --- | --- |
| `POST /api/Cars` (Thêm xe QA chính) | Admin | code `SWAGGER-FULL-20261219A-01` | 201, có ID | Điền sau khi chạy | ... |
| `GET /api/Cars` (Tìm lại xe vừa tạo) | Công khai | Search đúng code | 200, đúng xe | Điền sau khi chạy | ... |
| `PUT /api/Cars/{id}` (Sửa giá xe QA) | Admin | ID và version mới | 204, GET ra giá mới | Điền sau khi chạy | ... |

Các tài liệu liên quan: [Danh sách và quy tắc API](API_DOCUMENTATION.md), [cấu hình Supabase](../SUPABASE_SETUP.md), [bản sao SQL Server](SQL_SERVER_MIRROR.md), [nhật ký kiểm thử trước đây](TEST_CASES.md).
