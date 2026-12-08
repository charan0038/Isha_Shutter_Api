using System.Linq.Expressions;
using IshaShutter.Api.Models;
using IshaShutter.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace IshaShutter.Api.Data;

public class AppDbContext : DbContext
{
    private readonly ICurrentUserService? _currentUserService;

    public AppDbContext(DbContextOptions<AppDbContext> options, ICurrentUserService? currentUserService = null)
        : base(options)
    {
        _currentUserService = currentUserService;
    }

    public DbSet<CompanyProfile> CompanyProfiles => Set<CompanyProfile>();
    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<User> Users => Set<User>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<UserRefreshToken> UserRefreshTokens => Set<UserRefreshToken>();
    public DbSet<AppLicense> AppLicenses => Set<AppLicense>();
    public DbSet<Menu> Menus => Set<Menu>();
    public DbSet<RolePrivilege> RolePrivileges => Set<RolePrivilege>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Item> Items => Set<Item>();
    public DbSet<TermsTemplate> TermsTemplates => Set<TermsTemplate>();
    public DbSet<DocumentSequence> DocumentSequences => Set<DocumentSequence>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<QuotationItem> QuotationItems => Set<QuotationItem>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<InvoiceItem> InvoiceItems => Set<InvoiceItem>();
    public DbSet<InvoicePayment> InvoicePayments => Set<InvoicePayment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Apply BaseEntity defaults & soft-delete global query filter
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(BaseEntity).IsAssignableFrom(entityType.ClrType))
            {
                modelBuilder.Entity(entityType.ClrType)
                    .Property(nameof(BaseEntity.CreatedAt))
                    .HasDefaultValueSql("CURRENT_TIMESTAMP");

                modelBuilder.Entity(entityType.ClrType)
                    .Property(nameof(BaseEntity.IsDeleted))
                    .HasDefaultValue(false);

                var parameter = Expression.Parameter(entityType.ClrType, "e");
                var prop = Expression.Property(parameter, nameof(BaseEntity.IsDeleted));
                var filter = Expression.Lambda(Expression.Equal(prop, Expression.Constant(false)), parameter);
                modelBuilder.Entity(entityType.ClrType).HasQueryFilter(filter);
            }
        }

        // Specific column types & relationships
        modelBuilder.Entity<CompanyProfile>(e =>
        {
            e.Property(x => x.StateCode).HasColumnType("char(2)");
            e.Property(x => x.Gstin).IsUnicode(false);
            e.Property(x => x.Pincode).IsUnicode(false);
            e.Property(x => x.Phone).IsUnicode(false);
        });

        modelBuilder.Entity<BankAccount>(e =>
        {
            e.Property(x => x.AccountNumber).IsUnicode(false);
            e.Property(x => x.IfscCode).IsUnicode(false);
            e.HasOne(x => x.Company)
                .WithMany(c => c.BankAccounts)
                .HasForeignKey(x => x.CompanyId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Role>(e =>
        {
            e.HasIndex(x => x.RoleName)
                .IsUnique()
                .HasDatabaseName("UX_Roles_RoleName")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<User>(e =>
        {
            e.Property(x => x.UserName).IsUnicode(false);
            e.Property(x => x.Mobile).IsUnicode(false);
            e.Property(x => x.PasswordHash).IsUnicode(false);
            e.HasIndex(x => x.UserName)
                .IsUnique()
                .HasDatabaseName("UX_Users_UserName")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<UserRole>(e =>
        {
            e.HasOne(x => x.User)
                .WithMany(u => u.UserRoles)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Role)
                .WithMany(r => r.UserRoles)
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.UserId, x.RoleId })
                .IsUnique()
                .HasDatabaseName("UX_UserRoles_UserRole")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<UserRefreshToken>(e =>
        {
            e.Property(x => x.TokenHash).IsUnicode(false);
            e.HasOne(x => x.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(x => x.UserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.TokenHash)
                .IsUnique()
                .HasDatabaseName("UX_UserRefreshTokens_TokenHash");
        });

        modelBuilder.Entity<Menu>(e =>
        {
            e.Property(x => x.MenuCode).IsUnicode(false);
            e.Property(x => x.RoutePath).IsUnicode(false);
            e.Property(x => x.IconName).IsUnicode(false);
            e.HasOne(x => x.Parent)
                .WithMany(m => m.Children)
                .HasForeignKey(x => x.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.MenuCode)
                .IsUnique()
                .HasDatabaseName("UX_Menus_MenuCode")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<RolePrivilege>(e =>
        {
            e.HasOne(x => x.Role)
                .WithMany(r => r.RolePrivileges)
                .HasForeignKey(x => x.RoleId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Menu)
                .WithMany(m => m.RolePrivileges)
                .HasForeignKey(x => x.MenuId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.RoleId, x.MenuId })
                .IsUnique()
                .HasDatabaseName("UX_RolePriv_RoleMenu")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<AuditLog>(e =>
        {
            e.Property(x => x.Action).IsUnicode(false);
            e.Property(x => x.TableName).IsUnicode(false);
            e.Property(x => x.RecordId).IsUnicode(false);
            e.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        });

        modelBuilder.Entity<Customer>(e =>
        {
            e.Property(x => x.CustomerCode).IsUnicode(false);
            e.Property(x => x.Phone).IsUnicode(false);
            e.Property(x => x.AltPhone).IsUnicode(false);
            e.Property(x => x.Gstin).IsUnicode(false);
            e.Property(x => x.StateCode).HasColumnType("char(2)");
            e.Property(x => x.Pincode).IsUnicode(false);
            e.HasIndex(x => x.CustomerCode)
                .IsUnique()
                .HasDatabaseName("UX_Customers_Code")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<Unit>(e =>
        {
            e.HasIndex(x => x.UnitName)
                .IsUnique()
                .HasDatabaseName("UX_Units_Name")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<Item>(e =>
        {
            e.Property(x => x.ItemCode).IsUnicode(false);
            e.Property(x => x.HsnCode).IsUnicode(false);
            e.HasOne(x => x.Unit)
                .WithMany(u => u.Items)
                .HasForeignKey(x => x.UnitId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.ItemCode)
                .IsUnique()
                .HasDatabaseName("UX_Items_Code")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<TermsTemplate>(e =>
        {
            e.Property(x => x.DocType).IsUnicode(false);
        });

        modelBuilder.Entity<DocumentSequence>(e =>
        {
            e.Property(x => x.DocType).IsUnicode(false);
            e.Property(x => x.Prefix).IsUnicode(false);
            e.Property(x => x.FinYear).IsUnicode(false);
            e.HasIndex(x => new { x.DocType, x.FinYear })
                .IsUnique()
                .HasDatabaseName("UX_DocSeq_TypeYear")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<Quotation>(e =>
        {
            e.Property(x => x.QuotNo).IsUnicode(false);
            e.Property(x => x.Status).IsUnicode(false);
            e.HasOne(x => x.Customer)
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.QuotNo)
                .IsUnique()
                .HasDatabaseName("UX_Quotations_No")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<QuotationItem>(e =>
        {
            e.HasOne(x => x.Quotation)
                .WithMany(q => q.Items)
                .HasForeignKey(x => x.QuotationId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Item)
                .WithMany()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Invoice>(e =>
        {
            e.Property(x => x.InvoiceNo).IsUnicode(false);
            e.Property(x => x.PaymentStatus).IsUnicode(false);
            e.Property(x => x.Status).IsUnicode(false);
            e.Property(x => x.BalanceAmount)
                .HasComputedColumnSql("\"TotalAmount\" - \"PaidAmount\"", stored: true);
            e.HasOne(x => x.Quotation)
                .WithMany()
                .HasForeignKey(x => x.QuotationId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Customer)
                .WithMany()
                .HasForeignKey(x => x.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.InvoiceNo)
                .IsUnique()
                .HasDatabaseName("UX_Invoices_No")
                .HasFilter("\"IsDeleted\" = false");
        });

        modelBuilder.Entity<InvoiceItem>(e =>
        {
            e.Property(x => x.HsnCode).IsUnicode(false);
            e.HasOne(x => x.Invoice)
                .WithMany(i => i.Items)
                .HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Item)
                .WithMany()
                .HasForeignKey(x => x.ItemId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<InvoicePayment>(e =>
        {
            e.Property(x => x.PaymentMode).IsUnicode(false);
            e.Property(x => x.PaymentType).IsUnicode(false);
            e.HasOne(x => x.Invoice)
                .WithMany(i => i.Payments)
                .HasForeignKey(x => x.InvoiceId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var userId = _currentUserService?.UserId;
        var now = DateTime.UtcNow;

        foreach (var entry in ChangeTracker.Entries<BaseEntity>())
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.CreatedBy ??= userId;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
                entry.Entity.UpdatedBy = userId;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
