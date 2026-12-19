# Hóa đơn, hợp đồng mua xe và thời hạn

## Sử dụng

- **Khách hàng:** vào `/tai-khoan#documents`, chọn **Hóa đơn & hợp đồng**. Chỉ hiển thị các đơn của tài khoản đang đăng nhập.
- **Quản trị:** vào `/admin/documents`, chọn **Hóa đơn & hợp đồng** trên thanh bên. Có thể tìm kiếm khách hàng / xe và xem mọi đơn.
- **Sales:** được xem chứng từ của các đơn được phân công.
- Mỗi đơn có **Xem / In hóa đơn** và **Xem / In hợp đồng mua xe**. Trang chứng từ có nút **In / Lưu PDF**; chọn máy in hoặc **Save as PDF** trong hộp thoại của trình duyệt. Bố cục in dùng giấy A4, ẩn thanh thao tác.

Tại mục chứng từ của quản trị, bấm **Cập nhật thời hạn** trên đơn Pending / Confirmed:

1. Nhập **hạn thanh toán**.
2. Nhập **ngày giao xe dự kiến**; không được trước hạn thanh toán.
3. Nhập **thời hạn bảo hành** từ 0 đến 120 tháng. Nhập 0 nếu không có bảo hành.

Ngày tính theo giờ Việt Nam, hết hạn vào cuối ngày đã chọn. Để trống nếu chưa thỏa thuận; hệ thống không tự điền ngày hoặc thời hạn cho đơn cũ. Ngày hết hạn bảo hành tính theo số tháng kể từ `CompletedAt`, tức ngày đơn hoàn tất bàn giao, và xuất hiện trên bản in khi đủ thông tin. Các đơn đã hoàn tất, hủy hoặc từ chối không sửa được thời hạn.

Mỗi lần cập nhật có kiểm tra phiên bản đơn, ghi lịch sử, nhật ký quản trị và thông báo cho khách. Nếu đơn đã bị người khác sửa, tải lại trang trước khi lưu tiếp.

Hóa đơn dùng mã `HD-{OrderId}`, hợp đồng dùng `HDMX-{OrderId}` với ID tối thiểu sáu chữ số. Mỗi đơn có một hóa đơn và một hợp đồng được lưu riêng. Thông tin khách hàng, tên xe, số lượng và đơn giá được lưu tại lúc tạo chứng từ; sửa hồ sơ khách hàng hoặc danh mục xe không làm thay đổi các thông tin này trên chứng từ cũ. Thanh toán, trạng thái và thời hạn được cập nhật cùng giao dịch xử lý đơn. Đây là biểu mẫu nội bộ / minh họa, chưa phải hệ thống phát hành hóa đơn điện tử hoặc hợp đồng có chữ ký số. Hợp đồng Pending hiển thị bản dự thảo; đơn hủy / từ chối được đánh dấu rõ để tra cứu.

## Các bảng riêng trong Supabase và SSMS

| Bảng | Nội dung |
| --- | --- |
| `Invoices` | Mã hóa đơn, `OrderId`, khách hàng, tổng tiền, số đã trả, trạng thái thanh toán |
| `InvoiceItems` | Xe, số lượng, đơn giá đã lưu trên hóa đơn; liên kết bằng `InvoiceId` |
| `PurchaseContracts` | Mã hợp đồng, `OrderId`, khách hàng, giá trị, hạn thanh toán, giao xe, bảo hành |
| `PurchaseContractItems` | Xe, số lượng, đơn giá đã lưu trên hợp đồng; liên kết bằng `PurchaseContractId` |

Supabase dùng schema `autocar`, SQL Server dùng schema `dbo`. Các bảng liên kết với `Orders` bằng khóa ngoại và chỉ có một chứng từ mỗi loại cho một đơn. ID bảng chính giữ bằng ID đơn, ID chi tiết giữ bằng ID dòng đơn gốc để đồng bộ hai database ổn định. Chi tiết đã lưu không tự thay đổi khi sửa danh mục xe. Đơn cũ được bổ sung chứng từ trong migration; chạy lại không tạo trùng. Các cột thời hạn trên `Orders` được giữ để tương thích với danh sách đơn hiện có; bảng `PurchaseContracts` lưu nội dung dùng để xem/in hợp đồng.

```sql
-- Supabase SQL Editor
SELECT * FROM autocar."Invoices" ORDER BY "Id" DESC;
SELECT * FROM autocar."PurchaseContracts" ORDER BY "Id" DESC;
SELECT * FROM autocar."InvoiceItems" ORDER BY "InvoiceId" DESC;
SELECT * FROM autocar."PurchaseContractItems" ORDER BY "PurchaseContractId" DESC;
```

```sql
-- SSMS, database mirror đã cấu hình
SELECT * FROM dbo.Invoices ORDER BY Id DESC;
SELECT * FROM dbo.PurchaseContracts ORDER BY Id DESC;
SELECT * FROM dbo.InvoiceItems ORDER BY InvoiceId DESC;
SELECT * FROM dbo.PurchaseContractItems ORDER BY PurchaseContractId DESC;
```

## Cập nhật database

Migration `OrderDocumentTerms` bổ sung ba cột thời hạn trên `Orders`. Migration `SeparateOrderDocuments` tạo bốn bảng riêng và bổ sung chứng từ cho đơn cũ. Cả hai provider SQL Server / PostgreSQL đều được hỗ trợ; giữ nguyên dữ liệu đơn hàng.

- **SQL Server Development:** khởi động lại API với `Database:Initialize=true` theo cấu hình dự án để áp dụng migration. Nếu dùng SQL Server mirror, áp dụng migration cho database mirror trước khi bật lại đồng bộ.
- **Supabase / PostgreSQL:** dừng các API ghi dữ liệu và dùng cấu hình Cloud hiện có, chạy:

```powershell
$env:Cloud__MaintenanceEnabled = 'true'
dotnet run --project AutoCar.Api --no-launch-profile -- --cloud-migrate
# Nếu có bật SQL Server mirror: cập nhật schema và đồng bộ ngay dữ liệu từ Supabase.
dotnet run --project AutoCar.Api --no-launch-profile -- --cloud-migrate-mirror
Remove-Item Env:Cloud__MaintenanceEnabled
```

Chạy các lệnh bằng môi trường đã có cấu hình kết nối Cloud, sau đó khởi động lại API và Web. Quy trình Cloud đầy đủ nằm trong [SUPABASE_SETUP.md](../SUPABASE_SETUP.md). Nếu cập nhật SQL Server bằng SSMS, dùng `database/scripts/AutoCar.OrderDocumentTerms.sql` rồi `database/scripts/AutoCar.SeparateOrderDocuments.sql` trên database đã có schema ban đầu. Với database trống, cài schema bằng `AutoCarDB.sql` trước. Script PostgreSQL đầy đủ nằm tại `database/scripts/AutoCar.Supabase.sql`.

## API

- `GET /api/orders/{id}/documents`: dữ liệu dùng chung cho bản in; Admin xem mọi đơn, Sales xem đơn được giao, Customer xem đơn của mình. Đơn ngoài quyền truy cập trả 404.
- `GET /api/orders/{id}/invoice`: đọc hóa đơn đã lưu tại `Invoices` / `InvoiceItems`.
- `GET /api/orders/{id}/contract`: đọc hợp đồng đã lưu tại `PurchaseContracts` / `PurchaseContractItems`.
- `PUT /api/orders/{id}/terms`: chỉ Admin; body gồm `paymentDueAt`, `deliveryDueAt`, `warrantyMonths`, `rowVersion` nhận từ API chứng từ. Trả 409 nếu đơn đã thay đổi hoặc đã đóng.
- Trang in: `/chung-tu/{id}/hoa-don` và `/chung-tu/{id}/hop-dong`; yêu cầu đăng nhập và kiểm tra quyền qua API. Phản hồi trang chứng từ đặt `Cache-Control: no-store`.
