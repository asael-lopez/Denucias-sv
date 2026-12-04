using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemasDenuncias.Migrations
{
    /// <inheritdoc />
    public partial class DireccionAutomaticaDenuncia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DireccionAutomatica",
                table: "Denuncias",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DireccionAutomatica",
                table: "Denuncias");
        }
    }
}
