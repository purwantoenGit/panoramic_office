USE [db_panoramic];

IF OBJECT_ID(N'dbo.pano_agenda', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_agenda]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [Date] date NOT NULL,
        [Organizer] nvarchar(100) NOT NULL,
        [Start] time(0) NOT NULL,
        [End] time(0) NOT NULL,
        [IsRoutine] bit NOT NULL CONSTRAINT [DF_pano_agenda_IsRoutine] DEFAULT (0),
        [Name] nvarchar(250) NOT NULL,
        [Audience] nvarchar(500) NOT NULL CONSTRAINT [DF_pano_agenda_Audience] DEFAULT (N''),
        [Location] nvarchar(250) NOT NULL CONSTRAINT [DF_pano_agenda_Location] DEFAULT (N''),
        [UpdatedAt] datetime2(0) NOT NULL
            CONSTRAINT [DF_pano_agenda_UpdatedAt] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_pano_agenda] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_pano_agenda_Time] CHECK ([End] > [Start])
    );

    CREATE INDEX [IX_pano_agenda_Date_Start]
        ON [dbo].[pano_agenda] ([Date], [Start]);
END;
