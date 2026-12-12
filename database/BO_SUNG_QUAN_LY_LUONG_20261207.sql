-- Migration: Bo sung module Quan ly luong nhan vien (Payroll)
-- Chay tren CSDL V3 sau khi da co migration V3_20261108_WORKFLOW va DOI_TEN_BANG_BO_V3_20261111.sql.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET QUOTED_IDENTIFIER ON;
SET NUMERIC_ROUNDABORT OFF;

IF DB_NAME() IN (N'master', N'model', N'msdb', N'tempdb')
    THROW 51600, N'Hay chon CSDL ung dung V3.', 1;

IF OBJECT_ID(N'dbo.v3_schema_migration', N'U') IS NULL
    OR NOT EXISTS (SELECT 1 FROM dbo.v3_schema_migration WHERE version = 'V3_20261108_WORKFLOW')
    THROW 51601, N'Can ap dung migration V3_20261108_WORKFLOW truoc.', 1;

IF OBJECT_ID(N'dbo.cong_viec_sua_chua', N'U') IS NULL
    THROW 51602, N'Khong tim thay bang dbo.cong_viec_sua_chua. Can chay DOI_TEN_BANG_BO_V3_20261111.sql truoc.', 1;

IF EXISTS (SELECT 1 FROM dbo.v3_schema_migration WHERE version = 'V3_20261207_PAYROLL')
BEGIN
    PRINT N'Migration V3_20261207_PAYROLL da duoc ap dung truoc do.';
    RETURN;
END

BEGIN TRY
    BEGIN TRANSACTION;

    IF OBJECT_ID(N'dbo.cau_hinh_luong_nhan_vien', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.cau_hinh_luong_nhan_vien (
            nhan_vien_id bigint NOT NULL CONSTRAINT pk_chlnv PRIMARY KEY
                REFERENCES dbo.nhan_vien(id),
            luong_co_ban decimal(14,2) NOT NULL CONSTRAINT df_chlnv_lcb DEFAULT 0
                CONSTRAINT ck_chlnv_lcb CHECK (luong_co_ban >= 0),
            phu_cap_chuc_vu decimal(14,2) NOT NULL CONSTRAINT df_chlnv_pccv DEFAULT 0
                CONSTRAINT ck_chlnv_pccv CHECK (phu_cap_chuc_vu >= 0),
            phu_cap_khac decimal(14,2) NOT NULL CONSTRAINT df_chlnv_pck DEFAULT 0
                CONSTRAINT ck_chlnv_pck CHECK (phu_cap_khac >= 0),
            ngay_cong_chuan decimal(5,2) NOT NULL CONSTRAINT df_chlnv_ncc DEFAULT 26
                CONSTRAINT ck_chlnv_ncc CHECK (ngay_cong_chuan > 0 AND ngay_cong_chuan <= 31),
            co_dong_bao_hiem bit NOT NULL CONSTRAINT df_chlnv_bh DEFAULT 0,
            muc_luong_dong_bh decimal(14,2) NOT NULL CONSTRAINT df_chlnv_mldbh DEFAULT 0
                CONSTRAINT ck_chlnv_mldbh CHECK (muc_luong_dong_bh >= 0),
            tu_tinh_thue_tncn bit NOT NULL CONSTRAINT df_chlnv_tncn DEFAULT 0,
            so_nguoi_phu_thuoc int NOT NULL CONSTRAINT df_chlnv_npt DEFAULT 0
                CONSTRAINT ck_chlnv_npt CHECK (so_nguoi_phu_thuoc >= 0),
            so_tai_khoan varchar(50) NULL,
            ten_ngan_hang nvarchar(150) NULL,
            ghi_chu nvarchar(500) NULL,
            nguoi_cap_nhat_id bigint NULL REFERENCES dbo.nhan_vien(id),
            cap_nhat_luc datetime2(3) NOT NULL CONSTRAINT df_chlnv_cap_nhat DEFAULT SYSUTCDATETIME()
        );
    END

    IF OBJECT_ID(N'dbo.ky_luong', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.ky_luong (
            id bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_ky_luong PRIMARY KEY,
            thang int NOT NULL CONSTRAINT ck_kl_thang CHECK (thang BETWEEN 1 AND 12),
            nam int NOT NULL CONSTRAINT ck_kl_nam CHECK (nam BETWEEN 2020 AND 2100),
            trang_thai varchar(20) NOT NULL CONSTRAINT df_kl_trang_thai DEFAULT 'NHAP'
                CONSTRAINT ck_kl_trang_thai CHECK (trang_thai IN ('NHAP','DA_DUYET','DA_CHI_TRA')),
            tong_quy_luong decimal(16,2) NOT NULL CONSTRAINT df_kl_tong DEFAULT 0,
            nguoi_tao_id bigint NOT NULL REFERENCES dbo.nhan_vien(id),
            tao_luc datetime2(3) NOT NULL CONSTRAINT df_kl_tao DEFAULT SYSUTCDATETIME(),
            nguoi_duyet_id bigint NULL REFERENCES dbo.nhan_vien(id),
            duyet_luc datetime2(3) NULL,
            ghi_chu nvarchar(500) NULL,
            CONSTRAINT uq_ky_luong_thang_nam UNIQUE (thang, nam)
        );
    END

    IF OBJECT_ID(N'dbo.phieu_luong', N'U') IS NULL
    BEGIN
        CREATE TABLE dbo.phieu_luong (
            id bigint IDENTITY(1,1) NOT NULL CONSTRAINT pk_phieu_luong PRIMARY KEY,
            ky_luong_id bigint NOT NULL REFERENCES dbo.ky_luong(id) ON DELETE CASCADE,
            nhan_vien_id bigint NOT NULL REFERENCES dbo.nhan_vien(id),
            chuc_vu_snapshot varchar(20) NOT NULL,
            ngay_cong_chuan decimal(5,2) NOT NULL CONSTRAINT ck_pl_ncc CHECK (ngay_cong_chuan > 0 AND ngay_cong_chuan <= 31),
            ngay_cong_thuc_te decimal(5,2) NOT NULL CONSTRAINT ck_pl_nctt CHECK (ngay_cong_thuc_te >= 0 AND ngay_cong_thuc_te <= 31),
            luong_co_ban decimal(14,2) NOT NULL CONSTRAINT df_pl_lcb DEFAULT 0,
            luong_theo_ngay_cong decimal(14,2) NOT NULL CONSTRAINT df_pl_ltnc DEFAULT 0,
            phu_cap_chuc_vu decimal(14,2) NOT NULL CONSTRAINT df_pl_pccv DEFAULT 0,
            phu_cap_khac decimal(14,2) NOT NULL CONSTRAINT df_pl_pck DEFAULT 0,
            tien_cong_sua_chua decimal(14,2) NOT NULL CONSTRAINT df_pl_tcsc DEFAULT 0,
            so_viec_sua_chua int NOT NULL CONSTRAINT df_pl_svsc DEFAULT 0,
            thuong decimal(14,2) NOT NULL CONSTRAINT df_pl_thuong DEFAULT 0
                CONSTRAINT ck_pl_thuong CHECK (thuong >= 0),
            khau_tru_bao_hiem decimal(14,2) NOT NULL CONSTRAINT df_pl_bh DEFAULT 0
                CONSTRAINT ck_pl_bh CHECK (khau_tru_bao_hiem >= 0),
            thue_tncn decimal(14,2) NOT NULL CONSTRAINT df_pl_tncn DEFAULT 0
                CONSTRAINT ck_pl_tncn CHECK (thue_tncn >= 0),
            phat_khau_tru decimal(14,2) NOT NULL CONSTRAINT df_pl_phat DEFAULT 0
                CONSTRAINT ck_pl_phat CHECK (phat_khau_tru >= 0),
            tam_ung decimal(14,2) NOT NULL CONSTRAINT df_pl_tu DEFAULT 0
                CONSTRAINT ck_pl_tu CHECK (tam_ung >= 0),
            thuc_linh decimal(14,2) NOT NULL CONSTRAINT df_pl_tl DEFAULT 0,
            trang_thai_chi_tra varchar(20) NOT NULL CONSTRAINT df_pl_ttct DEFAULT 'CHUA_CHI'
                CONSTRAINT ck_pl_ttct CHECK (trang_thai_chi_tra IN ('CHUA_CHI','DA_CHI')),
            phuong_thuc_chi_tra varchar(20) NULL
                CONSTRAINT ck_pl_ptct CHECK (phuong_thuc_chi_tra IS NULL OR phuong_thuc_chi_tra IN ('TIEN_MAT','CHUYEN_KHOAN')),
            ma_tham_chieu_chi_tra nvarchar(100) NULL,
            chi_tra_luc datetime2(3) NULL,
            chi_tra_boi_id bigint NULL REFERENCES dbo.nhan_vien(id),
            ghi_chu nvarchar(500) NULL,
            cap_nhat_luc datetime2(3) NOT NULL CONSTRAINT df_pl_cnl DEFAULT SYSUTCDATETIME(),
            CONSTRAINT uq_phieu_luong_ky_nv UNIQUE (ky_luong_id, nhan_vien_id)
        );
        CREATE INDEX ix_phieu_luong_nv ON dbo.phieu_luong(nhan_vien_id, ky_luong_id);
    END

    IF COL_LENGTH(N'dbo.cong_viec_sua_chua', N'phieu_luong_id') IS NULL
    BEGIN
        ALTER TABLE dbo.cong_viec_sua_chua
            ADD phieu_luong_id bigint NULL REFERENCES dbo.phieu_luong(id);
        CREATE INDEX ix_cvs_phieu_luong ON dbo.cong_viec_sua_chua(phieu_luong_id);
    END

    INSERT INTO dbo.v3_schema_migration(version, applied_at)
    VALUES ('V3_20261207_PAYROLL', SYSUTCDATETIME());

    COMMIT TRANSACTION;
    PRINT N'Ap dung thanh cong migration V3_20261207_PAYROLL.';
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
