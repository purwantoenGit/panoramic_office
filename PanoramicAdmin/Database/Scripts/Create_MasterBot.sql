USE [db_panoramic];

IF OBJECT_ID(N'dbo.pano_master_bot', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_master_bot]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [BotKey] nvarchar(50) NOT NULL,
        [TriggerWords] nvarchar(500) NOT NULL,
        [FilterValue] nvarchar(100) NOT NULL,
        [Active] bit NOT NULL
            CONSTRAINT [DF_pano_master_bot_Active] DEFAULT (1),
        CONSTRAINT [PK_pano_master_bot] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS
(
    SELECT 1
    FROM [dbo].[pano_master_bot]
    WHERE [BotKey] = N'mom'
      AND [TriggerWords] = N'mom,p5m,kemarin'
      AND [FilterValue] = N'P5M'
)
BEGIN
    INSERT INTO [dbo].[pano_master_bot] ([BotKey], [TriggerWords], [FilterValue], [Active])
    VALUES (N'mom', N'mom,p5m,kemarin', N'P5M', 1);
END;
