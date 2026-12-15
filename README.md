# RepairSystem Backend

Backend ASP.NET Core (.NET 8 + SQL Server) cho hệ thống quản lý sửa chữa thiết bị điện tử (**QLSCTBDT_V3**). Mỗi thành viên có thể tự tạo CSDL `QLSCTBDT_V3` trên máy cá nhân mà không cần chép file DB từ máy khác.

## Cấu trúc dự án

Mở `RepairSystem.sln` trong Visual Studio để xem bốn project. Thư mục con chỉ nhóm mã nguồn; không làm đổi URL API, namespace hay kết nối CSDL.

```text
Project1_backend/
├─ RepairSystem/                 API, Program.cs, Infrastructure (DatabaseSchemaValidator.cs)
│  └─ Controllers/
│     ├─ Auth/                   đăng nhập, tài khoản, xác định nhân viên V3
│     ├─ Billing/                báo giá, hóa đơn, thanh toán, bàn giao, chứng từ đối soát
│     ├─ Catalog/                dịch vụ, linh kiện, loại/mẫu linh kiện, nhà cung cấp
│     ├─ Customer/               cổng khách hàng, hồ sơ khách, mã liên kết, lịch hẹn
│     ├─ Inventory/              kho, nhập kho, xuất/trả vật tư, kiểm kê, cách ly/thanh lý
│     ├─ Operations/             quy tắc vận hành và cấu hình kiểm soát
│     ├─ Repair/                 tiếp nhận, ảnh, KTV nhận máy/kiểm tra, công việc sửa chữa
│     ├─ Staff/                  nhân sự và quản lý lương (LuongController)
│     └─ Warranty/               bảo hành khách (duyệt lặp, phân tích chi phí) và bảo hành NCC
├─ RepairSystem.Service/         DTO, interface, service, helper
├─ RepairSystem.Model/           entity và AppDbContext (tương thích cũ)
│  └─ ScaffoldV3/                entity, ApiEntities.cs, RepairDbContext & ApiExtensions cho V3
├─ RepairSystem.Data/            repository và unit of work
├─ database/                     script tạo mới, dữ liệu mẫu và các migration SQL V3
├─ docs/                         tài liệu cài đặt, API, quy trình nghiệp vụ, lương và QA
├─ data/                         SQL tham khảo cũ
└─ archive/                      mã mẫu cũ (legacy-auth, WeatherForecast), không được build
```

**Quy ước mã nguồn:**
- Controller mới đặt theo đúng thư mục nghiệp vụ, dùng route tường minh `[Route("api/v3/...")]` và không thêm hậu tố `V3` vào tên lớp.
- Tên bảng nghiệp vụ trong CSDL đã bỏ hậu tố `_v3` (từ `V3_20261111_TABLE_RENAME`); tên CSDL vẫn giữ là `QLSCTBDT_V3`.
- Backend sử dụng cả `AppDbContext` (luồng tương thích) và `RepairDbContext` (tính năng V3) cùng trỏ vào `QLSCTBDT_V3`. Chỉ scaffold lại `ScaffoldV3` khi schema thay đổi và nhớ đối chiếu tránh trùng khai báo trong `ApiEntities.cs` / `RepairDbContext.ApiExtensions.cs` (xem [`../database_v3/HUONG_DAN.md`](../database_v3/HUONG_DAN.md)).
- `DatabaseSchemaValidator.cs` tự kiểm tra toàn bộ migration bắt buộc khi khởi động; nếu thiếu sẽ dừng sớm kèm thông báo rõ ràng thay vì để lỗi SQL 500 lúc gọi API.

## Chạy nhanh lần đầu trên Windows

1. Cài **.NET SDK 8**, **SQL Server** và **SSMS**.
2. Tạo và nâng cấp đầy đủ CSDL `QLSCTBDT_V3` theo [docs/SETUP_AND_MIGRATIONS.md](docs/SETUP_AND_MIGRATIONS.md).
3. Mặc định `appsettings.Development.json` dùng `Server=.`. Nếu máy dùng SQL Server Express, đặt biến môi trường trong **cùng cửa sổ PowerShell** (không commit chuỗi kết nối cá nhân lên Git):
   ```powershell
   $env:ConnectionStrings__DefaultConnection = 'Server=.\SQLEXPRESS;Database=QLSCTBDT_V3;Trusted_Connection=True;TrustServerCertificate=True'
   ```
4. Build và khởi chạy API:
   ```powershell
   dotnet restore RepairSystem.sln
   dotnet build RepairSystem.sln --no-restore -m:1
   dotnet run --project RepairSystem/RepairSystem.csproj --launch-profile http
   ```
5. Mở `http://localhost:5107/swagger`. Ở môi trường Development, nếu CSDL chưa có admin, hệ thống tự seed tài khoản `admin` / `Admin@123`. Frontend (Vite) mặc định chuyển tiếp `/api` về cổng `5107`.

> **Cấu hình ngoài Development:** ASP.NET Core đọc `appsettings.json`, `appsettings.Development.json` và biến môi trường; **không tự đọc `.env`** (file `.env.example` chỉ là mẫu). Khi triển khai thật, phải đặt riêng `ConnectionStrings__DefaultConnection`, `JwtSettings__SecretKey` (ít nhất 32 byte), `BootstrapAdmin__Password` (ít nhất 12 ký tự) và không đưa bí mật vào Git.

## Bản đồ tài liệu (`docs/`)

| Tài liệu | Nội dung |
|---|---|
| [docs/SETUP_AND_MIGRATIONS.md](docs/SETUP_AND_MIGRATIONS.md) | Hướng dẫn cài đặt từ đầu, thứ tự đủ 6 mốc migration (tới `V3_20261207_PAYROLL`), đổi tên bảng bỏ `_v3`, nạp dữ liệu mẫu và xử lý lỗi thường gặp. |
| [docs/API_AND_WORKFLOWS.md](docs/API_AND_WORKFLOWS.md) | Tổng hợp toàn bộ endpoint API và quy trình nghiệp vụ V3: khách hàng/lịch hẹn, tiếp nhận/ảnh, KTV & công việc, kho/serial/kiểm kê/cách ly, bảo hành và chứng từ/đối soát. |
| [docs/PAYROLL_MODULE.md](docs/PAYROLL_MODULE.md) | Chi tiết thiết kế CSDL, công thức lương/BHXH/Thuế TNCN, chống chi trùng công KTV và 13 endpoint `/api/v3/luong` (`V3_20261207_PAYROLL`). |
| [docs/QA_TEST_MATRIX.md](docs/QA_TEST_MATRIX.md) | Hướng dẫn chuẩn bị kiểm thử, ma trận ca kiểm thử A–F trên giao diện/API và checklist 7 tình huống nghiệm thu trên CSDL triển khai. |
