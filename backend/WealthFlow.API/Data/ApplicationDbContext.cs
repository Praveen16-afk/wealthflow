using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using WealthFlow.API.Data.Entities;
using WealthFlow.API.Modules.Banking.Enums;
using WealthFlow.API.Modules.Documents.Enums;
using WealthFlow.API.Modules.AISupport.Enums;

namespace WealthFlow.API.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<EmailOtp> EmailOtps => Set<EmailOtp>();
    public DbSet<CaptchaRedemption> CaptchaRedemptions => Set<CaptchaRedemption>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<CustomerProfile> CustomerProfiles => Set<CustomerProfile>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Application> Applications => Set<Application>();
    public DbSet<ApplicationStatusHistory> ApplicationStatusHistories => Set<ApplicationStatusHistory>();
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<TicketMessage> TicketMessages => Set<TicketMessage>();
    public DbSet<AISummary> AISummaries => Set<AISummary>();
    public DbSet<NextBestAction> NextBestActions => Set<NextBestAction>();
    public DbSet<Notification> Notifications => Set<Notification>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(u => u.Email).HasMaxLength(256);
            entity.Property(u => u.UserName).HasMaxLength(256);
        });

        builder.Entity<EmailOtp>(entity =>
        {
            entity.HasIndex(item => new { item.UserId, item.ScopeId }).IsUnique();
            entity.Property(item => item.CodeHash).HasMaxLength(64);
            entity.Property(item => item.Version).IsConcurrencyToken();
            entity.HasOne<ApplicationUser>().WithMany().HasForeignKey(item => item.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CaptchaRedemption>(entity =>
        {
            entity.HasKey(item => item.TokenHash);
            entity.Property(item => item.TokenHash).HasMaxLength(64);
            entity.HasIndex(item => item.ExpiresAt);
        });

        builder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(r => r.Id);
            entity.Property(r => r.TokenHash).IsRequired().HasMaxLength(128);
            entity.HasIndex(r => r.TokenHash);

            entity.HasOne(r => r.User)
                  .WithMany(u => u.RefreshTokens)
                  .HasForeignKey(r => r.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<CustomerProfile>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasOne(c => c.User)
                  .WithOne()
                  .HasForeignKey<CustomerProfile>(c => c.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(c => c.UserId).IsUnique();

            entity.Property(c => c.FirstName).IsRequired().HasMaxLength(100);
            entity.Property(c => c.LastName).IsRequired().HasMaxLength(100);
            entity.Property(c => c.PhoneNumber).HasMaxLength(20);
            entity.Property(c => c.AddressLine1).HasMaxLength(200);
            entity.Property(c => c.AddressLine2).HasMaxLength(200);
            entity.Property(c => c.City).HasMaxLength(100);
            entity.Property(c => c.State).HasMaxLength(100);
            entity.Property(c => c.PostalCode).HasMaxLength(20);
            entity.Property(c => c.Country).HasMaxLength(100);
            entity.Property(c => c.EmploymentStatus).HasMaxLength(50);
            entity.Property(c => c.AnnualIncome).HasColumnType("decimal(18,2)");
        });

        builder.Entity<Product>(entity =>
        {
            entity.HasKey(p => p.Id);
            entity.HasIndex(p => p.Code).IsUnique();
            entity.HasIndex(p => p.IsActive);

            entity.Property(p => p.Name).IsRequired().HasMaxLength(100);
            entity.Property(p => p.Code).IsRequired().HasMaxLength(50);
            entity.Property(p => p.Description).HasMaxLength(1000);
            entity.Property(p => p.Category).IsRequired().HasMaxLength(50);
            entity.Property(p => p.MinAmount).HasColumnType("decimal(18,2)");
            entity.Property(p => p.MaxAmount).HasColumnType("decimal(18,2)");
            entity.Property(p => p.InterestRate).HasColumnType("decimal(5,2)");
            entity.Property(p => p.RiskLevel).HasMaxLength(20);
            entity.Property(p => p.EligibilityRequirements).HasMaxLength(2000);
        });

        builder.Entity<Application>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.HasIndex(a => a.ReferenceNumber).IsUnique();
            entity.HasIndex(a => a.CustomerProfileId);
            entity.HasIndex(a => a.Status);
            entity.HasIndex(a => a.CreatedAt);

            // A draft edit or file upload racing submission must invalidate the earlier read.
            entity.Property(a => a.UpdatedAt).IsConcurrencyToken();

            entity.Property(a => a.ReferenceNumber).IsRequired().HasMaxLength(30);
            entity.Property(a => a.RequestedAmount).HasColumnType("decimal(18,2)").IsRequired();
            entity.Property(a => a.Purpose).HasMaxLength(500);
            entity.Property(a => a.EmploymentStatus).HasMaxLength(50);
            entity.Property(a => a.AnnualIncome).HasColumnType("decimal(18,2)");
            entity.Property(a => a.AdminRemarks).HasMaxLength(2000);
            entity.Property(a => a.Status)
                  .IsConcurrencyToken()
                  .HasConversion(
                      v => v.ToString(),
                      v => (ApplicationStatus)Enum.Parse(typeof(ApplicationStatus), v))
                  .HasMaxLength(20);

            entity.HasOne(a => a.CustomerProfile)
                  .WithMany(c => c.Applications)
                  .HasForeignKey(a => a.CustomerProfileId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.Product)
                  .WithMany(p => p.Applications)
                  .HasForeignKey(a => a.ProductId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(a => a.ReviewedByUser)
                  .WithMany()
                  .HasForeignKey(a => a.ReviewedByUserId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<ApplicationStatusHistory>(entity =>
        {
            entity.HasKey(h => h.Id);
            entity.HasIndex(h => h.ApplicationId);
            entity.HasIndex(h => h.ChangedAt);

            entity.Property(h => h.FromStatus)
                  .HasConversion(
                      v => v.ToString(),
                      v => (ApplicationStatus)Enum.Parse(typeof(ApplicationStatus), v))
                  .HasMaxLength(20);
            entity.Property(h => h.ToStatus)
                  .HasConversion(
                      v => v.ToString(),
                      v => (ApplicationStatus)Enum.Parse(typeof(ApplicationStatus), v))
                  .HasMaxLength(20);
            entity.Property(h => h.Remarks).HasMaxLength(2000);

            entity.HasOne(h => h.Application)
                  .WithMany(a => a.StatusHistory)
                  .HasForeignKey(h => h.ApplicationId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(h => h.ChangedByUser)
                  .WithMany()
                  .HasForeignKey(h => h.ChangedByUserId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Document>(entity =>
        {
            entity.HasKey(d => d.Id);
            entity.HasIndex(d => d.CustomerProfileId);
            entity.HasIndex(d => d.ApplicationId);
            entity.HasIndex(d => d.VerificationStatus);

            entity.Property(d => d.DocumentType)
                  .HasConversion(
                      v => v.ToString(),
                      v => (DocumentType)Enum.Parse(typeof(DocumentType), v))
                  .HasMaxLength(20);
            entity.Property(d => d.FileName).IsRequired().HasMaxLength(255);
            entity.Property(d => d.StorageKey).IsRequired().HasMaxLength(500);
            entity.Property(d => d.ContentType).IsRequired().HasMaxLength(100);
            entity.Property(d => d.VerificationStatus)
                  .HasConversion(
                      v => v.ToString(),
                      v => (DocumentVerificationStatus)Enum.Parse(typeof(DocumentVerificationStatus), v))
                  .HasMaxLength(20);
            entity.Property(d => d.VerificationRemarks).HasMaxLength(1000);

            entity.HasOne(d => d.CustomerProfile)
                  .WithMany(c => c.Documents)
                  .HasForeignKey(d => d.CustomerProfileId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(d => d.Application)
                  .WithMany(a => a.Documents)
                  .HasForeignKey(d => d.ApplicationId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(d => d.VerifiedByUser)
                  .WithMany()
                  .HasForeignKey(d => d.VerifiedByUserId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<SupportTicket>(entity =>
        {
            entity.HasKey(t => t.Id);
            entity.HasIndex(t => t.CreatedByUserId);
            entity.HasIndex(t => t.AssignedToUserId);
            entity.HasIndex(t => t.Status);
            entity.HasIndex(t => t.CreatedAt);

            entity.Property(t => t.Subject).IsRequired().HasMaxLength(200);
            entity.Property(t => t.Description).HasMaxLength(5000);
            entity.Property(t => t.Category)
                  .HasConversion(
                      v => v.ToString(),
                      v => (TicketCategory)Enum.Parse(typeof(TicketCategory), v))
                  .HasMaxLength(20);
            entity.Property(t => t.Priority)
                  .HasConversion(
                      v => v.ToString(),
                      v => (TicketPriority)Enum.Parse(typeof(TicketPriority), v))
                  .HasMaxLength(20);
            entity.Property(t => t.Sentiment)
                  .HasConversion(
                      v => v.ToString(),
                      v => (Sentiment)Enum.Parse(typeof(Sentiment), v))
                  .HasMaxLength(20);
            entity.Property(t => t.Status)
                  .HasConversion(
                      v => v.ToString(),
                      v => (TicketStatus)Enum.Parse(typeof(TicketStatus), v))
                  .HasMaxLength(20);

            entity.HasOne(t => t.CreatedByUser)
                  .WithMany(u => u.SupportTickets)
                  .HasForeignKey(t => t.CreatedByUserId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(t => t.AssignedToUser)
                  .WithMany()
                  .HasForeignKey(t => t.AssignedToUserId)
                  .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TicketMessage>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.HasIndex(m => m.TicketId);
            entity.HasIndex(m => m.SentAt);

            entity.Property(m => m.Content).IsRequired().HasMaxLength(10000);

            entity.HasOne(m => m.Ticket)
                  .WithMany(t => t.Messages)
                  .HasForeignKey(m => m.TicketId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(m => m.SenderUser)
                  .WithMany()
                  .HasForeignKey(m => m.SenderUserId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AISummary>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => s.TicketId).IsUnique();

            entity.Property(s => s.Summary).HasMaxLength(5000);
            entity.Property(s => s.SentimentLabel).HasMaxLength(100);
            entity.Property(s => s.SentimentExplanation).HasMaxLength(2000);
            entity.Property(s => s.SuggestedResponse).HasMaxLength(10000);

            entity.HasOne(s => s.Ticket)
                  .WithOne(t => t.AISummary)
                  .HasForeignKey<AISummary>(s => s.TicketId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<NextBestAction>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.HasIndex(n => n.AISummaryId);

            entity.Property(n => n.Action).IsRequired().HasMaxLength(500);
            entity.Property(n => n.Reason).HasMaxLength(1000);
            entity.Property(n => n.Priority).HasMaxLength(50);

            entity.HasOne(n => n.AISummary)
                  .WithMany(s => s.NextBestActions)
                  .HasForeignKey(n => n.AISummaryId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Notification>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.HasIndex(n => n.UserId);
            entity.HasIndex(n => n.IsRead);
            entity.HasIndex(n => n.CreatedAt);

            entity.Property(n => n.Title).IsRequired().HasMaxLength(200);
            entity.Property(n => n.Message).HasMaxLength(1000);
            entity.Property(n => n.Type).HasMaxLength(50);
            entity.Property(n => n.ReferenceType).HasMaxLength(50);

            entity.HasOne(n => n.User)
                  .WithMany()
                  .HasForeignKey(n => n.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
