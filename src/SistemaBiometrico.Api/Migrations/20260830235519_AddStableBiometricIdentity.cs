using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SistemaBiometrico.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddStableBiometricIdentity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Personas_UsuariosModeloIA_UsuariosModeloIAId",
                table: "Personas");

            migrationBuilder.DropForeignKey(
                name: "FK_RegistrosAcceso_UsuariosModeloIA_UsuarioModeloIAId",
                table: "RegistrosAcceso");

            migrationBuilder.DropIndex(
                name: "IX_Personas_UsuariosModeloIAId",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "UsuariosModeloIAId",
                table: "Personas");

            migrationBuilder.AddColumn<string>(
                name: "BiometricUserKey",
                table: "UsuariosModeloIA",
                type: "TEXT",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ExternalId",
                table: "UsuariosModeloIA",
                type: "TEXT",
                maxLength: 128,
                nullable: true);

            migrationBuilder.UpdateData(
                table: "UsuariosModeloIA",
                keyColumn: "Id",
                keyValue: 1,
                columns: new[] { "BiometricUserKey", "ExternalId" },
                values: new object[] { null, null });

            migrationBuilder.CreateIndex(
                name: "IX_UsuariosModeloIA_BiometricUserKey",
                table: "UsuariosModeloIA",
                column: "BiometricUserKey",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UsuariosModeloIA_ExternalId",
                table: "UsuariosModeloIA",
                column: "ExternalId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Personas_IdUsuariosModeloIA",
                table: "Personas",
                column: "IdUsuariosModeloIA",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Personas_UsuariosModeloIA_IdUsuariosModeloIA",
                table: "Personas",
                column: "IdUsuariosModeloIA",
                principalTable: "UsuariosModeloIA",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_RegistrosAcceso_UsuariosModeloIA_UsuarioModeloIAId",
                table: "RegistrosAcceso",
                column: "UsuarioModeloIAId",
                principalTable: "UsuariosModeloIA",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Personas_UsuariosModeloIA_IdUsuariosModeloIA",
                table: "Personas");

            migrationBuilder.DropForeignKey(
                name: "FK_RegistrosAcceso_UsuariosModeloIA_UsuarioModeloIAId",
                table: "RegistrosAcceso");

            migrationBuilder.DropIndex(
                name: "IX_UsuariosModeloIA_BiometricUserKey",
                table: "UsuariosModeloIA");

            migrationBuilder.DropIndex(
                name: "IX_UsuariosModeloIA_ExternalId",
                table: "UsuariosModeloIA");

            migrationBuilder.DropIndex(
                name: "IX_Personas_IdUsuariosModeloIA",
                table: "Personas");

            migrationBuilder.DropColumn(
                name: "BiometricUserKey",
                table: "UsuariosModeloIA");

            migrationBuilder.DropColumn(
                name: "ExternalId",
                table: "UsuariosModeloIA");

            migrationBuilder.AddColumn<int>(
                name: "UsuariosModeloIAId",
                table: "Personas",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Personas_UsuariosModeloIAId",
                table: "Personas",
                column: "UsuariosModeloIAId");

            migrationBuilder.AddForeignKey(
                name: "FK_Personas_UsuariosModeloIA_UsuariosModeloIAId",
                table: "Personas",
                column: "UsuariosModeloIAId",
                principalTable: "UsuariosModeloIA",
                principalColumn: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_RegistrosAcceso_UsuariosModeloIA_UsuarioModeloIAId",
                table: "RegistrosAcceso",
                column: "UsuarioModeloIAId",
                principalTable: "UsuariosModeloIA",
                principalColumn: "Id");
        }
    }
}
