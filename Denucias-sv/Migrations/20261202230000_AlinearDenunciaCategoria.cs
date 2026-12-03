using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SistemasDenuncias.Data;

#nullable disable

namespace SistemasDenuncias.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261202230000_AlinearDenunciaCategoria")]
public sealed class AlinearDenunciaCategoria : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(@"
IF OBJECT_ID(N'[dbo].[Denuncias]', N'U') IS NOT NULL
BEGIN
    DECLARE @Mappings TABLE
    (
        LegacyColumn sysname NOT NULL,
        TargetColumn sysname NOT NULL,
        BackupColumn sysname NOT NULL,
        LookupTable sysname NOT NULL,
        Fallback nvarchar(60) NOT NULL,
        TargetSize int NOT NULL
    );
    INSERT INTO @Mappings VALUES
        (N'CategoriaId', N'Categoria', N'CategoriaLegacyId', N'Categorias', N'Otro', 60),
        (N'EstadoId', N'Estado', N'EstadoLegacyId', N'Estados', N'Recibido', 30),
        (N'PrioridadId', N'Prioridad', N'PrioridadLegacyId', N'Prioridades', N'Común', 20);

    DECLARE @LegacyColumn sysname;
    DECLARE @TargetColumn sysname;
    DECLARE @BackupColumn sysname;
    DECLARE @LookupTable sysname;
    DECLARE @Fallback nvarchar(60);
    DECLARE @TargetSize int;
    DECLARE @sql nvarchar(max);
    DECLARE @constraint sysname;
    DECLARE @index sysname;
    DECLARE @parentObjectId int;
    DECLARE @parentSchema sysname;
    DECLARE @parentTable sysname;
    DECLARE @columnId int;
    DECLARE @maxLength int;
    DECLARE @targetType nvarchar(32);

    WHILE EXISTS (SELECT 1 FROM @Mappings)
    BEGIN
        SELECT TOP (1)
            @LegacyColumn = LegacyColumn,
            @TargetColumn = TargetColumn,
            @BackupColumn = BackupColumn,
            @LookupTable = LookupTable,
            @Fallback = Fallback,
            @TargetSize = TargetSize
        FROM @Mappings;
        DELETE FROM @Mappings WHERE LegacyColumn = @LegacyColumn;

        IF COL_LENGTH(N'dbo.Denuncias', @TargetColumn) IS NULL
        BEGIN
            SET @sql = N'ALTER TABLE [dbo].[Denuncias] ADD ' +
                QUOTENAME(@TargetColumn) + N' nvarchar(' +
                CONVERT(nvarchar(10), @TargetSize) + N') NULL;';
            EXEC sys.sp_executesql @sql;
        END;

        IF COL_LENGTH(N'dbo.Denuncias', @LegacyColumn) IS NOT NULL
        BEGIN
            IF COL_LENGTH(N'dbo.Denuncias', @BackupColumn) IS NULL
            BEGIN
                SET @sql = N'ALTER TABLE [dbo].[Denuncias] ADD ' +
                    QUOTENAME(@BackupColumn) + N' int NULL;';
                EXEC sys.sp_executesql @sql;
            END;

            SET @sql = N'UPDATE [dbo].[Denuncias] SET ' +
                QUOTENAME(@BackupColumn) + N' = ' + QUOTENAME(@LegacyColumn) +
                N' WHERE ' + QUOTENAME(@BackupColumn) + N' IS NULL;';
            EXEC sys.sp_executesql @sql;

            IF OBJECT_ID(N'dbo.' + @LookupTable, N'U') IS NOT NULL
               AND COL_LENGTH(N'dbo.' + @LookupTable, N'Nombre') IS NOT NULL
               AND COL_LENGTH(N'dbo.' + @LookupTable, N'Id') IS NOT NULL
            BEGIN
                SET @sql = N'UPDATE d SET ' + QUOTENAME(@TargetColumn) +
                    N' = l.[Nombre] FROM [dbo].[Denuncias] AS d INNER JOIN ' +
                    QUOTENAME(N'dbo') + N'.' + QUOTENAME(@LookupTable) +
                    N' AS l ON l.[Id] = d.' + QUOTENAME(@LegacyColumn) +
                    N' WHERE d.' + QUOTENAME(@TargetColumn) +
                    N' IS NULL OR LTRIM(RTRIM(d.' + QUOTENAME(@TargetColumn) + N')) = N'''';';
                EXEC sys.sp_executesql @sql;
            END;

            SET @columnId = COLUMNPROPERTY(
                OBJECT_ID(N'dbo.Denuncias'), @LegacyColumn, 'ColumnId');
            WHILE EXISTS
            (
                SELECT 1
                FROM sys.default_constraints AS dc
                WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                  AND dc.parent_column_id = @columnId
            )
            BEGIN
                SELECT TOP (1) @constraint = dc.name
                FROM sys.default_constraints AS dc
                WHERE dc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                  AND dc.parent_column_id = @columnId;

                SET @sql = N'ALTER TABLE [dbo].[Denuncias] DROP CONSTRAINT ' +
                    QUOTENAME(@constraint) + N';';
                EXEC sys.sp_executesql @sql;
            END;

            WHILE EXISTS
            (
                SELECT 1
                FROM sys.foreign_keys AS fk
                INNER JOIN sys.foreign_key_columns AS fkc
                    ON fkc.constraint_object_id = fk.object_id
                WHERE (fkc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                       AND fkc.parent_column_id = @columnId)
                   OR (fkc.referenced_object_id = OBJECT_ID(N'dbo.Denuncias')
                       AND fkc.referenced_column_id = @columnId)
            )
            BEGIN
                SELECT TOP (1)
                    @constraint = fk.name,
                    @parentObjectId = fk.parent_object_id,
                    @parentSchema = OBJECT_SCHEMA_NAME(fk.parent_object_id),
                    @parentTable = OBJECT_NAME(fk.parent_object_id)
                FROM sys.foreign_keys AS fk
                INNER JOIN sys.foreign_key_columns AS fkc
                    ON fkc.constraint_object_id = fk.object_id
                WHERE (fkc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                       AND fkc.parent_column_id = @columnId)
                   OR (fkc.referenced_object_id = OBJECT_ID(N'dbo.Denuncias')
                       AND fkc.referenced_column_id = @columnId);

                SET @sql = N'ALTER TABLE ' + QUOTENAME(@parentSchema) + N'.' +
                    QUOTENAME(@parentTable) + N' DROP CONSTRAINT ' +
                    QUOTENAME(@constraint) + N';';
                EXEC sys.sp_executesql @sql;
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
                  AND ic.column_id = @columnId
            )
            BEGIN
                SELECT TOP (1) @constraint = kc.name
                FROM sys.key_constraints AS kc
                INNER JOIN sys.index_columns AS ic
                    ON ic.object_id = kc.parent_object_id
                   AND ic.index_id = kc.unique_index_id
                WHERE kc.parent_object_id = OBJECT_ID(N'dbo.Denuncias')
                  AND kc.type = N'UQ'
                  AND ic.column_id = @columnId;

                SET @sql = N'ALTER TABLE [dbo].[Denuncias] DROP CONSTRAINT ' +
                    QUOTENAME(@constraint) + N';';
                EXEC sys.sp_executesql @sql;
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
                  AND ic.column_id = @columnId
            )
            BEGIN
                SELECT TOP (1) @index = i.name
                FROM sys.indexes AS i
                INNER JOIN sys.index_columns AS ic
                    ON ic.object_id = i.object_id
                   AND ic.index_id = i.index_id
                WHERE i.object_id = OBJECT_ID(N'dbo.Denuncias')
                  AND i.is_primary_key = 0
                  AND i.is_unique_constraint = 0
                  AND i.name IS NOT NULL
                  AND ic.column_id = @columnId;

                SET @sql = N'DROP INDEX ' + QUOTENAME(@index) +
                    N' ON [dbo].[Denuncias];';
                EXEC sys.sp_executesql @sql;
            END;

            SET @sql = N'ALTER TABLE [dbo].[Denuncias] DROP COLUMN ' +
                QUOTENAME(@LegacyColumn) + N';';
            EXEC sys.sp_executesql @sql;
        END;

        SET @sql = N'UPDATE [dbo].[Denuncias] SET ' +
            QUOTENAME(@TargetColumn) + N' = @fallback WHERE ' +
            QUOTENAME(@TargetColumn) + N' IS NULL OR LTRIM(RTRIM(' +
            QUOTENAME(@TargetColumn) + N')) = N'''';';
        EXEC sys.sp_executesql
            @sql,
            N'@fallback nvarchar(60)',
            @fallback = @Fallback;

        SELECT @maxLength = c.max_length
        FROM sys.columns AS c
        WHERE c.object_id = OBJECT_ID(N'dbo.Denuncias')
          AND c.name = @TargetColumn;

        SET @targetType = CASE
            WHEN @maxLength = -1 THEN N'nvarchar(max)'
            WHEN @maxLength / 2 > @TargetSize
                THEN N'nvarchar(' + CONVERT(nvarchar(10), @maxLength / 2) + N')'
            ELSE N'nvarchar(' + CONVERT(nvarchar(10), @TargetSize) + N')'
        END;
        SET @sql = N'ALTER TABLE [dbo].[Denuncias] ALTER COLUMN ' +
            QUOTENAME(@TargetColumn) + N' ' + @targetType + N' NOT NULL;';
        EXEC sys.sp_executesql @sql;
    END;
END;
");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // The backup ID columns preserve legacy values; rollback is intentionally non-destructive.
    }
}
