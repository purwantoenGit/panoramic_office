USE [db_panoramic];

-- Big Bang Project: memecah satu project jadi 2 baris (harus dijalankan di database kantor, sebelum memakai aplikasi versi ini).
-- Tanpa GO supaya bisa dijalankan dari klien SQL mana pun. Setiap langkah yang memakai kolom Part yang baru dibuat
-- dijalankan lewat EXEC, karena SQL Server memeriksa nama kolom sebelum batch berjalan. Aman dijalankan ulang.

-- Nama kedua bagian project yang dipecah. Project yang tidak ada di tabel ini tetap satu baris.
IF OBJECT_ID(N'dbo.pano_big_bang_split', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_big_bang_split]
    (
        [ProjectId] int NOT NULL,
        [Name1] nvarchar(50) NOT NULL,
        [Name2] nvarchar(50) NOT NULL,
        CONSTRAINT [PK_pano_big_bang_split] PRIMARY KEY ([ProjectId]),
        CONSTRAINT [FK_pano_big_bang_split_Project] FOREIGN KEY ([ProjectId])
            REFERENCES [dbo].[pano_MasterProject] ([Id]) ON DELETE CASCADE
    );
END;

-- Kolom Part (0 = baris pertama, 1 = baris kedua) pada rencana dan site existing; data lama otomatis Part 0.
IF COL_LENGTH(N'dbo.pano_big_bang_plan', N'Part') IS NULL
    EXEC (N'ALTER TABLE [dbo].[pano_big_bang_plan] ADD [Part] tinyint NOT NULL CONSTRAINT [DF_pano_big_bang_plan_Part] DEFAULT (0)');

IF COL_LENGTH(N'dbo.pano_big_bang_existing', N'Part') IS NULL
    EXEC (N'ALTER TABLE [dbo].[pano_big_bang_existing] ADD [Part] tinyint NOT NULL CONSTRAINT [DF_pano_big_bang_existing_Part] DEFAULT (0)');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_pano_big_bang_plan_Part')
    EXEC (N'ALTER TABLE [dbo].[pano_big_bang_plan] ADD CONSTRAINT [CK_pano_big_bang_plan_Part] CHECK ([Part] IN (0, 1))');

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_pano_big_bang_existing_Part')
    EXEC (N'ALTER TABLE [dbo].[pano_big_bang_existing] ADD CONSTRAINT [CK_pano_big_bang_existing_Part] CHECK ([Part] IN (0, 1))');

-- Satu site hanya sekali per project per baris (sebelumnya per project).
IF EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_pano_big_bang_plan_Project_Year_Site'
           AND [object_id] = OBJECT_ID(N'dbo.pano_big_bang_plan'))
    DROP INDEX [UX_pano_big_bang_plan_Project_Year_Site] ON [dbo].[pano_big_bang_plan];

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_pano_big_bang_plan_Project_Year_Part_Site'
               AND [object_id] = OBJECT_ID(N'dbo.pano_big_bang_plan'))
    EXEC (N'CREATE UNIQUE INDEX [UX_pano_big_bang_plan_Project_Year_Part_Site]
        ON [dbo].[pano_big_bang_plan] ([ProjectId], [Year], [Part], [SiteName])');

IF EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_pano_big_bang_existing_Project_Site'
           AND [object_id] = OBJECT_ID(N'dbo.pano_big_bang_existing'))
    DROP INDEX [UX_pano_big_bang_existing_Project_Site] ON [dbo].[pano_big_bang_existing];

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_pano_big_bang_existing_Project_Part_Site'
               AND [object_id] = OBJECT_ID(N'dbo.pano_big_bang_existing'))
    EXEC (N'CREATE UNIQUE INDEX [UX_pano_big_bang_existing_Project_Part_Site]
        ON [dbo].[pano_big_bang_existing] ([ProjectId], [Part], [SiteName])');
