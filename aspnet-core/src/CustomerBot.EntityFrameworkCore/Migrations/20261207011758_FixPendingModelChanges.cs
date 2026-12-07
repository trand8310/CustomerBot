using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomerBot.Migrations
{
    /// <inheritdoc />
    public partial class FixPendingModelChanges : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppChatAttachments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    OwnerUserId = table.Column<long>(type: "bigint", nullable: false),
                    SharedAttachmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SenderTenantId = table.Column<int>(type: "int", nullable: true),
                    SenderUserId = table.Column<long>(type: "bigint", nullable: false),
                    ReceiverTenantId = table.Column<int>(type: "int", nullable: true),
                    ReceiverUserId = table.Column<long>(type: "bigint", nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    FileSize = table.Column<long>(type: "bigint", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    StorageKey = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Sha256 = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ChunkSize = table.Column<int>(type: "int", nullable: false),
                    TotalChunks = table.Column<int>(type: "int", nullable: false),
                    NextChunkIndex = table.Column<int>(type: "int", nullable: false),
                    UploadedBytes = table.Column<long>(type: "bigint", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    AcceptedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppChatAttachments", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppChatAttachments_TenantId_ReceiverUserId_Status",
                table: "AppChatAttachments",
                columns: new[] { "TenantId", "ReceiverUserId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_AppChatAttachments_TenantId_SenderUserId_CreationTime",
                table: "AppChatAttachments",
                columns: new[] { "TenantId", "SenderUserId", "CreationTime" });

            migrationBuilder.CreateIndex(
                name: "IX_AppChatAttachments_TenantId_Status_ExpiresAt",
                table: "AppChatAttachments",
                columns: new[] { "TenantId", "Status", "ExpiresAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppChatAttachments");
        }
    }
}
