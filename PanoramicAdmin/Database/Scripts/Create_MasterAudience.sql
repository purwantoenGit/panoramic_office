USE [db_panoramic];

-- Master Agenda > Master Audience: daftar audience agenda dan asalnya (departemen/perusahaan).
IF OBJECT_ID(N'dbo.pano_master_audience', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_master_audience]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Origin] nvarchar(150) NOT NULL,
        CONSTRAINT [PK_pano_master_audience] PRIMARY KEY ([Id])
    );

    CREATE UNIQUE INDEX [UX_pano_master_audience_Name_Origin]
        ON [dbo].[pano_master_audience] ([Name], [Origin]);
END;
