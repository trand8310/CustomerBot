using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomerBot.Migrations
{
    /// <inheritdoc />
    public partial class AddInquiryLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ClosedAt",
                table: "AppPurchaseInquiries",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "ClosedByUserId",
                table: "AppPurchaseInquiries",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDeleted",
                table: "AppPurchaseInquiries",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "VoidReason",
                table: "AppPurchaseInquiries",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "VoidedAt",
                table: "AppPurchaseInquiries",
                type: "datetimeoffset",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "VoidedByUserId",
                table: "AppPurchaseInquiries",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "WriteStamp",
                table: "AppPurchaseInquiries",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ClosedAt",
                table: "AppPurchaseInquiries");

            migrationBuilder.DropColumn(
                name: "ClosedByUserId",
                table: "AppPurchaseInquiries");

            migrationBuilder.DropColumn(
                name: "IsDeleted",
                table: "AppPurchaseInquiries");

            migrationBuilder.DropColumn(
                name: "VoidReason",
                table: "AppPurchaseInquiries");

            migrationBuilder.DropColumn(
                name: "VoidedAt",
                table: "AppPurchaseInquiries");

            migrationBuilder.DropColumn(
                name: "VoidedByUserId",
                table: "AppPurchaseInquiries");

            migrationBuilder.DropColumn(
                name: "WriteStamp",
                table: "AppPurchaseInquiries");
        }
    }
}
