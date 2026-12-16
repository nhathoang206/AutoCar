# Cài đặt AutoCar

Xem [README tiếng Việt](../README.md) để clone hoặc pull, cài .NET và SQL Server, cấu hình file local, chạy đồng thời API và Web, đăng nhập tài khoản demo và chẩn đoán migration.

## Triển khai ngoài Development

Cấu hình kết nối SQL, JWT key và HTTPS qua cấu hình triển khai. Áp dụng migration và cấp quyền Identity theo quy trình triển khai của môi trường. Các thao tác seed demo tự động chỉ chạy trong Development.

AutoCar.Web giữ phiên API trong bộ nhớ phía máy chủ. Khi khởi động lại Web, người dùng cần đăng nhập lại. Ứng dụng hiện thiết kế để chạy trên một node Web. Biểu đồ và một số tài nguyên giao diện dùng CDN, còn ảnh xe đã đóng gói được API phục vụ từ thư mục `wwwroot/catalog`.
