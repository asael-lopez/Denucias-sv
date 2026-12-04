/* =====================================================================
   DAS-BASE.sql  --  Base de datos completa del sistema SistemasDenuncias
   Motor      : SQL Server (LocalDB en desarrollo)
   Contenido  : estructura (migraciones EF Core) + datos
   Restaurar  : sqlcmd -S "(localdb)\MSSQLLocalDB" -E -C -i "DAS-BASE.sql"
   ===================================================================== */

IF DB_ID(N'DAS-BASE') IS NULL
    CREATE DATABASE [DAS-BASE];
GO

USE [DAS-BASE];
GO
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE TABLE [Administradores] (
        [Id] int NOT NULL IDENTITY,
        [NombreCompleto] nvarchar(120) NOT NULL,
        [Dui] varchar(10) NOT NULL,
        [PasswordHash] nvarchar(255) NOT NULL,
        [Rol] int NOT NULL,
        [Categoria] nvarchar(60) NULL,
        [FechaCreacion] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Administradores] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Administradores_Categoria] CHECK (([Rol] = 1 AND [Categoria] IS NULL) OR ([Rol] = 2 AND [Categoria] IS NOT NULL))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE TABLE [Ciudadanos] (
        [Id] int NOT NULL IDENTITY,
        [NombreCompleto] nvarchar(120) NOT NULL,
        [Dui] varchar(10) NOT NULL,
        [Correo] nvarchar(254) NOT NULL,
        [PasswordHash] nvarchar(255) NOT NULL,
        [FechaCreacion] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Ciudadanos] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE TABLE [IntentosAutenticacion] (
        [Id] bigint NOT NULL IDENTITY,
        [Tipo] varchar(32) NOT NULL,
        [IdentidadHash] varchar(64) NOT NULL,
        [IpHash] varchar(64) NOT NULL,
        [FechaIntento] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_IntentosAutenticacion] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE TABLE [TokensRecuperacion] (
        [Id] int NOT NULL IDENTITY,
        [CiudadanoId] int NOT NULL,
        [TokenHash] varchar(64) NOT NULL,
        [Expira] datetime2 NOT NULL,
        [Usado] bit NOT NULL,
        [FechaCreacion] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_TokensRecuperacion] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TokensRecuperacion_Ciudadanos_CiudadanoId] FOREIGN KEY ([CiudadanoId]) REFERENCES [Ciudadanos] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Administradores_Dui] ON [Administradores] ([Dui]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Ciudadanos_Correo] ON [Ciudadanos] ([Correo]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Ciudadanos_Dui] ON [Ciudadanos] ([Dui]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE INDEX [IX_IntentosAutenticacion_Tipo_IdentidadHash_FechaIntento] ON [IntentosAutenticacion] ([Tipo], [IdentidadHash], [FechaIntento]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE INDEX [IX_TokensRecuperacion_CiudadanoId] ON [TokensRecuperacion] ([CiudadanoId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE INDEX [IX_TokensRecuperacion_Expira] ON [TokensRecuperacion] ([Expira]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TokensRecuperacion_TokenHash] ON [TokensRecuperacion] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261114235229_InicialDenuncias'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261114235229_InicialDenuncias', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202054846_DenunciasCore'
)
BEGIN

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

END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202054846_DenunciasCore'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202054846_DenunciasCore', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202061600_SeguridadSesionAuditoria'
)
BEGIN
    ALTER TABLE [Ciudadanos] ADD [PasswordVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202061600_SeguridadSesionAuditoria'
)
BEGIN
    ALTER TABLE [Administradores] ADD [PasswordVersion] int NOT NULL DEFAULT 1;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202061600_SeguridadSesionAuditoria'
)
BEGIN
    CREATE TABLE [AuditoriaEventos] (
        [Id] int NOT NULL IDENTITY,
        [UsuarioId] int NULL,
        [RolUsuario] nvarchar(30) NULL,
        [Accion] nvarchar(80) NOT NULL,
        [Entidad] nvarchar(80) NOT NULL,
        [EntidadId] nvarchar(100) NULL,
        [IpHash] varchar(64) NOT NULL,
        [FechaUtc] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_AuditoriaEventos] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202061600_SeguridadSesionAuditoria'
)
BEGIN
    CREATE INDEX [IX_AuditoriaEventos_Accion] ON [AuditoriaEventos] ([Accion]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202061600_SeguridadSesionAuditoria'
)
BEGIN
    CREATE INDEX [IX_AuditoriaEventos_FechaUtc] ON [AuditoriaEventos] ([FechaUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202061600_SeguridadSesionAuditoria'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202061600_SeguridadSesionAuditoria', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    ALTER TABLE [Denuncias] ADD [DenunciaPrincipalId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    ALTER TABLE [Denuncias] ADD [FechaNegacion] datetime2 NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    ALTER TABLE [Denuncias] ADD [MotivoNegacion] nvarchar(500) NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    ALTER TABLE [Denuncias] ADD [NegadaPorAdminId] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] int NOT NULL IDENTITY,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] int NOT NULL IDENTITY,
        [Dui] varchar(10) NOT NULL,
        [NombreCompleto] nvarchar(120) NOT NULL,
        [Categoria] nvarchar(60) NULL,
        [FechaRegistro] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [Activo] bit NOT NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE TABLE [Notificaciones] (
        [Id] int NOT NULL IDENTITY,
        [CiudadanoId] int NOT NULL,
        [DenunciaId] int NULL,
        [Tipo] nvarchar(30) NOT NULL,
        [Titulo] nvarchar(150) NOT NULL,
        [Mensaje] nvarchar(1000) NOT NULL,
        [Leida] bit NOT NULL,
        [Fecha] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Notificaciones] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Notificaciones_Ciudadanos_CiudadanoId] FOREIGN KEY ([CiudadanoId]) REFERENCES [Ciudadanos] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Notificaciones_Denuncias_DenunciaId] FOREIGN KEY ([DenunciaId]) REFERENCES [Denuncias] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE TABLE [ParesDuplicados] (
        [Id] int NOT NULL IDENTITY,
        [DenunciaAId] int NOT NULL,
        [DenunciaBId] int NOT NULL,
        [Puntaje] int NOT NULL,
        [DistanciaMetros] float NOT NULL,
        [Estado] nvarchar(20) NOT NULL,
        [ResueltoPorAdminId] int NULL,
        [FechaDeteccion] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [FechaResolucion] datetime2 NULL,
        [Origen] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_ParesDuplicados] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ParesDuplicados_Administradores_ResueltoPorAdminId] FOREIGN KEY ([ResueltoPorAdminId]) REFERENCES [Administradores] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_ParesDuplicados_Denuncias_DenunciaAId] FOREIGN KEY ([DenunciaAId]) REFERENCES [Denuncias] ([Id]),
        CONSTRAINT [FK_ParesDuplicados_Denuncias_DenunciaBId] FOREIGN KEY ([DenunciaBId]) REFERENCES [Denuncias] ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] int NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] int NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] int NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] int NOT NULL,
        [RoleId] int NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] int NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_Denuncias_DenunciaPrincipalId] ON [Denuncias] ([DenunciaPrincipalId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_Denuncias_NegadaPorAdminId] ON [Denuncias] ([NegadaPorAdminId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]) WHERE [NormalizedEmail] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE UNIQUE INDEX [IX_AspNetUsers_Dui] ON [AspNetUsers] ([Dui]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_Notificaciones_CiudadanoId_Leida] ON [Notificaciones] ([CiudadanoId], [Leida]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_Notificaciones_DenunciaId] ON [Notificaciones] ([DenunciaId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ParesDuplicados_DenunciaAId_DenunciaBId] ON [ParesDuplicados] ([DenunciaAId], [DenunciaBId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_ParesDuplicados_DenunciaBId] ON [ParesDuplicados] ([DenunciaBId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_ParesDuplicados_Estado] ON [ParesDuplicados] ([Estado]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    CREATE INDEX [IX_ParesDuplicados_ResueltoPorAdminId] ON [ParesDuplicados] ([ResueltoPorAdminId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    ALTER TABLE [Denuncias] ADD CONSTRAINT [FK_Denuncias_Administradores_NegadaPorAdminId] FOREIGN KEY ([NegadaPorAdminId]) REFERENCES [Administradores] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    ALTER TABLE [Denuncias] ADD CONSTRAINT [FK_Denuncias_Denuncias_DenunciaPrincipalId] FOREIGN KEY ([DenunciaPrincipalId]) REFERENCES [Denuncias] ([Id]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202215750_Fase1Identity'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202215750_Fase1Identity', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202225911_CorregirCoordenadasDecimal'
)
BEGIN

    IF OBJECT_ID(N'[dbo].[Denuncias]', N'U') IS NOT NULL
    BEGIN
        IF EXISTS (
            SELECT 1 FROM sys.columns
            WHERE object_id = OBJECT_ID(N'[dbo].[Denuncias]')
              AND name = N'Latitud'
              AND system_type_id IN (TYPE_ID(N'float'), TYPE_ID(N'real')))
        BEGIN
            IF EXISTS (SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_Denuncias_Latitud_Longitud'
                         AND object_id = OBJECT_ID(N'[dbo].[Denuncias]'))
                DROP INDEX [IX_Denuncias_Latitud_Longitud] ON [dbo].[Denuncias];

            ALTER TABLE [dbo].[Denuncias] ALTER COLUMN [Latitud] decimal(9,6) NULL;
            ALTER TABLE [dbo].[Denuncias] ALTER COLUMN [Longitud] decimal(9,6) NULL;
        END

        IF NOT EXISTS (SELECT 1 FROM sys.indexes
                       WHERE name = N'IX_Denuncias_Latitud_Longitud'
                         AND object_id = OBJECT_ID(N'[dbo].[Denuncias]'))
            CREATE INDEX [IX_Denuncias_Latitud_Longitud] ON [dbo].[Denuncias] ([Latitud], [Longitud]);
    END

END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202225911_CorregirCoordenadasDecimal'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202225911_CorregirCoordenadasDecimal', N'10.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT 1 FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202230000_AlinearDenunciaCategoria'
)
BEGIN
    IF OBJECT_ID(N'[dbo].[Denuncias]', N'U') IS NOT NULL
    BEGIN
        DECLARE @LegacyMaps TABLE
        (
            LegacyColumn sysname NOT NULL,
            TargetColumn sysname NOT NULL,
            BackupColumn sysname NOT NULL,
            LookupTable sysname NOT NULL,
            Fallback nvarchar(60) NOT NULL,
            TargetSize int NOT NULL
        );
        INSERT INTO @LegacyMaps VALUES
            (N'CategoriaId', N'Categoria', N'CategoriaLegacyId', N'Categorias', N'Otro', 60),
            (N'EstadoId', N'Estado', N'EstadoLegacyId', N'Estados', N'Recibido', 30),
            (N'PrioridadId', N'Prioridad', N'PrioridadLegacyId', N'Prioridades', N'Común', 20);

        DECLARE @LegacyColumn sysname;
        DECLARE @TargetColumn sysname;
        DECLARE @BackupColumn sysname;
        DECLARE @LookupTable sysname;
        DECLARE @Fallback nvarchar(60);
        DECLARE @TargetSize int;
        DECLARE @Sql nvarchar(max);
        DECLARE @Constraint sysname;
        DECLARE @Index sysname;
        DECLARE @ColumnId int;
        DECLARE @MaxLength int;
        DECLARE @TargetType nvarchar(32);

        WHILE EXISTS (SELECT 1 FROM @LegacyMaps)
        BEGIN
            SELECT TOP (1)
                @LegacyColumn = LegacyColumn,
                @TargetColumn = TargetColumn,
                @BackupColumn = BackupColumn,
                @LookupTable = LookupTable,
                @Fallback = Fallback,
                @TargetSize = TargetSize
            FROM @LegacyMaps;
            DELETE FROM @LegacyMaps WHERE LegacyColumn = @LegacyColumn;

            IF COL_LENGTH(N'dbo.Denuncias', @TargetColumn) IS NULL
            BEGIN
                SET @Sql = N'ALTER TABLE [dbo].[Denuncias] ADD ' +
                    QUOTENAME(@TargetColumn) + N' nvarchar(' +
                    CONVERT(nvarchar(10), @TargetSize) + N') NULL;';
                EXEC sys.sp_executesql @Sql;
            END;

            IF COL_LENGTH(N'dbo.Denuncias', @LegacyColumn) IS NOT NULL
            BEGIN
                IF COL_LENGTH(N'dbo.Denuncias', @BackupColumn) IS NULL
                BEGIN
                    SET @Sql = N'ALTER TABLE [dbo].[Denuncias] ADD ' +
                        QUOTENAME(@BackupColumn) + N' int NULL;';
                    EXEC sys.sp_executesql @Sql;
                END;
                SET @Sql = N'UPDATE [dbo].[Denuncias] SET ' +
                    QUOTENAME(@BackupColumn) + N' = ' + QUOTENAME(@LegacyColumn) +
                    N' WHERE ' + QUOTENAME(@BackupColumn) + N' IS NULL;';
                EXEC sys.sp_executesql @Sql;

                IF OBJECT_ID(N'dbo.' + @LookupTable, N'U') IS NOT NULL
                   AND COL_LENGTH(N'dbo.' + @LookupTable, N'Nombre') IS NOT NULL
                   AND COL_LENGTH(N'dbo.' + @LookupTable, N'Id') IS NOT NULL
                BEGIN
                    SET @Sql = N'UPDATE d SET ' + QUOTENAME(@TargetColumn) +
                        N' = l.[Nombre] FROM [dbo].[Denuncias] AS d INNER JOIN ' +
                        QUOTENAME(N'dbo') + N'.' + QUOTENAME(@LookupTable) +
                        N' AS l ON l.[Id] = d.' + QUOTENAME(@LegacyColumn) +
                        N' WHERE d.' + QUOTENAME(@TargetColumn) +
                        N' IS NULL OR LTRIM(RTRIM(d.' + QUOTENAME(@TargetColumn) + N')) = N'''';';
                    EXEC sys.sp_executesql @Sql;
                END;

                SET @ColumnId = COLUMNPROPERTY(
                    OBJECT_ID(N'dbo.Denuncias'), @LegacyColumn, 'ColumnId');
                WHILE EXISTS
                (
                    SELECT 1
                    FROM sys.default_constraints AS dc
                    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                      AND dc.parent_column_id = @ColumnId
                )
                BEGIN
                    SELECT TOP (1) @Constraint = dc.name
                    FROM sys.default_constraints AS dc
                    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                      AND dc.parent_column_id = @ColumnId;
                    SET @Sql = N'ALTER TABLE [dbo].[Denuncias] DROP CONSTRAINT ' +
                        QUOTENAME(@Constraint) + N';';
                    EXEC sys.sp_executesql @Sql;
                END;

                WHILE EXISTS
                (
                    SELECT 1
                    FROM sys.foreign_keys AS fk
                    INNER JOIN sys.foreign_key_columns AS fkc
                        ON fkc.constraint_object_id = fk.object_id
                    WHERE fkc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                      AND fkc.parent_column_id = @ColumnId
                )
                BEGIN
                    SELECT TOP (1) @Constraint = fk.name
                    FROM sys.foreign_keys AS fk
                    INNER JOIN sys.foreign_key_columns AS fkc
                        ON fkc.constraint_object_id = fk.object_id
                    WHERE fkc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                      AND fkc.parent_column_id = @ColumnId;
                    SET @Sql = N'ALTER TABLE [dbo].[Denuncias] DROP CONSTRAINT ' +
                        QUOTENAME(@Constraint) + N';';
                    EXEC sys.sp_executesql @Sql;
                END;

                WHILE EXISTS
                (
                    SELECT 1
                    FROM sys.key_constraints AS kc
                    INNER JOIN sys.index_columns AS ic
                        ON ic.object_id = kc.parent_object_id
                       AND ic.index_id = kc.unique_index_id
                    WHERE kc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                      AND kc.type = N'UQ'
                      AND ic.column_id = @ColumnId
                )
                BEGIN
                    SELECT TOP (1) @Constraint = kc.name
                    FROM sys.key_constraints AS kc
                    INNER JOIN sys.index_columns AS ic
                        ON ic.object_id = kc.parent_object_id
                       AND ic.index_id = kc.unique_index_id
                    WHERE kc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                      AND kc.type = N'UQ'
                      AND ic.column_id = @ColumnId;
                    SET @Sql = N'ALTER TABLE [dbo].[Denuncias] DROP CONSTRAINT ' +
                        QUOTENAME(@Constraint) + N';';
                    EXEC sys.sp_executesql @Sql;
                END;

                WHILE EXISTS
                (
                    SELECT 1
                    FROM sys.indexes AS i
                    INNER JOIN sys.index_columns AS ic
                        ON ic.object_id = i.object_id
                       AND ic.index_id = i.index_id
                    WHERE i.object_id = OBJECT_ID(N'dbo.Denuncias')
                      AND i.is_primary_key = 0
                      AND i.is_unique_constraint = 0
                      AND i.name IS NOT NULL
                      AND ic.column_id = @ColumnId
                )
                BEGIN
                    SELECT TOP (1) @Index = i.name
                    FROM sys.indexes AS i
                    INNER JOIN sys.index_columns AS ic
                        ON ic.object_id = i.object_id
                       AND ic.index_id = i.index_id
                    WHERE i.object_id = OBJECT_ID(N'dbo.Denuncias')
                      AND i.is_primary_key = 0
                      AND i.is_unique_constraint = 0
                      AND i.name IS NOT NULL
                      AND ic.column_id = @ColumnId;
                    SET @Sql = N'DROP INDEX ' + QUOTENAME(@Index) +
                        N' ON [dbo].[Denuncias];';
                    EXEC sys.sp_executesql @Sql;
                END;

                SET @Sql = N'ALTER TABLE [dbo].[Denuncias] DROP COLUMN ' +
                    QUOTENAME(@LegacyColumn) + N';';
                EXEC sys.sp_executesql @Sql;
            END;

            SET @Sql = N'UPDATE [dbo].[Denuncias] SET ' +
                QUOTENAME(@TargetColumn) + N' = @fallback WHERE ' +
                QUOTENAME(@TargetColumn) + N' IS NULL OR LTRIM(RTRIM(' +
                QUOTENAME(@TargetColumn) + N')) = N'''';';
            EXEC sys.sp_executesql @Sql, N'@fallback nvarchar(60)', @fallback = @Fallback;

            SELECT @MaxLength = c.max_length
            FROM sys.columns AS c
            WHERE c.object_id = OBJECT_ID(N'dbo.Denuncias')
              AND c.name = @TargetColumn;
            SET @TargetType = CASE
                WHEN @MaxLength = -1 THEN N'nvarchar(max)'
                WHEN @MaxLength / 2 > @TargetSize
                    THEN N'nvarchar(' + CONVERT(nvarchar(10), @MaxLength / 2) + N')'
                ELSE N'nvarchar(' + CONVERT(nvarchar(10), @TargetSize) + N')'
            END;
            SET @Sql = N'ALTER TABLE [dbo].[Denuncias] ALTER COLUMN ' +
                QUOTENAME(@TargetColumn) + N' ' + @TargetType + N' NOT NULL;';
            EXEC sys.sp_executesql @Sql;
        END;
    END;

    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261202230000_AlinearDenunciaCategoria', N'10.0.0');
END;
COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204012947_DireccionAutomaticaDenuncia'
)
BEGIN
    IF COL_LENGTH(N'[dbo].[Denuncias]', N'DireccionAutomatica') IS NULL
        ALTER TABLE [dbo].[Denuncias] ADD [DireccionAutomatica] nvarchar(300) NULL;

    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261204012947_DireccionAutomaticaDenuncia', N'10.0.0');
END;
COMMIT;
GO

/* ============================ DATOS ============================ */
GO
-- [AspNetRoles]: 3 fila(s)
SET IDENTITY_INSERT [AspNetRoles] ON;
INSERT INTO [AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp]) VALUES (1, N'Ciudadano', N'CIUDADANO', N'80ef9210-31cd-4e9b-85cf-0d6a008b6ad2');
INSERT INTO [AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp]) VALUES (2, N'AdminGeneral', N'ADMINGENERAL', N'a1fc5ee6-63ba-4aeb-954b-ce9089e4ddee');
INSERT INTO [AspNetRoles] ([Id], [Name], [NormalizedName], [ConcurrencyStamp]) VALUES (3, N'AdminArea', N'ADMINAREA', N'cfa30c2e-f449-4896-9c55-33a837cd7bc6');
SET IDENTITY_INSERT [AspNetRoles] OFF;

-- [AspNetUsers]: 8 fila(s)
SET IDENTITY_INSERT [AspNetUsers] ON;
INSERT INTO [AspNetUsers] ([Id], [Dui], [NombreCompleto], [Categoria], [FechaRegistro], [Activo], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount]) VALUES (1, N'11111111-1', N'ASAEL lopez', NULL, '2026-11-14T23:56:12.5057694', 1, N'11111111-1', N'11111111-1', N'asael3243@gamil.com', N'ASAEL3243@GAMIL.COM', 1, N'AQAAAAIAAYagAAAAEHF8VFOaTjIXoYI8JGO2WQLxBrcN8wnOu3HaqC0HBqT82UBeCEsqnpco7k73P7oiXA==', N'TNR4FA56AQNBXNS55A52JD57NDDHG7Q3', N'8e6e4b8f-d8e8-492f-ac79-003e76765bd5', NULL, 0, 0, NULL, 1, 0);
INSERT INTO [AspNetUsers] ([Id], [Dui], [NombreCompleto], [Categoria], [FechaRegistro], [Activo], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount]) VALUES (2, N'01234567-8', N'asael lopez', NULL, '2026-11-14T23:57:43.9172596', 1, N'01234567-8', N'01234567-8', N'maria.gonzalez@ejemplo.com', N'MARIA.GONZALEZ@EJEMPLO.COM', 1, N'AQAAAAIAAYagAAAAEKEXOLglOL6YspUWUKZemlmAM8xJuSaGMCqg9E3/rJksFodrHJSLPI/m+mZ3filCHA==', N'VXCZYZVPUSGIZEH5GKH56UJGK6AIL6RE', N'80135b06-0e93-4c5f-8863-5a7f348d80dd', NULL, 0, 0, NULL, 1, 0);
INSERT INTO [AspNetUsers] ([Id], [Dui], [NombreCompleto], [Categoria], [FechaRegistro], [Activo], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount]) VALUES (3, N'11111111-2', N'Asael.lopez.ramirez', NULL, '2026-11-15T01:49:49.5117594', 1, N'11111111-2', N'11111111-2', N'asael3264@gmail.com', N'ASAEL3264@GMAIL.COM', 1, N'AQAAAAIAAYagAAAAEBDIdH8/gf/NnKQHvvQkOVaZ3yfUmnDSGoeb1Rg/Po+Yu7PsFGobGg7pPGHh0UVfdg==', N'YLQRLY6FG4VY4KYRBFACLMBKHRQCVGBB', N'25232703-143b-477e-be3c-978d715fc92a', NULL, 0, 0, NULL, 1, 0);
INSERT INTO [AspNetUsers] ([Id], [Dui], [NombreCompleto], [Categoria], [FechaRegistro], [Activo], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount]) VALUES (4, N'12345678-9', N'Administrador General', NULL, '2026-11-15T00:04:07.6062772', 1, N'12345678-9', N'12345678-9', N'123456789@local.invalid', N'123456789@LOCAL.INVALID', 1, N'AQAAAAIAAYagAAAAEIb7oZe/m5pMKArp3LyD5iev+rVxHZACa+dXxynwevkERw3vkJ1y8J7HqX12Q2XZ2g==', N'DSMCSKHKK62VFDT5PB357ORKVCIIXNQS', N'fedf231d-e0e2-4285-8185-b9c74f787beb', NULL, 0, 0, NULL, 1, 0);
INSERT INTO [AspNetUsers] ([Id], [Dui], [NombreCompleto], [Categoria], [FechaRegistro], [Activo], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount]) VALUES (5, N'22222222-2', N'gerson lopez', N'Chapoda y Áreas Verdes', '2026-11-15T01:56:41.9762388', 1, N'22222222-2', N'22222222-2', N'222222222@local.invalid', N'222222222@LOCAL.INVALID', 1, N'AQAAAAIAAYagAAAAEIaHAQxwsdrw8S09hYs2g0ynk81oHFfIVxMgvctKP9d7mYjNs9PsIx5GU6NQFVTTiA==', N'26C5EOHK4IFUUEJLTKNFXFXHRTLP6YB2', N'fa992743-2b9c-4849-a87e-599971f6c7ad', NULL, 0, 0, NULL, 1, 0);
INSERT INTO [AspNetUsers] ([Id], [Dui], [NombreCompleto], [Categoria], [FechaRegistro], [Activo], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount]) VALUES (6, N'32222222-2', N'gerson', N'Luminaria dañada', '2026-11-19T03:43:38.7282302', 1, N'32222222-2', N'32222222-2', N'322222222@local.invalid', N'322222222@LOCAL.INVALID', 1, N'AQAAAAIAAYagAAAAEFwa6hut97RWD8bCw5xYrfGOHp5K+sAbfZNLHUAbU1EOsyJtd9kd20b/op6Ndxp8dg==', N'LBYUFI45LABXVXLHLFUXZFO63GUY7QSE', N'13dc9956-fc04-47f5-b453-c6d33223a19d', NULL, 0, 0, NULL, 1, 0);
INSERT INTO [AspNetUsers] ([Id], [Dui], [NombreCompleto], [Categoria], [FechaRegistro], [Activo], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount]) VALUES (7, N'00000000-0', N'Ciudadano Diagnostico', NULL, '2026-12-02T22:37:04.0346063', 1, N'00000000-0', N'00000000-0', N'diagnostico@example.com', N'DIAGNOSTICO@EXAMPLE.COM', 1, N'AQAAAAIAAYagAAAAEP9VUjmb+i5nn3c1jwtOwdwBfJrXlvYOYVPBhG37fST7nLmJQRx0T5m88G68X/afiQ==', N'KKV5TATRILXPC5XTTI2HI4E6A77F5E2V', N'ceb01d07-cf18-4dc4-a506-db21440a03d8', NULL, 0, 0, NULL, 1, 0);
INSERT INTO [AspNetUsers] ([Id], [Dui], [NombreCompleto], [Categoria], [FechaRegistro], [Activo], [UserName], [NormalizedUserName], [Email], [NormalizedEmail], [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumber], [PhoneNumberConfirmed], [TwoFactorEnabled], [LockoutEnd], [LockoutEnabled], [AccessFailedCount]) VALUES (8, N'12345678-4', N'Ciudadana Demostración 118', NULL, '2026-12-02T22:34:42.6738326', 1, N'12345678-4', N'12345678-4', N'demostracion118@example.test', N'DEMOSTRACION118@EXAMPLE.TEST', 1, N'AQAAAAIAAYagAAAAEOO9lQphIHZqhxgeNGdxo3+eV1PIxQLtLI33Cu1p9EZ+bPVE2WflBjnh+ix+RepfTA==', N'5WPAZZLV6S23X2I7SQ42QXMFZAVUDLE4', N'73a477a9-b58e-48d1-a05b-424c76444f52', NULL, 0, 0, NULL, 1, 0);
SET IDENTITY_INSERT [AspNetUsers] OFF;

-- [AspNetUserRoles]: 8 fila(s)
INSERT INTO [AspNetUserRoles] ([UserId], [RoleId]) VALUES (1, 1);
INSERT INTO [AspNetUserRoles] ([UserId], [RoleId]) VALUES (2, 1);
INSERT INTO [AspNetUserRoles] ([UserId], [RoleId]) VALUES (3, 1);
INSERT INTO [AspNetUserRoles] ([UserId], [RoleId]) VALUES (4, 2);
INSERT INTO [AspNetUserRoles] ([UserId], [RoleId]) VALUES (5, 3);
INSERT INTO [AspNetUserRoles] ([UserId], [RoleId]) VALUES (6, 3);
INSERT INTO [AspNetUserRoles] ([UserId], [RoleId]) VALUES (7, 1);
INSERT INTO [AspNetUserRoles] ([UserId], [RoleId]) VALUES (8, 1);

-- [Administradores]: 3 fila(s)
SET IDENTITY_INSERT [Administradores] ON;
INSERT INTO [Administradores] ([Id], [NombreCompleto], [Dui], [PasswordHash], [PasswordVersion], [Rol], [Categoria], [FechaCreacion]) VALUES (2, N'Administrador General', N'12345678-9', N'AQAAAAIAAYagAAAAEIb7oZe/m5pMKArp3LyD5iev+rVxHZACa+dXxynwevkERw3vkJ1y8J7HqX12Q2XZ2g==', 1, 1, NULL, '2026-11-15T00:04:07.6062772');
INSERT INTO [Administradores] ([Id], [NombreCompleto], [Dui], [PasswordHash], [PasswordVersion], [Rol], [Categoria], [FechaCreacion]) VALUES (3, N'gerson lopez', N'22222222-2', N'AQAAAAIAAYagAAAAEIaHAQxwsdrw8S09hYs2g0ynk81oHFfIVxMgvctKP9d7mYjNs9PsIx5GU6NQFVTTiA==', 1, 2, N'Chapoda y Áreas Verdes', '2026-11-15T01:56:41.9762388');
INSERT INTO [Administradores] ([Id], [NombreCompleto], [Dui], [PasswordHash], [PasswordVersion], [Rol], [Categoria], [FechaCreacion]) VALUES (4, N'gerson', N'32222222-2', N'AQAAAAIAAYagAAAAEFwa6hut97RWD8bCw5xYrfGOHp5K+sAbfZNLHUAbU1EOsyJtd9kd20b/op6Ndxp8dg==', 1, 2, N'Luminaria dañada', '2026-11-19T03:43:38.7282302');
SET IDENTITY_INSERT [Administradores] OFF;

-- [Ciudadanos]: 4 fila(s)
SET IDENTITY_INSERT [Ciudadanos] ON;
INSERT INTO [Ciudadanos] ([Id], [NombreCompleto], [Dui], [Correo], [PasswordHash], [PasswordVersion], [FechaCreacion]) VALUES (1, N'ASAEL lopez', N'11111111-1', N'asael3243@gamil.com', N'AQAAAAIAAYagAAAAEHF8VFOaTjIXoYI8JGO2WQLxBrcN8wnOu3HaqC0HBqT82UBeCEsqnpco7k73P7oiXA==', 1, '2026-11-14T23:56:12.5057694');
INSERT INTO [Ciudadanos] ([Id], [NombreCompleto], [Dui], [Correo], [PasswordHash], [PasswordVersion], [FechaCreacion]) VALUES (2, N'asael lopez', N'01234567-8', N'maria.gonzalez@ejemplo.com', N'AQAAAAIAAYagAAAAEKEXOLglOL6YspUWUKZemlmAM8xJuSaGMCqg9E3/rJksFodrHJSLPI/m+mZ3filCHA==', 1, '2026-11-14T23:57:43.9172596');
INSERT INTO [Ciudadanos] ([Id], [NombreCompleto], [Dui], [Correo], [PasswordHash], [PasswordVersion], [FechaCreacion]) VALUES (3, N'Asael.lopez.ramirez', N'11111111-2', N'asael3264@gmail.com', N'AQAAAAIAAYagAAAAEBDIdH8/gf/NnKQHvvQkOVaZ3yfUmnDSGoeb1Rg/Po+Yu7PsFGobGg7pPGHh0UVfdg==', 1, '2026-11-15T01:49:49.5117594');
INSERT INTO [Ciudadanos] ([Id], [NombreCompleto], [Dui], [Correo], [PasswordHash], [PasswordVersion], [FechaCreacion]) VALUES (4, N'Ciudadana Demostración 118', N'12345678-4', N'demostracion118@example.test', N'AQAAAAIAAYagAAAAEOO9lQphIHZqhxgeNGdxo3+eV1PIxQLtLI33Cu1p9EZ+bPVE2WflBjnh+ix+RepfTA==', 1, '2026-12-02T22:34:42.6738326');
SET IDENTITY_INSERT [Ciudadanos] OFF;

-- [AuditoriaEventos]: 5 fila(s)
SET IDENTITY_INSERT [AuditoriaEventos] ON;
INSERT INTO [AuditoriaEventos] ([Id], [UsuarioId], [RolUsuario], [Accion], [Entidad], [EntidadId], [IpHash], [FechaUtc]) VALUES (1, 2, NULL, N'login_exitoso', N'Sesion', N'2', N'eff8e7ca506627fe15dda5e0e512fcaad70b6d520f37cc76597fdb4f2d83a1a3', '2026-12-02T22:32:03.4994108');
INSERT INTO [AuditoriaEventos] ([Id], [UsuarioId], [RolUsuario], [Accion], [Entidad], [EntidadId], [IpHash], [FechaUtc]) VALUES (2, NULL, NULL, N'login_fallido', N'Sesion', NULL, N'eff8e7ca506627fe15dda5e0e512fcaad70b6d520f37cc76597fdb4f2d83a1a3', '2026-12-02T22:36:09.5752551');
INSERT INTO [AuditoriaEventos] ([Id], [UsuarioId], [RolUsuario], [Accion], [Entidad], [EntidadId], [IpHash], [FechaUtc]) VALUES (3, 7, NULL, N'login_exitoso', N'Sesion', N'7', N'eff8e7ca506627fe15dda5e0e512fcaad70b6d520f37cc76597fdb4f2d83a1a3', '2026-12-02T22:37:21.7223261');
INSERT INTO [AuditoriaEventos] ([Id], [UsuarioId], [RolUsuario], [Accion], [Entidad], [EntidadId], [IpHash], [FechaUtc]) VALUES (4, 7, NULL, N'login_exitoso', N'Sesion', N'7', N'eff8e7ca506627fe15dda5e0e512fcaad70b6d520f37cc76597fdb4f2d83a1a3', '2026-12-02T22:39:44.3625766');
INSERT INTO [AuditoriaEventos] ([Id], [UsuarioId], [RolUsuario], [Accion], [Entidad], [EntidadId], [IpHash], [FechaUtc]) VALUES (5, 7, NULL, N'login_exitoso', N'Sesion', N'7', N'eff8e7ca506627fe15dda5e0e512fcaad70b6d520f37cc76597fdb4f2d83a1a3', '2026-12-02T22:46:34.8922646');
SET IDENTITY_INSERT [AuditoriaEventos] OFF;

-- [IntentosAutenticacion]: 1 fila(s)
SET IDENTITY_INSERT [IntentosAutenticacion] ON;
INSERT INTO [IntentosAutenticacion] ([Id], [Tipo], [IdentidadHash], [IpHash], [FechaIntento]) VALUES (10025, N'admin_login', N'02dff122c93367af6933466abc1604b31d4aa15f2974b49afef078d83ab570bf', N'eff8e7ca506627fe15dda5e0e512fcaad70b6d520f37cc76597fdb4f2d83a1a3', '2026-12-02T05:31:45.2764602');
SET IDENTITY_INSERT [IntentosAutenticacion] OFF;

-- [Denuncias]: 3 fila(s)
SET IDENTITY_INSERT [Denuncias] ON;
INSERT INTO [Denuncias] ([Id], [CiudadanoId], [CreadaPorAdministradorId], [Ticket], [Categoria], [Descripcion], [Direccion], [Referencia], [Latitud], [Longitud], [CoordenadaAproximada], [Estado], [Prioridad], [Departamento], [Resultado], [EsDuplicado], [DenunciaOriginalId], [FechaCreacion], [FechaActualizacion], [DenunciaPrincipalId], [FechaNegacion], [MotivoNegacion], [NegadaPorAdminId]) VALUES (1, 3, NULL, N'SOY-2026-000001', N'Bacheo', N'en la via primcipal esta un bache de 2 metros', N'Boulevard El Jabalí, Colonia Santa Maria, Soyapango, San Salvador', N'enfrnte del atienda del abuelo', 13.688624, -89.148213, 1, N'Recibido', N'Común', NULL, NULL, 0, NULL, '2026-11-19T02:14:45.9918527', NULL, NULL, NULL, NULL, NULL);
INSERT INTO [Denuncias] ([Id], [CiudadanoId], [CreadaPorAdministradorId], [Ticket], [Categoria], [Descripcion], [Direccion], [Referencia], [Latitud], [Longitud], [CoordenadaAproximada], [Estado], [Prioridad], [Departamento], [Resultado], [EsDuplicado], [DenunciaOriginalId], [FechaCreacion], [FechaActualizacion], [DenunciaPrincipalId], [FechaNegacion], [MotivoNegacion], [NegadaPorAdminId]) VALUES (2, NULL, NULL, N'SOY-2026-000002', N'Bacheo', N'klmFFNOAFF', N'Avenida Prusia, Prados de Venecia 4ta Etapa, Soyapango, San Salvador', N'SDSDS', 13.717585, -89.146262, 1, N'Enviado a Alcaldía', N'Común', NULL, NULL, 0, NULL, '2026-11-19T02:34:28.9304682', '2026-11-19T02:34:59.0142588', NULL, NULL, NULL, NULL);
INSERT INTO [Denuncias] ([Id], [CiudadanoId], [CreadaPorAdministradorId], [Ticket], [Categoria], [Descripcion], [Direccion], [Referencia], [Latitud], [Longitud], [CoordenadaAproximada], [Estado], [Prioridad], [Departamento], [Resultado], [EsDuplicado], [DenunciaOriginalId], [FechaCreacion], [FechaActualizacion], [DenunciaPrincipalId], [FechaNegacion], [MotivoNegacion], [NegadaPorAdminId]) VALUES (3, 2, NULL, N'SOY-2026-000003', N'Chapoda y Áreas Verdes', N'en la colonia sierra morena dos el paeque tiene mucho grama', N'Colonia Maria de los Angeles, Soyapango, San Salvador', N'enfrete de la tienda del abuelo', 13.699021, -89.134922, 1, N'Finalizado', N'Común', NULL, N'cump´lido 100', 0, NULL, '2026-11-19T03:36:03.8773304', '2026-11-19T03:39:27.4968296', NULL, NULL, NULL, NULL);
SET IDENTITY_INSERT [Denuncias] OFF;

GO
