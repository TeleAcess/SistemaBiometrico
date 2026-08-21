using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaBiometrico.Api.Migrations
{
    /// <inheritdoc />
    public partial class FixPendingModelChangesV1 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<double>(
                name: "DuracionMs",
                table: "RegistrosAcceso",
                type: "REAL",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "TEXT");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "DuracionMs",
                table: "RegistrosAcceso",
                type: "TEXT",
                nullable: false,
                oldClrType: typeof(double),
                oldType: "REAL");
        }
    }
}
