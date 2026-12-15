# Ma trận Kiểm thử & Nghiệm thu QLSCTBDT V3

Tài liệu này tổng hợp hướng dẫn chuẩn bị kiểm thử thủ công/tích hợp, ma trận ca kiểm thử A–F trên toàn bộ phân hệ và checklist tình huống bắt buộc trước khi nghiệm thu trên CSDL triển khai.

> Xem chi tiết cài đặt tại [SETUP_AND_MIGRATIONS.md](SETUP_AND_MIGRATIONS.md), đặc tả API tại [API_AND_WORKFLOWS.md](API_AND_WORKFLOWS.md) và kiểm thử module Lương tại [`../../RepairFrontend/docs/PAYROLL_FRONTEND.md`](../../RepairFrontend/docs/PAYROLL_FRONTEND.md).

---

## 1. Chuẩn bị kiểm thử

- Chạy trên CSDL phát triển/kiểm thử riêng, gắn tiền tố `[TEST]` vào tên/ghi chú. Ghi mã phiếu, ID kho, ID chứng từ và số tồn trước mỗi ca (các bước chuyển trạng thái không có nút quay lại; khi thử nhánh khác hãy tạo bản ghi mới).
- Chuẩn bị **hai tài khoản Admin khác nhau** cho các ca yêu cầu người duyệt khác người tạo/đề xuất (tạo Admin thứ 2 ở `/hr`), cùng ít nhất 1 lễ tân, 1 thủ kho, 1 KTV và 1 khách (có sẵn trong `DU_LIEU_MAU_V3.sql`).
- Tạo ít nhất một **phiếu sửa mới** qua *Lễ tân & Thu ngân → Tiếp nhận máy* để thử đủ vòng đời kiểm soát tiếp nhận → KTV nhận máy/kiểm tra → báo giá → khách duyệt → sửa/vật tư → hoàn thành → hóa đơn/thu tiền → bàn giao → bảo hành.
- Chuẩn bị serial duy nhất (hàng theo serial), ảnh JPEG/PNG/WebP `< 5 MB` (ảnh tiếp nhận) và ảnh JPEG/PNG + PDF `< 10 MB` (hồ sơ thanh lý).
- Sau mỗi thao tác quan trọng, bấm **Làm mới**, tải lại trang và kiểm tra ở tài khoản vai trò liên quan để xác nhận dữ liệu thực sự lưu xuống API/CSDL.

**Thứ tự smoke check nhanh sau khi khởi động BE (`5107`) và FE (`3000`):**
1. Mở được `http://localhost:5107/swagger`.
2. Đăng nhập `admin` tại `http://localhost:3000/login`.
3. Vào **Tổng quan**, **Lễ tân & Thu ngân**, **Quản lý kho** không lỗi tải dữ liệu.
4. Đăng xuất, đăng nhập lần lượt 4 tài khoản demo (`nguyenthimai`, `tranvanbinh`, `phamquocan`, `nguyenminhanh`) kiểm tra phân quyền menu.

---

## 2. Ma trận kiểm thử trên giao diện & API (A–F)

Mẫu ghi nhận kết quả: `ID | PASS/FAIL/CHƯA THỬ | tài khoản | mã phiếu/ID | dữ liệu trước → sau | HTTP/status/lỗi | ảnh chụp`. Với ca âm, thao tác phải bị từ chối **và dữ liệu/tồn kho/tồn tiền không đổi**.

### A. Đăng nhập, phân quyền, tổng quan và danh mục
| ID | Vai trò / trang | Thao tác | Kết quả mong đợi |
|---|---|---|---|
| A01 | Khách chưa đăng nhập `/` | Mở trang chủ, xem dịch vụ và tra serial demo | Dữ liệu công khai tải được; không hiện phiếu người khác. |
| A02 | `/login` | Đăng nhập đúng từng tài khoản demo rồi đăng xuất | Đúng vai trò/menu; đăng xuất về trạng thái chưa đăng nhập. |
| A03 | `/login` | Đăng nhập sai mật khẩu và thử tài khoản bị khóa | Có thông báo lỗi; không vào trang được bảo vệ. |
| A04 | `/login` | Đăng ký khách mới, thử trùng username/SĐT | Bản hợp lệ đăng nhập được; bản trùng bị chặn. |
| A05 | Phân quyền | Truy cập trực tiếp `/hr`, `/finance`, `/payroll`, `/warehouse`, `/technician`, `/reception` bằng vai trò không có quyền | Bị chặn/chuyển hướng; gọi API trực tiếp qua Swagger cũng bị từ chối. |
| A06 | Tổng quan `/dashboard` | Đối chiếu số phiếu mở, hoàn thành, bảo hành và cảnh báo tồn | Khớp dữ liệu thực tế; KTV chỉ thấy phiếu được giao. |
| A07 | Admin `/hr` | Tạo lễ tân, thủ kho, KTV, Admin thứ hai | Từng tài khoản đăng nhập đúng vai trò. |
| A08 | Admin `/hr` | Khóa/mở tài khoản, đặt lại mật khẩu | Tài khoản khóa không đăng nhập được; mật khẩu mới dùng được, cũ hết hiệu lực. |
| A09 | Admin `/pricing` | Thêm, sửa, ngừng dùng dịch vụ; dùng lễ tân để xem | Giá cập nhật sau reload; dịch vụ ngừng dùng ẩn khỏi mặc định; lễ tân chỉ xem. |
| A10 | Admin `/warehouse` | Tạo kho, NCC, loại/thuộc tính, mẫu linh kiện; sửa cấu hình mẫu | Danh mục hiện ở phiếu nhập; thông số bắt buộc & chính sách serial được kiểm tra. |

### B. Khách hàng, lịch hẹn và tiếp nhận
| ID | Vai trò / trang | Thao tác | Kết quả mong đợi |
|---|---|---|---|
| B01 | Khách `/` → Đặt lịch | Chọn ngày tương lai, khung giờ còn chỗ, gửi lịch | Lịch vào `CHO_XAC_NHAN`, hiện ở *Lịch hẹn của tôi* và trang lễ tân. |
| B02 | Khách / Lễ tân | Đặt tới hết sức chứa khung; thử đặt thêm hoặc giờ quá khứ | Khung hết chỗ bị khóa; API chặn vượt sức chứa/quá khứ. |
| B03 | Lễ tân `/reception` | Xác nhận 1 lịch, từ chối 1 lịch, gắn lịch đã xác nhận vào phiếu mới | Trạng thái/ghi chú cập nhật; lịch gắn đúng mã phiếu. |
| B04 | Khách `/` | Hủy lịch tương lai hợp lệ; thử hủy lại | Chuyển `HUY`, trả lại chỗ trống; không hủy lặp. |
| B05 | Lễ tân `/reception` | Tiếp nhận máy đủ lỗi, ngoại quan, phụ kiện, 5 mục checklist; thử thiếu serial có lý do | Tạo thành công; thiếu cả serial lẫn lý do bị chặn. |
| B06 | Lễ tân → Điều phối · ảnh | Tải thiếu ảnh rồi thử xác nhận; sau đó tải đủ ảnh + biên nhận ký + tên người ký | Lần đầu bị chặn; lần sau lưu người ký, ID ảnh và khóa ảnh tiếp nhận. |
| B07 | KTV `/technician` | Thử nhận máy trước B06, rồi nhận sau B06 và lưu kết quả kiểm tra | Trước xác nhận bị chặn; sau đó lưu đủ người/giờ nhận và kết quả kiểm tra. |
| B08 | Lễ tân `/reception` | Đổi KTV của phiếu còn `TIEP_NHAN` | KTV cũ mất quyền; xóa xác nhận nhận máy & kết quả kiểm tra cũ. |
| B09 | Lễ tân + Khách | Cấp mã liên kết hồ sơ cũ tại quầy; đăng ký khách với mã đó | Khách thấy đúng hồ sơ liên kết; mã sai/hết hạn/đã dùng bị chặn. |
| B10 | Khách `/` → Phiếu của tôi | Xem tiến độ, lịch sử, báo giá và thử truy cập phiếu khách khác | Khớp phiếu của mình; không truy cập được phiếu người khác qua URL/API. |

### C. Báo giá, sửa chữa, vật tư và công việc
| ID | Vai trò / trang | Thao tác | Kết quả mong đợi |
|---|---|---|---|
| C01 | Lễ tân → Báo giá | Tạo báo giá, gửi khách; thử sửa bản đã gửi | Tổng tiền đúng; bản đã gửi không sửa trực tiếp, phải tạo phiên bản mới. |
| C02 | Khách `/` hoặc Lễ tân | Duyệt/từ chối báo giá đang chờ; tạo bản mới rồi thử duyệt bản cũ | Chỉ phản hồi đúng bản mới nhất; lưu lịch sử phản hồi. |
| C03 | KTV → phiếu | Thử chuyển `TIEP_NHAN → DANG_SUA` khi thiếu nhận máy, kiểm tra hoặc báo giá duyệt; bổ sung đủ rồi thử lại | Chặn ở từng điều kiện thiếu; đủ cả 3 thì chuyển thành công. |
| C04 | KTV → Yêu cầu vật tư | Tạo yêu cầu cho phiếu đang sửa | Hiện ở KTV và Kho, gắn đúng phiếu. |
| C05 | Kho → Xuất kho phiếu | Duyệt một phần/đủ yêu cầu; Admin tạo yêu cầu thử và tự duyệt | Không vượt số lượng yêu cầu; tự duyệt bị chặn kể cả Admin. |
| C06 | Kho → Xuất vật tư | Xuất đúng yêu cầu đã duyệt; thử vượt số lượng, sai phiếu, hết tồn, serial sai kho | Xuất hợp lệ giảm tồn 1 lần; ca sai không đổi tồn. |
| C07 | Kho / KTV | Trả vật tư tốt chưa dùng trước hóa đơn; thử trả vượt hoặc sau hóa đơn | Trả hợp lệ cộng tồn, serial về kho; ca sai bị chặn (có thể gọi API V3 qua Swagger nếu UI không có nút). |
| C08 | Lễ tân → Công việc | Giao việc cho KTV, gắn bảo hành nếu có; thử hủy việc giao nhầm | Hiện đúng phiếu/KTV; việc hủy có audit và không chặn hoàn thành phiếu. |
| C09 | KTV → Công việc | Bắt đầu, hoàn thành kèm kết quả & dòng xuất kho; thử hoàn thành phiếu khi còn việc chưa xong | Lưu đủ thông tin; phiếu bị chặn khi còn việc `CHO_LAM`/`DANG_LAM`. |
| C10 | KTV / Admin | KTV đề xuất công; Admin khác duyệt; thử tự duyệt | Lưu đúng đề xuất/duyệt; tự duyệt bị chặn. |
| C11 | KTV → phiếu | Thêm/xem ảnh sửa, chuyển `CHO_LINH_KIEN` rồi quay lại, hoàn thành | Ảnh xem lại được; trạng thái & nhật ký đúng quyền. |

### D. Nhập kho, serial, kiểm kê và cách ly
| ID | Vai trò / trang | Thao tác | Kết quả mong đợi |
|---|---|---|---|
| D01 | Kho → Lịch sử Nhập hàng | Xác nhận phiếu nháp `MP-2026-0419`; tạo phiếu mới rồi hủy nháp | Xác nhận cộng tồn 1 lần; hủy nháp không cộng tồn. |
| D02 | Kho → Phiếu nhập | Nhập mẫu theo serial đủ & duy nhất; thử thiếu/trùng serial | Chỉ bản hợp lệ xác nhận được; serial hiện ở Tra cứu Serial. |
| D03 | Kho → Danh mục & Tồn kho | Lọc kho, đặt ngưỡng tồn tối thiểu cao hơn tồn hiện tại | Cảnh báo thiếu hàng và tổng quan cập nhật sau làm mới. |
| D04 | Kho → Tra cứu Serial | Tra serial còn kho, đã xuất và không tồn tại | Nguồn nhập, NCC, kho, trạng thái khớp chứng từ; serial lạ không lộ dữ liệu sai. |
| D05 | Kho → Kiểm kê & cách ly | Tạo phiếu kiểm kê đủ mọi dòng tồn (gồm dòng 0) + serial quét; thử thiếu dòng/trùng serial | Hợp lệ ở trạng thái chờ duyệt; sai/thiếu bị chặn. |
| D06 | Admin khác người kiểm | Duyệt/từ chối kiểm kê; thử tự duyệt hoặc đổi tồn sau khi đếm rồi mới duyệt | Duyệt hợp lệ cập nhật tồn/serial; tự duyệt và tồn đã biến động bị chặn. |
| D07 | Kho → Kiểm kê & cách ly | Cách ly hàng/serial lỗi; thử xuất chính hàng đó | Tồn khả dụng giảm ngay; không xuất được hàng cách ly. |
| D08 | Kho / Admin → Cách ly | Đề xuất `NHAP_LAI`/`THANH_LY`/`TIEU_HUY`, tải >= 1 ảnh + 1 biên bản, Admin khác duyệt rồi xử lý | Lưu lịch sử & chứng cứ; nhập lại cộng tồn, thanh lý/tiêu hủy giữ tồn đã trừ. |
| D09 | Admin → Quy tắc vận hành | Đổi ngưỡng ảnh/bảo hành lặp, quy tắc công & serial; reload | Lưu và áp dụng cho bản ghi mới; thủ kho không sửa được. |

### E. Hóa đơn, công nợ, bảo hành và đối soát
| ID | Vai trò / trang | Thao tác | Kết quả mong đợi |
|---|---|---|---|
| E01 | Lễ tân → phiếu hoàn thành | Ghi dịch vụ duyệt, lập hóa đơn; thử lập lần 2 | Tổng sau giảm đúng, chi tiết chốt không đổi; không lập trùng. |
| E02 | Lễ tân → Hóa đơn · thu tiền | Với phiếu demo D, thu 100.000đ còn lại; thử thu vượt / hoàn vượt | Công nợ về 0; thu/hoàn sai bị chặn. |
| E03 | Lễ tân → Bàn giao | Thử bàn giao khi thiếu hóa đơn/còn nợ; sau khi đủ điều kiện bàn giao | Chặn vượt điều kiện; chuyển `DA_TRA`, ghi lịch sử (bàn giao còn nợ cần người duyệt + lý do). |
| E04 | Lễ tân → Bảo hành khách | Tạo cam kết sau bàn giao, tiếp nhận khách quay lại, liên kết phiếu cùng thiết bị | Hạn bảo hành, lần quay lại và phiếu liên kết khớp; khách thấy ở cổng khách. |
| E05 | Admin / Lễ tân → Bảo hành | Tạo đến ngưỡng bảo hành lặp, thử chuyển trạng thái khi chưa duyệt; Admin khác duyệt/từ chối | Trước duyệt bị chặn; lưu quyết định, nguyên nhân sơ bộ, lý do. |
| E06 | Lễ tân → Bảo hành khách | Ghi phân tích nguyên nhân, bên chịu chi phí, chi phí dự kiến/thực tế; thử hoàn thành khi thiếu chi phí thực tế | Thiếu chi phí thực tế bị chặn; đủ thông tin mới hoàn thành. |
| E07 | Kho → Bảo hành NCC | Gửi hàng từ kho/khách, nhận kết quả, xử lý `NHAP_LAI`/`NHAP_THAY_THE`/`KHONG_NHAP` | Trừ/cộng tồn đúng nguồn; `NHAP_THAY_THE` qua phiếu nhập đã xác nhận, không cộng hai lần. |
| E08 | Kho → Hóa đơn đầu vào | Ghi hóa đơn cho phiếu nhập đã xác nhận (cả ca khớp và lệch MST/tiền) | Ca khớp đối chiếu ổn; ca lệch thành `CHENH_LECH` bắt buộc ghi chú. |
| E09 | Admin → Hóa đơn · thu tiền | Ghi số HĐĐT đã phát hành bên ngoài và điều chỉnh/thay thế/hủy | Tổng và chênh lệch hiện trong đối soát (không phát hành HĐ thật). |
| E10 | Admin `/finance` | Xem thiếu hóa đơn đầu vào/ra, công nợ, công chưa chi; ghi chi trả công | Số liệu khớp; không chi hai lần (và chặn chi lẻ công đã gom phiếu lương). |

### F. Kiểm tra chung
| ID | Thao tác | Kết quả mong đợi |
|---|---|---|
| F01 | Tải lại trang / đăng xuất rồi đăng nhập lại | Trạng thái, tiền, tồn kho vẫn khớp CSDL. |
| F02 | DevTools → Network | Request `/api` hợp lệ, không phát sinh 401/403/500 ngoài ca âm cố ý. |
| F03 | Bấm gửi/lưu 2 lần liên tiếp | Không sinh trùng phiếu nhập, hóa đơn, giao dịch hay chi trả. |
| F04 | Mở trực tiếp URL/Swagger bằng vai trò không đủ quyền | Backend từ chối (không chỉ ẩn UI). |
| F05 | Khởi động lại API rồi xem lại ảnh tiếp nhận & tài liệu thanh lý | Xem được bình thường (nhớ sao lưu hai thư mục `App_Data` cùng CSDL). |

---

## 3. Checklist 7 tình huống bắt buộc trên CSDL triển khai (trước nghiệm thu)

*(Nếu DB có hồ sơ bảo hành lặp bị từ chối trước 29/11/2026, sao lưu rồi chạy `database/SUA_BAO_HANH_LAP_TU_CHOI_20261129.sql` trước khi kiểm thử.)*

1. Bảo hành lặp được duyệt và từ chối; nhánh từ chối kết thúc hồ sơ kèm lý do.
2. KTV không được giao không đổi được trạng thái bảo hành; KTV được giao chỉ đổi bước kỹ thuật; Lễ tân/Admin quyết định và bàn giao.
3. Phiếu mới không có việc / còn việc đang làm / đã hoàn thành; kiểm tra nhánh tự tạo việc khi bắt đầu, nhánh có sẵn 1 việc chờ, nhánh nhiều thợ, quyền xem việc của KTV chính và chặn KTV ngoài tự tạo việc.
4. Nhập kho serial thiếu/trùng; mẫu số lượng bị gửi serial; xuất kho sai serial hoặc serial đã xuất.
5. Cách ly → tải ảnh/biên bản → Admin khác duyệt → thanh lý/tiêu hủy; đối chiếu chứng cứ và khoản thu thực tế ngoài hệ thống.
6. Tạo trên 300 phiếu/hóa đơn/công việc để xác nhận `GET /api/v3/chung-tu/doi-soat` vẫn tổng hợp đủ toàn DB và phân trang chính xác.
7. Hóa đơn đầu vào có MST nhà cung cấp thiếu/lệch; hóa đơn đầu ra thiếu chứng từ; ghi chi trả công kèm mã tham chiếu sau khi chi thực tế.

> **Lưu ý:** Các bộ test tự động nằm ở `_work/run_system_api_tests.ps1`, `_work/test_frontend_http.ps1` và `database_v3/tests/kiem_thu.ps1`. Chỉ chạy script SQL test khi chắc chắn được phép tạo/xóa CSDL test trên instance cục bộ; test tự động bổ trợ chứ không thay thế hoàn toàn ma trận kiểm thử nghiệp vụ trên.
