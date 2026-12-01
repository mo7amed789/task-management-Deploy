using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Task_Management_API.Migrations
{
    /// <inheritdoc />
    public partial class MwRst : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "Users",
                columns: new[] { "Id", "Email", "HashPassword", "Name", "Role", "TokenVersion" },
                values: new object[,]
                {
                    { 1, "admin1@example.com", "STATIC_HASH_HERE", "Admin One", "Admin", 1 },
                    { 2, "admin2@example.com", "STATIC_HASH_HERE", "Admin Two", "Admin", 1 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 2);
        }
    }
}
