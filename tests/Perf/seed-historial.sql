-- Siembra el historial del enunciado: 180.000 asesoras y 36 campañas x 150.000 pedidos (~5,4 M) + 1 línea por pedido.
-- Uso: sqlcmd -C -I -S localhost,14333 -U sa -P <pwd> -d NaturalAndinaPerf -i seed-historial.sql
SET NOCOUNT ON;
IF NOT EXISTS (SELECT 1 FROM Asesora WHERE Codigo = 'S-000001')
BEGIN
  ;WITH n AS (SELECT TOP (180000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i FROM sys.all_objects a CROSS JOIN sys.all_objects b)
  INSERT Asesora (Codigo, Nombre, Documento, Celular, DireccionEntrega, CupoAsignado, CupoUtilizado, Estado)
  SELECT 'S-' + RIGHT('000000' + CAST(i AS varchar(6)), 6), 'Asesora sintetica ' + CAST(i AS varchar(6)),
         CAST(1000000 + i AS varchar(20)), '3000000000', 'Calle sintetica ' + CAST(i AS varchar(6)), 5000000, 0, 'Activa'
  FROM n;
END
DECLARE @c int = 1;
WHILE @c <= 36
BEGIN
  DECLARE @camp varchar(7) = CASE WHEN @c <= 18 THEN '2025-' ELSE '2026-' END
        + RIGHT('0' + CAST(((@c - 1) % 18) + 1 AS varchar(2)), 2);
  IF NOT EXISTS (SELECT 1 FROM Pedido WHERE Campana = @camp)
  BEGIN
    ;WITH n AS (SELECT TOP (150000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS i FROM sys.all_objects a CROSS JOIN sys.all_objects b)
    INSERT Pedido (Campana, AsesoraCodigo, Estado, ValorCatalogo, Ganancia, AyudasVentas, ValorAPagar, DireccionEntrega, CelularContacto, FechaRegistro, ClaveIdempotencia)
    SELECT @camp, 'S-' + RIGHT('000000' + CAST(i AS varchar(6)), 6), 'PendientePago', 200000, 50000, 0, 150000,
           'Calle sintetica 123', '3000000000', SYSDATETIMEOFFSET(), NULL
    FROM n ORDER BY i;
    INSERT LineaPedido (PedidoId, CodigoProducto, Cantidad, PrecioUnitario, Tipo)
    SELECT Id, '20533', 2, 100000, 'Linea' FROM Pedido WHERE Campana = @camp;
  END
  SET @c += 1;
END
SELECT COUNT_BIG(*) AS pedidos FROM Pedido;
