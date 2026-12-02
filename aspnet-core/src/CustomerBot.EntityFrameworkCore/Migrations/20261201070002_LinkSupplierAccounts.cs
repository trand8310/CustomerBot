using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomerBot.Migrations
{
    /// <inheritdoc />
    public partial class LinkSupplierAccounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "AccountUserId",
                table: "AppSuppliers",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ActivationExpiresAt",
                table: "AppSuppliers",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ActivationHash",
                table: "AppSuppliers",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppSuppliers_AccountUserId",
                table: "AppSuppliers",
                column: "AccountUserId",
                unique: true,
                filter: "[AccountUserId] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_AppSuppliers_TenantId_ActivationHash",
                table: "AppSuppliers",
                columns: new[] { "TenantId", "ActivationHash" },
                filter: "[ActivationHash] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_AppSuppliers_AbpUsers_AccountUserId",
                table: "AppSuppliers",
                column: "AccountUserId",
                principalTable: "AbpUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AppSuppliers_AbpUsers_AccountUserId",
                table: "AppSuppliers");

            migrationBuilder.DropIndex(
                name: "IX_AppSuppliers_AccountUserId",
                table: "AppSuppliers");

            migrationBuilder.DropIndex(
                name: "IX_AppSuppliers_TenantId_ActivationHash",
                table: "AppSuppliers");

            migrationBuilder.DropColumn(
                name: "AccountUserId",
                table: "AppSuppliers");

            migrationBuilder.DropColumn(
                name: "ActivationExpiresAt",
                table: "AppSuppliers");

            migrationBuilder.DropColumn(
                name: "ActivationHash",
                table: "AppSuppliers");
        }
    }
}
