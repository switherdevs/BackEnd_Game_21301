# Cửa hàng vật phẩm game GAM106

API ASP.NET Core 10, MySQL và EF Core Migrations. Tên bảng/cột nghiệp vụ khớp sơ đồ đề; cột `TokenVersion` là cột bổ sung duy nhất để thu hồi JWT.

## Yêu cầu

- .NET SDK 10
- MySQL đang chạy trên `localhost:3306`; mẫu kết nối development dùng `root` không mật khẩu trong `appsettings.json`. Nếu MySQL yêu cầu mật khẩu, chỉnh chuỗi kết nối mẫu với credential development cục bộ (không commit mật khẩu thật).
- CSDL `gam106_shop` phải được tài khoản MySQL tạo/quyền tạo tự động khi kết nối. Ứng dụng tự chạy migration và seed lúc khởi động.

## Chạy

```powershell
dotnet restore
dotnet run --launch-profile http
```

Swagger: <http://localhost:5280/swagger>. HTTPS: `dotnet run --launch-profile https` dùng `https://localhost:7280` và HTTP `http://localhost:5280`; cần dev certificate ASP.NET Core được tin cậy.

## Tài khoản seed

Mật khẩu các tài khoản seed: `Abc@123`. Quản trị: `admin`; người chơi: `player1` đến `player5`. Đổi mật khẩu development-only `Jwt:Key` trước khi triển khai thật. Không dùng khóa mẫu hoặc thông tin kết nối mẫu trong production.

## API

- `POST /api/auth/register`, `POST /api/auth/login`, `GET /api/auth/me`, `POST /api/auth/change-password`, `POST /api/auth/logout`
- `GET /api/shop/items`, `POST /api/shop/buy`
- `GET /api/inventory`, `POST /api/inventory/sell`, `GET /api/purchases`
- `GET/POST /api/admin/items`, `PUT/DELETE /api/admin/items/{id}`
- `GET /api/admin/players`, `PATCH /api/admin/players/{id}/lock`

Đăng nhập phát JWT trong cookie `HttpOnly` tên `gam106_auth`; body chỉ chứa DTO tài khoản. Cookie bị xóa khi đăng xuất/đổi mật khẩu, token cũ đồng thời bị vô hiệu hóa qua `TokenVersion`. Tất cả lỗi API có dạng `{"message":"..."}` bằng tiếng Việt.

## Kiểm thử thủ công

Trong Swagger, đăng nhập `player1` / `Abc@123`; trình duyệt giữ cookie `gam106_auth` tự động. Kiểm tra DevTools → Application → Cookies để xác nhận `HttpOnly`, `SameSite=Lax`, `Path=/`. Player gọi `/api/shop/items`, `/api/inventory`, `/api/purchases`, mua rồi bán một vật phẩm; thử mua vượt tồn kho hoặc vượt số vàng để nhận lỗi JSON tiếng Việt và xác nhận số dư/tồn kho không đổi. Player gọi `/api/admin/items` phải nhận 403; admin gọi được endpoint admin nhưng không endpoint player.

Đăng nhập lại và gọi `/api/auth/logout`, sau đó gọi `/api/auth/me`: nhận 401. Đăng nhập lại, đổi mật khẩu đúng mật khẩu hiện tại, rồi gọi `/api/auth/me`: nhận 401; đăng nhập bằng mật khẩu mới thành công. Admin khóa `player2`; cookie đang đăng nhập `player2` phải nhận 401 ngay ở request tiếp theo. Thử dữ liệu sai/thiếu để kiểm tra 400 `{"message":"Dữ liệu gửi lên không hợp lệ"}`.
