using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ThaiBeer.Core.Domain.Common;
using ThaiBeer.Core.Domain.Entities;

namespace ThaiBeer.Infrastructure.Data;

public static class DbInitializer
{
    public static async Task KhoiTaoDuLieuMauAsync(ThaiBeerDbContext context, IConfiguration configuration, ILogger logger)
    {
        // 1. Tự động đảm bảo database và các bảng được tạo (nếu chưa có)
        await context.Database.EnsureCreatedAsync();

        // 2. Đảm bảo cấu trúc cột ToneMau trong bảng DanhMucs (chỉ thêm cột nếu thiếu cấu trúc, tuyệt đối KHÔNG tự ý UPDATE dữ liệu người dùng)
        try
        {
            await context.Database.ExecuteSqlRawAsync(@"
                IF EXISTS (SELECT * FROM sys.tables WHERE name = 'DanhMucs')
                BEGIN
                    IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('DanhMucs') AND name = 'ToneMau')
                    BEGIN
                        EXEC('ALTER TABLE DanhMucs ADD ToneMau varchar(30) NULL DEFAULT ''#007A29'';');
                    END
                END
            ");
        }
        catch { }

        // 3. Bảng tài khoản đăng nhập Quản trị + tài khoản quản trị đầu tiên
        await DamBaoBangNguoiDungAsync(context);
        await DamBaoBangThongKeAsync(context);
        await DamBaoBangGioHangAsync(context);
        await KhoiTaoTaiKhoanQuanTriAsync(context, configuration, logger);

        // 4. Nếu database đã có dữ liệu danh mục hoặc sản phẩm, dừng lại ngay lập tức.
        // Tuyệt đối không can thiệp, không tự ý chèn dữ liệu mẫu hay update đè lên dữ liệu đã lưu của người dùng.
        if (await context.DanhMucs.AnyAsync() || await context.SanPhams.AnyAsync())
        {
            return;
        }

        // Đã dọn dẹp toàn bộ các câu lệnh tự ý UPDATE sản phẩm/danh mục và các khối tự động chèn dữ liệu giả lập.
        // Mọi dữ liệu sản phẩm, danh mục, bài viết, banner sẽ do quản trị viên toàn quyền thêm mới và chỉnh sửa qua trang Quản Trị (/quan-tri).
    }

    /// <summary>
    /// EnsureCreated() KHÔNG thêm bảng mới vào database đã tồn tại, nên tự tạo bảng NguoiDungs nếu chưa có.
    /// Cấu trúc cột khớp với entity NguoiDung.
    /// </summary>
    private static async Task DamBaoBangNguoiDungAsync(ThaiBeerDbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(@"
            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'NguoiDungs')
            BEGIN
                CREATE TABLE NguoiDungs (
                    Id                INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_NguoiDungs PRIMARY KEY,
                    TenDangNhap       VARCHAR(50)   NOT NULL,
                    MatKhauHash       VARCHAR(500)  NOT NULL,
                    HoTen             NVARCHAR(150) NOT NULL,
                    Email             VARCHAR(150)  NULL,
                    VaiTro            VARCHAR(30)   NOT NULL,
                    TrangThaiHoatDong BIT           NOT NULL,
                    PhaiDoiMatKhau    BIT           NOT NULL,
                    SoLanDangNhapSai  INT           NOT NULL,
                    KhoaDenLuc        DATETIME2     NULL,
                    LanDangNhapCuoi   DATETIME2     NULL,
                    MaBaoMat          VARCHAR(64)   NOT NULL,
                    NgayTao           DATETIME2     NOT NULL,
                    NgayCapNhat       DATETIME2     NULL
                );
                CREATE UNIQUE INDEX IX_NguoiDungs_TenDangNhap ON NguoiDungs (TenDangNhap);
            END
        ");
    }

    /// <summary>Tạo 2 bảng thống kê truy cập trên database đã tồn tại (khớp entity PhienTruyCap, LuotXemTrang).</summary>
    private static async Task DamBaoBangThongKeAsync(ThaiBeerDbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(@"
            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'PhienTruyCaps')
            BEGIN
                CREATE TABLE PhienTruyCaps (
                    Id               BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_PhienTruyCaps PRIMARY KEY,
                    MaPhien          VARCHAR(36)   NOT NULL,
                    MaKhach          VARCHAR(36)   NOT NULL,
                    KhachMoi         BIT           NOT NULL,
                    DiaChiIp         VARCHAR(45)   NULL,
                    UserAgent        NVARCHAR(500) NULL,
                    ThietBi          NVARCHAR(30)  NOT NULL,
                    HeDieuHanh       NVARCHAR(50)  NOT NULL,
                    TrinhDuyet       NVARCHAR(50)  NOT NULL,
                    TinhThanh        NVARCHAR(100) NOT NULL,
                    NguonTruyCap     NVARCHAR(200) NOT NULL,
                    TrangVao         NVARCHAR(500) NOT NULL,
                    KichThuocManHinh VARCHAR(20)   NULL,
                    BatDau           DATETIME2     NOT NULL,
                    HoatDongCuoi     DATETIME2     NOT NULL,
                    ThoiGianOGiay    INT           NOT NULL,
                    SoTrangXem       INT           NOT NULL
                );
                CREATE INDEX IX_PhienTruyCaps_BatDau ON PhienTruyCaps (BatDau);
                CREATE INDEX IX_PhienTruyCaps_MaPhien ON PhienTruyCaps (MaPhien);
                CREATE INDEX IX_PhienTruyCaps_MaKhach ON PhienTruyCaps (MaKhach);
                CREATE INDEX IX_PhienTruyCaps_HoatDongCuoi ON PhienTruyCaps (HoatDongCuoi);
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LuotXemTrangs')
            BEGIN
                CREATE TABLE LuotXemTrangs (
                    Id             BIGINT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LuotXemTrangs PRIMARY KEY,
                    PhienTruyCapId BIGINT        NOT NULL CONSTRAINT FK_LuotXemTrangs_PhienTruyCaps_PhienTruyCapId
                                   REFERENCES PhienTruyCaps (Id) ON DELETE CASCADE,
                    DuongDan       NVARCHAR(500) NOT NULL,
                    TieuDe         NVARCHAR(300) NULL,
                    ThoiDiem       DATETIME2     NOT NULL,
                    ThoiGianOGiay  INT           NOT NULL
                );
                CREATE INDEX IX_LuotXemTrangs_ThoiDiem ON LuotXemTrangs (ThoiDiem);
                CREATE INDEX IX_LuotXemTrangs_PhienTruyCapId ON LuotXemTrangs (PhienTruyCapId);
            END
        ");
    }

    /// <summary>
    /// Giỏ hàng / đơn hàng: thêm cột giá + link sàn cho SanPhams (nếu thiếu) và tạo các bảng
    /// DonHangs, ChiTietDonHangs, LichSuDonHangs, MucPhiShips, CauHinhs trên database đã tồn tại.
    /// Các mức phí ship mặc định chỉ được chèn đúng 1 lần khi bảng MucPhiShips vừa được tạo.
    /// </summary>
    private static async Task DamBaoBangGioHangAsync(ThaiBeerDbContext context)
    {
        await context.Database.ExecuteSqlRawAsync(@"
            IF EXISTS (SELECT * FROM sys.tables WHERE name = 'SanPhams')
            BEGIN
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('SanPhams') AND name = 'GiaBan')
                    EXEC('ALTER TABLE SanPhams ADD GiaBan DECIMAL(18,0) NULL;');
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('SanPhams') AND name = 'LinkShopee')
                    EXEC('ALTER TABLE SanPhams ADD LinkShopee VARCHAR(500) NULL;');
                IF NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('SanPhams') AND name = 'LinkTikTok')
                    EXEC('ALTER TABLE SanPhams ADD LinkTikTok VARCHAR(500) NULL;');
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'DonHangs')
            BEGIN
                CREATE TABLE DonHangs (
                    Id                  INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_DonHangs PRIMARY KEY,
                    MaDonHang           VARCHAR(20)    NOT NULL,
                    HoTen               NVARCHAR(150)  NOT NULL,
                    SoDienThoai         VARCHAR(20)    NOT NULL,
                    Email               VARCHAR(150)   NULL,
                    DiaChi              NVARCHAR(500)  NOT NULL,
                    GhiChu              NVARCHAR(1000) NULL,
                    KenhBan             VARCHAR(20)    NOT NULL,
                    TrangThai           VARCHAR(30)    NOT NULL,
                    PhuongThucThanhToan VARCHAR(20)    NOT NULL,
                    TamTinh             DECIMAL(18,0)  NOT NULL,
                    PhiShip             DECIMAL(18,0)  NULL,
                    TongTien            DECIMAL(18,0)  NULL,
                    GhiChuNoiBo         NVARCHAR(1000) NULL,
                    DiaChiIp            VARCHAR(45)    NULL,
                    NgayTao             DATETIME2      NOT NULL,
                    NgayCapNhat         DATETIME2      NULL
                );
                CREATE UNIQUE INDEX IX_DonHangs_MaDonHang ON DonHangs (MaDonHang);
                CREATE INDEX IX_DonHangs_TrangThai_NgayTao ON DonHangs (TrangThai, NgayTao);
                CREATE INDEX IX_DonHangs_SoDienThoai ON DonHangs (SoDienThoai);
            END

            IF EXISTS (SELECT * FROM sys.tables WHERE name = 'DonHangs')
                AND NOT EXISTS (SELECT * FROM sys.columns WHERE object_id = OBJECT_ID('DonHangs') AND name = 'MaVanDon')
                EXEC('ALTER TABLE DonHangs ADD MaVanDon NVARCHAR(100) NULL;');

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'ChiTietDonHangs')
            BEGIN
                CREATE TABLE ChiTietDonHangs (
                    Id         INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_ChiTietDonHangs PRIMARY KEY,
                    DonHangId  INT           NOT NULL CONSTRAINT FK_ChiTietDonHangs_DonHangs_DonHangId
                               REFERENCES DonHangs (Id) ON DELETE CASCADE,
                    SanPhamId  INT           NULL CONSTRAINT FK_ChiTietDonHangs_SanPhams_SanPhamId
                               REFERENCES SanPhams (Id) ON DELETE SET NULL,
                    TenSanPham NVARCHAR(250) NOT NULL,
                    HinhAnh    VARCHAR(500)  NULL,
                    QuyCach    NVARCHAR(150) NULL,
                    DonGia     DECIMAL(18,0) NOT NULL,
                    SoLuong    INT           NOT NULL,
                    ThanhTien  DECIMAL(18,0) NOT NULL
                );
                CREATE INDEX IX_ChiTietDonHangs_DonHangId ON ChiTietDonHangs (DonHangId);
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'LichSuDonHangs')
            BEGIN
                CREATE TABLE LichSuDonHangs (
                    Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_LichSuDonHangs PRIMARY KEY,
                    DonHangId     INT           NOT NULL CONSTRAINT FK_LichSuDonHangs_DonHangs_DonHangId
                                  REFERENCES DonHangs (Id) ON DELETE CASCADE,
                    TrangThaiCu   VARCHAR(30)   NULL,
                    TrangThaiMoi  VARCHAR(30)   NOT NULL,
                    GhiChu        NVARCHAR(500) NULL,
                    NguoiThucHien NVARCHAR(150) NOT NULL,
                    ThoiDiem      DATETIME2     NOT NULL
                );
                CREATE INDEX IX_LichSuDonHangs_DonHangId ON LichSuDonHangs (DonHangId);
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'MucPhiShips')
            BEGIN
                CREATE TABLE MucPhiShips (
                    Id                INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_MucPhiShips PRIMARY KEY,
                    DonToiThieu       DECIMAL(18,0) NOT NULL,
                    PhiShip           DECIMAL(18,0) NOT NULL,
                    TrangThaiHoatDong BIT           NOT NULL
                );
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'TinNhanZalos')
            BEGIN
                CREATE TABLE TinNhanZalos (
                    Id          INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_TinNhanZalos PRIMARY KEY,
                    DonHangId   INT            NULL CONSTRAINT FK_TinNhanZalos_DonHangs_DonHangId
                                REFERENCES DonHangs (Id) ON DELETE CASCADE,
                    Loai        VARCHAR(30)    NOT NULL,
                    SoDienThoai VARCHAR(15)    NOT NULL,
                    TemplateId  VARCHAR(50)    NOT NULL,
                    DuLieuJson  NVARCHAR(MAX)  NOT NULL,
                    TrangThai   VARCHAR(10)    NOT NULL,
                    SoLanThu    INT            NOT NULL,
                    GuiLuc      DATETIME2      NOT NULL,
                    KetQua      NVARCHAR(500)  NULL,
                    MsgId       VARCHAR(50)    NULL,
                    NgayTao     DATETIME2      NOT NULL,
                    DaGuiLuc    DATETIME2      NULL
                );
                CREATE INDEX IX_TinNhanZalos_TrangThai_GuiLuc ON TinNhanZalos (TrangThai, GuiLuc);
                CREATE INDEX IX_TinNhanZalos_DonHangId ON TinNhanZalos (DonHangId);
            END

            IF NOT EXISTS (SELECT * FROM sys.tables WHERE name = 'CauHinhs')
            BEGIN
                CREATE TABLE CauHinhs (
                    Khoa   VARCHAR(100)   NOT NULL CONSTRAINT PK_CauHinhs PRIMARY KEY,
                    GiaTri NVARCHAR(1000) NULL
                );
            END
        ");

        // Mức phí ship mặc định, chỉ chèn 1 lần duy nhất (có cờ đánh dấu): quản trị viên xóa hết các mức thì không chèn lại.
        // Dưới 300k ship 30k, từ 300k ship 15k, từ 500k miễn phí. Sửa tại /quan-tri/cau-hinh-ship.
        const string coKhoiTao = "PhiShip.DaKhoiTao";
        if (!await context.CauHinhs.AnyAsync(c => c.Khoa == coKhoiTao))
        {
            if (!await context.MucPhiShips.AnyAsync())
            {
                context.MucPhiShips.AddRange(
                    new MucPhiShip { DonToiThieu = 0, PhiShip = 30000 },
                    new MucPhiShip { DonToiThieu = 300000, PhiShip = 15000 },
                    new MucPhiShip { DonToiThieu = 500000, PhiShip = 0 });
            }
            context.CauHinhs.Add(new CauHinh { Khoa = coKhoiTao, GiaTri = "1" });
            await context.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Chỉ chạy khi bảng NguoiDungs CHƯA có tài khoản nào: tạo 1 Quản trị viên từ cấu hình AdminAccount
    /// (Username/Password trong appsettings.json). Mật khẩu được băm trước khi lưu và bắt buộc đổi ở lần đăng nhập đầu.
    /// Sau khi đã có tài khoản, cấu hình AdminAccount KHÔNG còn được dùng để đăng nhập nữa.
    /// </summary>
    private static async Task KhoiTaoTaiKhoanQuanTriAsync(ThaiBeerDbContext context, IConfiguration configuration, ILogger logger)
    {
        if (await context.NguoiDungs.AnyAsync())
            return;

        var tenDangNhap = (configuration["AdminAccount:Username"] ?? "admin").Trim().ToLowerInvariant();
        var matKhau = configuration["AdminAccount:Password"];

        if (string.IsNullOrWhiteSpace(matKhau))
        {
            logger.LogError("Bảng NguoiDungs trống và chưa cấu hình AdminAccount:Password, không thể tạo tài khoản quản trị đầu tiên.");
            return;
        }

        var admin = new NguoiDung
        {
            TenDangNhap = tenDangNhap,
            HoTen = "Quản Trị Viên ThaiBeer",
            VaiTro = VaiTroNguoiDung.QuanTriVien,
            TrangThaiHoatDong = true,
            PhaiDoiMatKhau = true,
            MaBaoMat = Guid.NewGuid().ToString("N"),
            NgayTao = DateTime.UtcNow
        };
        admin.MatKhauHash = new PasswordHasher<NguoiDung>().HashPassword(admin, matKhau);

        context.NguoiDungs.Add(admin);
        await context.SaveChangesAsync();

        logger.LogWarning("Đã tạo tài khoản quản trị đầu tiên '{TenDangNhap}' từ cấu hình AdminAccount. Hãy đăng nhập, đổi mật khẩu và xóa AdminAccount:Password khỏi appsettings.json.", tenDangNhap);
    }
}
