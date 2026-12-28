USE [db_panoramic];

-- Master Admin > Master Division: daftar division beserta status aktif.
IF OBJECT_ID(N'dbo.pano_master_division', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_master_division]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [Name] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL
            CONSTRAINT [DF_pano_master_division_IsActive] DEFAULT (1),
        CONSTRAINT [PK_pano_master_division] PRIMARY KEY ([Id])
    );

    CREATE UNIQUE INDEX [UX_pano_master_division_Name]
        ON [dbo].[pano_master_division] ([Name]);
END;
