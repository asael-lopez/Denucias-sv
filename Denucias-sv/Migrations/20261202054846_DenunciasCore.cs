using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemasDenuncias.Migrations;

public partial class DenunciasCore : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[Denuncias]', N'U') IS NULL
BEGIN
    CREATE TABLE [Denuncias] (
        [Id] int NOT NULL IDENTITY,
        [CiudadanoId] int NULL,
        [CreadaPorAdministradorId] int NULL,
        [Ticket] varchar(20) NOT NULL,
        [Categoria] nvarchar(60) NOT NULL,
        [Descripcion] nvarchar(500) NOT NULL,
        [Direccion] nvarchar(180) NOT NULL,
        [Referencia] nvarchar(180) NULL,
        [Latitud] decimal(9,6) NULL,
        [Longitud] decimal(9,6) NULL,
        [CoordenadaAproximada] bit NOT NULL CONSTRAINT [DF_Denuncias_CoordenadaAproximada] DEFAULT 1,
        [Estado] nvarchar(30) NOT NULL CONSTRAINT [DF_Denuncias_Estado] DEFAULT N'Recibido',
        [Prioridad] nvarchar(20) NOT NULL CONSTRAINT [DF_Denuncias_Prioridad] DEFAULT N'Común',
        [Departamento] nvarchar(80) NULL,
        [Resultado] nvarchar(500) NULL,
        [EsDuplicado] bit NOT NULL CONSTRAINT [DF_Denuncias_EsDuplicado] DEFAULT 0,
        [DenunciaOriginalId] int NULL,
        [FechaCreacion] datetime2 NOT NULL CONSTRAINT [DF_Denuncias_FechaCreacion] DEFAULT (SYSUTCDATETIME()),
        [FechaActualizacion] datetime2 NULL,
        CONSTRAINT [PK_Denuncias] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Denuncias_Ciudadanos] FOREIGN KEY ([CiudadanoId]) REFERENCES [Ciudadanos] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_Denuncias_Administradores] FOREIGN KEY ([CreadaPorAdministradorId]) REFERENCES [Administradores] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_Denuncias_Original] FOREIGN KEY ([DenunciaOriginalId]) REFERENCES [Denuncias] ([Id])
    );
END
ELSE
BEGIN
    IF COL_LENGTH(N'[dbo].[Denuncias]', N'CreadaPorAdministradorId') IS NULL
        ALTER TABLE [Denuncias] ADD [CreadaPorAdministradorId] int NULL;
    IF COL_LENGTH(N'[dbo].[Denuncias]', N'Categoria') IS NULL
        ALTER TABLE [Denuncias] ADD [Categoria] nvarchar(60) NULL;
    IF COL_LENGTH(N'[dbo].[Denuncias]', N'Estado') IS NULL
        ALTER TABLE [Denuncias] ADD [Estado] nvarchar(30) NULL;
    IF COL_LENGTH(N'[dbo].[Denuncias]', N'Prioridad') IS NULL
        ALTER TABLE [Denuncias] ADD [Prioridad] nvarchar(20) NULL;
    IF COL_LENGTH(N'[dbo].[Denuncias]', N'CoordenadaAproximada') IS NULL
        ALTER TABLE [Denuncias] ADD [CoordenadaAproximada] bit NOT NULL CONSTRAINT [DF_Denuncias_CoordenadaAproximada] DEFAULT 1;
    IF COL_LENGTH(N'[dbo].[Denuncias]', N'EsDuplicado') IS NULL
        ALTER TABLE [Denuncias] ADD [EsDuplicado] bit NOT NULL CONSTRAINT [DF_Denuncias_EsDuplicado] DEFAULT 0;
    IF COL_LENGTH(N'[dbo].[Denuncias]', N'DenunciaOriginalId') IS NULL
        ALTER TABLE [Denuncias] ADD [DenunciaOriginalId] int NULL;
    IF COL_LENGTH(N'[dbo].[Denuncias]', N'Departamento') IS NULL
        ALTER TABLE [Denuncias] ADD [Departamento] nvarchar(80) NULL;

    IF OBJECT_ID(N'[dbo].[Categorias]', N'U') IS NOT NULL
       AND COL_LENGTH(N'dbo.Denuncias', N'CategoriaId') IS NOT NULL
        EXEC(N'UPDATE d SET d.Categoria = c.Nombre FROM [Denuncias] d JOIN [Categorias] c ON c.Id = d.CategoriaId');
    IF OBJECT_ID(N'[dbo].[Estados]', N'U') IS NOT NULL
       AND COL_LENGTH(N'dbo.Denuncias', N'EstadoId') IS NOT NULL
        EXEC(N'UPDATE d SET d.Estado = e.Nombre FROM [Denuncias] d JOIN [Estados] e ON e.Id = d.EstadoId');
    IF OBJECT_ID(N'[dbo].[Prioridades]', N'U') IS NOT NULL
       AND COL_LENGTH(N'dbo.Denuncias', N'PrioridadId') IS NOT NULL
        EXEC(N'UPDATE d SET d.Prioridad = p.Nombre FROM [Denuncias] d JOIN [Prioridades] p ON p.Id = d.PrioridadId');
    EXEC(N'UPDATE [Denuncias] SET [Estado] = N''Recibido'' WHERE [Estado] IS NULL');
    EXEC(N'UPDATE [Denuncias] SET [Prioridad] = N''Común'' WHERE [Prioridad] IS NULL');
END;

IF OBJECT_ID(N'[dbo].[Evidencias]', N'U') IS NULL
BEGIN
    CREATE TABLE [Evidencias] (
        [Id] int NOT NULL IDENTITY,
        [DenunciaId] int NOT NULL,
        [NombreArchivo] nvarchar(255) NOT NULL,
        [RutaArchivo] nvarchar(500) NOT NULL,
        [ContentType] nvarchar(100) NOT NULL,
        [Tamano] bigint NOT NULL,
        [FechaCreacion] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Evidencias] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Evidencias_Denuncias] FOREIGN KEY ([DenunciaId]) REFERENCES [Denuncias] ([Id]) ON DELETE CASCADE
    );
END;

IF OBJECT_ID(N'[dbo].[HistorialEstados]', N'U') IS NULL
BEGIN
    CREATE TABLE [HistorialEstados] (
        [Id] int NOT NULL IDENTITY,
        [DenunciaId] int NOT NULL,
        [AdministradorId] int NULL,
        [EstadoAnterior] nvarchar(30) NOT NULL,
        [EstadoNuevo] nvarchar(30) NOT NULL,
        [Mensaje] nvarchar(500) NULL,
        [FechaCambio] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_HistorialEstados] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_HistorialEstados_Denuncias] FOREIGN KEY ([DenunciaId]) REFERENCES [Denuncias] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_HistorialEstados_Administradores] FOREIGN KEY ([AdministradorId]) REFERENCES [Administradores] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Denuncias_Ticket' AND object_id = OBJECT_ID(N'[dbo].[Denuncias]'))
    CREATE UNIQUE INDEX [IX_Denuncias_Ticket] ON [Denuncias] ([Ticket]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Denuncias_Estado' AND object_id = OBJECT_ID(N'[dbo].[Denuncias]'))
    CREATE INDEX [IX_Denuncias_Estado] ON [Denuncias] ([Estado]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Denuncias_Categoria' AND object_id = OBJECT_ID(N'[dbo].[Denuncias]'))
    CREATE INDEX [IX_Denuncias_Categoria] ON [Denuncias] ([Categoria]);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Denuncias_CiudadanoId' AND object_id = OBJECT_ID(N'[dbo].[Denuncias]'))
    CREATE INDEX [IX_Denuncias_CiudadanoId] ON [Denuncias] ([CiudadanoId]);
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[HistorialEstados]', N'U') IS NOT NULL DROP TABLE [HistorialEstados];
IF OBJECT_ID(N'[dbo].[Evidencias]', N'U') IS NOT NULL DROP TABLE [Evidencias];
");
    }
}
