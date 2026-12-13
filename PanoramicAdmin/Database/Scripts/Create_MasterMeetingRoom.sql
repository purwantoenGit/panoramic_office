USE [db_panoramic];

-- Master Agenda > Lokasi Meeting: daftar ruang meeting dan lokasinya.
IF OBJECT_ID(N'dbo.pano_master_meeting_room', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_master_meeting_room]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [Name] nvarchar(150) NOT NULL,
        [Location] nvarchar(150) NOT NULL,
        CONSTRAINT [PK_pano_master_meeting_room] PRIMARY KEY ([Id])
    );

    CREATE UNIQUE INDEX [UX_pano_master_meeting_room_Name_Location]
        ON [dbo].[pano_master_meeting_room] ([Name], [Location]);
END;
