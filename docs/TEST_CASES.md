# Kiểm thử AutoCar

## Kiểm thử lại toàn dự án ngày 19/12/2026

Kết quả mới nhất: [báo cáo toàn dự án, Supabase và SQL Server](FULL_QA_20261219.md), [JSON kết quả](FULL_QA_20261219.json).

- Build 5 project đạt 0 lỗi/cảnh báo; **58/58 xUnit** chạy cả PostgreSQL và SQL Server, không bỏ qua; console API **23/23**, Web **14/14**, JavaScript **8/8**, smoke **14/14**.
- **177/177 kiểm tra HTTP**, bao phủ **66/66 thao tác Swagger**, gồm các luồng đơn/tồn/thanh toán/thông báo và ảnh. Đã sửa lỗi local upload 201 rồi GET 404 và kiểm tra byte ảnh qua API/MVC.
- Supabase: 21 bảng, 0 dữ liệu mồ côi, 21 RLS, 4 trigger phiên bản, 0 migration chờ. Đối chiếu 9 bảng nghiệp vụ mirror và ID/tên người dùng với SQL Server không thiếu/khác bản ghi nguồn. 42 đường dẫn ảnh đạt; upload/download/delete ảnh QA trên Storage thật đạt và đã dọn file mới.
- Những phần chưa xác nhận trên môi trường chính: API/Web đang chạy bản cũ; Ollama chưa chạy; Sales thật không khớp mật khẩu demo cấu hình; kiểm tra trực quan Cốc Cốc bị công cụ chặn. Các giới hạn và bản ghi SQL Server chỉ có ở đích được ghi rõ trong báo cáo, không coi là toàn bộ môi trường đã sẵn sàng.

## Thông báo đặt/giao đơn cho Admin và Sales ngày 19/12/2026

- Build API, Web và hai project test đạt 0 lỗi, 0 cảnh báo. xUnit đạt **51 bài**, 2 bài PostgreSQL cục bộ bỏ qua. Bộ Web console đạt **14/14**. `node --test scripts/Test-StaffNotifications.cjs` đạt **8/8**.
- Database LocalDB riêng xác nhận: tạo đơn báo cho cả hai Admin thử, không gửi cho Sales/Customer; phân công báo đúng Sales; cùng người phụ trách không báo trùng; chuyển người phụ trách báo Sales mới; chuyển trạng thái không hợp lệ không lưu việc giao hoặc thông báo. Tạo đơn thiếu tồn không tạo thông báo. Giả lập lỗi INSERT Notifications sau khi lưu đơn xác nhận rollback cả đơn, chi tiết và lịch sử.
- Endpoint thông báo nhân viên chỉ lấy thông báo đặt/giao chưa đọc thuộc người gọi; loại thông báo hồ sơ không liên quan. Đánh dấu đã đọc chỉ áp dụng cho thông báo của mình, ID người khác trả 404.
- Kiểm thử JavaScript: Admin nhận đơn mới, Sales nhận đơn được giao, hàng đợi không lặp và không ghi đè thông báo đang xem, đóng gửi PUT kèm CSRF, Customer không chạy polling, tab ẩn tạm ngừng và kiểm tra khi trở lại, lỗi mạng có thử lại, 401 dừng polling, quay lại bằng back/forward khởi động lại, nội dung được hiển thị bằng textContent.
- Kiểm tra trực quan desktop/mobile chưa thực hiện được: công cụ Computer Use dừng vì chưa hỗ trợ kiểm soát URL cho trình duyệt Cốc Cốc hiện tại. Không tạo đơn hoặc phân công đơn thật trên Supabase để kiểm thử.
- Kiểm tra thủ công sau khi chạy lại API/Web: mở Admin và Customer ở hai hồ sơ trình duyệt tách biệt, khách đặt một đơn → Admin thấy thông báo trong khoảng 10 giây; giao đơn cho Sales rồi mở hồ sơ Sales riêng → Sales thấy thông báo; bấm × và tải lại để kiểm tra đã đọc. Thông báo chỉ có nội dung và nút đóng.

## Mở rộng mirror đơn hàng ngày 19/12/2026

- Build API/test và công cụ đối chiếu đạt 0 lỗi, 0 cảnh báo. xUnit đạt **50/52** khi bật SQL Server LocalDB riêng; 2 bài PostgreSQL cục bộ được bỏ qua vì chưa cấu hình server kiểm thử.
- Kiểm thử SQL Server xác nhận thêm/cập nhật đơn Pending → Completed/Paid, chi tiết xe và giá lúc đặt, lịch sử Unicode và thời điểm, khoản thanh toán, giữ nguyên ID, SQL Server tự sinh RowVersion, chạy lặp lại không thêm trùng. Lỗi ở bảng thanh toán cuối chu kỳ rollback cả sửa tên người dùng, đơn và lịch sử.
- Snapshot chỉ chọn ID/tên các tài khoản được đơn/lịch sử/thanh toán tham chiếu. Kiểm thử chứng minh tài khoản cũ giữ username, email, password hash, security/concurrency stamp và quyền; hồ sơ tham chiếu mới không chép credentials hoặc quyền. Tài khoản riêng ở SQL Server được giữ.
- Đối chiếu thực tế Supabase → SQL Server bằng đúng kết nối mirror local: từ 7 lên **11 đơn**, đủ **11 chi tiết đơn, 33 dòng lịch sử, 5 khoản thanh toán, 5 tên người dùng liên quan**. Đã so sánh mọi giá trị scalar của bốn bảng đơn (trừ RowVersion) và ID/tên với snapshot nguồn. Chu kỳ cập nhật 51 dòng ở đích, không ghi vào Supabase.
- Đơn **11** đã xuất hiện trong SQL Server với **4 dòng lịch sử, 1 khoản thanh toán**, trạng thái nguồn tại thời điểm đối chiếu là **Confirmed / Paid**, chưa có `CompletedAt`. Không tự chuyển trạng thái đơn.
- API đang chạy trước khi thay mã cần được khởi động lại để chu kỳ nền tiếp tục chép cả đơn hàng. Endpoint trạng thái thêm `orders`, `orderHistories`, `payments`; xem [hướng dẫn SSMS](SQL_SERVER_MIRROR.md#xem-đơn-và-lịch-sử-xử-lý-trong-ssms).

## Kết quả bổ sung ngày 19/12/2026: mirror SQL Server và upload Admin

- Build toàn solution đạt 0 lỗi, 0 cảnh báo.
- xUnit đạt **47 bài**, **1 bài bỏ qua** vì chưa cấp `AUTOCAR_LOCAL_POSTGRES_TEST` cho PostgreSQL thử nghiệm riêng. Bài mirror chạy SQL Server thật trong database tạm `autocar_mirror_test_<GUID>`, không ghi vào database ứng dụng trong bộ test.
- Mirror được kiểm tra giữ ID, thêm/sửa Unicode và giá, tồn kho, ẩn/hiện, thay ảnh, lặp lại không trùng, RowVersion riêng, giữ tài khoản, rollback khi lỗi và khóa giữa các worker. Lỗi worker được báo trạng thái và không làm dừng background service.
- Bộ console Web đạt **14/14**, gồm hai bài mới: multipart vẫn giữ đúng file sau MVC đọc form và cập nhật JSON vẫn đi qua gateway. Trước khi sửa, bài multipart thất bại với `IOException`; sau khi sửa đã đạt.
- Kiểm tra vận hành thật: API vẫn kết nối PostgreSQL; SQL Server `AutoCarDB` đã có xe **81** và xe **82**, mã `API-TEST-20261219-01`, thay vì chỉ 80 xe cũ. Xe 82 khớp API về ID, mã, tên, giá, trạng thái hiển thị, tồn kho và số ảnh. Đọc chi tiết qua API làm tăng lượt xem; chu kỳ mirror tiếp theo đã cập nhật lượt xem vào SQL Server. Endpoint trạng thái mirror trả **401** khi chưa xác thực.

Xem [hướng dẫn cấu hình, xem SSMS và giới hạn của mirror](SQL_SERVER_MIRROR.md). Các kết quả cũ bên dưới là nhật ký theo từng thời điểm, không thay thế kết quả bổ sung này.

## Kết quả ngày 16/12/2026

| Nhóm | Kết quả |
| --- | --- |
| Restore, build, dotnet test | Các lệnh chạy thành công. Build có 0 lỗi, 0 cảnh báo. Hai bộ kiểm tra console được chạy riêng. |
| Bộ kiểm tra console | AutoCar.Tests đạt 23/23, AutoCar.Web.Tests đạt 12/12. |
| SQL Server LocalDB | Trên database trắng, startup tạo 15 hãng, 39 dòng xe, 78 phiên bản, 78 ảnh, 7 người dùng, 3 vai trò và 7 liên kết vai trò. Trên database đã có xe và chưa có tài khoản, startup thêm tài khoản và giữ nguyên mã, giá, tồn kho của phiên bản cũ đặt làm mẫu đối chiếu. |
| Identity, JWT và Web | Đăng nhập API và Web bằng cả ba vai trò, kiểm tra quyền truy cập, khôi phục vai trò Sales thiếu và chuyển đổi tài khoản demo cũ giữ ID. Mật khẩu tài khoản thường giữ nguyên. Production từ chối đăng nhập demo, refresh token và bearer token demo. |
| Integration nghiệp vụ | 49/49 trên database thử nghiệm. Bao gồm CRUD, hai đơn tranh một xe, xác nhận và hoàn tồn, thanh toán, doanh thu, lái thử, tư vấn, đánh giá, vòng đời token và phiên Web. |
| Khởi động lại và đồng thời | Số bản ghi demo và tồn kho giữ nguyên sau restart. Lệnh `--database` cũng giữ nguyên các số đếm sau integration. Hai tiến trình khởi tạo cùng database trắng ghi tổng cộng 1 migration, 78 phiên bản, 7 người dùng, 7 liên kết vai trò và 1 thanh toán demo. |

Các bài kiểm thử trên chạy với Windows Authentication của LocalDB, API và Web thật qua HTTP. Dùng [hướng dẫn kiểm thử](../README.md#6-kiểm-thử-trên-database-riêng) để chạy lại. Chưa chạy bằng SQL Authentication hoặc kiểm tra giao diện trực quan trên trình duyệt.

## Nhật ký phiên 30/10/2026

SQL đã kết nối khi chạy qua Visual Studio. Phiên đó mới chạy một phần integration, phát hiện lỗi HTTP 500 khi deadlock và bổ sung xử lý. [Ghi chú kết nối của phiên trước](SQL_CONNECTION_STATUS.md).

Ngày thực hiện: 30/10/2026. Phân biệt kiểm tra mã/schema, HTTP không cần SQL và integration thật.

## Đã chạy

| Nhóm | Lệnh | Kết quả |
|---|---|---|
| Build .NET8 + Razor | `dotnet build AutoCar.sln --no-restore` | 0 errors, 0 warnings ở lần build cuối trước bàn giao |
| Unit/schema executable harness | `dotnet run --project AutoCar.Tests` | 16/16: transition terminal, điều kiện doanh thu, refresh hash, validation, bảng bắt buộc, precision, concurrency, restrict FK, schema SQL, migration compiled, idempotent script có bảng nghiệp vụ |
| JavaScript syntax | `node --check` cho site.js, account.js, admin.js | Đạt |
| HTTP smoke | `powershell -File scripts/Test-Smoke.ps1` | 14/14; chi tiết `SMOKE_RESULTS.json` |
| EF scaffolding | `--scaffold` | Sinh InitialCreate + designer + snapshot; migration được compile trong API |
| SQL script | `--script` | Sinh idempotent `database/scripts/AutoCarDB.sql` từ migration |
| SQL migration live | `--database` | Thất bại trước khi áp dụng: **Failed to generate SSPI context** |
| Browser visual QA | Browser inventory | Không thực hiện được: browser access host unavailable |

`AutoCar.Tests` là console test harness chạy không cần tải test framework từ Internet; không giả định `dotnet test` đã chạy xUnit/MSTest. Script integration gọi HTTP thật, không mock database. Kết quả unit không chứng minh EF transaction SQL đã chạy đúng.

## Checklist yêu cầu và trạng thái

| # | Test case | Kỳ vọng | Trạng thái |
|---|---|---|---|
| 1 | GET cars |200, phân trang từ SQL | Chưa chạy SQL |
| 2 | GET car id |200 đúng ID | Chưa chạy SQL |
| 3 | POST brand/car Admin |201, lưu SQL | Chưa chạy SQL |
| 4 | PUT brand/car |204, GET thấy thay đổi | Chưa chạy SQL |
| 5 | DELETE | hãng trống xóa; hãng có xe vô hiệu; xe xóa hẳn; có đơn/lịch/tư vấn trả 409 | CarDeletionTests đạt trên LocalDB; xóa thực qua API/Supabase đạt 19/12/2026 |
| 6 | ID thiếu |404 | Chưa chạy SQL; route không tồn tại404 đã smoke |
| 7 | Input sai |400 | Đã smoke registration; DTO car đã unit; POST car live chưa chạy |
| 8 | Anonymous gọi protected |401 | Đã smoke orders/dashboard/brands POST |
| 9 | Customer gọi Admin |403 | Có script, chưa chạy SQL |
| 10 | Order quantity > stock |409 | Có script, chưa chạy SQL |
| 11 | Confirm/cancel stock |trừ/hoàn đúng một lần; không âm | Có script, chưa chạy SQL |
| 12 | Dashboard revenue |chỉ Paid+Completed | Điều kiện unit đạt; SQL chưa chạy |
| 13 | Login đúng/sai |200/401 | Có script, chưa chạy SQL |
| 14 | MVC hiển thị xe API |HTML có car-card từ API | Chưa chạy SQL; login/about/contact Razor200 đã smoke |
| 15 | Restart giữ dữ liệu |SQL vẫn có xe/đơn | Chưa chạy; cần quy trình manual dưới đây |

## HTTP smoke 14 mục

Health200; Swagger200; orders401; dashboard401; brand POST anonymous401; register sai400; route thiếu404; MVC login/register/about/compare/contact200; admin anonymous302; gateway POST thiếu antiforgery400. API được chạy với `Database__Initialize=false` để kiểm tra các route không cần SQL. Chế độ này không thay thế DB và không trả catalog giả.

## Integration sau khi sửa kết nối

1. Cấu hình SQL cho database thử nghiệm và chạy API Development để migrate và seed tự động. Xem [tài khoản demo](../README.md#4-tài-khoản-và-dữ-liệu-demo).
2. Chạy cả API/Web; đặt `AUTOCAR_TEST_PASSWORD`, chạy `scripts/Test-Integration.ps1`.
3. Script kiểm CRUD brands/cars, validation,403,404, version stale409, order vượt stock409, xác nhận hai đơn cạnh tranh cùng một stock, hoàn tồn, Paid→Completed, revenue, lái thử, tư vấn, đánh giá sau mua, refresh rotation/logout và Web homepage gọi API. Kết quả được lưu `INTEGRATION_RESULTS.json`; chưa có file kết quả đạt ở phiên này.
4. Script giữ QA records phục vụ đối chiếu, không xóa dữ liệu giao dịch. Chỉ chạy ở Development.

## Race đồng thời thực tế (đã có script, chưa chạy)

`Test-Integration.ps1` tạo riêng xe QA-RACE stock1 và hai Pending orders quantity1, gửi hai `HttpClient.SendAsync` trước khi `Task.WaitAll`. Kỳ vọng một204, một409 (hoặc xung đột deadlock được map409), Stock0, Sold1, chỉ một đơn Confirmed. Script kiểm tồn sau race, hủy đơn Confirmed để hoàn tồn và ẩn xe QA. Chưa chạy do SQL SSPI; không dùng kết quả kiểm tra tuần tự để tuyên bố đã chứng minh race đồng thời. Script cũng kiểm MVC cookie login và gateway gọi auth/me bằng token server.

## Restart persistence (chưa chạy)

Ghi lại ID/Code/OrderId, tắt API/Web, khởi động lại cùng connection string, GET lại và SELECT SSMS. Yêu cầu dữ liệu không mất. Web đăng nhập lại là hành vi dự kiến của vault RAM; không phải mất dữ liệu SQL.

## Visual/responsive (chưa chạy)

Desktop1440, tablet768, mobile390: header/mobile menu, hero, card grid, filter, gallery, modal, form validation, compare table scroll, sidebar admin, status badges, Chart.js empty state, ảnh không vỡ. Kiểm tra keyboard focus/labels/dialog và reduced motion. Hiện CSS breakpoint/alt/aria đã có; chưa thay thế được quan sát trên browser.

## Kiểm thử xóa cứng xe ngày 19/12/2026

- `CarDeletionTests` chạy trên database LocalDB riêng: xóa xe hiện/ẩn cùng tồn kho, liên kết ảnh, yêu thích, đánh giá; giữ xe khác và hãng/dòng; chặn riêng từng trường hợp có đơn, lịch lái thử, tư vấn với 409 và giữ nguyên dữ liệu; ID không tồn tại trả 404. Database kiểm thử đã được dọn.
- Bộ test mặc định: 46 đạt, 4 test cần database riêng được bỏ qua. Test xóa LocalDB ở trên chạy riêng và đạt. Test PostgreSQL cục bộ chưa chạy vì chưa có server kiểm thử riêng.
- API bản mới chạy tạm ở cổng 5181, cùng Supabase với API 5180: 16 kiểm tra đạt. Tạo xe thử ẩn, xác nhận API 5180 đọc được; DELETE bằng Admin trả 204; cả hai API trả 404 cho Admin và không tìm thấy kể cả `IncludeHidden=true`; tạo lại cùng mã thành công, chứng minh bản ghi đã xóa vật lý. DELETE không token trả 401, xóa lại trả 404. Cả hai xe thử đã được xóa, các phiên đăng nhập thử đã đóng; API tạm đã dừng.
- Script `Test-Integration.ps1` đã cập nhật để kỳ vọng 409 cho xe có giao dịch và ẩn bằng PUT. Đã kiểm tra cú pháp; chưa chạy lại toàn bộ luồng đơn hàng/MVC trong đợt này.

## Lỗi đã xử lý trong triển khai

- CLI template cache ngoài workspace: đổi DOTNET_CLI_HOME cục bộ.
- Restore mạng bị chặn: dùng cache NuGet có sẵn; không đổi backend/database.
- Thiếu package Identity EF/JwtBearer net8: Identity EF stores và JWT handler tường minh, vẫn dùng manager/hasher/validator chuẩn.
- Lỗi Razor closing tag/using: đã sửa và build lại.
- Migration ban đầu nằm ngoài project: đã chuyển vào AutoCar.Api/Migrations và thêm test xác minh discovery/script.
- Form stock stale: thêm InventoryVersion và kiểm tra cả hai rowversions.
- Windows EventLog/Data Protection dưới sandbox: console logging, Development ephemeral key repository trong RAM.
- SQL SSPI: đã xác định nhưng chưa thể giải quyết khi không có SQL credential hợp lệ trong phiên agent. Không báo pass integration.
