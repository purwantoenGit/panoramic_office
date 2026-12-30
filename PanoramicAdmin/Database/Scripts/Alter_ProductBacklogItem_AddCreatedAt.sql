-- Menambah kolom tanggal dibuat (CreatedAt) pada Product Backlog Item.
-- Jalankan sekali di database kantor SEBELUM menjalankan aplikasi versi terbaru.
-- PBI yang sudah ada diberi tanggal saat skrip ini dijalankan.
IF COL_LENGTH(N'dbo.pano_scrum_product_backlog_item', N'CreatedAt') IS NULL
BEGIN
    ALTER TABLE dbo.pano_scrum_product_backlog_item
        ADD [CreatedAt] datetime2(0) NOT NULL
            CONSTRAINT [DF_pano_scrum_product_backlog_item_CreatedAt] DEFAULT (SYSDATETIME());
END;
