# Hướng dẫn Cài đặt, Migration & Đồng bộ CSDL V3 (`QLSCTBDT_V3`)

Tài liệu này gom đầy đủ hướng dẫn cài đặt môi trường Windows, tạo mới hoặc nâng cấp CSDL `QLSCTBDT_V3`, đồng bộ tên bảng bỏ hậu tố `_v3`, nạp dữ liệu mẫu và xử lý lỗi thường gặp cho `Project1_backend`.

---

## 1. Chuẩn bị môi trường

- **SQL Server & SSMS:** Ghi lại đúng tên instance (ví dụ `.`, `.\SQLEXPRESS` hoặc `(localdb)\MSSQLLocalDB`). Tài khoản Windows cần quyền tạo CSDL.
- **.NET SDK 8 & ASP.NET Core Runtime 8:** Kiểm tra bằng `dotnet --list-sdks` và `dotnet --list-runtimes` (cần có `Microsoft.NETCore.App 8.x` và `Microsoft.AspNetCore.App 8.x`).
- **Node.js (nếu chạy kèm Frontend):** `20.19+` hoặc `22.12+` (tương thích Vite 8).
- Đảm bảo bản clone `Project1_backend` có đầy đủ `RepairSystem.Model/ScaffoldV3/` và thư mục `database/`.

---

## 2. Thứ tự đầy đủ 6 mốc Migration (`dbo.v3_schema_migration`)

Tất cả script migration đều kiểm tra phiên bản trong `dbo.v3_schema_migration`, chạy trong transaction và tự dừng an toàn nếu đã áp dụng. **Luôn dừng backend và sao lưu CSDL (`.bak`) trước khi chạy migration trên DB đang có dữ liệu.**

| Thứ tự | Version trong `dbo.v3_schema_migration` | File SQL | Mục đích |
|---|---|---|---|
| 1 | `V3_20261106_API` | [`../../database_v3/BO_SUNG_API_20261106.sql`](../../database_v3/BO_SUNG_API_20261106.sql) | Mã liên kết khách, lịch hẹn, ảnh phiếu, xử lý kho bảo hành NCC *(đã có sẵn trong `TAO_MOI_QLSCTBDT_V3.sql`)* |
| 2 | `V3_20261107_KTV` | [`../../database_v3/BO_SUNG_QUY_TRINH_KTV_20261107.sql`](../../database_v3/BO_SUNG_QUY_TRINH_KTV_20261107.sql) | KTV nhận máy, ghi kết quả kiểm tra *(đã có sẵn trong `TAO_MOI_QLSCTBDT_V3.sql`)* |
| 3 | `V3_20261108_RULES` | [`../database/BO_SUNG_QUY_TAC_KIEM_KE_20261108.sql`](../database/BO_SUNG_QUY_TAC_KIEM_KE_20261108.sql) | Quy tắc vận hành, xác nhận tiếp nhận, duyệt bảo hành lặp, kiểm kê, cách ly |
| 4 | `V3_20261108_WORKFLOW` | [`../database/BO_SUNG_CONG_VIEC_THANH_LY_TAI_CHINH_20261108.sql`](../database/BO_SUNG_CONG_VIEC_THANH_LY_TAI_CHINH_20261108.sql) | Công việc sửa chữa, phân tích bảo hành, hồ sơ thanh lý, chứng từ tài chính |
| 5 | `V3_20261111_TABLE_RENAME` | [`../database/DOI_TEN_BANG_BO_V3_20261111.sql`](../database/DOI_TEN_BANG_BO_V3_20261111.sql) | Đổi tên tối đa 23 bảng bỏ hậu tố `_v3` tại chỗ, cập nhật procedure/view/trigger *(chỉ cần cho CSDL cũ còn bảng `*_v3`)* |
| 6 | `V3_20261207_PAYROLL` | [`../database/BO_SUNG_QUAN_LY_LUONG_20261207.sql`](../database/BO_SUNG_QUAN_LY_LUONG_20261207.sql) | Module Quản lý lương (`cau_hinh_luong_nhan_vien`, `ky_luong`, `phieu_luong`, `cong_viec_sua_chua.phieu_luong_id`) |

*(Bổ sung xử lý dữ liệu cũ nếu có: với CSDL đã phát sinh hồ sơ bảo hành lặp bị từ chối trước ngày 29/11/2026, sao lưu rồi chạy thêm [`../database/SUA_BAO_HANH_LAP_TU_CHOI_20261129.sql`](../database/SUA_BAO_HANH_LAP_TU_CHOI_20261129.sql). Script này chỉ khép dữ liệu cũ, không đổi lược đồ.)*

---

## 3. Nhánh A — Cài mới hoàn toàn (`QLSCTBDT_V3` chưa tồn tại)

1. Mở SSMS, kết nối SQL Server bằng **Windows Authentication**.
2. Mở và Execute toàn bộ [`../database/TAO_MOI_QLSCTBDT_V3.sql`](../database/TAO_MOI_QLSCTBDT_V3.sql).
   - Script tự tạo `QLSCTBDT_V3` kèm sẵn 3 loại linh kiện mẫu (RAM, quạt laptop, màn hình), đã bao gồm mốc `V3_20261106_API`, `V3_20261107_KTV` và dùng tên bảng không hậu tố `_v3`.
   - Script **tự dừng nếu `QLSCTBDT_V3` đã tồn tại** để bảo vệ dữ liệu. Không chạy `NANG_CAP_QLSCTBDT_V3.sql` sau file này.
3. Mở cửa sổ query mới, **chọn đúng database `QLSCTBDT_V3`** (xác nhận `SELECT DB_NAME();` trả về `QLSCTBDT_V3`) rồi Execute lần lượt 3 file còn lại:
   1. `database/BO_SUNG_QUY_TAC_KIEM_KE_20261108.sql`
   2. `database/BO_SUNG_CONG_VIEC_THANH_LY_TAI_CHINH_20261108.sql`
   3. `database/BO_SUNG_QUAN_LY_LUONG_20261207.sql`
   *(Hoặc chạy nhanh bằng `sqlcmd`, đổi `.` thành `.\SQLEXPRESS` nếu dùng Express:)*
   ```powershell
   sqlcmd -S "." -d QLSCTBDT_V3 -E -C -b -f 65001 -i "database\BO_SUNG_QUY_TAC_KIEM_KE_20261108.sql"
   sqlcmd -S "." -d QLSCTBDT_V3 -E -C -b -f 65001 -i "database\BO_SUNG_CONG_VIEC_THANH_LY_TAI_CHINH_20261108.sql"
   sqlcmd -S "." -d QLSCTBDT_V3 -E -C -b -f 65001 -i "database\BO_SUNG_QUAN_LY_LUONG_20261207.sql"
   ```

---

## 4. Nhánh B — Nâng cấp & Đổi tên bảng cho CSDL `QLSCTBDT_V3` đã có sẵn

1. **Dừng backend và sao lưu CSDL** trong SSMS (**Tasks → Back Up...**), xác minh file `.bak` tồn tại. Không chạy lại `TAO_MOI_QLSCTBDT_V3.sql` hay `CAI_DAT_QLSCTBDT_V3_MOT_FILE.sql` lên CSDL đang có dữ liệu.
2. Kiểm tra trạng thái migration và các bảng còn hậu tố `_v3`:
   ```sql
   USE [QLSCTBDT_V3];
   SELECT DB_NAME() AS ten_csdl;
   SELECT version, applied_at FROM dbo.v3_schema_migration ORDER BY applied_at;
   SELECT name AS bang_con_hau_to_v3
   FROM sys.tables
   WHERE schema_id = SCHEMA_ID(N'dbo') AND name LIKE N'%[_]v3'
   ORDER BY name;
   ```
3. Chạy các migration **còn thiếu** từ mốc 1 đến mốc 4 theo bảng ở Mục 2 (lưu ý hai script ngày 08/11 không tự `USE QLSCTBDT_V3`, cần chọn đúng DB trước khi Execute).
4. **Nếu còn bảng mang hậu tố `_v3`** (tối đa 23 bảng):
   - Ghi lại số dòng đối chiếu trước khi đổi tên (ví dụ `lich_hen_v3`, `chi_tiet_hoa_don_v3`, `yeu_cau_linh_kien_v3`).
   - Chạy toàn bộ `database/DOI_TEN_BANG_BO_V3_20261111.sql`:
     ```powershell
     sqlcmd -S "." -E -C -b -f 65001 -d "QLSCTBDT_V3" -i "database\DOI_TEN_BANG_BO_V3_20261111.sql"
     ```
   - Thông báo thành công: `Renamed V3 tables and updated dependent modules.` (nếu đã chạy rồi sẽ báo `Table rename migration has already been applied.`).
   - Nếu gặp mã lỗi `51703` (trùng tên cũ/mới), `51704` (thiếu bảng bắt buộc), `51706` (module SQL khác tham chiếu tên cũ) hoặc `51709` (dấu migration không khớp bảng) → dừng lại đối chiếu schema, không tự chạy lại script tạo CSDL.
5. Cuối cùng, chạy mốc 6 (`database/BO_SUNG_QUAN_LY_LUONG_20261207.sql`).

### Truy vấn kiểm tra sau khi hoàn tất Nhánh A hoặc B

```sql
USE [QLSCTBDT_V3];
SELECT version, applied_at FROM dbo.v3_schema_migration ORDER BY applied_at;

SELECT COUNT(*) AS so_bang_con_hau_to_v3
FROM sys.tables
WHERE schema_id = SCHEMA_ID(N'dbo') AND name LIKE N'%[_]v3';

SELECT OBJECT_ID(N'dbo.kiem_ke_kho', N'U') AS bang_kiem_ke,
       OBJECT_ID(N'dbo.cong_viec_sua_chua', N'U') AS bang_cong_viec,
       OBJECT_ID(N'dbo.hoa_don_dien_tu', N'U') AS bang_chung_tu,
       OBJECT_ID(N'dbo.phieu_luong', N'U') AS bang_phieu_luong;
```

Kỳ vọng: `so_bang_con_hau_to_v3 = 0`, cả 4 `OBJECT_ID` khác `NULL`, và có đầy đủ các version migration tương ứng.

---

## 5. Nạp dữ liệu mẫu & Tài khoản phát triển

- **Admin tự khởi tạo (Development):** Khi chạy profile `http`, nếu `QLSCTBDT_V3` chưa có admin, backend tự tạo `admin` / `Admin@123` (hash BCrypt). Nếu đã có admin từ trước, lần chạy sau không ghi đè mật khẩu.
- **Dữ liệu mẫu cho môi trường phát triển:** Sau khi đủ migration, chạy [`../database/DU_LIEU_MAU_V3.sql`](../database/DU_LIEU_MAU_V3.sql) trên `QLSCTBDT_V3` (chạy lại an toàn, không tạo trùng).
  - Nếu CSDL từng nạp bộ cũ có tiền tố `[DEMO]`, sao lưu rồi chạy [`../database/CHUAN_HOA_DU_LIEU_V3_20261114.sql`](../database/CHUAN_HOA_DU_LIEU_V3_20261114.sql) thay vì nạp mới lần hai.

| Tài khoản thử nghiệm | Vai trò | Mật khẩu (Development) |
|---|---|---|
| `admin` | Quản trị viên (tự seed khi chạy API) | `Admin@123` |
| `nguyenthimai` | Lễ tân | `Demo@123456` |
| `tranvanbinh` | Thủ kho | `Demo@123456` |
| `phamquocan` | Kỹ thuật viên | `Demo@123456` |
| `nguyenminhanh` | Khách hàng | `Demo@123456` |

Bộ dữ liệu mẫu gồm 2 khách, 5 thiết bị, 5 phiếu sửa ở các trạng thái A (mới tiếp nhận), B (chờ duyệt báo giá), C (đang sửa, có yêu cầu vật tư chờ duyệt), D (hoàn thành, hóa đơn 150.000đ đã thu 50.000đ), E (đã bàn giao, có bảo hành). Dựa vào **mã phiếu và tên khách do script in ra**, không đoán ID cố định.

---

## 6. Cấu hình kết nối, Build & Bảo mật triển khai

- Mặc định `RepairSystem/appsettings.Development.json`:
  `Server=.;Database=QLSCTBDT_V3;Trusted_Connection=True;TrustServerCertificate=True`
- Khi dùng SQL Server Express hoặc instance khác, ưu tiên ghi đè bằng biến môi trường trong PowerShell thay vì sửa file tracked trên Git:
  ```powershell
  $env:ConnectionStrings__DefaultConnection = 'Server=.\SQLEXPRESS;Database=QLSCTBDT_V3;Trusted_Connection=True;TrustServerCertificate=True'
  dotnet restore RepairSystem.sln
  dotnet build RepairSystem.sln --no-restore -m:1
  dotnet run --project RepairSystem/RepairSystem.csproj --launch-profile http
  ```
- **Không cần chạy `dotnet ef database update` hoặc scaffold lại** khi chỉ cài đặt theo repo hiện có.
- **Lưu trữ file ngoài CSDL:** Ảnh tiếp nhận lưu tại `RepairSystem/App_Data/repair-photos` và tài liệu thanh lý lưu tại `RepairSystem/App_Data/thanh-ly`. File `.bak` của SQL Server không chứa các file này — khi chuyển máy/sao lưu phải sao lưu kèm hai thư mục `App_Data`.
- **Nhiều máy cùng trỏ một CSDL:** Dữ liệu mật khẩu thiết bị mã hóa bằng ASP.NET Core Data Protection cần dùng chung key ring lưu an toàn ngoài Git.
- Không commit `.vs`, `*.csproj.user`, `.env`, `.bak` hay khóa bí mật lên Git.

---

## 7. Lỗi thường gặp

| Hiện tượng | Cách kiểm tra |
|---|---|
| `Cannot open database QLSCTBDT_V3` | Kiểm tra tên SQL Server instance trong SSMS khớp `ConnectionStrings__DefaultConnection` chưa; SQL Server service đã chạy chưa. |
| `Login failed for user ...` | Backend dùng Windows Authentication; tài khoản Windows đang chạy API cần có quyền truy cập `QLSCTBDT_V3`. |
| API dừng lúc khởi động báo thiếu migration (`V3_20261108_*`, `V3_20261207_PAYROLL`...) | Kiểm tra `dbo.v3_schema_migration`, dừng API, chọn đúng `QLSCTBDT_V3` và chạy đúng script còn thiếu theo bảng Mục 2. |
| SQL báo CSDL `QLSCTBDT_V3` đã tồn tại | Script `TAO_MOI_QLSCTBDT_V3.sql` cố ý dừng để bảo vệ dữ liệu; không chạy lại lên DB đã có. |
| `admin / Admin@123` không đăng nhập được | Kiểm tra profile `http` (`ASPNETCORE_ENVIRONMENT=Development`) và xem CSDL có admin cũ sẵn hay không (seed không ghi đè mật khẩu đã có). |
| EF scaffold lỗi khóa ngoại `thong_so_linh_kien` | Chỉ xảy ra ở bản V3 rất cũ; `database/TAO_MOI_QLSCTBDT_V3.sql` hiện tại đã sửa sẵn. |
| `dotnet restore` báo `NU1301` với `api.nuget.org` | Kiểm tra kết nối Internet/proxy để tải gói NuGet lần đầu. |
| Mở Frontend `/login` nhưng `/api` lỗi proxy | Đảm bảo backend đang lắng nghe tại `http://localhost:5107` và khớp cấu hình proxy trong `RepairFrontend/vite.config.js`. |
