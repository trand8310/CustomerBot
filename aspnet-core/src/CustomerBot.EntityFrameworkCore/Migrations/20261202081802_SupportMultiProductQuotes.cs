using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomerBot.Migrations
{
    /// <inheritdoc />
    public partial class SupportMultiProductQuotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppSupplierQuotes_Number",
                table: "AppSupplierQuotes");

            migrationBuilder.AddColumn<string>(
                name: "QuoteNumber",
                table: "AppSupplierQuoteRevisions",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppSupplierQuotes_Number",
                table: "AppSupplierQuotes",
                column: "Number");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_AppSupplierQuotes_Number",
                table: "AppSupplierQuotes");

            migrationBuilder.DropColumn(
                name: "QuoteNumber",
                table: "AppSupplierQuoteRevisions");

            migrationBuilder.CreateIndex(
                name: "IX_AppSupplierQuotes_Number",
                table: "AppSupplierQuotes",
                column: "Number",
                unique: true);
        }
    }
}
