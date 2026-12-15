using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BlazorCinemaMS.Server.Migrations
{
    /// <summary>
    /// Stop storing card secrets: mask saved card numbers down to the last 4 digits and drop the CVV columns.
    /// (SQLite databases are created with EnsureCreated instead; see CardDataCleanup.)
    /// </summary>
    public partial class RemoveCvvMaskCardNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            foreach (var table in new[] { "AspNetUsers", "Customers" })
            {
                migrationBuilder.Sql(
                    $"UPDATE [{table}] SET [CardNumber] = '**** **** **** ' + RIGHT([CardNumber], 4) " +
                    "WHERE LEN([CardNumber]) >= 4 AND [CardNumber] NOT LIKE '*%';");
            }

            migrationBuilder.DropColumn(
                name: "CVV",
                table: "AspNetUsers");

            migrationBuilder.DropColumn(
                name: "CVV",
                table: "Customers");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // The columns come back empty: masked card numbers and dropped CVVs cannot be restored.
            migrationBuilder.AddColumn<string>(
                name: "CVV",
                table: "AspNetUsers",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CVV",
                table: "Customers",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }
    }
}
