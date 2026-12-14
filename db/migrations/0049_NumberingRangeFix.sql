-- Corrige los rangos que quedaron con un consecutivo anterior al número desde
-- (por ejemplo, al editar el rango FV a 300-1500 sin reiniciar el consecutivo).
UPDATE dbo.T_RangoNumeracion
SET Consecutivo = CASE
        WHEN NumeroDesde > 0 AND Consecutivo < NumeroDesde
            THEN NumeroDesde - 1
        ELSE Consecutivo
    END
WHERE Consecutivo < NumeroDesde;
GO
