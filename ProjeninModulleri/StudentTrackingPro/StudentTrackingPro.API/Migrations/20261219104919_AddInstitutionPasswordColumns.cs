using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StudentTrackingPro.API.Migrations
{
    /// <inheritdoc />
    public partial class AddInstitutionPasswordColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "MustChangePassword",
                table: "Institutions",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "Password",
                table: "Institutions",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MustChangePassword",
                table: "Institutions");

            migrationBuilder.DropColumn(
                name: "Password",
                table: "Institutions");
        }
    }
}
