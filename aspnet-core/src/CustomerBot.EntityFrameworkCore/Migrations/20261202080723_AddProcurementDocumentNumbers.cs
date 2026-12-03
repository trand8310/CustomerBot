using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomerBot.Migrations
{
    /// <inheritdoc />
    public partial class AddProcurementDocumentNumbers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Number",
                table: "AppSupplierQuotes",
                type: "nvarchar(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.Sql("""
                CREATE TABLE dbo.AppProcurementNumberSequences (
                    Series varchar(12) NOT NULL PRIMARY KEY,
                    LastValue int NOT NULL
                );
                """);

            // Compile the backfill after the column exists, including when deployed as one SQL script.
            const string backfill = """
                ;WITH first_submissions AS (
                    SELECT q.Id, COALESCE(MIN(r.SubmittedAt), TODATETIMEOFFSET(q.CreationTime, '+08:00')) AS FirstAt
                    FROM dbo.AppSupplierQuotes q
                    LEFT JOIN dbo.AppSupplierQuoteRevisions r ON r.QuoteId = q.Id
                    GROUP BY q.Id, q.CreationTime
                ), dated AS (
                    SELECT Id, FirstAt, CONVERT(char(8), SWITCHOFFSET(FirstAt, '+08:00'), 112) AS DayKey
                    FROM first_submissions
                ), numbered AS (
                    SELECT Id, DayKey, ROW_NUMBER() OVER (PARTITION BY DayKey ORDER BY FirstAt, Id) AS Seq
                    FROM dated
                )
                UPDATE q SET Number = CONCAT('QUO-', n.DayKey, '-',
                    CASE WHEN n.Seq < 1000 THEN RIGHT('0000' + CAST(n.Seq AS varchar(20)), 4)
                         ELSE CAST(n.Seq AS varchar(20)) END)
                FROM dbo.AppSupplierQuotes q JOIN numbered n ON q.Id = n.Id;

                INSERT INTO dbo.AppProcurementNumberSequences (Series, LastValue)
                SELECT LEFT(Number, 12), COUNT(*) FROM dbo.AppSupplierQuotes GROUP BY LEFT(Number, 12);

                INSERT INTO dbo.AppProcurementNumberSequences (Series, LastValue)
                SELECT LEFT(Number, 12), MAX(CONVERT(int, SUBSTRING(Number, 14, 27)))
                FROM dbo.AppPurchaseInquiries
                WHERE Number LIKE 'RFQ-[0-9][0-9][0-9][0-9][0-9][0-9][0-9][0-9]-%'
                  AND TRY_CONVERT(int, SUBSTRING(Number, 14, 27)) IS NOT NULL
                GROUP BY LEFT(Number, 12);
                """;
            migrationBuilder.Sql("EXEC(N'" + backfill.Replace("'", "''") + "');");

            migrationBuilder.AlterColumn<string>(
                name: "Number", table: "AppSupplierQuotes", type: "nvarchar(40)", maxLength: 40,
                nullable: false, oldClrType: typeof(string), oldType: "nvarchar(40)", oldMaxLength: 40, oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppSupplierQuotes_Number",
                table: "AppSupplierQuotes",
                column: "Number",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "AppProcurementNumberSequences");

            migrationBuilder.DropIndex(
                name: "IX_AppSupplierQuotes_Number",
                table: "AppSupplierQuotes");

            migrationBuilder.DropColumn(
                name: "Number",
                table: "AppSupplierQuotes");
        }
    }
}
