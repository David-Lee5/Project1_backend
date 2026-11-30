-- Chạy một lần sau khi sao lưu CSDL V3 để khép các hồ sơ bảo hành lặp đã bị
-- từ chối trước bản sửa ngày 29/11/2026. Script có thể chạy lại an toàn.
SET XACT_ABORT ON;
BEGIN TRANSACTION;

UPDATE p
SET p.trang_thai = 'TU_CHOI',
    p.ket_luan = LEFT(COALESCE(NULLIF(LTRIM(RTRIM(a.ly_do_quyet_dinh)), N''),
        N'Bảo hành lặp lại không được duyệt.'), 1000)
FROM dbo.phieu_bao_hanh AS p
JOIN dbo.duyet_bao_hanh_lap AS a ON a.phieu_bao_hanh_id = p.id
WHERE a.trang_thai = 'TU_CHOI'
  AND p.trang_thai = 'TIEP_NHAN';

SELECT @@ROWCOUNT AS so_ho_so_da_khep;
COMMIT TRANSACTION;
