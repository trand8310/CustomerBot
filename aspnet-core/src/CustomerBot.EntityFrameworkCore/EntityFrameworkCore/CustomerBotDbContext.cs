using Abp.Zero.EntityFrameworkCore;
using CustomerBot.Authorization.Roles;
using CustomerBot.Authorization.Users;
using CustomerBot.Chat;
using CustomerBot.Friendships;
using CustomerBot.MultiTenancy;
using CustomerBot.Procurement;
using CustomerBot.Products;
using CustomerBot.Storage;
using CustomerBot.Suppliers;
using Microsoft.EntityFrameworkCore;

namespace CustomerBot.EntityFrameworkCore;

public class CustomerBotDbContext : AbpZeroDbContext<Tenant, Role, User, CustomerBotDbContext>
{
    public virtual DbSet<RecentPassword> RecentPasswords { get; set; }
    public virtual DbSet<BinaryObject> BinaryObjects { get; set; }
    public virtual DbSet<Friendship> Friendships { get; set; }
    public virtual DbSet<ChatMessage> ChatMessages { get; set; }
    public virtual DbSet<ChatAttachment> ChatAttachments { get; set; }


    public DbSet<Product> Products { get; set; }
    public DbSet<Supplier> Suppliers { get; set; }
    public DbSet<SupplierMember> SupplierMembers { get; set; }

    public DbSet<PurchaseInquiry> PurchaseInquirys { get; set; }
    public DbSet<PurchaseInquiryLine> PurchaseInquiryLines { get; set; }
    public DbSet<PurchaseInquiryInvitation> PurchaseInquiryInvitations { get; set; }
    public DbSet<SupplierQuote> SupplierQuotes { get; set; }
    public DbSet<SupplierQuoteRevision> SupplierQuoteRevisions { get; set; }
    public DbSet<PurchaseAward> PurchaseAwards { get; set; }
    public DbSet<ProcurementAttachment> ProcurementAttachments { get; set; }
    public DbSet<PurchaseInquiryChange> PurchaseInquiryChanges { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<BinaryObject>(b => { b.HasIndex(e => new { e.TenantId }); });
        modelBuilder.Entity<ChatMessage>(b =>
        {
            b.HasIndex(e => new { e.TenantId, e.UserId, e.ReadState });
            b.HasIndex(e => new { e.TenantId, e.TargetUserId, e.ReadState });
            b.HasIndex(e => new { e.TargetTenantId, e.TargetUserId, e.ReadState });
            b.HasIndex(e => new { e.TargetTenantId, e.UserId, e.ReadState });
        });

        modelBuilder.Entity<ChatAttachment>(b =>
        {
            b.HasIndex(e => new { e.TenantId, e.SenderUserId, e.CreationTime });
            b.HasIndex(e => new { e.TenantId, e.ReceiverUserId, e.Status });
            b.HasIndex(e => new { e.TenantId, e.Status, e.ExpiresAt });
        });

        modelBuilder.Entity<Friendship>(b =>
        {
            b.HasIndex(e => new { e.TenantId, e.UserId });
            b.HasIndex(e => new { e.TenantId, e.FriendUserId });
            b.HasIndex(e => new { e.FriendTenantId, e.UserId });
            b.HasIndex(e => new { e.FriendTenantId, e.FriendUserId });
        });

        modelBuilder.Entity<Tenant>(b =>
        {
            b.HasIndex(e => new { e.CreationTime });
        });



        ProcurementModel.Configure(modelBuilder);


        var members = modelBuilder.Entity<SupplierMember>();
        members.HasOne(row => row.Supplier).WithMany().HasForeignKey(row => row.SupplierId).OnDelete(DeleteBehavior.Restrict);
        members.HasOne(row => row.User).WithMany().HasForeignKey(row => row.UserId).OnDelete(DeleteBehavior.Restrict);
        members.HasIndex(row => row.UserId).IsUnique().HasFilter("[IsDeleted] = 0");
        members.HasIndex(row => new { row.TenantId, row.ActivationHash }).HasFilter("[ActivationHash] IS NOT NULL");
        modelBuilder.Entity<Product>().Property(row => row.KgPerPiece).HasPrecision(18, 6);
        modelBuilder.Entity<Product>().HasIndex(row => new { row.TenantId, row.Name })
            .IsUnique().HasFilter("[IsDeleted] = 0");
        modelBuilder.Entity<Supplier>().HasOne(row => row.AccountUser).WithMany()
            .HasForeignKey(row => row.AccountUserId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Supplier>().HasIndex(row => row.AccountUserId)
            .IsUnique().HasFilter("[AccountUserId] IS NOT NULL AND [IsDeleted] = 0");
        modelBuilder.Entity<Supplier>().HasIndex(row => new { row.TenantId, row.ActivationHash })
            .HasFilter("[ActivationHash] IS NOT NULL");
        modelBuilder.Entity<Supplier>().HasIndex(row => new { row.TenantId, row.Name })
            .IsUnique().HasFilter("[IsDeleted] = 0");
    }

    public CustomerBotDbContext(DbContextOptions<CustomerBotDbContext> options)
        : base(options)
    {
    }
}
