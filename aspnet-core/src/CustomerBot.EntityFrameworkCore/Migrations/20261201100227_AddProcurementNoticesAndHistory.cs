using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomerBot.Migrations
{
    /// <inheritdoc />
    public partial class AddProcurementNoticesAndHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "DeadlineReminderSentAt",
                table: "AppPurchaseInquiryInvitations",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AppPurchaseInquiryChanges",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    InquiryId = table.Column<int>(type: "int", nullable: false),
                    Action = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ActorName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    SnapshotJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPurchaseInquiryChanges", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppPurchaseInquiryChanges_AppPurchaseInquiries_InquiryId",
                        column: x => x.InquiryId,
                        principalTable: "AppPurchaseInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseInquiryChanges_InquiryId",
                table: "AppPurchaseInquiryChanges",
                column: "InquiryId");

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseInquiryChanges_TenantId_InquiryId_Id",
                table: "AppPurchaseInquiryChanges",
                columns: new[] { "TenantId", "InquiryId", "Id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppPurchaseInquiryChanges");

            migrationBuilder.DropColumn(
                name: "DeadlineReminderSentAt",
                table: "AppPurchaseInquiryInvitations");
        }
    }
}
