USE [db_panoramic];

-- Master Agenda > Master Organizer: daftar organizer agenda dan asalnya (departemen/perusahaan).
IF OBJECT_ID(N'dbo.pano_master_organizer', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_master_organizer]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [Origin] nvarchar(150) NOT NULL,
        CONSTRAINT [PK_pano_master_organizer] PRIMARY KEY ([Id])
    );

    CREATE UNIQUE INDEX [UX_pano_master_organizer_Name_Origin]
        ON [dbo].[pano_master_organizer] ([Name], [Origin]);
END;
