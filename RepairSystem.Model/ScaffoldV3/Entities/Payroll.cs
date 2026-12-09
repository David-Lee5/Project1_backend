namespace RepairSystem.Model.ScaffoldV3.Entities;

public sealed class CauHinhLuongNhanVien
{
    public long NhanVienId { get; set; }
    public decimal LuongCoBan { get; set; }
    public decimal PhuCapChucVu { get; set; }
    public decimal PhuCapKhac { get; set; }
    public decimal NgayCongChuan { get; set; } = 26m;
    public bool CoDongBaoHiem { get; set; }
    public decimal MucLuongDongBh { get; set; }
    public bool TuTinhThueTncn { get; set; }
    public int SoNguoiPhuThuoc { get; set; }
    public string? SoTaiKhoan { get; set; }
    public string? TenNganHang { get; set; }
    public string? GhiChu { get; set; }
    public long? NguoiCapNhatId { get; set; }
    public DateTime CapNhatLuc { get; set; }
}

public sealed class KyLuong
{
    public long Id { get; set; }
    public int Thang { get; set; }
    public int Nam { get; set; }
    public string TrangThai { get; set; } = "NHAP";
    public decimal TongQuyLuong { get; set; }
    public long NguoiTaoId { get; set; }
    public DateTime TaoLuc { get; set; }
    public long? NguoiDuyetId { get; set; }
    public DateTime? DuyetLuc { get; set; }
    public string? GhiChu { get; set; }
    public List<PhieuLuong> PhieuLuongs { get; set; } = [];
}

public sealed class PhieuLuong
{
    public long Id { get; set; }
    public long KyLuongId { get; set; }
    public long NhanVienId { get; set; }
    public string ChucVuSnapshot { get; set; } = null!;
    public decimal NgayCongChuan { get; set; }
    public decimal NgayCongThucTe { get; set; }
    public decimal LuongCoBan { get; set; }
    public decimal LuongTheoNgayCong { get; set; }
    public decimal PhuCapChucVu { get; set; }
    public decimal PhuCapKhac { get; set; }
    public decimal TienCongSuaChua { get; set; }
    public int SoViecSuaChua { get; set; }
    public decimal Thuong { get; set; }
    public decimal KhauTruBaoHiem { get; set; }
    public decimal ThueTncn { get; set; }
    public decimal PhatKhauTru { get; set; }
    public decimal TamUng { get; set; }
    public decimal ThucLinh { get; set; }
    public string TrangThaiChiTra { get; set; } = "CHUA_CHI";
    public string? PhuongThucChiTra { get; set; }
    public string? MaThamChieuChiTra { get; set; }
    public DateTime? ChiTraLuc { get; set; }
    public long? ChiTraBoiId { get; set; }
    public string? GhiChu { get; set; }
    public DateTime CapNhatLuc { get; set; }
}
