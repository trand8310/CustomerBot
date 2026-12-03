using CustomerBot.Authorization.Users;
using CustomerBot.Procurement;
using CustomerBot.Products;
using CustomerBot.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.EntityFrameworkCore;

internal static class ProcurementModel
{
    internal static void Configure(ModelBuilder model)
    {
        model.Entity<PurchaseInquiry>().HasIndex(x => x.Number).IsUnique();
        model.Entity<PurchaseInquiry>().HasIndex(x => new { x.TenantId, x.Id });
        var changes = model.Entity<PurchaseInquiryChange>();
        changes.HasOne<PurchaseInquiry>().WithMany().HasForeignKey(x => x.InquiryId).OnDelete(DeleteBehavior.Restrict);
        changes.HasIndex(x => new { x.TenantId, x.InquiryId, x.Id });

        var lines = model.Entity<PurchaseInquiryLine>();
        lines.HasOne<PurchaseInquiry>().WithMany().HasForeignKey(x => x.InquiryId).OnDelete(DeleteBehavior.Restrict);
        lines.HasOne<Product>().WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Restrict);
        lines.Property(x => x.Quantity).HasPrecision(18, 6);
        lines.Property(x => x.KgPerPiece).HasPrecision(18, 6);

        var invites = model.Entity<PurchaseInquiryInvitation>();
        invites.HasOne<PurchaseInquiryLine>().WithMany().HasForeignKey(x => x.LineId).OnDelete(DeleteBehavior.Restrict);
        invites.HasOne<Supplier>().WithMany().HasForeignKey(x => x.SupplierId).OnDelete(DeleteBehavior.Restrict);
        invites.HasIndex(x => new { x.LineId, x.SupplierId }).IsUnique();
        invites.HasIndex(x => new { x.TenantId, x.SupplierId });

        var quotes = model.Entity<SupplierQuote>();
        quotes.HasOne<PurchaseInquiryInvitation>().WithMany().HasForeignKey(x => x.InvitationId).OnDelete(DeleteBehavior.Restrict);
        quotes.HasIndex(x => x.Number);
        quotes.HasIndex(x => x.InvitationId).IsUnique();

        var revisions = model.Entity<SupplierQuoteRevision>();
        revisions.HasOne<SupplierQuote>().WithMany().HasForeignKey(x => x.QuoteId).OnDelete(DeleteBehavior.Restrict);
        revisions.HasOne<User>().WithMany().HasForeignKey(x => x.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
        revisions.HasIndex(x => new { x.QuoteId, x.Version }).IsUnique();
        revisions.Property(x => x.NetPrice).HasPrecision(16, 6);
        revisions.Property(x => x.TaxRate).HasPrecision(7, 4);
        revisions.Property(x => x.Freight).HasPrecision(16, 2);

        var awards = model.Entity<PurchaseAward>();
        awards.HasOne<PurchaseInquiryLine>().WithMany().HasForeignKey(x => x.LineId).OnDelete(DeleteBehavior.Restrict);
        awards.HasOne<SupplierQuoteRevision>().WithMany().HasForeignKey(x => x.QuoteRevisionId).OnDelete(DeleteBehavior.Restrict);
        awards.HasOne<User>().WithMany().HasForeignKey(x => x.AwardedByUserId).OnDelete(DeleteBehavior.Restrict);
        awards.HasOne<User>().WithMany().HasForeignKey(x => x.AcceptedByUserId).OnDelete(DeleteBehavior.Restrict);
        awards.HasIndex(x => x.LineId).IsUnique();

        var attachments = model.Entity<ProcurementAttachment>();
        attachments.HasOne<PurchaseInquiry>().WithMany().HasForeignKey(x => x.InquiryId).OnDelete(DeleteBehavior.Restrict);
        attachments.HasOne<SupplierQuoteRevision>().WithMany().HasForeignKey(x => x.QuoteRevisionId).OnDelete(DeleteBehavior.Restrict);
        attachments.ToTable(table => table.HasCheckConstraint("CK_ProcurementAttachment_Parent",
            "([InquiryId] IS NOT NULL AND [QuoteRevisionId] IS NULL) OR ([InquiryId] IS NULL AND [QuoteRevisionId] IS NOT NULL)"));
    }
}
