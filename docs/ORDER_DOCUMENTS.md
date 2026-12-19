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

Hóa đơn dùng mã `HD-{OrderId}`, hợp đồng dùng `HDMX-{OrderId}` với ID tối thiểu sáu chữ số. Giá và số lượng lấy từ đơn hàng, các khoản đã trả lấy từ thanh toán thực tế đã ghi nhận. Thông tin liên hệ khách hàng và tên phiên bản xe lấy từ hồ sơ hiện tại. Đây là biểu mẫu nội bộ / minh họa, chưa phải hệ thống phát hành hóa đơn điện tử hoặc hợp đồng có chữ ký số. Hợp đồng Pending hiển thị bản dự thảo; đơn hủy / từ chối được đánh dấu rõ để tra cứu.

## Cập nhật database

Đã thêm migration `OrderDocumentTerms` cho cả SQL Server và PostgreSQL. Migration chỉ bổ sung ba cột nullable trên `Orders`: `PaymentDueAt`, `DeliveryDueAt`, `WarrantyMonths`; giữ dữ liệu đơn cũ.

- **SQL Server Development:** khởi động lại API với `Database:Initialize=true` theo cấu hình dự án để áp dụng migration. Nếu dùng SQL Server mirror, áp dụng migration cho database mirror trước khi bật lại đồng bộ.
- **Supabase / PostgreSQL:** dừng các API ghi dữ liệu và dùng cấu hình Cloud hiện có, chạy:

```powershell
dotnet run --project AutoCar.Api --no-launch-profile -- --cloud-migrate
```

Sau đó khởi động lại API và Web. Quy trình Cloud đầy đủ nằm trong [SUPABASE_SETUP.md](../SUPABASE_SETUP.md). Nếu cập nhật SQL Server bằng SSMS, dùng `database/scripts/AutoCar.OrderDocumentTerms.sql` trên database đã có schema ban đầu. Với database trống, cài schema bằng `AutoCarDB.sql` trước, rồi chạy script nâng cấp này. Script PostgreSQL đầy đủ đã được cập nhật tại `database/scripts/AutoCar.Supabase.sql`.

## API

- `GET /api/orders/{id}/documents`: dữ liệu dùng chung cho bản in; Admin xem mọi đơn, Sales xem đơn được giao, Customer xem đơn của mình. Đơn ngoài quyền truy cập trả 404.
- `PUT /api/orders/{id}/terms`: chỉ Admin; body gồm `paymentDueAt`, `deliveryDueAt`, `warrantyMonths`, `rowVersion` nhận từ API chứng từ. Trả 409 nếu đơn đã thay đổi hoặc đã đóng.
- Trang in: `/chung-tu/{id}/hoa-don` và `/chung-tu/{id}/hop-dong`; yêu cầu đăng nhập và kiểm tra quyền qua API. Phản hồi trang chứng từ đặt `Cache-Control: no-store`.
