using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomerBot.Migrations
{
    /// <inheritdoc />
    public partial class AddProcurementWorkflow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AppPurchaseInquiries",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    Number = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ClosesAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    SealedBids = table.Column<bool>(type: "bit", nullable: false),
                    RequiresInvoice = table.Column<bool>(type: "bit", nullable: false),
                    DeliveryAddress = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPurchaseInquiries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AppPurchaseInquiryLines",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    InquiryId = table.Column<int>(type: "int", nullable: false),
                    ProductId = table.Column<int>(type: "int", nullable: false),
                    ProductName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Material = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Specification = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Drawing = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Unit = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    KgPerPiece = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: true),
                    Quantity = table.Column<decimal>(type: "decimal(18,6)", precision: 18, scale: 6, nullable: false),
                    RequiredDeliveryDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WriteStamp = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPurchaseInquiryLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppPurchaseInquiryLines_AppProducts_ProductId",
                        column: x => x.ProductId,
                        principalTable: "AppProducts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppPurchaseInquiryLines_AppPurchaseInquiries_InquiryId",
                        column: x => x.InquiryId,
                        principalTable: "AppPurchaseInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppPurchaseInquiryInvitations",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    LineId = table.Column<int>(type: "int", nullable: false),
                    SupplierId = table.Column<int>(type: "int", nullable: false),
                    SupplierName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    DeclinedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPurchaseInquiryInvitations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppPurchaseInquiryInvitations_AppPurchaseInquiryLines_LineId",
                        column: x => x.LineId,
                        principalTable: "AppPurchaseInquiryLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppPurchaseInquiryInvitations_AppSuppliers_SupplierId",
                        column: x => x.SupplierId,
                        principalTable: "AppSuppliers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppSupplierQuotes",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    InvitationId = table.Column<int>(type: "int", nullable: false),
                    CurrentVersion = table.Column<int>(type: "int", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSupplierQuotes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppSupplierQuotes_AppPurchaseInquiryInvitations_InvitationId",
                        column: x => x.InvitationId,
                        principalTable: "AppPurchaseInquiryInvitations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppSupplierQuoteRevisions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    QuoteId = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false),
                    SubmittedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    SubmittedByName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    IsWithdrawn = table.Column<bool>(type: "bit", nullable: false),
                    Unit = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    NetPrice = table.Column<decimal>(type: "decimal(16,6)", precision: 16, scale: 6, nullable: false),
                    TaxRate = table.Column<decimal>(type: "decimal(7,4)", precision: 7, scale: 4, nullable: false),
                    Freight = table.Column<decimal>(type: "decimal(16,2)", precision: 16, scale: 2, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    DeliveryDate = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ValidUntil = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppSupplierQuoteRevisions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppSupplierQuoteRevisions_AbpUsers_SubmittedByUserId",
                        column: x => x.SubmittedByUserId,
                        principalTable: "AbpUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppSupplierQuoteRevisions_AppSupplierQuotes_QuoteId",
                        column: x => x.QuoteId,
                        principalTable: "AppSupplierQuotes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppProcurementAttachments",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    InquiryId = table.Column<int>(type: "int", nullable: true),
                    QuoteRevisionId = table.Column<int>(type: "int", nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppProcurementAttachments", x => x.Id);
                    table.CheckConstraint("CK_ProcurementAttachment_Parent", "([InquiryId] IS NOT NULL AND [QuoteRevisionId] IS NULL) OR ([InquiryId] IS NULL AND [QuoteRevisionId] IS NOT NULL)");
                    table.ForeignKey(
                        name: "FK_AppProcurementAttachments_AppPurchaseInquiries_InquiryId",
                        column: x => x.InquiryId,
                        principalTable: "AppPurchaseInquiries",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppProcurementAttachments_AppSupplierQuoteRevisions_QuoteRevisionId",
                        column: x => x.QuoteRevisionId,
                        principalTable: "AppSupplierQuoteRevisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AppPurchaseAwards",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<int>(type: "int", nullable: true),
                    LineId = table.Column<int>(type: "int", nullable: false),
                    QuoteRevisionId = table.Column<int>(type: "int", nullable: false),
                    AwardedByUserId = table.Column<long>(type: "bigint", nullable: false),
                    AwardedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                    AcceptedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    AcceptedByUserId = table.Column<long>(type: "bigint", nullable: true),
                    CreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatorUserId = table.Column<long>(type: "bigint", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AppPurchaseAwards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AppPurchaseAwards_AbpUsers_AcceptedByUserId",
                        column: x => x.AcceptedByUserId,
                        principalTable: "AbpUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppPurchaseAwards_AbpUsers_AwardedByUserId",
                        column: x => x.AwardedByUserId,
                        principalTable: "AbpUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppPurchaseAwards_AppPurchaseInquiryLines_LineId",
                        column: x => x.LineId,
                        principalTable: "AppPurchaseInquiryLines",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AppPurchaseAwards_AppSupplierQuoteRevisions_QuoteRevisionId",
                        column: x => x.QuoteRevisionId,
                        principalTable: "AppSupplierQuoteRevisions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AppProcurementAttachments_InquiryId",
                table: "AppProcurementAttachments",
                column: "InquiryId");

            migrationBuilder.CreateIndex(
                name: "IX_AppProcurementAttachments_QuoteRevisionId",
                table: "AppProcurementAttachments",
                column: "QuoteRevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseAwards_AcceptedByUserId",
                table: "AppPurchaseAwards",
                column: "AcceptedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseAwards_AwardedByUserId",
                table: "AppPurchaseAwards",
                column: "AwardedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseAwards_LineId",
                table: "AppPurchaseAwards",
                column: "LineId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseAwards_QuoteRevisionId",
                table: "AppPurchaseAwards",
                column: "QuoteRevisionId");

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseInquiries_Number",
                table: "AppPurchaseInquiries",
                column: "Number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseInquiries_TenantId_Id",
                table: "AppPurchaseInquiries",
                columns: new[] { "TenantId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseInquiryInvitations_LineId_SupplierId",
                table: "AppPurchaseInquiryInvitations",
                columns: new[] { "LineId", "SupplierId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseInquiryInvitations_SupplierId",
                table: "AppPurchaseInquiryInvitations",
                column: "SupplierId");

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseInquiryInvitations_TenantId_SupplierId",
                table: "AppPurchaseInquiryInvitations",
                columns: new[] { "TenantId", "SupplierId" });

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseInquiryLines_InquiryId",
                table: "AppPurchaseInquiryLines",
                column: "InquiryId");

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchaseInquiryLines_ProductId",
                table: "AppPurchaseInquiryLines",
                column: "ProductId");

            migrationBuilder.CreateIndex(
                name: "IX_AppSupplierQuoteRevisions_QuoteId_Version",
                table: "AppSupplierQuoteRevisions",
                columns: new[] { "QuoteId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AppSupplierQuoteRevisions_SubmittedByUserId",
                table: "AppSupplierQuoteRevisions",
                column: "SubmittedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_AppSupplierQuotes_InvitationId",
                table: "AppSupplierQuotes",
                column: "InvitationId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AppProcurementAttachments");

            migrationBuilder.DropTable(
                name: "AppPurchaseAwards");

            migrationBuilder.DropTable(
                name: "AppSupplierQuoteRevisions");

            migrationBuilder.DropTable(
                name: "AppSupplierQuotes");

            migrationBuilder.DropTable(
                name: "AppPurchaseInquiryInvitations");

            migrationBuilder.DropTable(
                name: "AppPurchaseInquiryLines");

            migrationBuilder.DropTable(
                name: "AppPurchaseInquiries");
        }
    }
}
