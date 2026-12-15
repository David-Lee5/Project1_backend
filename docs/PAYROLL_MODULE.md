# Module Quản lý Lương nhân viên — Backend (`V3_20261207_PAYROLL`)

Tài liệu này tổng hợp toàn bộ thiết kế CSDL, API, công thức tính lương, ràng buộc nghiệp vụ và các lưu ý vận hành dành cho Backend (`RepairSystem`).

---

## 1. Cập nhật Cơ sở dữ liệu (Bắt buộc trước khi chạy Backend)

### Thứ tự chạy Migration
Chạy file **`database/BO_SUNG_QUAN_LY_LUONG_20261207.sql`** trên đúng CSDL `QLSCTBDT_V3` **sau** khi đã áp dụng đủ 5 mốc trước đó (xem [SETUP_AND_MIGRATIONS.md](SETUP_AND_MIGRATIONS.md)):
1. `V3_20261106_API`
2. `V3_20261107_KTV`
3. `V3_20261108_RULES`
4. `V3_20261108_WORKFLOW` (`database/BO_SUNG_CONG_VIEC_THANH_LY_TAI_CHINH_20261108.sql`)
5. `V3_20261111_TABLE_RENAME` (`database/DOI_TEN_BANG_BO_V3_20261111.sql`)

### Lưu ý khi chạy SQL & khởi động Backend
- **Idempotent:** Script tự kiểm tra `dbo.v3_schema_migration` với version `'V3_20261207_PAYROLL'`. Nếu đã chạy sẽ in thông báo và `RETURN` an toàn.
- **Kiểm tra lúc khởi động (`DatabaseSchemaValidator.cs`):** Backend kiểm tra sự tồn tại của migration `V3_20261207_PAYROLL`, 3 bảng mới (`cau_hinh_luong_nhan_vien`, `ky_luong`, `phieu_luong`) và cột `cong_viec_sua_chua.phieu_luong_id`.
- **Lệnh chạy nhanh bằng `sqlcmd` (đổi `.\SQLEXPRESS` thành `.` nếu dùng instance mặc định):**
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
  - `co_dong_bao_hiem` (`bit`), `muc_luong_dong_bh` (`decimal(14,2)` — nếu bật BHXH mà truyền `<= 0` thì tự lấy bằng `luong_co_ban`).
  - `tu_tinh_thue_tncn` (`bit`), `so_nguoi_phu_thuoc` (`int >= 0`).
  - `so_tai_khoan`, `ten_ngan_hang`, `ghi_chu`, `nguoi_cap_nhat_id`, `cap_nhat_luc` (UTC).

### 2.2. `dbo.ky_luong`
- Kỳ lương theo tháng/năm (`UNIQUE (thang, nam)`).
- Trạng thái vòng đời: `NHAP` $\rightarrow$ `DA_DUYET` $\rightarrow$ `DA_CHI_TRA`.
- `tong_quy_luong` (`decimal(16,2)`): Tổng thực lĩnh của toàn bộ phiếu lương trong kỳ.

### 2.3. `dbo.phieu_luong`
- Khóa duy nhất `UNIQUE (ky_luong_id, nhan_vien_id)` — xóa kỳ lương `NHAP` sẽ cascade xóa `phieu_luong`.
- Lưu **snapshot** tại thời điểm lập/tính lại (`chuc_vu_snapshot`, `ngay_cong_chuan`, `luong_co_ban`, `phu_cap_chuc_vu`, `phu_cap_khac`) để khi điều chỉnh lương về sau không làm sai lệch bảng lương lịch sử đã chốt.
- Trạng thái chi trả từng phiếu: `CHUA_CHI` / `DA_CHI`, kèm `phuong_thuc_chi_tra` (`TIEN_MAT` / `CHUYEN_KHOAN`), `ma_tham_chieu_chi_tra`, `chi_tra_luc`, `chi_tra_boi_id`.

### 2.4. Liên kết `dbo.cong_viec_sua_chua.phieu_luong_id`
- Nullable FK trỏ về `dbo.phieu_luong(id)` để đánh dấu các đầu việc KTV đã được gom vào phiếu lương tháng.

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

> **Lưu ý về thực lĩnh âm:** API cho phép `thuc_linh` tính toán tự nhiên (nếu `tam_ung` hoặc `phat_khau_tru` lớn hơn thu nhập) để phản ánh đúng công nợ lương; cần kiểm tra kỹ trước khi duyệt chi.

### 3.2. Liên kết tiền công KTV & Chống chi trả trùng
- **Điều kiện gom công KTV khi tạo kỳ lương (`POST /api/v3/luong/ky-luong`) hoặc tính lại (`POST /tinh-lai`):**
  - `trang_thai == "HOAN_THANH"`, `cong_duyet != null`, `chi_tra_luc == null`, `phieu_luong_id == null`.
  - `(cong_duyet_luc ?? hoan_thanh_luc ?? tao_luc) < ngày mùng 1 tháng kế tiếp (UTC)` (gom cả việc tồn tháng trước chưa trả).
- **Chống chi trùng 2 chiều:**
  1. Tại [`CongViecSuaChuaController.cs`](../RepairSystem/Controllers/Repair/CongViecSuaChuaController.cs): `POST /api/v3/cong-viec-sua-chua/{id}/chi-tra` trả về `409 Conflict` nếu `row.PhieuLuongId != null`.
  2. Tại `LuongController`: Khi **Chi trả** phiếu lương (lẻ hoặc cả kỳ), mọi `cong_viec_sua_chua` có `phieu_luong_id == phieu.Id && chi_tra_luc == null` tự động gán `chi_tra_luc`, `chi_tra_boi_id`, `phuong_thuc_chi_tra` và `ma_tham_chieu_chi_tra = "LUONG-{YYYYMM}-{maRef}"`.
  3. Muốn tách công việc khỏi bảng lương nháp để chi lẻ trước: xóa nháp (`DELETE /ky-luong/{id}`) để tự reset `phieu_luong_id = null`, hoặc chi lẻ xong rồi bấm **Tính lại** (`POST /tinh-lai`).

### 3.3. Quy tắc chuyển trạng thái & Khóa dữ liệu
- **Nhân viên đã xóa mềm (`deleted_at != null`):** Không được thêm vào kỳ lương mới.
- **`NHAP`:** Cho phép sửa phiếu, tính lại, duyệt, xóa; chưa cho chi trả; nhân viên thường không thấy ở `/cua-toi`.
- **`DA_DUYET`:** Khóa sửa/tính lại/xóa; cho chi trả lẻ hoặc tất cả; cho `POST /mo-khoa` về `NHAP` **chỉ khi chưa có phiếu nào `DA_CHI`**.
- **`DA_CHI_TRA`:** Tự động chuyển khi phiếu cuối cùng được đánh dấu `DA_CHI` (hoặc gọi `chi-tra-tat-ca`).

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

### Lưu ý kỹ thuật & Checklist mã nguồn
- Transaction thay đổi trạng thái/tiền dùng `IsolationLevel.Serializable` để tránh race condition.
- Timestamp lưu UTC (`DateTime.UtcNow`) với `ValueConverter` gắn `DateTimeKind.Utc` trong `RepairDbContext.ApiExtensions.cs` để JSON có hậu tố `Z`.
- Xác thực `nhan_vien_id` qua `NhanVienAuth.NhanVienIdAsync(db, User)` (nếu admin seed chưa gắn `nhan_vien` hợp lệ sẽ trả `401 Unauthorized`).
- **Files chính:** `database/BO_SUNG_QUAN_LY_LUONG_20261207.sql`, `RepairSystem.Model/ScaffoldV3/Entities/Payroll.cs`, `WorkflowFinance.cs`, `RepairDbContext.ApiExtensions.cs`, `DatabaseSchemaValidator.cs`, `CongViecSuaChuaController.cs`, `Controllers/Staff/LuongController.cs`.
