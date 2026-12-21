USE [db_panoramic];

-- Big Bang Project: rencana implementasi project (Master Project) per site dan quarter.
IF OBJECT_ID(N'dbo.pano_big_bang_plan', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_big_bang_plan]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [ProjectId] int NOT NULL,
        [Year] int NOT NULL,
        [Quarter] tinyint NOT NULL,
        [SiteName] nvarchar(100) NOT NULL,
        [IsFinished] bit NOT NULL CONSTRAINT [DF_pano_big_bang_plan_IsFinished] DEFAULT (0),
        [FinishedDate] date NULL,
        CONSTRAINT [PK_pano_big_bang_plan] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_pano_big_bang_plan_Quarter] CHECK ([Quarter] BETWEEN 1 AND 4),
        CONSTRAINT [FK_pano_big_bang_plan_Project] FOREIGN KEY ([ProjectId])
            REFERENCES [dbo].[pano_MasterProject] ([Id]) ON DELETE CASCADE
    );

    -- Satu site hanya diimplementasikan sekali per project per tahun.
    CREATE UNIQUE INDEX [UX_pano_big_bang_plan_Project_Year_Site]
        ON [dbo].[pano_big_bang_plan] ([ProjectId], [Year], [SiteName]);
END;
