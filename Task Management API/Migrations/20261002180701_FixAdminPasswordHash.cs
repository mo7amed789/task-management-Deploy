using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Task_Management_API.Migrations
{
    /// <inheritdoc />
    public partial class FixAdminPasswordHash : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "HashPassword",
                value: "$2a$11$ZeRuXXwTMJpLSK1omqQE2uHEVqA2.0DNhhnlaaMp8Yt7nRnzEWyJi");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 2,
                column: "HashPassword",
                value: "$2a$11$ZeRuXXwTMJpLSK1omqQE2uHEVqA2.0DNhhnlaaMp8Yt7nRnzEWyJi");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 1,
                column: "HashPassword",
                value: "STATIC_HASH_HERE");

            migrationBuilder.UpdateData(
                table: "Users",
                keyColumn: "Id",
                keyValue: 2,
                column: "HashPassword",
                value: "STATIC_HASH_HERE");
        }
    }
}
