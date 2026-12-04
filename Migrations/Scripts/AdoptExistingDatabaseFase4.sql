SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
    THROW 51000, 'No se encontró el historial de migraciones de EF Core.', 1;

IF EXISTS (
    SELECT 1
    FROM dbo.__EFMigrationsHistory
    WHERE MigrationId = N'20261203225654_Fase4ServiciosWeb')
BEGIN
    COMMIT TRANSACTION;
    RETURN;
END;

IF NOT EXISTS (
    SELECT 1
    FROM dbo.__EFMigrationsHistory
    WHERE MigrationId = N'20261114235229_InicialDenuncias')
    OR NOT EXISTS (
        SELECT 1
        FROM dbo.__EFMigrationsHistory
        WHERE MigrationId = N'20261116051919_Catalogos')
    OR NOT EXISTS (
        SELECT 1
        FROM dbo.__EFMigrationsHistory
        WHERE MigrationId = N'20261117180447_DenunciasP3')
    THROW 51001, 'La base no tiene el historial de fases esperado; no se modificó.', 1;

IF OBJECT_ID(N'dbo.Categorias', N'U') IS NULL
    OR OBJECT_ID(N'dbo.Departamentos', N'U') IS NULL
    OR OBJECT_ID(N'dbo.Estados', N'U') IS NULL
    OR OBJECT_ID(N'dbo.Prioridades', N'U') IS NULL
    OR OBJECT_ID(N'dbo.Denuncias', N'U') IS NULL
    OR OBJECT_ID(N'dbo.DenunciasDuplicadas', N'U') IS NULL
    OR OBJECT_ID(N'dbo.EvidenciasDenuncia', N'U') IS NULL
    OR OBJECT_ID(N'dbo.HistorialDenuncias', N'U') IS NULL
    THROW 51002, 'Faltan tablas esperadas de las fases anteriores; no se modificó.', 1;

IF EXISTS (SELECT 1 FROM dbo.Denuncias)
    OR EXISTS (SELECT 1 FROM dbo.DenunciasDuplicadas)
    OR EXISTS (SELECT 1 FROM dbo.EvidenciasDenuncia)
    OR EXISTS (SELECT 1 FROM dbo.HistorialDenuncias)
    THROW 51003, 'Hay denuncias, evidencias o historial que requieren una migración de datos específica; no se modificó.', 1;

IF COL_LENGTH(N'dbo.DenunciasDuplicadas', N'FechaIdentificacion') IS NULL
    OR COL_LENGTH(N'dbo.EvidenciasDenuncia', N'NombreArchivo') IS NULL
    OR COL_LENGTH(N'dbo.EvidenciasDenuncia', N'RutaArchivo') IS NULL
    OR COL_LENGTH(N'dbo.HistorialDenuncias', N'TipoCambio') IS NULL
    OR COL_LENGTH(N'dbo.HistorialDenuncias', N'EstadoNuevoId') IS NULL
    THROW 51004, 'El esquema legado no coincide con el esperado; no se modificó.', 1;

IF EXISTS (
    SELECT Nivel
    FROM dbo.Prioridades
    GROUP BY Nivel
    HAVING COUNT(*) > 1)
    THROW 51005, 'Los niveles de prioridad no son únicos; no se modificó.', 1;

ALTER TABLE dbo.Categorias ALTER COLUMN Nombre nvarchar(100) NOT NULL;
ALTER TABLE dbo.Categorias ALTER COLUMN Descripcion nvarchar(300) NULL;

ALTER TABLE dbo.Departamentos ALTER COLUMN Nombre nvarchar(120) NOT NULL;
ALTER TABLE dbo.Departamentos ADD CorreoContacto nvarchar(254) NULL;

ALTER TABLE dbo.Estados
    ADD ColorIndicador nvarchar(30) NOT NULL
        CONSTRAINT DF_Estados_ColorIndicador DEFAULT (N'Gris') WITH VALUES;
EXEC sys.sp_executesql N'
    UPDATE dbo.Estados
    SET ColorIndicador = CASE Nombre
        WHEN N''Recibido'' THEN N''Gris''
        WHEN N''En proceso'' THEN N''Naranja''
        WHEN N''Enviado a Alcaldía'' THEN N''Azul''
        WHEN N''Finalizado'' THEN N''Verde''
        ELSE N''Gris''
    END;';

ALTER TABLE dbo.Prioridades
    ADD TiempoRespuestaHoras int NOT NULL
        CONSTRAINT DF_Prioridades_TiempoRespuestaHoras DEFAULT (24) WITH VALUES;
EXEC sys.sp_executesql N'
    UPDATE dbo.Prioridades
    SET TiempoRespuestaHoras = CASE Nivel
        WHEN 1 THEN 72
        WHEN 2 THEN 48
        WHEN 3 THEN 24
        ELSE 24
    END;';

DROP INDEX IX_Denuncias_Ticket ON dbo.Denuncias;
ALTER TABLE dbo.Denuncias ALTER COLUMN Ticket nvarchar(32) NOT NULL;
CREATE UNIQUE INDEX IX_Denuncias_Ticket ON dbo.Denuncias(Ticket);
ALTER TABLE dbo.Denuncias ALTER COLUMN Latitud decimal(9, 6) NULL;
ALTER TABLE dbo.Denuncias ALTER COLUMN Longitud decimal(9, 6) NULL;
UPDATE dbo.Denuncias
SET FechaActualizacion = FechaCreacion
WHERE FechaActualizacion IS NULL;
ALTER TABLE dbo.Denuncias ALTER COLUMN FechaActualizacion datetime2 NOT NULL;
ALTER TABLE dbo.Denuncias
    ADD CONSTRAINT DF_Denuncias_FechaActualizacion
        DEFAULT (SYSUTCDATETIME()) FOR FechaActualizacion;
ALTER TABLE dbo.Denuncias
    ADD Eliminada bit NOT NULL
        CONSTRAINT DF_Denuncias_Eliminada DEFAULT (CONVERT(bit, 0)) WITH VALUES;
ALTER TABLE dbo.Denuncias ADD FechaEliminacion datetime2 NULL;

EXEC sys.sp_rename
    N'dbo.DenunciasDuplicadas.FechaIdentificacion',
    N'Fecha',
    N'COLUMN';

EXEC sys.sp_rename
    N'dbo.EvidenciasDenuncia.NombreArchivo',
    N'NombreOriginal',
    N'COLUMN';
EXEC sys.sp_rename
    N'dbo.EvidenciasDenuncia.RutaArchivo',
    N'NombreAlmacenado',
    N'COLUMN';
EXEC sys.sp_executesql N'
    ALTER TABLE dbo.EvidenciasDenuncia
    ALTER COLUMN NombreAlmacenado nvarchar(80) NOT NULL;';
EXEC sys.sp_rename
    N'dbo.EvidenciasDenuncia.TipoContenido',
    N'ContentType',
    N'COLUMN';
EXEC sys.sp_executesql N'
    ALTER TABLE dbo.EvidenciasDenuncia
    ALTER COLUMN ContentType nvarchar(64) NOT NULL;';
EXEC sys.sp_rename
    N'dbo.EvidenciasDenuncia.FechaRegistro',
    N'Fecha',
    N'COLUMN';
ALTER TABLE dbo.EvidenciasDenuncia
    ADD HashSha256 varchar(64) NOT NULL
        CONSTRAINT DF_EvidenciasDenuncia_HashSha256 DEFAULT ('') WITH VALUES;

EXEC sys.sp_rename
    N'dbo.HistorialDenuncias.TipoCambio',
    N'Tipo',
    N'COLUMN';
EXEC sys.sp_executesql N'
    ALTER TABLE dbo.HistorialDenuncias
    ALTER COLUMN Tipo nvarchar(32) NOT NULL;';
EXEC sys.sp_rename
    N'dbo.HistorialDenuncias.EstadoNuevoId',
    N'EstadoId',
    N'COLUMN';
EXEC sys.sp_rename
    N'dbo.HistorialDenuncias.Observaciones',
    N'Detalle',
    N'COLUMN';
EXEC sys.sp_rename
    N'dbo.HistorialDenuncias.FechaCambio',
    N'Fecha',
    N'COLUMN';
ALTER TABLE dbo.HistorialDenuncias
    ADD ActorNombre nvarchar(120) NOT NULL
        CONSTRAINT DF_HistorialDenuncias_ActorNombre DEFAULT (N'Sistema') WITH VALUES;
ALTER TABLE dbo.HistorialDenuncias ADD PrioridadId int NULL;
ALTER TABLE dbo.HistorialDenuncias ADD DepartamentoId int NULL;
ALTER TABLE dbo.HistorialDenuncias ADD CiudadanoId int NULL;

ALTER TABLE dbo.Denuncias
    DROP CONSTRAINT FK_Denuncias_Departamentos_DepartamentoId;
ALTER TABLE dbo.Denuncias
    ADD CONSTRAINT FK_Denuncias_Departamentos_DepartamentoId
        FOREIGN KEY (DepartamentoId) REFERENCES dbo.Departamentos(Id) ON DELETE SET NULL;

ALTER TABLE dbo.DenunciasDuplicadas
    DROP CONSTRAINT FK_DenunciasDuplicadas_Administradores_AdministradorId;
ALTER TABLE dbo.DenunciasDuplicadas
    ADD CONSTRAINT FK_DenunciasDuplicadas_Administradores_AdministradorId
        FOREIGN KEY (AdministradorId) REFERENCES dbo.Administradores(Id) ON DELETE SET NULL;

ALTER TABLE dbo.HistorialDenuncias
    DROP CONSTRAINT FK_HistorialDenuncias_Estados_EstadoNuevoId;
EXEC sys.sp_executesql N'
    ALTER TABLE dbo.HistorialDenuncias
    ADD CONSTRAINT FK_HistorialDenuncias_Estados_EstadoId
        FOREIGN KEY (EstadoId) REFERENCES dbo.Estados(Id) ON DELETE SET NULL;';
ALTER TABLE dbo.HistorialDenuncias
    DROP CONSTRAINT FK_HistorialDenuncias_Administradores_AdministradorId;
ALTER TABLE dbo.HistorialDenuncias
    ADD CONSTRAINT FK_HistorialDenuncias_Administradores_AdministradorId
        FOREIGN KEY (AdministradorId) REFERENCES dbo.Administradores(Id) ON DELETE SET NULL;
EXEC sys.sp_executesql N'
    ALTER TABLE dbo.HistorialDenuncias
    ADD CONSTRAINT FK_HistorialDenuncias_Prioridades_PrioridadId
        FOREIGN KEY (PrioridadId) REFERENCES dbo.Prioridades(Id) ON DELETE SET NULL;
    ALTER TABLE dbo.HistorialDenuncias
    ADD CONSTRAINT FK_HistorialDenuncias_Departamentos_DepartamentoId
        FOREIGN KEY (DepartamentoId) REFERENCES dbo.Departamentos(Id) ON DELETE SET NULL;
    ALTER TABLE dbo.HistorialDenuncias
    ADD CONSTRAINT FK_HistorialDenuncias_Ciudadanos_CiudadanoId
        FOREIGN KEY (CiudadanoId) REFERENCES dbo.Ciudadanos(Id) ON DELETE SET NULL;';

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_DenunciasDuplicadas_Distintas'
      AND parent_object_id = OBJECT_ID(N'dbo.DenunciasDuplicadas'))
    ALTER TABLE dbo.DenunciasDuplicadas WITH CHECK
        ADD CONSTRAINT CK_DenunciasDuplicadas_Distintas
            CHECK (DenunciaOriginalId <> DenunciaDuplicadaId);

CREATE INDEX IX_Denuncias_EstadoId_FechaCreacion
    ON dbo.Denuncias(EstadoId, FechaCreacion);
CREATE INDEX IX_Denuncias_CiudadanoId_FechaCreacion
    ON dbo.Denuncias(CiudadanoId, FechaCreacion);
CREATE INDEX IX_Estados_Orden ON dbo.Estados(Orden);
CREATE UNIQUE INDEX IX_Prioridades_Nivel ON dbo.Prioridades(Nivel);
EXEC sys.sp_executesql N'
    CREATE INDEX IX_HistorialDenuncias_DenunciaId_Fecha
    ON dbo.HistorialDenuncias(DenunciaId, Fecha);';

INSERT INTO dbo.__EFMigrationsHistory (MigrationId, ProductVersion)
VALUES (N'20261203225654_Fase4ServiciosWeb', N'10.0.0');

COMMIT TRANSACTION;
