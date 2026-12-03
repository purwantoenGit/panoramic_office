USE [db_panoramic];

IF OBJECT_ID(N'dbo.pano_kpi_divisi', N'U') IS NULL
BEGIN
    CREATE TABLE [dbo].[pano_kpi_divisi]
    (
        [Id] int IDENTITY(1,1) NOT NULL,
        [Year] int NOT NULL,
        [Perspective] nvarchar(100) NOT NULL,
        [Indicator] nvarchar(250) NOT NULL,
        [Unit] nvarchar(50) NOT NULL,
        [Weight] decimal(5,2) NOT NULL,
        [SemesterTarget] nvarchar(1000) NOT NULL,
        [YearTarget] nvarchar(1000) NOT NULL,
        [Formula] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_pano_kpi_divisi] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_pano_kpi_divisi_Year] CHECK ([Year] BETWEEN 2000 AND 9999),
        CONSTRAINT [CK_pano_kpi_divisi_Weight] CHECK ([Weight] BETWEEN 0 AND 100),
        CONSTRAINT [UX_pano_kpi_divisi_Year_Perspective_Indicator]
            UNIQUE ([Year], [Perspective], [Indicator])
    );
END;
