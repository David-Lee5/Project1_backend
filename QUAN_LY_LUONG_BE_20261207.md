# Hướng dẫn & Lưu ý Backend — Module Quản lý lương nhân viên (`V3_20261207_PAYROLL`)

Tài liệu này tổng hợp toàn bộ thiết kế CSDL, API, công thức tính lương, ràng buộc nghiệp vụ và các lưu ý vận hành dành cho Backend (`RepairSystem`).

---

## 1. Cập nhật Cơ sở dữ liệu (Bắt buộc trước khi chạy Backend)

### Thứ tự chạy Migration
Chạy file **`database/BO_SUNG_QUAN_LY_LUONG_20261207.sql`** trên đúng CSDL V3 (`QLSCTBDT_V3`) **sau** khi đã áp dụng:
1. `V3_20261106_API`
2. `V3_20261107_KTV`
3. `V3_20261108_RULES`
4. `V3_20261108_WORKFLOW` (`database/BO_SUNG_CONG_VIEC_THANH_LY_TAI_CHINH_20261108.sql`)
5. Đổi tên bảng không hậu tố `_v3` (`database/DOI_TEN_BANG_BO_V3_20261111.sql`)

### Lưu ý quan trọng khi chạy SQL & khởi động Backend
- **Không chạy lại nhiều lần:** Script tự kiểm tra `dbo.v3_schema_migration` với version `'V3_20261207_PAYROLL'`. Nếu đã chạy sẽ in thông báo và `RETURN` an toàn.
- **Kiểm tra lúc khởi động (`DatabaseSchemaValidator.cs`):** Backend kiểm tra sự tồn tại của migration `V3_20261207_PAYROLL` cùng 3 bảng mới (`cau_hinh_luong_nhan_vien`, `ky_luong`, `phieu_luong`) và cột `cong_viec_sua_chua.phieu_luong_id`. Nếu máy đồng đội chưa chạy script SQL này, backend sẽ chặn khởi động và báo lỗi rõ ràng.
- **Chuỗi kết nối SQL Server (`appsettings.Development.json`):**
  - Mặc định repo cấu hình `Server=.;Database=QLSCTBDT_V3;...`
  - Nếu máy dùng **SQL Server Express**, cần đổi local thành `Server=.\SQLEXPRESS;...` (lưu ý **không commit** thay đổi máy cá nhân này lên Git).
  - Lệnh chạy nhanh bằng `sqlcmd`:
    ```powershell
    sqlcmd -S ".\SQLEXPRESS" -d QLSCTBDT_V3 -E -b -i "database\BO_SUNG_QUAN_LY_LUONG_20261207.sql"
    ```

---

## 2. Cấu trúc Database mới

### 2.1. `dbo.cau_hinh_luong_nhan_vien`
- Khóa chính `nhan_vien_id` (1-1 với `dbo.nhan_vien.id`).
- Các cột chính:
  - `luong_co_ban`, `phu_cap_chuc_vu`, `phu_cap_khac` (`decimal(14,2) >= 0`).
  - `ngay_cong_chuan` (`decimal(5,2)`, mặc định `26`, thuộc `(0, 31]`).
  - `co_dong_bao_hiem` (`bit`), `muc_luong_dong_bh` (`decimal(14,2)` — nếu bật BHXH mà truyền `<= 0` thì hệ thống tự lấy bằng `luong_co_ban`).
  - `tu_tinh_thue_tncn` (`bit`), `so_nguoi_phu_thuoc` (`int >= 0`).
  - `so_tai_khoan`, `ten_ngan_hang`, `ghi_chu`, `nguoi_cap_nhat_id`, `cap_nhat_luc` (UTC).

### 2.2. `dbo.ky_luong`
- Kỳ lương theo tháng/năm (`UNIQUE (thang, nam)`).
- Trạng thái vòng đời: `NHAP` $\rightarrow$ `DA_DUYET` $\rightarrow$ `DA_CHI_TRA`.
- `tong_quy_luong` (`decimal(16,2)`): Tổng thực lĩnh của toàn bộ phiếu lương trong kỳ.

### 2.3. `dbo.phieu_luong`
- Khóa duy nhất `UNIQUE (ky_luong_id, nhan_vien_id)` — xóa kỳ lương `NHAP` sẽ cascade xóa `phieu_luong`.
- Lưu **snapshot** tại thời điểm lập/tính lại (`chuc_vu_snapshot`, `ngay_cong_chuan`, `luong_co_ban`, `phu_cap_chuc_vu`, `phu_cap_khac`) để nếu sau này tăng lương cho nhân viên thì các bảng lương cũ đã chốt **không bị sai lệch lịch sử**.
- Trạng thái chi trả từng phiếu: `CHUA_CHI` / `DA_CHI`, kèm `phuong_thuc_chi_tra` (`TIEN_MAT` / `CHUYEN_KHOAN`), `ma_tham_chieu_chi_tra`, `chi_tra_luc`, `chi_tra_boi_id`.

### 2.4. Liên kết `dbo.cong_viec_sua_chua.phieu_luong_id`
- Nullable FK trỏ về `dbo.phieu_luong(id)`.
- Dùng để đánh dấu các đầu việc KTV đã được gom vào phiếu lương tháng.

---

## 3. Công thức tính lương & Quy tắc nghiệp vụ

### 3.1. Công thức trong `LuongController.RecalculatePayslip`
1. **Lương theo ngày công** (làm tròn đến đồng `MidpointRounding.AwayFromZero`):
   $$\text{Lương theo ngày công} = \text{round}\left(\text{Lương cơ bản} \times \frac{\text{Ngày công thực tế}}{\text{Ngày công chuẩn}}\right)$$
2. **Tổng thu nhập**:
   $$\text{Tổng thu nhập} = \text{Lương theo ngày công} + \text{Phụ cấp chức vụ} + \text{Phụ cấp khác} + \text{Tiền công sửa chữa KTV} + \text{Thưởng}$$
3. **Khấu trừ BHXH/BHYT/BHTN** *(nếu `co_dong_bao_hiem = true` và không bị ghi đè tay)*:
   - Tỷ lệ người lao động đóng: **10.5%** (`8%` BHXH + `1.5%` BHYT + `1%` BHTN) nhân với `muc_luong_dong_bh` (hoặc `luong_co_ban` nếu `muc_luong_dong_bh == 0`).
4. **Thuế TNCN lũy tiến** *(nếu `tu_tinh_thue_tncn = true` và không bị ghi đè tay)*:
   - $\text{Thu nhập tính thuế} = \text{Tổng thu nhập} - \text{Bảo hiểm} - 11.000.000 - (\text{Số người phụ thuộc} \times 4.400.000)$.
   - Áp dụng 7 bậc lũy tiến chuẩn Việt Nam (5% đến 35%). Nếu $\le 0$ thì thuế = `0`.
5. **Thực lĩnh**:
   $$\text{Thực lĩnh} = \text{Tổng thu nhập} - \text{Bảo hiểm} - \text{Thuế TNCN} - \text{Phạt/Khấu trừ khác} - \text{Tạm ứng}$$

> **Lưu ý về thực lĩnh âm:** Hiện tại API cho phép `thuc_linh` tính toán tự nhiên (nếu `tam_ung` hoặc `phat_khau_tru` lớn hơn thu nhập) để phản ánh đúng số dư công nợ lương, cần lưu ý kiểm tra trước khi duyệt chi.

### 3.2. Cơ chế liên kết tiền công KTV & Chống chi trả trùng
- **Điều kiện gom công KTV khi tạo kỳ lương (`POST /api/v3/luong/ky-luong`) hoặc tính lại (`POST /tinh-lai`):**
  - `trang_thai == "HOAN_THANH"`
  - `cong_duyet != null`
  - `chi_tra_luc == null` (chưa chi trả lẻ ở Đối soát tài chính)
  - `phieu_luong_id == null` (chưa gắn vào kỳ lương khác)
  - Thời điểm `(cong_duyet_luc ?? hoan_thanh_luc ?? tao_luc) < ngày mùng 1 tháng kế tiếp (UTC)` — tức gom các việc đã duyệt đến hết tháng kỳ lương (bao gồm cả việc tồn tháng trước chưa trả).
- **Chống chi trùng 2 chiều:**
  1. Ở [CongViecSuaChuaController.cs](RepairSystem/Controllers/Repair/CongViecSuaChuaController.cs): Endpoint `POST /api/v3/cong-viec-sua-chua/{id}/chi-tra` sẽ trả về `409 Conflict` nếu `row.PhieuLuongId != null` (đã gom vào phiếu lương tháng).
  2. Ở `LuongController`: Khi **Chi trả** phiếu lương (lẻ hoặc cả kỳ), mọi `cong_viec_sua_chua` có `phieu_luong_id == phieu.Id && chi_tra_luc == null` sẽ tự động được gán `chi_tra_luc`, `chi_tra_boi_id`, `phuong_thuc_chi_tra`, và `ma_tham_chieu_chi_tra = "LUONG-{YYYYMM}-{maRef}"`.
  3. Nếu cần tách công việc ra khỏi bảng lương nháp (ví dụ muốn chi lẻ trước), Admin chỉ cần xóa nháp (`DELETE /ky-luong/{id}`) — hệ thống sẽ tự reset `phieu_luong_id = null` cho các công việc liên quan; hoặc nếu đã chi lẻ xong, bấm **Tính lại** (`POST /tinh-lai`) thì việc đã chi lẻ sẽ tự động được gỡ khỏi phiếu lương nháp.

### 3.3. Quy tắc chuyển trạng thái & Khóa dữ liệu
- **Nhân viên đã xóa mềm (`deleted_at != null`)**: Không được thêm vào kỳ lương mới.
- **Trạng thái `NHAP`**:
  - Cho phép: Sửa phiếu lương (`PUT /phieu-luong/{id}`), Tính lại (`POST /tinh-lai`), Duyệt (`POST /duyet`), Xóa (`DELETE`).
  - Không cho phép: Ghi nhận chi trả; nhân viên thường không thấy phiếu lương `NHAP` ở `/cua-toi`.
- **Trạng thái `DA_DUYET`**:
  - Khóa mọi thao tác sửa/tính lại/xóa.
  - Cho phép: Chi trả từng phiếu hoặc chi trả tất cả.
  - Cho phép `POST /mo-khoa` về lại `NHAP` **chỉ khi chưa có bất kỳ phiếu nào trong kỳ có `trang_thai_chi_tra == 'DA_CHI'`**.
- **Trạng thái `DA_CHI_TRA`**:
  - Tự động chuyển khi phiếu cuối cùng trong kỳ được đánh dấu `DA_CHI` (hoặc khi gọi `chi-tra-tat-ca`).

---

## 4. Danh sách Endpoint API (`/api/v3/luong`)

| Method | Route | Quyền | Chức năng |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/v3/luong/cau-hinh` | `ADMIN` | Danh sách nhân viên đang hoạt động kèm cấu hình lương |
| `PUT` | `/api/v3/luong/cau-hinh/{nhanVienId}` | `ADMIN` | Tạo/cập nhật cấu hình lương & tài khoản ngân hàng |
| `GET` | `/api/v3/luong/ky-luong` | `ADMIN` | Danh sách các kỳ lương (tối đa 60 kỳ gần nhất) |
| `POST` | `/api/v3/luong/ky-luong` | `ADMIN` | Tạo kỳ lương tháng/năm mới + tự động gom công KTV |
| `GET` | `/api/v3/luong/ky-luong/{id}` | `ADMIN` | Chi tiết kỳ lương, tổng hợp & danh sách phiếu lương + việc KTV |
| `POST` | `/api/v3/luong/ky-luong/{id}/tinh-lai` | `ADMIN` | Tính lại bảng lương `NHAP` từ cấu hình & công KTV mới nhất |
| `POST` | `/api/v3/luong/ky-luong/{id}/duyet` | `ADMIN` | Duyệt bảng lương (`NHAP` $\rightarrow$ `DA_DUYET`) |
| `POST` | `/api/v3/luong/ky-luong/{id}/mo-khoa` | `ADMIN` | Mở khóa về `NHAP` (nếu chưa chi trả phiếu nào) |
| `DELETE` | `/api/v3/luong/ky-luong/{id}` | `ADMIN` | Xóa bảng lương `NHAP` & gỡ liên kết `phieu_luong_id` |
| `PUT` | `/api/v3/luong/phieu-luong/{phieuLuongId}` | `ADMIN` | Cập nhật ngày công, thưởng, phạt, tạm ứng, BHXH/thuế (khi `NHAP`) |
| `POST` | `/api/v3/luong/phieu-luong/{phieuLuongId}/chi-tra` | `ADMIN` | Ghi nhận chi trả 1 phiếu lương |
| `POST` | `/api/v3/luong/ky-luong/{id}/chi-tra-tat-ca` | `ADMIN` | Ghi nhận chi trả toàn bộ phiếu chưa chi trong kỳ |
| `GET` | `/api/v3/luong/cua-toi` | `Roles.NhanVien` | Nhân viên tự xem cấu hình lương & phiếu lương đã duyệt của mình |

### Lưu ý kỹ thuật Backend
- Các transaction thay đổi trạng thái/tiền đều dùng `IsolationLevel.Serializable` để tránh race condition khi nhiều request duyệt/chi trả đồng thời.
- Tất cả timestamp lưu UTC (`DateTime.UtcNow`) và cấu hình `ValueConverter` trong `RepairDbContext.ApiExtensions.cs` gắn `DateTimeKind.Utc` để JSON trả về có hậu tố `Z` cho Frontend hiển thị đúng giờ địa phương.
- Xác thực `nhan_vien_id` người thao tác qua `NhanVienAuth.NhanVienIdAsync(db, User)`. Nếu tài khoản admin seed chưa gắn bản ghi `nhan_vien` hợp lệ (hoặc bị xóa mềm), API sẽ trả `401 Unauthorized`.

---

## 5. Checklist thay đổi Backend
- `database/BO_SUNG_QUAN_LY_LUONG_20261207.sql` (mới)
- `RepairSystem.Model/ScaffoldV3/Entities/Payroll.cs` (mới)
- `RepairSystem.Model/ScaffoldV3/Entities/WorkflowFinance.cs` (thêm `PhieuLuongId`)
- `RepairSystem.Model/ScaffoldV3/RepairDbContext.ApiExtensions.cs` (map 3 bảng mới & `PhieuLuongId`)
- `RepairSystem/Infrastructure/DatabaseSchemaValidator.cs` (kiểm tra `V3_20261207_PAYROLL`)
- `RepairSystem/Controllers/Repair/CongViecSuaChuaController.cs` (chặn chi lẻ nếu đã gắn `PhieuLuongId`)
- `RepairSystem/Controllers/Staff/LuongController.cs` (mới)

Kiểm tra build sau khi kéo code:
```powershell
dotnet build RepairSystem.sln
```
