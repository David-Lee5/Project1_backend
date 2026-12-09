using System.Data;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RepairSystem.Model.ScaffoldV3.Entities;
using RepairSystem.Service.DTOs;
using RepairSystem.Service.Helpers;

namespace RepairSystem.Controllers.V3;

[ApiController]
[Route("api/v3/cong-viec-sua-chua")]
[Authorize(Roles = Roles.Admin + "," + Roles.LeTan + "," + Roles.KyThuatVien)]
public sealed class CongViecSuaChuaController(RepairDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> DanhSach([FromQuery] long? phieuId, [FromQuery] long? phieuBaoHanhId)
    {
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();
        var q = db.CongViecSuaChuas.AsNoTracking().Include(x => x.VatTu).AsQueryable();
        if (phieuId.HasValue) q = q.Where(x => x.PhieuId == phieuId);
        if (phieuBaoHanhId.HasValue) q = q.Where(x => x.PhieuBaoHanhId == phieuBaoHanhId);
        if (User.IsInRole(Roles.KyThuatVien) && !User.IsInRole(Roles.Admin)
            && !User.IsInRole(Roles.LeTan))
            q = q.Where(x => x.KyThuatVienId == actor || db.PhieuSuaChuas.Any(p =>
                p.Id == x.PhieuId && p.KyThuatVienId == actor));
        var rows = await q.OrderByDescending(x => x.TaoLuc).Take(300).ToListAsync();
        var employeeIds = rows.SelectMany(x => new[] { x.KyThuatVienId, x.TaoBoiId }).Distinct().ToArray();
        var employeeNames = await db.NhanViens.AsNoTracking().Where(x => employeeIds.Contains(x.Id))
            .Select(x => new { x.Id, x.HoTen }).ToDictionaryAsync(x => x.Id, x => x.HoTen);
        var showAllPay = User.IsInRole(Roles.Admin);
        var showOwnPay = User.IsInRole(Roles.KyThuatVien);
        return Ok(ApiResponse<object>.SuccessResponse(rows.Select(x => {
            var canSeePay = showAllPay || (showOwnPay && x.KyThuatVienId == actor);
            return new {
            x.Id, x.PhieuId, x.PhieuBaoHanhId, x.MoTa, x.KyThuatVienId,
            TenKyThuatVien = employeeNames.GetValueOrDefault(x.KyThuatVienId),
            TenNguoiGhi = employeeNames.GetValueOrDefault(x.TaoBoiId),
            LaCuaToi = x.KyThuatVienId == actor,
            x.TrangThai, x.TaoBoiId, x.TaoLuc, x.BatDauLuc, x.HoanThanhLuc,
            x.KetQua, VatTu = x.VatTu.Select(v => v.ChiTietXuatKhoId),
            CongDeXuat = canSeePay ? x.CongDeXuat : null,
            CongDuyet = canSeePay ? x.CongDuyet : null,
            CongDuyetBoiId = canSeePay ? x.CongDuyetBoiId : null,
            CongDuyetLuc = canSeePay ? x.CongDuyetLuc : null,
            LyDoDuyetCong = canSeePay ? x.LyDoDuyetCong : null,
            ChiTraLuc = canSeePay ? x.ChiTraLuc : null,
            MaThamChieuChiTra = canSeePay ? x.MaThamChieuChiTra : null
            };
        })));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin + "," + Roles.LeTan + "," + Roles.KyThuatVien)]
    public async Task<IActionResult> Tao([FromBody] TaoCongViecRequest req)
    {
        var selfCreate = User.IsInRole(Roles.KyThuatVien)
            && !User.IsInRole(Roles.Admin) && !User.IsInRole(Roles.LeTan);
        if (req.PhieuId <= 0 || (selfCreate ? req.KyThuatVienId < 0 : req.KyThuatVienId <= 0)
            || string.IsNullOrWhiteSpace(req.MoTa) || req.MoTa.Length > 500)
            return BadRequest(ApiResponse<object>.ErrorResponse("Cần phiếu, kỹ thuật viên và mô tả công việc."));
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var ticket = await db.PhieuSuaChuas.AsNoTracking().FirstOrDefaultAsync(x => x.Id == req.PhieuId);
        if (ticket == null || ticket.TrangThai is "DA_TRA" or "HUY" or "HOAN_THANH")
            return Conflict(ApiResponse<object>.ErrorResponse("Phiếu không còn nhận công việc mới."));
        if (selfCreate && ticket.KyThuatVienId != actor)
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse<object>.ErrorResponse("Bạn chỉ được ghi công việc trên phiếu mình phụ trách."));
        if (selfCreate && req.KyThuatVienId > 0 && req.KyThuatVienId != actor)
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse<object>.ErrorResponse("Chỉ người điều phối được giao việc cho thợ khác."));
        if (selfCreate && ticket.TrangThai is not ("DANG_SUA" or "CHO_LINH_KIEN"))
            return Conflict(ApiResponse<object>.ErrorResponse("Hãy bắt đầu sửa sau khi khách duyệt báo giá trước khi ghi việc."));
        if (selfCreate && await db.BaoGia.AsNoTracking().Where(x => x.PhieuId == req.PhieuId)
            .OrderByDescending(x => x.PhienBan).ThenByDescending(x => x.Id)
            .Select(x => x.TrangThai).FirstOrDefaultAsync() != "DA_DUYET")
            return Conflict(ApiResponse<object>.ErrorResponse("Báo giá mới nhất chưa được khách đồng ý."));
        var technicianId = selfCreate ? actor.Value : req.KyThuatVienId;
        if (!await db.KyThuatViens.AsNoTracking().AnyAsync(x => x.NhanVienId == technicianId
            && x.NhanVien.DeletedAt == null && x.NhanVien.TaiKhoan.HoatDong))
            return BadRequest(ApiResponse<object>.ErrorResponse("Kỹ thuật viên không hoạt động."));
        var warrantyId = selfCreate
            ? await db.PhieuBaoHanhs.AsNoTracking().Where(x => x.PhieuSuaBaoHanhId == req.PhieuId
                && x.TrangThai != "TU_CHOI" && x.TrangThai != "DA_TRA")
                .OrderByDescending(x => x.Id)
                .Select(x => (long?)x.Id).FirstOrDefaultAsync()
            : req.PhieuBaoHanhId;
        if (selfCreate && req.PhieuBaoHanhId.HasValue && req.PhieuBaoHanhId != warrantyId)
            return BadRequest(ApiResponse<object>.ErrorResponse("Hồ sơ bảo hành không thuộc phiếu sửa lại này."));
        if (warrantyId.HasValue && !await db.PhieuBaoHanhs.AsNoTracking().AnyAsync(x =>
            x.Id == warrantyId && (x.PhieuGocId == req.PhieuId || x.PhieuSuaBaoHanhId == req.PhieuId)))
            return BadRequest(ApiResponse<object>.ErrorResponse("Hồ sơ bảo hành không liên kết với phiếu sửa này."));
        var row = new CongViecSuaChua {
            PhieuId = req.PhieuId, PhieuBaoHanhId = warrantyId,
            MoTa = req.MoTa.Trim(), KyThuatVienId = technicianId,
            TrangThai = "CHO_LAM", TaoBoiId = actor.Value, TaoLuc = DateTime.UtcNow
        };
        db.CongViecSuaChuas.Add(row);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(ApiResponse<object>.SuccessResponse(new { row.Id, row.TrangThai }));
    }

    [HttpPost("{id:long}/huy")]
    [Authorize(Roles = Roles.Admin + "," + Roles.LeTan)]
    public async Task<IActionResult> Huy(long id, [FromBody] HuyCongViecRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.LyDo) || req.LyDo.Length > 500)
            return BadRequest(ApiResponse<object>.ErrorResponse("Cần lý do hủy công việc."));
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var row = await db.CongViecSuaChuas.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return NotFound();
        if (row.TrangThai is not ("CHO_LAM" or "DANG_LAM") || row.CongDeXuat != null)
            return Conflict(ApiResponse<object>.ErrorResponse("Chỉ hủy việc chưa hoàn thành và chưa đề xuất công."));
        row.TrangThai = "HUY";
        row.KetQua = $"Hủy: {req.LyDo.Trim()}";
        db.AuditLogs.Add(new AuditLog {
            Bang = "cong_viec_sua_chua", BanGhiId = id, HanhDong = "HUY",
            DuLieuMoi = JsonSerializer.Serialize(new { LyDo = req.LyDo.Trim(), NguoiHuyId = actor }),
            NguoiThucHienId = User.GetTaiKhoanId()
        });
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(ApiResponse<object>.SuccessResponse(new { row.Id, row.TrangThai }));
    }

    [HttpPost("{id:long}/bat-dau")]
    [Authorize(Roles = Roles.KyThuatVien)]
    public async Task<IActionResult> BatDau(long id)
    {
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var row = await db.CongViecSuaChuas.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return NotFound();
        if (row.KyThuatVienId != actor) return Forbid();
        if (row.TrangThai != "CHO_LAM")
            return Conflict(ApiResponse<object>.ErrorResponse("Công việc không còn ở trạng thái chờ làm."));
        var ticket = await db.PhieuSuaChuas.AsNoTracking().FirstAsync(x => x.Id == row.PhieuId);
        if (ticket.TrangThai != "DANG_SUA")
            return Conflict(ApiResponse<object>.ErrorResponse("Phiếu phải ở trạng thái đang sửa."));
        row.TrangThai = "DANG_LAM";
        row.BatDauLuc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(ApiResponse<object>.SuccessResponse(new { row.Id, row.TrangThai }));
    }

    [HttpPost("{id:long}/hoan-thanh")]
    [Authorize(Roles = Roles.KyThuatVien)]
    public async Task<IActionResult> HoanThanh(long id, [FromBody] HoanThanhCongViecRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.KetQua) || req.KetQua.Length > 1000
            || (req.ChiTietXuatKhoIds?.Count ?? 0) > 50
            || (req.ChiTietXuatKhoIds?.Distinct().Count() ?? 0) != (req.ChiTietXuatKhoIds?.Count ?? 0))
            return BadRequest(ApiResponse<object>.ErrorResponse("Kết quả hoặc danh sách linh kiện không hợp lệ."));
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var row = await db.CongViecSuaChuas.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return NotFound();
        if (row.KyThuatVienId != actor) return Forbid();
        if (row.TrangThai != "DANG_LAM")
            return Conflict(ApiResponse<object>.ErrorResponse("Công việc chưa bắt đầu hoặc đã kết thúc."));
        var ticket = await db.PhieuSuaChuas.AsNoTracking().FirstAsync(x => x.Id == row.PhieuId);
        if (ticket.TrangThai is not ("DANG_SUA" or "CHO_LINH_KIEN"))
            return Conflict(ApiResponse<object>.ErrorResponse("Phiếu không còn ở giai đoạn sửa."));
        var ids = req.ChiTietXuatKhoIds ?? [];
        if (ids.Count > 0)
        {
            var issued = await db.ChiTietXuatKhos.AsNoTracking().Where(x =>
                ids.Contains(x.Id) && x.PhieuId == row.PhieuId)
                .Select(x => new { x.Id, x.SoLuongXuat }).ToListAsync();
            var returned = await db.TraLinhKienKhos.AsNoTracking()
                .Where(x => ids.Contains(x.ChiTietXuatKhoId))
                .GroupBy(x => x.ChiTietXuatKhoId)
                .Select(g => new { Id = g.Key, Quantity = g.Sum(x => x.SoLuong) }).ToListAsync();
            if (issued.Count != ids.Count || issued.Any(x => x.SoLuongXuat <=
                    (returned.FirstOrDefault(r => r.Id == x.Id)?.Quantity ?? 0))
                || await db.CongViecVatTus.AsNoTracking()
                .AnyAsync(x => ids.Contains(x.ChiTietXuatKhoId)))
                return Conflict(ApiResponse<object>.ErrorResponse(
                    "Linh kiện không thuộc phiếu, đã trả hết hoặc đã gắn công việc khác."));
            foreach (var partId in ids)
                db.CongViecVatTus.Add(new CongViecVatTu {
                    CongViecId = id, ChiTietXuatKhoId = partId });
        }
        row.KetQua = req.KetQua.Trim();
        row.HoanThanhLuc = DateTime.UtcNow;
        row.TrangThai = "HOAN_THANH";
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(ApiResponse<object>.SuccessResponse(new { row.Id, row.TrangThai }));
    }

    [HttpPost("{id:long}/de-xuat-cong")]
    [Authorize(Roles = Roles.KyThuatVien)]
    public async Task<IActionResult> DeXuatCong(long id, [FromBody] DeXuatCongRequest req)
    {
        if (req.SoTien < 0 || req.SoTien > 999_999_999_999.99m)
            return BadRequest(ApiResponse<object>.ErrorResponse("Số tiền công không hợp lệ."));
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();
        var row = await db.CongViecSuaChuas.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return NotFound();
        if (row.KyThuatVienId != actor) return Forbid();
        if (row.TrangThai != "HOAN_THANH" || row.CongDuyet != null)
            return Conflict(ApiResponse<object>.ErrorResponse("Công việc chưa hoàn thành hoặc đã duyệt công."));
        row.CongDeXuat = req.SoTien;
        row.CongDeXuatBoiId = actor;
        await db.SaveChangesAsync();
        return Ok(ApiResponse<object>.SuccessResponse(new { row.Id, row.CongDeXuat }));
    }

    [HttpPost("{id:long}/duyet-cong")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DuyetCong(long id, [FromBody] DuyetCongRequest req)
    {
        if (req.SoTien < 0 || req.SoTien > 999_999_999_999.99m
            || string.IsNullOrWhiteSpace(req.LyDo) || req.LyDo.Length > 500)
            return BadRequest(ApiResponse<object>.ErrorResponse("Cần số công được duyệt và lý do."));
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var row = await db.CongViecSuaChuas.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return NotFound();
        if (row.TrangThai != "HOAN_THANH" || row.CongDeXuat == null || row.CongDuyet != null)
            return Conflict(ApiResponse<object>.ErrorResponse("Chưa có đề xuất công hợp lệ hoặc đã duyệt."));
        if (row.CongDeXuatBoiId == actor || row.KyThuatVienId == actor)
            return Conflict(ApiResponse<object>.ErrorResponse("Người đề xuất hoặc người làm không được tự duyệt công."));
        row.CongDuyet = req.SoTien;
        row.CongDuyetBoiId = actor;
        row.CongDuyetLuc = DateTime.UtcNow;
        row.LyDoDuyetCong = req.LyDo.Trim();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(ApiResponse<object>.SuccessResponse(new { row.Id, row.CongDuyet }));
    }

    [HttpPost("{id:long}/chi-tra")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ChiTra(long id, [FromBody] ChiTraCongRequest req)
    {
        if (req.PhuongThuc is not ("TIEN_MAT" or "CHUYEN_KHOAN")
            || string.IsNullOrWhiteSpace(req.MaThamChieu) || req.MaThamChieu.Length > 100)
            return BadRequest(ApiResponse<object>.ErrorResponse("Cần phương thức và mã chứng từ chi trả."));
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var row = await db.CongViecSuaChuas.FirstOrDefaultAsync(x => x.Id == id);
        if (row == null) return NotFound();
        if (row.CongDuyet == null || row.ChiTraLuc != null)
            return Conflict(ApiResponse<object>.ErrorResponse("Công chưa duyệt hoặc đã ghi chi trả."));
        if (row.PhieuLuongId != null)
            return Conflict(ApiResponse<object>.ErrorResponse(
                $"Công việc này đã được gom vào phiếu lương #{row.PhieuLuongId}. Hãy chi trả qua bảng lương tháng để tránh chi trùng."));
        row.ChiTraLuc = DateTime.UtcNow;
        row.ChiTraBoiId = actor;
        row.PhuongThucChiTra = req.PhuongThuc;
        row.MaThamChieuChiTra = req.MaThamChieu.Trim();
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(ApiResponse<object>.SuccessResponse(new { row.Id, row.ChiTraLuc }));
    }
}

public sealed record TaoCongViecRequest(long PhieuId, long KyThuatVienId,
    long? PhieuBaoHanhId, string? MoTa);
public sealed record HoanThanhCongViecRequest(string? KetQua, List<long>? ChiTietXuatKhoIds);
public sealed record DeXuatCongRequest(decimal SoTien);
public sealed record DuyetCongRequest(decimal SoTien, string? LyDo);
public sealed record ChiTraCongRequest(string? PhuongThuc, string? MaThamChieu);
public sealed record HuyCongViecRequest(string? LyDo);
