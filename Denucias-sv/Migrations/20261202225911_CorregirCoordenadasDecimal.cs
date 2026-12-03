using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemasDenuncias.Migrations
{
    /// <inheritdoc />
    public partial class CorregirCoordenadasDecimal : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // La tabla Denuncias se creó en fases anteriores con Latitud/Longitud como
            // float (SQL Server). El modelo las espera como decimal(9,6); SqlClient lanza
            // InvalidCastException ("Unable to cast object of type 'System.Double' to
            // type 'System.Decimal'") al leerlas. Esta migración normaliza las columnas
            // y garantiza el índice compuesto que declara el modelo.
            migrationBuilder.Sql(@"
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
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // No se revierte a float: el modelo requiere decimal(9,6).
        }
    }
}
