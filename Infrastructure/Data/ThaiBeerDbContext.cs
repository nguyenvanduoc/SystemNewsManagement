using Microsoft.EntityFrameworkCore;
using ThaiBeer.Core.Domain.Entities;

namespace ThaiBeer.Infrastructure.Data;

public class ThaiBeerDbContext : DbContext
{
    public ThaiBeerDbContext(DbContextOptions<ThaiBeerDbContext> options) : base(options)
    {
    }

    public DbSet<DanhMuc> DanhMucs => Set<DanhMuc>();
    public DbSet<SanPham> SanPhams => Set<SanPham>();
    public DbSet<BaiViet> BaiViets => Set<BaiViet>();
    public DbSet<BannerQuangCao> BannerQuangCaos => Set<BannerQuangCao>();
    public DbSet<LienHe> LienHes => Set<LienHe>();
    public DbSet<HinhAnhSanPham> HinhAnhSanPhams => Set<HinhAnhSanPham>();
    public DbSet<NguoiDung> NguoiDungs => Set<NguoiDung>();
    public DbSet<PhienTruyCap> PhienTruyCaps => Set<PhienTruyCap>();
    public DbSet<LuotXemTrang> LuotXemTrangs => Set<LuotXemTrang>();
    public DbSet<DonHang> DonHangs => Set<DonHang>();
    public DbSet<ChiTietDonHang> ChiTietDonHangs => Set<ChiTietDonHang>();
    public DbSet<LichSuDonHang> LichSuDonHangs => Set<LichSuDonHang>();
    public DbSet<MucPhiShip> MucPhiShips => Set<MucPhiShip>();
    public DbSet<CauHinh> CauHinhs => Set<CauHinh>();
    public DbSet<TinNhanZalo> TinNhanZalos => Set<TinNhanZalo>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Cấu hình DanhMuc
        modelBuilder.Entity<DanhMuc>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.DuongDanSlug)
                  .IsUnique()
                  .HasDatabaseName("IX_DanhMucs_DuongDanSlug");
            
            entity.HasIndex(e => new { e.TrangThaiHoatDong, e.ThuTuHienThi })
                  .HasDatabaseName("IX_DanhMucs_TrangThai_ThuTu");

            entity.Property(e => e.DuongDanSlug).IsUnicode(false);
            entity.Property(e => e.HinhAnhWebP).IsUnicode(false);
            entity.Property(e => e.ToneMau).IsUnicode(false).HasMaxLength(30);
        });

        // Cấu hình SanPham
        modelBuilder.Entity<SanPham>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.DuongDanSlug)
                  .IsUnique()
                  .HasDatabaseName("IX_SanPhams_DuongDanSlug");

            entity.HasIndex(e => e.DanhMucId)
                  .HasDatabaseName("IX_SanPhams_DanhMucId");

            entity.HasIndex(e => new { e.TrangThaiHoatDong, e.HienThiTrangChu, e.ThuTuHienThi })
                  .HasDatabaseName("IX_SanPhams_LocTrangChu");

            entity.Property(e => e.DuongDanSlug).IsUnicode(false);
            entity.Property(e => e.HinhAnhWebP).IsUnicode(false);
            entity.Property(e => e.DanhSachHinhAnhPhu).IsUnicode(false);
            entity.Property(e => e.VideoGioiThieuUrl).IsUnicode(false);
            entity.Property(e => e.NongDoCon).HasPrecision(4, 2);
            entity.Property(e => e.GiaBan).HasPrecision(18, 0);
            entity.Property(e => e.LinkShopee).IsUnicode(false);
            entity.Property(e => e.LinkTikTok).IsUnicode(false);

            entity.HasOne(e => e.DanhMuc)
                  .WithMany(d => d.SanPhams)
                  .HasForeignKey(e => e.DanhMucId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        // Cấu hình BaiViet
        modelBuilder.Entity<BaiViet>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.DuongDanSlug)
                  .IsUnique()
                  .HasDatabaseName("IX_BaiViets_DuongDanSlug");

            entity.HasIndex(e => new { e.TrangThaiHoatDong, e.NgayTao })
                  .HasDatabaseName("IX_BaiViets_TrangThai_NgayTao");

            entity.Property(e => e.DuongDanSlug).IsUnicode(false);
            entity.Property(e => e.HinhAnhWebP).IsUnicode(false);
        });

        // Cấu hình BannerQuangCao
        modelBuilder.Entity<BannerQuangCao>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.TrangThaiHoatDong, e.ThuTuHienThi })
                  .HasDatabaseName("IX_BannerQuangCaos_TrangThai_ThuTu");

            entity.Property(e => e.HinhAnhWebP).IsUnicode(false);
            entity.Property(e => e.HinhAnhMobileWebP).IsUnicode(false);
            entity.Property(e => e.LienKetUrl).IsUnicode(false);
        });

        // Cấu hình LienHe
        modelBuilder.Entity<LienHe>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.DaXuLy, e.NgayTao })
                  .HasDatabaseName("IX_LienHes_DaXuLy_NgayTao");

            entity.Property(e => e.SoDienThoai).IsUnicode(false);
            entity.Property(e => e.Email).IsUnicode(false);
        });

        // Cấu hình HinhAnhSanPham (tối đa 4 ảnh chi tiết cho mỗi sản phẩm)
        modelBuilder.Entity<HinhAnhSanPham>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.SanPhamId, e.ThuTu })
                  .HasDatabaseName("IX_HinhAnhSanPhams_SanPhamId");

            entity.Property(e => e.DuongDanWebP).IsUnicode(false).HasMaxLength(500);

            entity.HasOne(e => e.SanPham)
                  .WithMany(s => s.HinhAnhPhus)
                  .HasForeignKey(e => e.SanPhamId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // Cấu hình NguoiDung (tài khoản đăng nhập trang Quản trị)
        modelBuilder.Entity<NguoiDung>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.TenDangNhap)
                  .IsUnique()
                  .HasDatabaseName("IX_NguoiDungs_TenDangNhap");
        });

        // Cấu hình thống kê truy cập
        modelBuilder.Entity<PhienTruyCap>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.BatDau).HasDatabaseName("IX_PhienTruyCaps_BatDau");
            entity.HasIndex(e => e.MaPhien).HasDatabaseName("IX_PhienTruyCaps_MaPhien");
            entity.HasIndex(e => e.MaKhach).HasDatabaseName("IX_PhienTruyCaps_MaKhach");
            entity.HasIndex(e => e.HoatDongCuoi).HasDatabaseName("IX_PhienTruyCaps_HoatDongCuoi");
        });

        modelBuilder.Entity<LuotXemTrang>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.ThoiDiem).HasDatabaseName("IX_LuotXemTrangs_ThoiDiem");
            entity.HasIndex(e => e.PhienTruyCapId).HasDatabaseName("IX_LuotXemTrangs_PhienTruyCapId");

            entity.HasOne(e => e.PhienTruyCap)
                  .WithMany(p => p.LuotXemTrangs)
                  .HasForeignKey(e => e.PhienTruyCapId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        // Cấu hình giỏ hàng / đơn hàng
        modelBuilder.Entity<DonHang>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.MaDonHang).IsUnique().HasDatabaseName("IX_DonHangs_MaDonHang");
            entity.HasIndex(e => new { e.TrangThai, e.NgayTao }).HasDatabaseName("IX_DonHangs_TrangThai_NgayTao");
            entity.HasIndex(e => e.SoDienThoai).HasDatabaseName("IX_DonHangs_SoDienThoai");
            entity.Property(e => e.TamTinh).HasPrecision(18, 0);
            entity.Property(e => e.PhiShip).HasPrecision(18, 0);
            entity.Property(e => e.TongTien).HasPrecision(18, 0);
        });

        modelBuilder.Entity<ChiTietDonHang>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.DonHangId).HasDatabaseName("IX_ChiTietDonHangs_DonHangId");
            entity.Property(e => e.DonGia).HasPrecision(18, 0);
            entity.Property(e => e.ThanhTien).HasPrecision(18, 0);

            entity.HasOne(e => e.DonHang)
                  .WithMany(d => d.ChiTiets)
                  .HasForeignKey(e => e.DonHangId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Xóa sản phẩm thì dòng đơn vẫn giữ (đã chụp lại tên/giá), chỉ bỏ liên kết
            entity.HasOne(e => e.SanPham)
                  .WithMany()
                  .HasForeignKey(e => e.SanPhamId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<LichSuDonHang>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.DonHangId).HasDatabaseName("IX_LichSuDonHangs_DonHangId");
            entity.HasOne(e => e.DonHang)
                  .WithMany(d => d.LichSus)
                  .HasForeignKey(e => e.DonHangId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MucPhiShip>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.DonToiThieu).HasPrecision(18, 0);
            entity.Property(e => e.PhiShip).HasPrecision(18, 0);
        });

        modelBuilder.Entity<CauHinh>(entity =>
        {
            entity.HasKey(e => e.Khoa);
        });

        modelBuilder.Entity<TinNhanZalo>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.TrangThai, e.GuiLuc }).HasDatabaseName("IX_TinNhanZalos_TrangThai_GuiLuc");
            entity.HasIndex(e => e.DonHangId).HasDatabaseName("IX_TinNhanZalos_DonHangId");
            entity.HasOne(e => e.DonHang)
                  .WithMany()
                  .HasForeignKey(e => e.DonHangId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
