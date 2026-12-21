USE [db_panoramic];

-- Big Bang Project: site existing (sudah ada sebelum rencana tahun berjalan) per project, status Plan/Done/Progress/Overdue.
IF OBJECT_ID(N'dbo.pano_big_bang_existing', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_big_bang_existing]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [ProjectId] int NOT NULL,
        [SiteName] nvarchar(100) NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_pano_big_bang_existing] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_pano_big_bang_existing_Project] FOREIGN KEY ([ProjectId])
            REFERENCES [dbo].[pano_MasterProject] ([Id]) ON DELETE CASCADE
    );

    -- Satu site hanya punya satu status per project.
    CREATE UNIQUE INDEX [UX_pano_big_bang_existing_Project_Site]
        ON [dbo].[pano_big_bang_existing] ([ProjectId], [SiteName]);
END;

-- Batasan status (aman dijalankan ulang; memperbarui tabel lama yang hanya mengenal Done/Overdue).
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_pano_big_bang_existing_Status')
    ALTER TABLE [dbo].[pano_big_bang_existing] DROP CONSTRAINT [CK_pano_big_bang_existing_Status];

ALTER TABLE [dbo].[pano_big_bang_existing]
    ADD CONSTRAINT [CK_pano_big_bang_existing_Status]
    CHECK ([Status] IN (N'Plan', N'Done', N'Progress', N'Overdue'));
