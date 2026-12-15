# Tổng hợp API & Quy trình Nghiệp vụ V3 (RepairSystem)

Tài liệu này hợp nhất đặc tả endpoint và quy tắc kiểm soát nghiệp vụ của toàn bộ các phân hệ V3 (từ các bản cập nhật API 06/11, KTV 07/11, Quy tắc/Kiểm kê/Công việc/Thanh lý/Tài chính 08/11 và Kiểm soát nghiệm thu 29/11). Riêng phân hệ **Quản lý lương (`V3_20261207_PAYROLL`)** xem tại [PAYROLL_MODULE.md](PAYROLL_MODULE.md).

---

## 1. Tài khoản, Cổng khách hàng, Mã liên kết & Lịch hẹn

### 1.1. Đặt lại mật khẩu (Admin)
- `POST /api/users/{id}/reset-password` với `{ "newPassword": "...", "confirmPassword": "..." }` (dài 8–100 ký tự).
- Admin **không được tự đặt lại mật khẩu của chính mình** qua endpoint này (dùng `POST /api/auth/change-password`).
- Mật khẩu băm BCrypt, thu hồi refresh token, ghi audit không lưu mật khẩu (access token cũ còn hiệu lực đến khi hết hạn, mặc định 15 phút).

### 1.2. Cổng khách hàng, Mã liên kết & Lịch hẹn
| Vai trò | Endpoint | Công dụng |
|---|---|---|
| Admin / Lễ tân | `GET /api/khach-hang?soDienThoai=...` | Tìm đúng hồ sơ khách để cấp mã liên kết. |
| Admin / Lễ tân | `POST /api/khach-hang/{id}/ma-lien-ket` | Cấp mã một lần, hiệu lực **15 phút** sau khi xác minh tại quầy (chỉ trả về đúng 1 lần trong phản hồi). |
| Công khai | `POST /api/auth/register` | Nếu SĐT đã có hồ sơ, bắt buộc gửi kèm `maLienKet`; hồ sơ mới không cần mã. |
| Khách hàng | `GET /api/khach-hang/me/phieu-sua-chua`, `.../{id}`, `GET /api/khach-hang/me/bao-hanh` | Chỉ trả dữ liệu thuộc tài khoản đang đăng nhập; không lộ mật khẩu máy hay thông tin nội bộ. |
| Khách hàng | `POST /api/khach-hang/me/bao-gia/{id}/phan-hoi` | Gửi `{ "quyetDinh": "DA_DUYET" \| "TU_CHOI", "noiDung": "..." }` cho phiên bản báo giá mới nhất đang chờ. |
| Công khai | `GET /api/lich-hen/khung-gio?ngay=YYYY-MM-DD` | Trả khung giờ theo **UTC+7** và số chỗ còn lại. |
| Khách hàng | `POST /api/lich-hen`, `GET /api/lich-hen/me`, `POST /api/lich-hen/{id}/huy` | Đặt lịch, xem và hủy lịch của mình. |
| Admin / Lễ tân | `GET /api/lich-hen`, `PATCH /api/lich-hen/{id}/trang-thai` | Xác nhận/từ chối lịch, liên kết lịch với phiếu sửa sau khi tiếp nhận. |

**Quy tắc khung giờ đặt lịch:**
- Cấu hình trong `RepairSystem/appsettings.json`: `Appointments:StartHour` (mặc định `9`), `EndHourExclusive` (`18`), `CapacityPerSlot` (`3`).
- Chỉ nhận đúng đầu giờ làm việc, thời điểm đặt phải cách hiện tại hơn 1 giờ và được kiểm tra sức chứa lại trong transaction.
- Trạng thái `CHO_XAC_NHAN` và `DA_XAC_NHAN` chiếm chỗ; hủy hoặc từ chối sẽ hoàn chỗ.
- Backend không tự gửi SMS/email và không tự sinh phiếu sửa từ lịch hẹn.

---

## 2. Danh mục linh kiện V3 & Quy tắc vận hành

### 2.1. Chỉnh sửa danh mục linh kiện V3
| Vai trò | Endpoint | Payload / Ghi chú |
|---|---|---|
| Admin | `PUT /api/v3/loai-linh-kien/{id}` | `{ "ma", "ten", "hoatDong" }` |
| Admin | `PUT /api/v3/loai-linh-kien/thuoc-tinh/{id}` | `{ "ma", "ten", "kieuDuLieu", "donVi", "batBuoc", "thuTu", "hoatDong" }` |
| Admin | `PUT /api/v3/loai-linh-kien/lua-chon/{id}` | `{ "giaTri", "thuTu", "hoatDong" }` |
| Admin / Thủ kho | `PUT /api/v3/mau-linh-kien/{id}` | Cùng payload API tạo mẫu; danh sách `thongSo` gồm giá trị các thuộc tính đang hoạt động. |

**Ràng buộc bảo toàn dữ liệu:** Không cho đổi kiểu thuộc tính đã có giá trị/lựa chọn, không bật bắt buộc khi mẫu cũ thiếu giá trị, không đổi loại của mẫu đã có thông số và không đổi chính sách serial của linh kiện đã có lịch sử kho. Giá trị thuộc tính đã ngừng dùng vẫn được giữ lại.

### 2.2. Quy tắc vận hành
- `GET /api/v3/quy-tac-van-hanh` (nhân viên xem) và `PUT /api/v3/quy-tac-van-hanh` (Admin sửa, có audit log).
- Cấu hình: ngưỡng bảo hành lặp (`2–10`), số ảnh tiếp nhận tối thiểu (`1–5`), nguyên tắc trả công, chính sách serial, thông tin tham chiếu loại hình kinh doanh / phương pháp thuế / đơn vị hóa đơn điện tử.
- **Tách quyền duyệt:** Người tạo yêu cầu vật tư không được tự duyệt, kể cả Admin.

---

## 3. Tiếp nhận thiết bị, Ảnh chứng cứ & Xác nhận tiếp nhận

### 3.1. Tạo phiếu sửa chữa (`POST /api/phieu-sua-chua`)
Các trường bắt buộc với phiếu mới (`ap_dung_kiem_soat_tiep_nhan = 1`; phiếu cũ trước migration có giá trị `0` để không khóa dữ liệu cũ):
- `tinhTrangLoi`, `tinhTrangNgoaiQuan`, `phuKienKemTheo` (ghi `KHONG_CO` nếu không có).
- `checklistTiepNhan`:
  - `manHinh`, `voMay`: `BINH_THUONG` | `TRAY_XUOC` | `VO_HONG` | `KHONG_KIEM_TRA`
  - `nguon`: `BAT_DUOC` | `KHONG_BAT_DUOC` | `KHONG_KIEM_TRA`
  - `temOc`: `NGUYEN_VEN` | `HONG_THIEU` | `KHONG_KIEM_TRA`
  - `dauHieuNuoc`: `CO` | `KHONG` | `KHONG_KIEM_TRA`
- Thiết bị phải có `soSerial` hoặc `lyDoKhongSerial` (tối đa 250 ký tự); `maThietBi` là mã nội bộ để dán lên máy không serial.

### 3.2. Ảnh chứng cứ & Xác nhận tiếp nhận
| Vai trò | Endpoint | Công dụng |
|---|---|---|
| Admin / Lễ tân | `PATCH /api/phieu-sua-chua/{id}/phan-cong`, `.../hen-tra` | Điều phối KTV và ngày hẹn trả. |
| Admin / Lễ tân / KTV phụ trách | `GET/POST /api/phieu-sua-chua/{id}/anh`, `GET .../anh/{anhId}` | Tải/xem ảnh JPEG/PNG/WebP tối đa **5 MB** (lưu người tải + mã SHA-256, kiểm tra toàn vẹn trước khi trả file tại `RepairSystem/App_Data/repair-photos`). |
| Admin / Lễ tân | `POST /api/phieu-sua-chua/{id}/xac-nhan-tiep-nhan` | `{ "nguoiXacNhan": "Tên người ký", "anhBienNhanId": 123 }` |

**Thứ tự bắt buộc:**
1. Tải đủ số ảnh `LUC_TIEP_NHAN` tối thiểu theo quy tắc vận hành.
2. Tải ảnh biên nhận khách đã ký với `loai = KHAC`.
3. Gọi `xac-nhan-tiep-nhan` (lưu chứng cứ biên nhận giấy, không tự xác thực chữ ký/OTP).
4. Sau khi xác nhận, ảnh đầu vào bị khóa (không thêm/xóa) và mọi ảnh trên phiếu đã xác nhận không thể xóa. KTV chỉ được gọi `nhan-may` sau bước này.

---

## 4. Quy trình KTV, Báo giá & Công việc sửa chữa

### 4.1. Luồng KTV nhận máy → kiểm tra → bắt đầu sửa
| Vai trò | Endpoint | Dữ liệu & Quy tắc |
|---|---|---|
| KTV được phân công | `POST /api/phieu-sua-chua/{id}/nhan-may` | Không cần body; gọi lại không tạo trùng. |
| KTV đã xác nhận | `PATCH /api/phieu-sua-chua/{id}/kiem-tra` | `{ "ketQuaKiemTra": "..." }` (tối đa 1000 ký tự). |
| Nhân viên có quyền | `GET /api/phieu-sua-chua/{id}` | Trả `ktvNhanId`, `ktvNhanLuc`, `ketQuaKiemTra`, `baoGiaMoiNhatTrangThai`. |
| KTV / Admin | `PUT /api/phieu-sua-chua/{id}/trang-thai` | Chuyển `TIEP_NHAN → DANG_SUA` bị chặn ở Backend nếu thiếu 1 trong 3 điều kiện: KTV đã nhận máy, có kết quả kiểm tra, và phiên bản báo giá mới nhất là `DA_DUYET`. |

- Khi lễ tân đổi KTV phụ trách: xác nhận nhận máy cũ bị xóa; nếu phiếu còn `TIEP_NHAN` thì kết quả kiểm tra cũ cũng bị xóa để KTV mới làm lại (audit giữ lịch sử).

### 4.2. Công việc sửa chữa theo thợ (`cong_viec_sua_chua`)
- **Giao việc:** Lễ tân/Admin gọi `POST /api/v3/cong-viec-sua-chua` với `{"phieuId":12,"kyThuatVienId":5,"phieuBaoHanhId":null,"moTa":"Thay cổng sạc"}`.
- **Ca một thợ:** Khi KTV chính chuyển `TIEP_NHAN → DANG_SUA` sau khi báo giá được duyệt, hệ thống tự tạo & bắt đầu 1 việc mặc định gắn số báo giá (hoặc bắt đầu việc chờ duy nhất nếu đã có đúng 1 việc chờ của KTV chính) trong cùng transaction.
- **KTV chính thêm việc:** Có thể gọi `POST /api/v3/cong-viec-sua-chua` với `kyThuatVienId = 0` khi phiếu đang `DANG_SUA` và báo giá mới nhất đã duyệt; không được tự giao cho thợ khác. Hạng mục làm đổi giá/phạm vi phải báo khách duyệt lại.
- **Thực hiện & Hoàn thành:**
  - `POST /api/v3/cong-viec-sua-chua/{id}/bat-dau` (khi phiếu `DANG_SUA`).
  - `POST /api/v3/cong-viec-sua-chua/{id}/hoan-thanh` với `ketQua` và `chiTietXuatKhoIds` cùng phiếu (mỗi dòng xuất kho chỉ gắn vào 1 việc).
  - `POST /api/v3/cong-viec-sua-chua/{id}/huy` (kèm lý do; giữ audit, không chặn hoàn thành phiếu).
  - Phiếu tiếp nhận mới phải có ít nhất 1 việc hoàn thành và **không còn việc `CHO_LAM`/`DANG_LAM`** mới chuyển được `HOAN_THANH`.
- **Phân quyền xem:** `GET /api/v3/cong-viec-sua-chua?phieuId=...` — KTV chính thấy mọi việc nhưng chỉ thao tác và xem tiền công của mình; Lễ tân xem nghiệp vụ, không thấy tiền công; thợ được giao việc riêng có quyền xem phiếu/ảnh/vật tư liên quan nhưng không đổi được trạng thái toàn phiếu.
- **Đề xuất, duyệt & chi trả công KTV:**
  - `/{id}/de-xuat-cong` (KTV đề xuất sau khi xong việc) → `/{id}/duyet-cong` (Admin khác KTV duyệt kèm lý do) → `/{id}/chi-tra` (Admin ghi chi trả lẻ 1 lần kèm phương thức & mã tham chiếu).
  - **Liên kết Module Lương:** Nếu việc đã gom vào phiếu lương tháng (`phieu_luong_id != null`), endpoint chi trả lẻ trả về `409 Conflict` để chống chi trùng. Xem chi tiết tại [PAYROLL_MODULE.md](PAYROLL_MODULE.md).

---

## 5. Kho, Serial, Kiểm kê & Cách ly / Thanh lý vật tư

### 5.1. Chính sách Serial khi nhập/xuất
- API nhập kho đọc `theo_doi_serial` từ mẫu linh kiện (kiểm tra lại cả phiếu nháp cũ trước khi xác nhận):
  - `1` (theo serial): bắt buộc đúng 1 serial duy nhất cho mỗi đơn vị.
  - `0` (theo số lượng): không nhận danh sách serial.
  - `NULL` (chưa chọn chính sách): từ chối xác nhận.

### 5.2. Kiểm kê kho (`kiem_ke_kho`)
- `POST /api/v3/kiem-ke-kho` (Thủ kho/Admin): gửi **toàn bộ** dòng tồn của kho kể cả tồn `0`; mẫu theo serial kèm `serialThucTe`. Mỗi kho chỉ có 1 phiếu chờ duyệt tại một thời điểm.
  ```json
  {
    "khoId": 1,
    "ghiChu": "Kiểm kê cuối ngày",
    "chiTiet": [
      { "linhKienId": 1, "soLuongThucTe": 2, "serialThucTe": ["RAM-A", "RAM-B"] },
      { "linhKienId": 2, "soLuongThucTe": 5, "serialThucTe": [] }
    ]
  }
  ```
- `GET /api/v3/kiem-ke-kho?khoId=...` và `GET /api/v3/kiem-ke-kho/{id}` để đối chiếu.
- `POST /api/v3/kiem-ke-kho/{id}/duyet` với `{ "quyetDinh": "DA_DUYET" | "TU_CHOI", "lyDo": "..." }`: chỉ Admin **khác người kiểm** được duyệt; nếu tồn hoặc serial thay đổi sau thời điểm đếm thì bị chặn, phải kiểm kê lại.
- Khi duyệt: ghi chênh lệch vào `bien_dong_kho`, serial thiếu chuyển `THIEU_KIEM_KE` (không xuất được), serial tìm thấy lại ở cùng kho chuyển về `TRONG_KHO` qua phiếu kiểm kê mới; mọi thay đổi lưu tại `bien_dong_serial_kiem_ke`. Không tự tạo serial lạ chưa có nguồn gốc.

### 5.3. Cách ly, Đề xuất & Thanh lý / Tiêu hủy (`cach_ly_vat_tu`)
> **Phạm vi:** Chỉ áp dụng cho **linh kiện thuộc tồn kho cửa hàng**, tuyệt đối không dùng để thanh lý thiết bị của khách hàng.

1. `POST /api/v3/cach-ly-vat-tu` (Thủ kho/Admin): khóa tồn khả dụng ngay lập tức; serial chuyển `CACH_LY` (không xuất được). Xem danh sách qua `GET /api/v3/cach-ly-vat-tu?khoId=...&trangThai=CACH_LY`.
2. `POST /api/v3/cach-ly-vat-tu/{id}/de-xuat`: ghi hướng xử lý `NHAP_LAI` | `THANH_LY` | `TIEU_HUY` và giá trị ước tính.
3. `POST /api/v3/cach-ly-vat-tu/{hoSoId}/tai-lieu` (multipart: `loai`, `file`): bắt buộc ít nhất 1 `ANH` (JPEG/PNG) và 1 `BIEN_BAN` (PDF), tối đa **10 MB**, lưu ngoài `wwwroot` tại `RepairSystem/App_Data/thanh-ly` và kiểm tra SHA-256 khi đọc.
4. `POST /api/v3/cach-ly-vat-tu/{hoSoId}/duyet`: Admin **khác người cách ly và người đề xuất** duyệt kèm lý do và giá trị duyệt. Hồ sơ bị từ chối có thể lập đề xuất mới (giữ lịch sử).
5. `POST /api/v3/cach-ly-vat-tu/{cachLyId}/xu-ly`: Admin thực hiện đúng hướng đã duyệt kèm giá trị thu về. `NHAP_LAI` cộng lại tồn và ghi biến động; `THANH_LY`/`TIEU_HUY` giữ tồn đã trừ (trạng thái serial là `THANH_LY`, phân biệt bằng `huong_xu_ly`). Khoản thu thanh lý chưa tự cộng vào đối soát thu sửa chữa.

---

## 6. Bảo hành khách & Bảo hành nhà cung cấp

### 6.1. Bảo hành khách (bảo hành lặp & phân tích chi phí)
- `GET /api/v3/bao-hanh/khach`: trả thêm số lần quay lại theo phiếu gốc, `pheDuyetLap` và phân tích chi phí.
- **Duyệt bảo hành lặp:** Khi đạt ngưỡng cấu hình, hồ sơ chờ Admin **khác người tiếp nhận** duyệt qua `POST /api/v3/bao-hanh/khach/{id}/duyet-lap-lai` với `{ "quyetDinh": "DA_DUYET" | "TU_CHOI", "nguyenNhanSoBo": "...", "lyDoQuyetDinh": "..." }`. Quyết định `TU_CHOI` kết thúc hồ sơ kèm lý do.
- **Liên kết phiếu sửa & Phân tích chi phí:**
  - Liên kết phiếu sửa cùng thiết bị khi tạo hoặc qua `PATCH /api/v3/bao-hanh/khach/{id}/lien-ket-phieu-sua`.
  - Admin/Lễ tân gọi `PUT /api/v3/bao-hanh/khach/{id}/phan-tich-chi-phi` (nguyên nhân, bên chịu chi phí: `CUA_HANG` | `KHACH` | `NCC` | `KTV`, chi phí dự kiến và thực tế). Bắt buộc có chi phí thực tế (và hoàn thành công việc nếu có phiếu sửa lại) trước khi hoàn thành bảo hành.
- **Phân quyền:** KTV chỉ cập nhật bước kỹ thuật của hồ sơ mình được giao; chấp nhận, từ chối và bàn giao thuộc Admin/Lễ tân.

### 6.2. Bảo hành nhà cung cấp (Admin / Thủ kho)
- `POST /api/v3/bao-hanh/nha-cung-cap/{id}/gui`:
  - Mẫu: `{ "nguon": "KHO", "khoId": 1 }` (trừ tồn, chuyển serial sang `BAO_HANH`) hoặc `{ "nguon": "KHACH" }` (không trừ tồn). Mẫu theo serial bắt buộc chọn serial lúc tạo hồ sơ.
- `POST /api/v3/bao-hanh/nha-cung-cap/{id}/xu-ly-kho`:
  - `{ "loai": "NHAP_LAI", "khoId": 1 }`
  - `{ "loai": "NHAP_THAY_THE", "phieuNhapId": 12 }` (yêu cầu phiếu nhập đã xác nhận cùng NCC & linh kiện; không cộng tồn lần hai)
  - `{ "loai": "KHONG_NHAP", "ghiChu": "Không đủ điều kiện" }`
- Hồ sơ tạo trước migration có `nguon_hang = CU` phải đối soát thủ công trước khi thay đổi tồn.

---

## 7. Chứng từ đầu vào / đầu ra & Đối soát tài chính

- **Hóa đơn đầu vào (Kho / Admin):** `POST /api/v3/chung-tu/dau-vao` và `GET /api/v3/chung-tu/dau-vao`.
  - Ghi hóa đơn NCC cho phiếu nhập đã xác nhận. Yêu cầu danh mục NCC đã có mã số thuế.
  - Tự so tiền hàng với tổng giá trị nhập và so MST với NCC; nếu lệch đánh dấu `CHENH_LECH` (bắt buộc ghi chú). `KHOP` là đối chiếu dữ liệu nội bộ.
- **Hóa đơn điện tử đầu ra (Admin):** `POST /api/v3/chung-tu/dau-ra` và `POST /api/v3/chung-tu/dau-ra/{id}/dieu-chinh`.
  - Ghi nhận số hóa đơn, mã tra cứu, ngày phát hành và các chứng từ điều chỉnh/thay thế/hủy **đã phát hành ở hệ thống ngoài**; so tổng tiền với `hoa_don` nội bộ.
  - **Giới hạn pháp lý:** Ứng dụng chưa tự phát hành, ký số hay truyền dữ liệu cơ quan thuế; dữ liệu trong `hoa_don_dien_tu` không thay thế chứng từ gốc. Khi tích hợp nhà cung cấp hóa đơn điện tử cần đối chiếu [Nghị định 254/2026/NĐ-CP](https://vanban.chinhphu.vn/?classid=0&docid=218689&pageid=27160) và [Thông tư 91/2026/TT-BTC](https://vanban.chinhphu.vn/?classid=1&docid=219006&orggroupid=4&pageid=27160).
- **Đối soát tài chính (Admin):** `GET /api/v3/chung-tu/doi-soat` (hỗ trợ phân trang `phieuNhapPage`, `hoaDonRaPage`, `bangCongPage`, `pageSize` tối đa `100`, đồng thời trả tổng hợp toàn CSDL):
  - Liệt kê phiếu nhập thiếu hóa đơn, hóa đơn đầu vào chênh lệch, hóa đơn đầu ra thiếu chứng từ, công nợ thu/hoàn và công KTV đã duyệt chưa chi.
- **Giao diện tương ứng:**
  - *Lễ tân & Thu ngân*: Công việc sửa chữa, Bảo hành khách (phân tích chi phí), Hóa đơn · thu tiền (đối chiếu HĐĐT).
  - *Bàn làm việc KTV*: Nhận máy, kiểm tra, bắt đầu/hoàn thành công việc, đề xuất công.
  - *Quản lý kho*: Quy tắc vận hành, Kiểm kê & cách ly, Hóa đơn đầu vào, Bảo hành NCC.
  - *Đối soát tài chính* (`/finance`, Admin): Tổng hợp chứng từ, công nợ và bảng công.
