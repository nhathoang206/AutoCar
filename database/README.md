# Database

1. Cấu hình connection string riêng theo [README](../README.md).
2. Khởi động API Development với `Database:Initialize=true` để áp dụng migration và seed. Lệnh `dotnet run --project AutoCar.Tests -- --database` từ thư mục gốc cũng chạy cùng trình khởi tạo Development.
3. Dùng script SQL bên dưới khi cần xử lý schema qua SSMS. Script tạo schema và kiểm tra migration history. Sau đó chạy API Development để thêm dữ liệu demo và tài khoản Identity.

`scripts/AutoCarDB.sql` là script idempotent sinh trực tiếp từ migration. Có thể mở bằng SSMS và chạy bằng tài khoản có quyền tạo database. Không chạy song song migration từ nhiều process; lần đầu khởi tạo chỉ chạy một instance API. Không chạy lại CREATE TABLE thủ công.

Sinh lại SQL khi thêm migration: `dotnet run --project AutoCar.Tests -- --script`.

## Khi gặp lỗi index đã tồn tại

Script EF idempotent nguyên bản dựa vào `__EFMigrationsHistory`, không dựa vào từng bảng/index. Nếu schema đã được tạo thủ công hoặc lần chạy bị gián đoạn trước khi ghi migration history, phần CREATE có thể bị chạy lại.

`AutoCarDB.sql` hiện có thêm các guard cho từng bảng/index (kể cả filtered unique index), kiểm tra schema theo EF model và transaction TRY/CATCH. Mở **bản file mới nhất**, tạo một query connection mới trong SSMS và Execute **toàn bộ file**, không bôi đen riêng phần CREATE INDEX. Không cần DROP database/bảng/index.

Trước COMMIT, script đối chiếu column/type/nullability/identity, PK, index/unique/filter, FK và check constraints. Nếu schema cũ không khớp, script báo tên đối tượng và rollback, bao gồm mọi thay đổi migration history trong lần chạy đó. Không tự chèn bản ghi migration history bằng tay để bỏ qua kiểm tra. Nếu có statistics trùng tên nhưng không phải index, hoặc định nghĩa index khác, cần chẩn đoán riêng thay vì xóa mù quáng.

Kiểm tra sau khi migration/seed:

```sql
USE AutoCarDB;
SELECT * FROM __EFMigrationsHistory;
SELECT COUNT(*) AS Brands FROM Brands;
SELECT COUNT(*) AS Variants FROM CarVariants;
SELECT MIN(Stock) AS MinStock, SUM(Stock) AS Stock, SUM(Sold) AS Sold FROM CarInventories;
SELECT Status, PaymentStatus, COUNT(*) AS Orders, SUM(Total) AS Amount
FROM Orders GROUP BY Status, PaymentStatus;
SELECT SUM(Total) AS Revenue FROM Orders WHERE Status='Completed' AND PaymentStatus='Paid';
```

Để kiểm tra script trên database riêng, tạo một bản sao của file SQL và đổi mọi tham chiếu `AutoCarDB` trong bản sao sang tên thử nghiệm. Dùng cùng tên database trong connection string của API khi kiểm tra seed.
