USE [db_panoramic];

-- Agenda berulang gaya Outlook: template + aturan ulang di series, kejadian yang diubah/dihapus di exception.
-- Kejadian dihitung saat dibaca, jadi "tanpa tanggal akhir" tidak membuat baris tak terbatas.

IF OBJECT_ID(N'dbo.pano_agenda_series', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_agenda_series]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [Organizer] nvarchar(100) NOT NULL,
        [Start] time(0) NOT NULL,
        [End] time(0) NOT NULL,
        [IsRoutine] bit NOT NULL CONSTRAINT [DF_pano_agenda_series_IsRoutine] DEFAULT (0),
        [Name] nvarchar(250) NOT NULL,
        [Audience] nvarchar(500) NOT NULL CONSTRAINT [DF_pano_agenda_series_Audience] DEFAULT (N''),
        [Location] nvarchar(250) NOT NULL CONSTRAINT [DF_pano_agenda_series_Location] DEFAULT (N''),
        [StartDate] date NOT NULL,
        [Frequency] nvarchar(20) NOT NULL,      -- Daily, Weekly, Monthly, Yearly
        [Interval] int NOT NULL CONSTRAINT [DF_pano_agenda_series_Interval] DEFAULT (1),
        [DaysOfWeek] int NOT NULL CONSTRAINT [DF_pano_agenda_series_DaysOfWeek] DEFAULT (0), -- bitmask, Minggu = bit 0
        [DayOfMonth] int NULL,
        [WeekOfMonth] int NULL,                 -- 1-4, 5 = terakhir
        [Weekday] int NULL,                     -- 0 = Minggu ... 6 = Sabtu
        [EndType] nvarchar(20) NOT NULL,        -- Never, Count, Date
        [EndDate] date NULL,
        [OccurrenceCount] int NULL,
        [UpdatedAt] datetime2(0) NOT NULL
            CONSTRAINT [DF_pano_agenda_series_UpdatedAt] DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_pano_agenda_series] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_pano_agenda_series_Time] CHECK ([End] > [Start]),
        CONSTRAINT [CK_pano_agenda_series_Frequency] CHECK ([Frequency] IN (N'Daily', N'Weekly', N'Monthly', N'Yearly')),
        CONSTRAINT [CK_pano_agenda_series_EndType] CHECK ([EndType] IN (N'Never', N'Count', N'Date')),
        CONSTRAINT [CK_pano_agenda_series_Interval] CHECK ([Interval] BETWEEN 1 AND 99)
    );

    CREATE INDEX [IX_pano_agenda_series_StartDate]
        ON [dbo].[pano_agenda_series] ([StartDate]);
END;

IF OBJECT_ID(N'dbo.pano_agenda_exception', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_agenda_exception]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [SeriesId] int NOT NULL,
        [OriginalDate] date NOT NULL,           -- tanggal kejadian menurut aturan ulang
        [IsDeleted] bit NOT NULL CONSTRAINT [DF_pano_agenda_exception_IsDeleted] DEFAULT (0),
        [NewDate] date NULL,                    -- tanggal baru bila kejadian dipindah
        [Organizer] nvarchar(100) NULL,         -- kolom di bawah kosong = ikut template seri
        [Start] time(0) NULL,
        [End] time(0) NULL,
        [IsRoutine] bit NULL,
        [Name] nvarchar(250) NULL,
        [Audience] nvarchar(500) NULL,
        [Location] nvarchar(250) NULL,
        CONSTRAINT [PK_pano_agenda_exception] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_pano_agenda_exception_series] FOREIGN KEY ([SeriesId])
            REFERENCES [dbo].[pano_agenda_series] ([Id]) ON DELETE CASCADE
    );

    CREATE UNIQUE INDEX [UX_pano_agenda_exception_Series_Date]
        ON [dbo].[pano_agenda_exception] ([SeriesId], [OriginalDate]);

    CREATE INDEX [IX_pano_agenda_exception_NewDate]
        ON [dbo].[pano_agenda_exception] ([NewDate]);
END;
