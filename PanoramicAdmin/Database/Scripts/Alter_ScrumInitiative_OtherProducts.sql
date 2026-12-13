-- Menambah produk Digital Initiative (selain SMARE dan OMP) ke constraint Initiative.
-- Jalankan sekali di database sebelum memakai Sprint Monitoring produk baru.
DECLARE @list nvarchar(max) =
    N'N''SMARE'', N''OMP'', N''OPA'', N''MH02'', N''OBSMS'', N''MIR'', N''CAS'', N''TRANSMAN'', ' +
    N'N''IFLASH'', N''H2D'', N''RDOZER'', N''DTWIN'', N''CCTV'', N''COMPVIS''';

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_pano_scrum_sprint_Initiative')
    ALTER TABLE dbo.pano_scrum_sprint DROP CONSTRAINT CK_pano_scrum_sprint_Initiative;
EXEC (N'ALTER TABLE dbo.pano_scrum_sprint ADD CONSTRAINT CK_pano_scrum_sprint_Initiative CHECK ([Initiative] IN (' + @list + N'))');

IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_pano_scrum_product_backlog_item_Initiative')
    ALTER TABLE dbo.pano_scrum_product_backlog_item DROP CONSTRAINT CK_pano_scrum_product_backlog_item_Initiative;
EXEC (N'ALTER TABLE dbo.pano_scrum_product_backlog_item ADD CONSTRAINT CK_pano_scrum_product_backlog_item_Initiative CHECK ([Initiative] IN (' + @list + N'))');
