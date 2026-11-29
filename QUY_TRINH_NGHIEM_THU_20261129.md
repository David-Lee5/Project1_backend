# Quy trình kiểm soát trước nghiệm thu

Tài liệu này mô tả phạm vi chức năng và cách vận hành bản mã ngày 29/11/2026.
Nó không thay thế việc kiểm thử trên CSDL triển khai hoặc xác nhận nghiệp vụ của
người phụ trách kế toán và chủ sở hữu tài sản.

## Sửa chữa và bảo hành lặp

- Mỗi phiếu sửa mới đại diện cho một thiết bị. Lễ tân/Admin tạo ít nhất một công
  việc khi cần giao nhiều thợ. Với ca một thợ, lúc KTV chính chuyển phiếu từ
  `TIEP_NHAN` sang `DANG_SUA` sau khi khách duyệt báo giá, hệ thống tự tạo việc
  mặc định gắn số báo giá và ghi giờ bắt đầu trong cùng giao dịch. Nếu đã có đúng
  một việc chờ thuộc KTV chính, bước này bắt đầu việc đó; nhiều việc vẫn cần
  bắt đầu riêng để giữ đúng thời gian thực tế. KTV chính có thể tự ghi thêm việc
  cho mình khi phiếu đang sửa và báo giá mới nhất đã duyệt. Hạng mục làm thay đổi
  giá hoặc phạm vi đã duyệt phải được báo lại để khách đồng ý trước khi thực hiện.
  KTV chính nhìn thấy mọi việc trên phiếu, nhưng chỉ thao tác và xem tiền công
  của mình; việc giao thợ khác vẫn do Lễ tân/Admin điều phối. Mỗi việc hiện
  người làm, người ghi và thời điểm ghi. Phiếu tiếp nhận mới cần ít nhất một việc
  hoàn thành và không còn việc chờ hoặc đang làm mới được chuyển sang
  `HOAN_THANH`. Phiếu cũ trước khi áp dụng kiểm soát tiếp nhận được miễn yêu cầu
  có việc để tránh khóa dữ liệu cũ.
- Hồ sơ bảo hành lặp từ ngưỡng cấu hình chờ Admin khác người tiếp nhận duyệt.
  Quyết định `TU_CHOI` kết thúc hồ sơ với lý do. KTV chỉ được cập nhật bước kỹ
  thuật của hồ sơ mình được giao qua phiếu sửa lại hoặc công việc; việc chấp nhận,
  từ chối và bàn giao bảo hành thuộc Admin/Lễ tân.
- Trước khi hoàn thành bảo hành có phiếu sửa lại, cần phân tích nguyên nhân,
  chi phí thực tế và công việc sửa đã hoàn thành theo điều kiện của API.

## Serial và thanh lý

- API nhập kho đọc chính sách `theo_doi_serial` từ mẫu linh kiện. Mẫu theo dõi
  serial phải có đúng một serial cho mỗi đơn vị; mẫu quản lý số lượng không nhận
  serial; mẫu chưa có chính sách bị từ chối. Chính sách được kiểm lại trước khi
  xác nhận cả phiếu nháp cũ, để không cộng tồn từ dữ liệu không hợp lệ. Việc xuất
  kho và kiểm kê tiếp tục đối chiếu serial, kho và trạng thái trước khi ghi biến động.
- `Quản lý kho → Kiểm kê & cách ly` chỉ áp dụng cho **linh kiện thuộc tồn kho cửa
  hàng**. Thiết bị của khách không được thanh lý qua API vật tư. Nếu cửa hàng muốn
  xử lý thiết bị khách không đến lấy, phải chốt thỏa thuận với chủ sở hữu, cách
  lưu chứng cứ đồng ý và quy trình riêng trước khi xây chức năng đó.
- Thanh lý hoặc tiêu hủy vật tư cần đề xuất, ảnh, biên bản và Admin khác người
  lập duyệt. Giá trị thu về lưu trên hồ sơ; người phụ trách tài chính đối chiếu
  khoản thu thực tế ở sổ/chứng từ ngoài hệ thống. Trạng thái serial hiện dùng
  `THANH_LY` cho cả hai hướng; trường `huong_xu_ly` trên hồ sơ phân biệt chúng.

## Hóa đơn, thuế và trả công khi chưa tích hợp dịch vụ ngoài

1. **Quản lý và người phụ trách kế toán** xác nhận loại hình kinh doanh, phương
   pháp thuế, đơn vị hóa đơn điện tử và quy tắc trả công. Admin lưu thông tin
   tham chiếu tại `Quản lý kho → Quy tắc vận hành`. Các trường này không tự tính
   thuế hoặc chứng minh việc tuân thủ quy định.
2. **Hóa đơn đầu vào:** thủ kho nhập phiếu và serial, kiểm tra chứng từ gốc của
   nhà cung cấp rồi ghi số/ngày hóa đơn, mã số thuế, tiền hàng và tiền thuế tại
   `Hóa đơn đầu vào`. Nếu mã số thuế nhà cung cấp trong danh mục còn thiếu, API
   yêu cầu cập nhật danh mục trước khi ghi hóa đơn. Mã số thuế khác danh mục
   hoặc tiền hàng khác giá trị nhập kho được đánh dấu `CHENH_LECH` và yêu cầu
   ghi lý do. Trạng thái `KHOP` chỉ là đối chiếu dữ liệu nội bộ.
3. **Hóa đơn đầu ra:** lễ tân lập hóa đơn nội bộ và ghi thu/hoàn tiền trên phiếu.
   Người được giao phát hành hóa đơn điện tử ở dịch vụ bên ngoài, kiểm tra kết
   quả, giao chứng từ cho khách. Admin ghi số hóa đơn, ngày phát hành, mã tra cứu
   và tổng tiền ở `Đối chiếu hóa đơn điện tử đầu ra`. Việc hủy/thay thế/điều
   chỉnh phải thực hiện trên dịch vụ phát hành trước khi ghi lại trong ứng dụng.
4. **Đối soát:** Admin xử lý phiếu nhập thiếu hóa đơn, hóa đơn đầu vào lệch,
   hóa đơn ra thiếu chứng từ, công nợ và công thợ chưa chi. `GET
   /api/v3/chung-tu/doi-soat` trả tổng hợp trên toàn bộ CSDL, các bảng phân trang
   bằng `phieuNhapPage`, `hoaDonRaPage`, `bangCongPage`, `pageSize` (tối đa 100).
   Đối chiếu số thu/chi với ngân hàng, tiền mặt và chứng từ gốc. Khoản thu thanh
   lý hiện chưa cộng vào đối soát thu tiền sửa chữa.
5. **Trả công:** KTV hoàn thành việc rồi đề xuất. Admin khác người làm duyệt
   theo quy tắc đã thống nhất. Người có trách nhiệm chi trả thực tế bên ngoài
   hệ thống, giữ chứng từ; sau đó Admin ghi phương thức và mã tham chiếu.
   Bảng công trong ứng dụng chưa phải bảng lương hoặc phép tính khấu trừ thuế.

Văn bản nhà nước về hóa đơn điện tử cần đối chiếu khi chọn nhà cung cấp và thiết
kế tích hợp tại thời điểm 29/11/2026: [Nghị định 254/2026/NĐ-CP](https://vanban.chinhphu.vn/?classid=0&docid=218689&pageid=27160)
và [Thông tư 91/2026/TT-BTC](https://vanban.chinhphu.vn/?classid=1&docid=219006&orggroupid=4&pageid=27160).
Ứng dụng hiện chưa phát hành, ký số hoặc xác minh hóa đơn với dịch vụ/cơ quan thuế.

## Tình huống cần chạy trên CSDL triển khai

Trước khi thử bản sửa trên CSDL đã có dữ liệu, sao lưu CSDL và chạy
`database/SUA_BAO_HANH_LAP_TU_CHOI_20261129.sql` để khép các hồ sơ lặp đã bị từ
chối nhưng còn ở trạng thái tiếp nhận. Script chỉ sửa dữ liệu, không đổi lược đồ.

1. Bảo hành lặp được duyệt và từ chối; nhánh từ chối kết thúc hồ sơ và hiện lý do.
2. KTV không được giao không đổi được trạng thái bảo hành; KTV được giao chỉ đổi
   được bước kỹ thuật; Lễ tân/Admin xử lý quyết định và bàn giao.
3. Phiếu sửa mới không có việc, còn việc đang làm, và có việc hoàn thành.
   Kiểm tra thêm nhánh bắt đầu một lần tự tạo việc, nhánh đã có một việc chờ,
   nhánh nhiều thợ, quyền xem việc của thợ chính và KTV không được giao cố tạo việc.
4. Nhập kho mẫu theo serial thiếu/trùng serial; mẫu theo số lượng bị gửi serial;
   xuất kho sai serial hoặc serial đã xuất.
5. Cách ly, tải ảnh/biên bản, duyệt bởi người khác, thanh lý/tiêu hủy; đối chiếu
   chứng cứ và khoản tiền thực nhận ở hệ thống tài chính ngoài.
6. Tạo trên 300 phiếu/hóa đơn/công việc để xác nhận tổng hợp vẫn đủ và bảng
   phân trang đúng.
7. Hóa đơn đầu vào có mã số thuế nhà cung cấp thiếu/khác; hóa đơn đầu ra thiếu
   chứng từ; ghi chi trả công với mã tham chiếu sau khi thực tế đã chi.
