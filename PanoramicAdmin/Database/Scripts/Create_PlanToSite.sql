USE [db_panoramic];

-- Agenda > Plan to Site: penugasan PIC (pano_master_pic) dinas ke site berdasarkan rencana Big Bang Project.
IF OBJECT_ID(N'dbo.pano_plan_to_site', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_plan_to_site]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [PicId] int NOT NULL,
        [ProjectId] int NOT NULL,
        [SiteName] nvarchar(100) NOT NULL,
        [StartDate] date NOT NULL,
        [EndDate] date NOT NULL,
        [Note] nvarchar(300) NULL,
        CONSTRAINT [PK_pano_plan_to_site] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_pano_plan_to_site_pic] FOREIGN KEY ([PicId])
            REFERENCES [dbo].[pano_master_pic] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_pano_plan_to_site_project] FOREIGN KEY ([ProjectId])
            REFERENCES [dbo].[pano_MasterProject] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [CK_pano_plan_to_site_dates] CHECK ([EndDate] >= [StartDate])
    );

    CREATE INDEX [IX_pano_plan_to_site_StartDate] ON [dbo].[pano_plan_to_site] ([StartDate]);
END;
