using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RepairSystem.Model.ScaffoldV3.Entities;
using RepairSystem.Service.DTOs;
using RepairSystem.Service.Helpers;

namespace RepairSystem.Controllers.V3;

[ApiController]
[Route("api/v3/luong")]
[Authorize(Roles = Roles.NhanVien)]
public sealed class LuongController(RepairDbContext db) : ControllerBase
{
    private const decimal TyLeBaoHiemNld = 0.105m; // 8% BHXH + 1.5% BHYT + 1% BHTN
    private const decimal GiamTruBanThan = 11_000_000m;
    private const decimal GiamTruNguoiPhuThuoc = 4_400_000m;

    // =========================================================================
    // 1. CẤU HÌNH LƯƠNG NHÂN VIÊN (ADMIN)
    // =========================================================================

    [HttpGet("cau-hinh")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DanhSachCauHinh()
    {
        var staff = await db.NhanViens.AsNoTracking()
            .Where(x => x.DeletedAt == null)
            .OrderBy(x => x.HoTen)
            .Select(x => new { x.Id, x.MaNv, x.HoTen, x.SoDienThoai, x.Email, x.ChucVu })
            .ToListAsync();

        var configs = await db.CauHinhLuongNhanViens.AsNoTracking()
            .ToDictionaryAsync(x => x.NhanVienId);

        var data = staff.Select(nv =>
        {
            configs.TryGetValue(nv.Id, out var cfg);
            return new
            {
                NhanVienId = nv.Id,
                nv.MaNv,
                nv.HoTen,
                nv.SoDienThoai,
                nv.Email,
                nv.ChucVu,
                DaCauHinh = cfg != null,
                LuongCoBan = cfg?.LuongCoBan ?? 0m,
                PhuCapChucVu = cfg?.PhuCapChucVu ?? 0m,
                PhuCapKhac = cfg?.PhuCapKhac ?? 0m,
                NgayCongChuan = cfg?.NgayCongChuan ?? 26m,
                CoDongBaoHiem = cfg?.CoDongBaoHiem ?? false,
                MucLuongDongBh = cfg?.MucLuongDongBh ?? 0m,
                TuTinhThueTncn = cfg?.TuTinhThueTncn ?? false,
                SoNguoiPhuThuoc = cfg?.SoNguoiPhuThuoc ?? 0,
                SoTaiKhoan = cfg?.SoTaiKhoan,
                TenNganHang = cfg?.TenNganHang,
                GhiChu = cfg?.GhiChu,
                CapNhatLuc = cfg?.CapNhatLuc
            };
        });

        return Ok(ApiResponse<object>.SuccessResponse(data));
    }

    [HttpPut("cau-hinh/{nhanVienId:long}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> LuuCauHinh(long nhanVienId, [FromBody] CauHinhLuongRequest req)
    {
        if (req.LuongCoBan < 0 || req.PhuCapChucVu < 0 || req.PhuCapKhac < 0 || req.MucLuongDongBh < 0)
            return BadRequest(ApiResponse<object>.ErrorResponse("Các khoản tiền lương và phụ cấp không được âm."));
        if (req.NgayCongChuan <= 0 || req.NgayCongChuan > 31)
            return BadRequest(ApiResponse<object>.ErrorResponse("Ngày công chuẩn phải lớn hơn 0 và không quá 31."));
        if (req.SoNguoiPhuThuoc < 0 || req.SoNguoiPhuThuoc > 20)
            return BadRequest(ApiResponse<object>.ErrorResponse("Số người phụ thuộc không hợp lệ."));
        if (req.SoTaiKhoan?.Trim().Length > 50 || req.TenNganHang?.Trim().Length > 150 || req.GhiChu?.Trim().Length > 500)
            return BadRequest(ApiResponse<object>.ErrorResponse("Thông tin tài khoản ngân hàng hoặc ghi chú quá dài."));

        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();

        var exists = await db.NhanViens.AsNoTracking().AnyAsync(x => x.Id == nhanVienId && x.DeletedAt == null);
        if (!exists)
            return NotFound(ApiResponse<object>.ErrorResponse($"Không tìm thấy nhân viên id={nhanVienId}."));

        var row = await db.CauHinhLuongNhanViens.FirstOrDefaultAsync(x => x.NhanVienId == nhanVienId);
        if (row == null)
        {
            row = new CauHinhLuongNhanVien { NhanVienId = nhanVienId };
            db.CauHinhLuongNhanViens.Add(row);
        }

        row.LuongCoBan = req.LuongCoBan;
        row.PhuCapChucVu = req.PhuCapChucVu;
        row.PhuCapKhac = req.PhuCapKhac;
        row.NgayCongChuan = req.NgayCongChuan;
        row.CoDongBaoHiem = req.CoDongBaoHiem;
        row.MucLuongDongBh = req.CoDongBaoHiem
            ? (req.MucLuongDongBh > 0 ? req.MucLuongDongBh : req.LuongCoBan)
            : 0m;
        row.TuTinhThueTncn = req.TuTinhThueTncn;
        row.SoNguoiPhuThuoc = req.SoNguoiPhuThuoc;
        row.SoTaiKhoan = NullIfBlank(req.SoTaiKhoan);
        row.TenNganHang = NullIfBlank(req.TenNganHang);
        row.GhiChu = NullIfBlank(req.GhiChu);
        row.NguoiCapNhatId = actor;
        row.CapNhatLuc = DateTime.UtcNow;

        await db.SaveChangesAsync();
        return Ok(ApiResponse<object>.SuccessResponse(row, "Đã lưu cấu hình lương nhân viên."));
    }

    // =========================================================================
    // 2. KỲ LƯƠNG & BẢNG LƯƠNG THÁNG (ADMIN)
    // =========================================================================

    [HttpGet("ky-luong")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DanhSachKyLuong()
    {
        var periods = await db.KyLuongs.AsNoTracking()
            .OrderByDescending(x => x.Nam)
            .ThenByDescending(x => x.Thang)
            .Take(60)
            .ToListAsync();

        var periodIds = periods.Select(x => x.Id).ToArray();
        var stats = await db.PhieuLuongs.AsNoTracking()
            .Where(x => periodIds.Contains(x.KyLuongId))
            .GroupBy(x => x.KyLuongId)
            .Select(g => new
            {
                KyLuongId = g.Key,
                SoNhanVien = g.Count(),
                DaChi = g.Count(x => x.TrangThaiChiTra == "DA_CHI"),
                TongTienCongKtv = g.Sum(x => x.TienCongSuaChua),
                TongThucLinh = g.Sum(x => x.ThucLinh)
            })
            .ToDictionaryAsync(x => x.KyLuongId);

        var actorIds = periods
            .SelectMany(x => new[] { x.NguoiTaoId, x.NguoiDuyetId ?? 0L })
            .Where(id => id > 0)
            .Distinct()
            .ToArray();
        var actorNames = await db.NhanViens.AsNoTracking()
            .Where(x => actorIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.HoTen);

        var data = periods.Select(p =>
        {
            stats.TryGetValue(p.Id, out var st);
            return new
            {
                p.Id,
                p.Thang,
                p.Nam,
                p.TrangThai,
                p.TongQuyLuong,
                SoNhanVien = st?.SoNhanVien ?? 0,
                SoDaChi = st?.DaChi ?? 0,
                SoChuaChi = (st?.SoNhanVien ?? 0) - (st?.DaChi ?? 0),
                TongTienCongKtv = st?.TongTienCongKtv ?? 0m,
                TenNguoiTao = actorNames.GetValueOrDefault(p.NguoiTaoId),
                p.TaoLuc,
                TenNguoiDuyet = p.NguoiDuyetId.HasValue ? actorNames.GetValueOrDefault(p.NguoiDuyetId.Value) : null,
                p.DuyetLuc,
                p.GhiChu
            };
        });

        return Ok(ApiResponse<object>.SuccessResponse(data));
    }

    [HttpPost("ky-luong")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> TaoKyLuong([FromBody] TaoKyLuongRequest req)
    {
        if (req.Thang is < 1 or > 12 || req.Nam is < 2020 or > 2100)
            return BadRequest(ApiResponse<object>.ErrorResponse("Tháng hoặc năm không hợp lệ."));
        if (req.GhiChu?.Trim().Length > 500)
            return BadRequest(ApiResponse<object>.ErrorResponse("Ghi chú tối đa 500 ký tự."));

        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        if (await db.KyLuongs.AnyAsync(x => x.Thang == req.Thang && x.Nam == req.Nam))
            return Conflict(ApiResponse<object>.ErrorResponse($"Kỳ lương tháng {req.Thang:D2}/{req.Nam} đã tồn tại."));

        var staff = await db.NhanViens.AsNoTracking()
            .Where(x => x.DeletedAt == null)
            .OrderBy(x => x.HoTen)
            .ToListAsync();
        if (staff.Count == 0)
            return Conflict(ApiResponse<object>.ErrorResponse("Không có nhân viên đang hoạt động để tạo bảng lương."));

        var configs = await db.CauHinhLuongNhanViens.AsNoTracking()
            .ToDictionaryAsync(x => x.NhanVienId);

        var now = DateTime.UtcNow;
        var kyLuong = new KyLuong
        {
            Thang = req.Thang,
            Nam = req.Nam,
            TrangThai = "NHAP",
            TongQuyLuong = 0m,
            NguoiTaoId = actor.Value,
            TaoLuc = now,
            GhiChu = NullIfBlank(req.GhiChu)
        };
        db.KyLuongs.Add(kyLuong);
        await db.SaveChangesAsync();

        var payslips = new List<PhieuLuong>();
        foreach (var nv in staff)
        {
            configs.TryGetValue(nv.Id, out var cfg);
            var ngayChuan = cfg?.NgayCongChuan ?? 26m;
            var phieu = new PhieuLuong
            {
                KyLuongId = kyLuong.Id,
                NhanVienId = nv.Id,
                ChucVuSnapshot = nv.ChucVu,
                NgayCongChuan = ngayChuan,
                NgayCongThucTe = ngayChuan,
                LuongCoBan = cfg?.LuongCoBan ?? 0m,
                PhuCapChucVu = cfg?.PhuCapChucVu ?? 0m,
                PhuCapKhac = cfg?.PhuCapKhac ?? 0m,
                Thuong = 0m,
                PhatKhauTru = 0m,
                TamUng = 0m,
                TrangThaiChiTra = "CHUA_CHI",
                CapNhatLuc = now
            };
            payslips.Add(phieu);
            db.PhieuLuongs.Add(phieu);
        }
        await db.SaveChangesAsync();

        // Gom công KTV đã duyệt và chưa chi trả tính đến hết tháng kỳ lương
        var nextMonthStartUtc = new DateTime(req.Nam, req.Thang, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);
        var eligibleJobs = await db.CongViecSuaChuas
            .Where(x => x.TrangThai == "HOAN_THANH"
                && x.CongDuyet != null
                && x.ChiTraLuc == null
                && x.PhieuLuongId == null
                && (x.CongDuyetLuc ?? x.HoanThanhLuc ?? x.TaoLuc) < nextMonthStartUtc)
            .ToListAsync();

        var payslipByNv = payslips.ToDictionary(x => x.NhanVienId);
        foreach (var job in eligibleJobs)
        {
            if (payslipByNv.TryGetValue(job.KyThuatVienId, out var phieu))
            {
                job.PhieuLuongId = phieu.Id;
                phieu.TienCongSuaChua += job.CongDuyet ?? 0m;
                phieu.SoViecSuaChua += 1;
            }
        }

        foreach (var phieu in payslips)
        {
            configs.TryGetValue(phieu.NhanVienId, out var cfg);
            RecalculatePayslip(phieu, cfg, overrideBaoHiem: null, overrideThueTncn: null);
        }

        kyLuong.TongQuyLuong = payslips.Sum(x => x.ThucLinh);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(ApiResponse<object>.SuccessResponse(new
        {
            kyLuong.Id,
            kyLuong.Thang,
            kyLuong.Nam,
            kyLuong.TrangThai,
            kyLuong.TongQuyLuong,
            SoNhanVien = payslips.Count
        }, $"Đã tạo bảng lương tháng {req.Thang:D2}/{req.Nam}."));
    }

    [HttpGet("ky-luong/{id:long}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ChiTietKyLuong(long id)
    {
        var kyLuong = await db.KyLuongs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (kyLuong == null)
            return NotFound(ApiResponse<object>.ErrorResponse($"Không tìm thấy kỳ lương id={id}."));

        var payslips = await db.PhieuLuongs.AsNoTracking()
            .Where(x => x.KyLuongId == id)
            .OrderBy(x => x.Id)
            .ToListAsync();

        var nvIds = payslips.Select(x => x.NhanVienId)
            .Concat(new[] { kyLuong.NguoiTaoId, kyLuong.NguoiDuyetId ?? 0L })
            .Where(x => x > 0)
            .Distinct()
            .ToArray();

        var staffMap = await db.NhanViens.AsNoTracking()
            .Where(x => nvIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => new { x.MaNv, x.HoTen, x.SoDienThoai, x.ChucVu });

        var configMap = await db.CauHinhLuongNhanViens.AsNoTracking()
            .Where(x => nvIds.Contains(x.NhanVienId))
            .ToDictionaryAsync(x => x.NhanVienId);

        var payslipIds = payslips.Select(x => x.Id).ToArray();
        var linkedJobs = await db.CongViecSuaChuas.AsNoTracking()
            .Where(x => x.PhieuLuongId != null && payslipIds.Contains(x.PhieuLuongId.Value))
            .OrderByDescending(x => x.CongDuyetLuc ?? x.HoanThanhLuc)
            .Select(x => new
            {
                x.Id,
                x.PhieuId,
                x.MoTa,
                x.CongDuyet,
                x.CongDuyetLuc,
                x.ChiTraLuc,
                x.PhieuLuongId
            })
            .ToListAsync();

        var jobsByPayslip = linkedJobs
            .GroupBy(x => x.PhieuLuongId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var items = payslips.Select(p =>
        {
            staffMap.TryGetValue(p.NhanVienId, out var nv);
            configMap.TryGetValue(p.NhanVienId, out var cfg);
            jobsByPayslip.TryGetValue(p.Id, out var jobs);
            return new
            {
                p.Id,
                p.KyLuongId,
                p.NhanVienId,
                MaNv = nv?.MaNv,
                HoTen = nv?.HoTen ?? $"NV #{p.NhanVienId}",
                SoDienThoai = nv?.SoDienThoai,
                ChucVu = p.ChucVuSnapshot,
                p.NgayCongChuan,
                p.NgayCongThucTe,
                p.LuongCoBan,
                p.LuongTheoNgayCong,
                p.PhuCapChucVu,
                p.PhuCapKhac,
                p.TienCongSuaChua,
                p.SoViecSuaChua,
                p.Thuong,
                p.KhauTruBaoHiem,
                p.ThueTncn,
                p.PhatKhauTru,
                p.TamUng,
                p.ThucLinh,
                p.TrangThaiChiTra,
                p.PhuongThucChiTra,
                p.MaThamChieuChiTra,
                p.ChiTraLuc,
                p.GhiChu,
                SoTaiKhoan = cfg?.SoTaiKhoan,
                TenNganHang = cfg?.TenNganHang,
                CoDongBaoHiem = cfg?.CoDongBaoHiem ?? false,
                TuTinhThueTncn = cfg?.TuTinhThueTncn ?? false,
                CongViecLienKet = jobs ?? []
            };
        });

        var tongDaChi = payslips.Where(x => x.TrangThaiChiTra == "DA_CHI").Sum(x => x.ThucLinh);
        var tongConLai = payslips.Where(x => x.TrangThaiChiTra != "DA_CHI").Sum(x => x.ThucLinh);

        return Ok(ApiResponse<object>.SuccessResponse(new
        {
            KyLuong = new
            {
                kyLuong.Id,
                kyLuong.Thang,
                kyLuong.Nam,
                kyLuong.TrangThai,
                kyLuong.TongQuyLuong,
                TongTienCongKtv = payslips.Sum(x => x.TienCongSuaChua),
                TongDaChi = tongDaChi,
                TongConLai = tongConLai,
                SoNhanVien = payslips.Count,
                SoDaChi = payslips.Count(x => x.TrangThaiChiTra == "DA_CHI"),
                TenNguoiTao = staffMap.GetValueOrDefault(kyLuong.NguoiTaoId)?.HoTen,
                kyLuong.TaoLuc,
                TenNguoiDuyet = kyLuong.NguoiDuyetId.HasValue ? staffMap.GetValueOrDefault(kyLuong.NguoiDuyetId.Value)?.HoTen : null,
                kyLuong.DuyetLuc,
                kyLuong.GhiChu
            },
            PhieuLuongs = items
        }));
    }

    [HttpPost("ky-luong/{id:long}/tinh-lai")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> TinhLaiKyLuong(long id)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var kyLuong = await db.KyLuongs.FirstOrDefaultAsync(x => x.Id == id);
        if (kyLuong == null)
            return NotFound(ApiResponse<object>.ErrorResponse($"Không tìm thấy kỳ lương id={id}."));
        if (kyLuong.TrangThai != "NHAP")
            return Conflict(ApiResponse<object>.ErrorResponse("Chỉ được tính lại khi kỳ lương ở trạng thái Nháp."));

        var now = DateTime.UtcNow;
        var activeStaff = await db.NhanViens.AsNoTracking()
            .Where(x => x.DeletedAt == null)
            .ToListAsync();
        var configs = await db.CauHinhLuongNhanViens.AsNoTracking()
            .ToDictionaryAsync(x => x.NhanVienId);
        var existingPayslips = await db.PhieuLuongs
            .Where(x => x.KyLuongId == id)
            .ToListAsync();
        var payslipByNv = existingPayslips.ToDictionary(x => x.NhanVienId);

        // Bổ sung nhân viên mới nếu có
        foreach (var nv in activeStaff)
        {
            if (!payslipByNv.ContainsKey(nv.Id))
            {
                configs.TryGetValue(nv.Id, out var cfg);
                var ngayChuan = cfg?.NgayCongChuan ?? 26m;
                var newSlip = new PhieuLuong
                {
                    KyLuongId = kyLuong.Id,
                    NhanVienId = nv.Id,
                    ChucVuSnapshot = nv.ChucVu,
                    NgayCongChuan = ngayChuan,
                    NgayCongThucTe = ngayChuan,
                    TrangThaiChiTra = "CHUA_CHI",
                    CapNhatLuc = now
                };
                db.PhieuLuongs.Add(newSlip);
                existingPayslips.Add(newSlip);
                payslipByNv[nv.Id] = newSlip;
            }
        }
        await db.SaveChangesAsync();

        var payslipIds = existingPayslips.Select(x => x.Id).ToArray();
        var nextMonthStartUtc = new DateTime(kyLuong.Nam, kyLuong.Thang, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(1);

        // Lấy tất cả công việc đang gắn với kỳ này + các công việc mới duyệt chưa gắn
        var jobs = await db.CongViecSuaChuas
            .Where(x => (x.PhieuLuongId != null && payslipIds.Contains(x.PhieuLuongId.Value))
                || (x.TrangThai == "HOAN_THANH"
                    && x.CongDuyet != null
                    && x.ChiTraLuc == null
                    && x.PhieuLuongId == null
                    && (x.CongDuyetLuc ?? x.HoanThanhLuc ?? x.TaoLuc) < nextMonthStartUtc))
            .ToListAsync();

        foreach (var slip in existingPayslips)
        {
            slip.TienCongSuaChua = 0m;
            slip.SoViecSuaChua = 0;
        }

        foreach (var job in jobs)
        {
            if (job.ChiTraLuc != null || job.CongDuyet == null || job.TrangThai != "HOAN_THANH")
            {
                if (job.PhieuLuongId != null && payslipIds.Contains(job.PhieuLuongId.Value))
                    job.PhieuLuongId = null;
                continue;
            }
            if (payslipByNv.TryGetValue(job.KyThuatVienId, out var slip))
            {
                job.PhieuLuongId = slip.Id;
                slip.TienCongSuaChua += job.CongDuyet.Value;
                slip.SoViecSuaChua += 1;
            }
        }

        foreach (var slip in existingPayslips)
        {
            configs.TryGetValue(slip.NhanVienId, out var cfg);
            if (cfg != null)
            {
                slip.LuongCoBan = cfg.LuongCoBan;
                slip.PhuCapChucVu = cfg.PhuCapChucVu;
                slip.PhuCapKhac = cfg.PhuCapKhac;
                slip.NgayCongChuan = cfg.NgayCongChuan;
                if (slip.NgayCongThucTe > cfg.NgayCongChuan)
                    slip.NgayCongThucTe = cfg.NgayCongChuan;
            }
            RecalculatePayslip(slip, cfg, overrideBaoHiem: null, overrideThueTncn: null);
            slip.CapNhatLuc = now;
        }

        kyLuong.TongQuyLuong = existingPayslips.Sum(x => x.ThucLinh);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(ApiResponse<object>.SuccessResponse(new { kyLuong.Id, kyLuong.TongQuyLuong },
            "Đã tính lại bảng lương từ cấu hình lương và công việc KTV mới nhất."));
    }

    [HttpPut("phieu-luong/{phieuLuongId:long}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> CapNhatPhieuLuong(long phieuLuongId, [FromBody] CapNhatPhieuLuongRequest req)
    {
        if (req.NgayCongThucTe < 0 || req.NgayCongThucTe > 31)
            return BadRequest(ApiResponse<object>.ErrorResponse("Ngày công thực tế phải từ 0 đến 31."));
        if (req.Thuong < 0 || req.PhatKhauTru < 0 || req.TamUng < 0
            || (req.KhauTruBaoHiem.HasValue && req.KhauTruBaoHiem.Value < 0)
            || (req.ThueTncn.HasValue && req.ThueTncn.Value < 0))
            return BadRequest(ApiResponse<object>.ErrorResponse("Các khoản thưởng, khấu trừ và tạm ứng không được âm."));
        if (req.GhiChu?.Trim().Length > 500)
            return BadRequest(ApiResponse<object>.ErrorResponse("Ghi chú tối đa 500 ký tự."));

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var phieu = await db.PhieuLuongs.FirstOrDefaultAsync(x => x.Id == phieuLuongId);
        if (phieu == null)
            return NotFound(ApiResponse<object>.ErrorResponse($"Không tìm thấy phiếu lương id={phieuLuongId}."));

        var kyLuong = await db.KyLuongs.FirstAsync(x => x.Id == phieu.KyLuongId);
        if (kyLuong.TrangThai != "NHAP")
            return Conflict(ApiResponse<object>.ErrorResponse("Kỳ lương đã duyệt hoặc đã chi trả, không thể chỉnh sửa."));

        var cfg = await db.CauHinhLuongNhanViens.AsNoTracking()
            .FirstOrDefaultAsync(x => x.NhanVienId == phieu.NhanVienId);

        phieu.NgayCongThucTe = req.NgayCongThucTe;
        phieu.Thuong = req.Thuong;
        phieu.PhatKhauTru = req.PhatKhauTru;
        phieu.TamUng = req.TamUng;
        phieu.GhiChu = NullIfBlank(req.GhiChu);
        phieu.CapNhatLuc = DateTime.UtcNow;

        RecalculatePayslip(phieu, cfg, req.KhauTruBaoHiem, req.ThueTncn);

        await db.SaveChangesAsync();
        kyLuong.TongQuyLuong = await db.PhieuLuongs
            .Where(x => x.KyLuongId == kyLuong.Id)
            .SumAsync(x => x.ThucLinh);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(ApiResponse<object>.SuccessResponse(phieu, "Đã cập nhật phiếu lương."));
    }

    [HttpPost("ky-luong/{id:long}/duyet")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> DuyetKyLuong(long id)
    {
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var kyLuong = await db.KyLuongs.FirstOrDefaultAsync(x => x.Id == id);
        if (kyLuong == null)
            return NotFound(ApiResponse<object>.ErrorResponse($"Không tìm thấy kỳ lương id={id}."));
        if (kyLuong.TrangThai != "NHAP")
            return Conflict(ApiResponse<object>.ErrorResponse("Kỳ lương không ở trạng thái Nháp."));

        kyLuong.TrangThai = "DA_DUYET";
        kyLuong.NguoiDuyetId = actor.Value;
        kyLuong.DuyetLuc = DateTime.UtcNow;
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(ApiResponse<object>.SuccessResponse(new { kyLuong.Id, kyLuong.TrangThai },
            $"Đã duyệt bảng lương tháng {kyLuong.Thang:D2}/{kyLuong.Nam}."));
    }

    [HttpPost("ky-luong/{id:long}/mo-khoa")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> MoKhoaKyLuong(long id)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var kyLuong = await db.KyLuongs.FirstOrDefaultAsync(x => x.Id == id);
        if (kyLuong == null)
            return NotFound(ApiResponse<object>.ErrorResponse($"Không tìm thấy kỳ lương id={id}."));
        if (kyLuong.TrangThai != "DA_DUYET")
            return Conflict(ApiResponse<object>.ErrorResponse("Chỉ có thể mở khóa kỳ lương ở trạng thái Đã duyệt."));

        var hasPaid = await db.PhieuLuongs.AnyAsync(x => x.KyLuongId == id && x.TrangThaiChiTra == "DA_CHI");
        if (hasPaid)
            return Conflict(ApiResponse<object>.ErrorResponse("Kỳ lương đã có phiếu được chi trả, không thể mở khóa về Nháp."));

        kyLuong.TrangThai = "NHAP";
        kyLuong.NguoiDuyetId = null;
        kyLuong.DuyetLuc = null;
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(ApiResponse<object>.SuccessResponse(new { kyLuong.Id, kyLuong.TrangThai },
            "Đã mở khóa bảng lương về trạng thái Nháp."));
    }

    [HttpDelete("ky-luong/{id:long}")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> XoaKyLuong(long id)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var kyLuong = await db.KyLuongs.FirstOrDefaultAsync(x => x.Id == id);
        if (kyLuong == null)
            return NotFound(ApiResponse<object>.ErrorResponse($"Không tìm thấy kỳ lương id={id}."));
        if (kyLuong.TrangThai != "NHAP")
            return Conflict(ApiResponse<object>.ErrorResponse("Chỉ được xóa kỳ lương ở trạng thái Nháp."));

        var payslipIds = await db.PhieuLuongs
            .Where(x => x.KyLuongId == id)
            .Select(x => x.Id)
            .ToArrayAsync();

        if (payslipIds.Length > 0)
        {
            var linkedJobs = await db.CongViecSuaChuas
                .Where(x => x.PhieuLuongId != null && payslipIds.Contains(x.PhieuLuongId.Value))
                .ToListAsync();
            foreach (var job in linkedJobs)
                job.PhieuLuongId = null;
            await db.SaveChangesAsync();
        }

        db.KyLuongs.Remove(kyLuong);
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(ApiResponse<object>.SuccessResponse(new { id }, "Đã xóa bảng lương nháp."));
    }

    [HttpPost("phieu-luong/{phieuLuongId:long}/chi-tra")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ChiTraPhieuLuong(long phieuLuongId, [FromBody] ChiTraLuongRequest req)
    {
        if (req.PhuongThuc is not ("TIEN_MAT" or "CHUYEN_KHOAN")
            || string.IsNullOrWhiteSpace(req.MaThamChieu) || req.MaThamChieu.Trim().Length > 100)
            return BadRequest(ApiResponse<object>.ErrorResponse("Cần phương thức chi trả (TIEN_MAT/CHUYEN_KHOAN) và mã chứng từ."));

        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var phieu = await db.PhieuLuongs.FirstOrDefaultAsync(x => x.Id == phieuLuongId);
        if (phieu == null)
            return NotFound(ApiResponse<object>.ErrorResponse($"Không tìm thấy phiếu lương id={phieuLuongId}."));

        var kyLuong = await db.KyLuongs.FirstAsync(x => x.Id == phieu.KyLuongId);
        if (kyLuong.TrangThai == "NHAP")
            return Conflict(ApiResponse<object>.ErrorResponse("Cần duyệt bảng lương trước khi ghi nhận chi trả."));
        if (phieu.TrangThaiChiTra == "DA_CHI")
            return Conflict(ApiResponse<object>.ErrorResponse("Phiếu lương này đã được chi trả."));

        var now = DateTime.UtcNow;
        var maRef = req.MaThamChieu.Trim();
        await MarkPayslipPaidAsync(phieu, kyLuong, actor.Value, req.PhuongThuc, maRef, now);

        await db.SaveChangesAsync();

        var remaining = await db.PhieuLuongs.AnyAsync(x => x.KyLuongId == kyLuong.Id && x.TrangThaiChiTra != "DA_CHI");
        if (!remaining)
        {
            kyLuong.TrangThai = "DA_CHI_TRA";
            await db.SaveChangesAsync();
        }

        await tx.CommitAsync();
        return Ok(ApiResponse<object>.SuccessResponse(new { phieu.Id, phieu.TrangThaiChiTra, KyLuongTrangThai = kyLuong.TrangThai },
            "Đã ghi nhận chi trả phiếu lương."));
    }

    [HttpPost("ky-luong/{id:long}/chi-tra-tat-ca")]
    [Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> ChiTraTatCa(long id, [FromBody] ChiTraLuongRequest req)
    {
        if (req.PhuongThuc is not ("TIEN_MAT" or "CHUYEN_KHOAN")
            || string.IsNullOrWhiteSpace(req.MaThamChieu) || req.MaThamChieu.Trim().Length > 100)
            return BadRequest(ApiResponse<object>.ErrorResponse("Cần phương thức chi trả (TIEN_MAT/CHUYEN_KHOAN) và mã chứng từ."));

        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var kyLuong = await db.KyLuongs.FirstOrDefaultAsync(x => x.Id == id);
        if (kyLuong == null)
            return NotFound(ApiResponse<object>.ErrorResponse($"Không tìm thấy kỳ lương id={id}."));
        if (kyLuong.TrangThai == "NHAP")
            return Conflict(ApiResponse<object>.ErrorResponse("Cần duyệt bảng lương trước khi ghi nhận chi trả."));

        var unpaid = await db.PhieuLuongs
            .Where(x => x.KyLuongId == id && x.TrangThaiChiTra != "DA_CHI")
            .ToListAsync();
        if (unpaid.Count == 0)
            return Conflict(ApiResponse<object>.ErrorResponse("Tất cả phiếu lương trong kỳ đã được chi trả."));

        var now = DateTime.UtcNow;
        var maRef = req.MaThamChieu.Trim();
        foreach (var phieu in unpaid)
            await MarkPayslipPaidAsync(phieu, kyLuong, actor.Value, req.PhuongThuc, maRef, now);

        kyLuong.TrangThai = "DA_CHI_TRA";
        await db.SaveChangesAsync();
        await tx.CommitAsync();

        return Ok(ApiResponse<object>.SuccessResponse(new { kyLuong.Id, SoPhieuDaChi = unpaid.Count, kyLuong.TrangThai },
            $"Đã ghi nhận chi trả cho {unpaid.Count} phiếu lương."));
    }

    // =========================================================================
    // 3. LƯƠNG CỦA TÔI (TẤT CẢ NHÂN VIÊN)
    // =========================================================================

    [HttpGet("cua-toi")]
    [Authorize(Roles = Roles.NhanVien)]
    public async Task<IActionResult> LuongCuaToi()
    {
        var actor = await NhanVienAuth.NhanVienIdAsync(db, User);
        if (actor == null) return Unauthorized();

        var nv = await db.NhanViens.AsNoTracking()
            .Where(x => x.Id == actor.Value)
            .Select(x => new { x.Id, x.MaNv, x.HoTen, x.ChucVu })
            .FirstOrDefaultAsync();
        if (nv == null) return Unauthorized();

        var cfg = await db.CauHinhLuongNhanViens.AsNoTracking()
            .FirstOrDefaultAsync(x => x.NhanVienId == actor.Value);

        var rows = await (
            from p in db.PhieuLuongs.AsNoTracking()
            join k in db.KyLuongs.AsNoTracking() on p.KyLuongId equals k.Id
            where p.NhanVienId == actor.Value && k.TrangThai != "NHAP"
            orderby k.Nam descending, k.Thang descending
            select new
            {
                p.Id,
                p.KyLuongId,
                k.Thang,
                k.Nam,
                TrangThaiKyLuong = k.TrangThai,
                p.ChucVuSnapshot,
                p.NgayCongChuan,
                p.NgayCongThucTe,
                p.LuongCoBan,
                p.LuongTheoNgayCong,
                p.PhuCapChucVu,
                p.PhuCapKhac,
                p.TienCongSuaChua,
                p.SoViecSuaChua,
                p.Thuong,
                p.KhauTruBaoHiem,
                p.ThueTncn,
                p.PhatKhauTru,
                p.TamUng,
                p.ThucLinh,
                p.TrangThaiChiTra,
                p.PhuongThucChiTra,
                p.MaThamChieuChiTra,
                p.ChiTraLuc,
                p.GhiChu
            }
        ).Take(36).ToListAsync();

        var payslipIds = rows.Select(x => x.Id).ToArray();
        var jobs = await db.CongViecSuaChuas.AsNoTracking()
            .Where(x => x.PhieuLuongId != null && payslipIds.Contains(x.PhieuLuongId.Value))
            .Select(x => new
            {
                x.Id,
                x.PhieuId,
                x.MoTa,
                x.CongDuyet,
                x.CongDuyetLuc,
                x.PhieuLuongId
            })
            .ToListAsync();

        var jobsByPayslip = jobs
            .GroupBy(x => x.PhieuLuongId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        return Ok(ApiResponse<object>.SuccessResponse(new
        {
            NhanVien = nv,
            CauHinh = cfg == null ? null : new
            {
                cfg.LuongCoBan,
                cfg.PhuCapChucVu,
                cfg.PhuCapKhac,
                cfg.NgayCongChuan,
                cfg.CoDongBaoHiem,
                cfg.MucLuongDongBh,
                cfg.TuTinhThueTncn,
                cfg.SoNguoiPhuThuoc,
                cfg.SoTaiKhoan,
                cfg.TenNganHang
            },
            PhieuLuongs = rows.Select(r => new
            {
                r.Id,
                r.KyLuongId,
                r.Thang,
                r.Nam,
                r.TrangThaiKyLuong,
                r.ChucVuSnapshot,
                r.NgayCongChuan,
                r.NgayCongThucTe,
                r.LuongCoBan,
                r.LuongTheoNgayCong,
                r.PhuCapChucVu,
                r.PhuCapKhac,
                r.TienCongSuaChua,
                r.SoViecSuaChua,
                r.Thuong,
                r.KhauTruBaoHiem,
                r.ThueTncn,
                r.PhatKhauTru,
                r.TamUng,
                r.ThucLinh,
                r.TrangThaiChiTra,
                r.PhuongThucChiTra,
                r.MaThamChieuChiTra,
                r.ChiTraLuc,
                r.GhiChu,
                CongViecLienKet = jobsByPayslip.GetValueOrDefault(r.Id) ?? []
            })
        }));
    }

    // =========================================================================
    // HELPERS
    // =========================================================================

    private async Task MarkPayslipPaidAsync(
        PhieuLuong phieu, KyLuong kyLuong, long actorId,
        string phuongThuc, string maRef, DateTime now)
    {
        phieu.TrangThaiChiTra = "DA_CHI";
        phieu.PhuongThucChiTra = phuongThuc;
        phieu.MaThamChieuChiTra = maRef;
        phieu.ChiTraLuc = now;
        phieu.ChiTraBoiId = actorId;
        phieu.CapNhatLuc = now;

        // Tự động đánh dấu đã chi cho các công việc KTV đã gom vào phiếu lương này
        var linkedJobs = await db.CongViecSuaChuas
            .Where(x => x.PhieuLuongId == phieu.Id && x.ChiTraLuc == null && x.CongDuyet != null)
            .ToListAsync();

        var jobRef = $"LUONG-{kyLuong.Nam:D4}{kyLuong.Thang:D2}-{maRef}";
        if (jobRef.Length > 100) jobRef = jobRef[..100];

        foreach (var job in linkedJobs)
        {
            job.ChiTraLuc = now;
            job.ChiTraBoiId = actorId;
            job.PhuongThucChiTra = phuongThuc;
            job.MaThamChieuChiTra = jobRef;
        }
    }

    private static void RecalculatePayslip(
        PhieuLuong phieu,
        CauHinhLuongNhanVien? cfg,
        decimal? overrideBaoHiem,
        decimal? overrideThueTncn)
    {
        var ngayChuan = phieu.NgayCongChuan > 0 ? phieu.NgayCongChuan : 26m;
        phieu.LuongTheoNgayCong = Math.Round(
            phieu.LuongCoBan * (phieu.NgayCongThucTe / ngayChuan),
            0, MidpointRounding.AwayFromZero);

        var tongThuNhap = phieu.LuongTheoNgayCong
            + phieu.PhuCapChucVu
            + phieu.PhuCapKhac
            + phieu.TienCongSuaChua
            + phieu.Thuong;

        if (overrideBaoHiem.HasValue)
        {
            phieu.KhauTruBaoHiem = Math.Round(overrideBaoHiem.Value, 0, MidpointRounding.AwayFromZero);
        }
        else if (cfg is { CoDongBaoHiem: true })
        {
            var mucDong = cfg.MucLuongDongBh > 0 ? cfg.MucLuongDongBh : phieu.LuongCoBan;
            phieu.KhauTruBaoHiem = Math.Round(mucDong * TyLeBaoHiemNld, 0, MidpointRounding.AwayFromZero);
        }
        else
        {
            phieu.KhauTruBaoHiem = 0m;
        }

        if (overrideThueTncn.HasValue)
        {
            phieu.ThueTncn = Math.Round(overrideThueTncn.Value, 0, MidpointRounding.AwayFromZero);
        }
        else if (cfg is { TuTinhThueTncn: true })
        {
            phieu.ThueTncn = TinhThueTncnLuyTien(tongThuNhap, phieu.KhauTruBaoHiem, cfg.SoNguoiPhuThuoc);
        }
        else
        {
            phieu.ThueTncn = 0m;
        }

        phieu.ThucLinh = tongThuNhap
            - phieu.KhauTruBaoHiem
            - phieu.ThueTncn
            - phieu.PhatKhauTru
            - phieu.TamUng;
    }

    private static decimal TinhThueTncnLuyTien(decimal tongThuNhap, decimal baoHiem, int soNguoiPhuThuoc)
    {
        var thuNhapTinhThue = tongThuNhap - baoHiem - GiamTruBanThan - (soNguoiPhuThuoc * GiamTruNguoiPhuThuoc);
        if (thuNhapTinhThue <= 0m) return 0m;

        var thue = thuNhapTinhThue switch
        {
            <= 5_000_000m => thuNhapTinhThue * 0.05m,
            <= 10_000_000m => thuNhapTinhThue * 0.10m - 250_000m,
            <= 18_000_000m => thuNhapTinhThue * 0.15m - 750_000m,
            <= 32_000_000m => thuNhapTinhThue * 0.20m - 1_650_000m,
            <= 52_000_000m => thuNhapTinhThue * 0.25m - 3_250_000m,
            <= 80_000_000m => thuNhapTinhThue * 0.30m - 5_850_000m,
            _ => thuNhapTinhThue * 0.35m - 9_850_000m
        };
        return Math.Round(Math.Max(0m, thue), 0, MidpointRounding.AwayFromZero);
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public sealed record CauHinhLuongRequest(
        decimal LuongCoBan,
        decimal PhuCapChucVu,
        decimal PhuCapKhac,
        decimal NgayCongChuan,
        bool CoDongBaoHiem,
        decimal MucLuongDongBh,
        bool TuTinhThueTncn,
        int SoNguoiPhuThuoc,
        string? SoTaiKhoan,
        string? TenNganHang,
        string? GhiChu);

    public sealed record TaoKyLuongRequest(int Thang, int Nam, string? GhiChu);

    public sealed record CapNhatPhieuLuongRequest(
        decimal NgayCongThucTe,
        decimal Thuong,
        decimal PhatKhauTru,
        decimal TamUng,
        decimal? KhauTruBaoHiem,
        decimal? ThueTncn,
        string? GhiChu);

    public sealed record ChiTraLuongRequest(string PhuongThuc, string MaThamChieu);
}
