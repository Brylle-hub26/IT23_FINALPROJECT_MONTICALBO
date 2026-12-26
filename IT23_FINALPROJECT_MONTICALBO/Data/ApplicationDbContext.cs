using IT23_FINALPROJECT_MONTICALBO.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace IT23_FINALPROJECT_MONTICALBO.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole, string>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Alert> Alerts => Set<Alert>();
        public DbSet<Case> Cases => Set<Case>();
        public DbSet<IncidentPhase> IncidentPhases => Set<IncidentPhase>();
        public DbSet<CaseAssignment> CaseAssignments => Set<CaseAssignment>();
        public DbSet<EvidenceFile> EvidenceFiles => Set<EvidenceFile>();
        public DbSet<InvestigationNote> InvestigationNotes => Set<InvestigationNote>();
        public DbSet<ResponseHistory> ResponseHistories => Set<ResponseHistory>();
        public DbSet<SlaSetting> SlaSettings => Set<SlaSetting>();
        public DbSet<SlaTracking> SlaTrackings => Set<SlaTracking>();
        public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
        public DbSet<WazuhConfiguration> WazuhConfigurations => Set<WazuhConfiguration>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // Case Number unique index
            builder.Entity<Case>()
                .HasIndex(c => c.CaseNumber)
                .IsUnique();

            // Wazuh Alert Id unique when not null
            builder.Entity<Alert>()
                .HasIndex(a => a.WazuhAlertId)
                .IsUnique()
                .HasFilter("[WazuhAlertId] IS NOT NULL");

            // Alert -> Case relationship (Optional 1-to-1 or 1-to-many relationship)
            builder.Entity<Alert>()
                .HasOne(a => a.Case)
                .WithMany()
                .HasForeignKey(a => a.CaseId)
                .OnDelete(DeleteBehavior.SetNull);

            // Case -> RelatedAlert
            builder.Entity<Case>()
                .HasOne(c => c.RelatedAlert)
                .WithMany()
                .HasForeignKey(c => c.RelatedAlertId)
                .OnDelete(DeleteBehavior.Restrict);

            // User relationships - Restrict deletes
            builder.Entity<Case>()
                .HasOne(c => c.CreatedBy)
                .WithMany()
                .HasForeignKey(c => c.CreatedById)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Case>()
                .HasOne(c => c.AssignedAnalyst)
                .WithMany()
                .HasForeignKey(c => c.AssignedAnalystId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Case>()
                .HasOne(c => c.ClosureApprovedBy)
                .WithMany()
                .HasForeignKey(c => c.ClosureApprovedById)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Case>()
                .HasOne(c => c.ArchivedBy)
                .WithMany()
                .HasForeignKey(c => c.ArchivedById)
                .OnDelete(DeleteBehavior.Restrict);

            // IncidentPhase
            builder.Entity<IncidentPhase>()
                .HasOne(p => p.Case)
                .WithMany(c => c.Phases)
                .HasForeignKey(p => p.CaseId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<IncidentPhase>()
                .HasOne(p => p.AssignedUser)
                .WithMany()
                .HasForeignKey(p => p.AssignedUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // CaseAssignment
            builder.Entity<CaseAssignment>()
                .HasOne(a => a.Case)
                .WithMany(c => c.Assignments)
                .HasForeignKey(a => a.CaseId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<CaseAssignment>()
                .HasOne(a => a.AssignedToUser)
                .WithMany()
                .HasForeignKey(a => a.AssignedToUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<CaseAssignment>()
                .HasOne(a => a.AssignedByUser)
                .WithMany()
                .HasForeignKey(a => a.AssignedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // EvidenceFile
            builder.Entity<EvidenceFile>()
                .HasOne(e => e.Case)
                .WithMany(c => c.EvidenceFiles)
                .HasForeignKey(e => e.CaseId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<EvidenceFile>()
                .HasOne(e => e.UploadedBy)
                .WithMany()
                .HasForeignKey(e => e.UploadedById)
                .OnDelete(DeleteBehavior.Restrict);

            // InvestigationNote
            builder.Entity<InvestigationNote>()
                .HasOne(n => n.Case)
                .WithMany(c => c.Notes)
                .HasForeignKey(n => n.CaseId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<InvestigationNote>()
                .HasOne(n => n.Author)
                .WithMany()
                .HasForeignKey(n => n.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);

            // ResponseHistory
            builder.Entity<ResponseHistory>()
                .HasOne(r => r.Case)
                .WithMany(c => c.Histories)
                .HasForeignKey(r => r.CaseId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<ResponseHistory>()
                .HasOne(r => r.User)
                .WithMany()
                .HasForeignKey(r => r.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            // SlaTracking
            builder.Entity<SlaTracking>()
                .HasOne(s => s.Case)
                .WithMany(c => c.SlaTrackings)
                .HasForeignKey(s => s.CaseId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<SlaTracking>()
                .HasOne(s => s.SlaSetting)
                .WithMany()
                .HasForeignKey(s => s.SlaSettingId)
                .OnDelete(DeleteBehavior.Restrict);

            // SlaSetting
            builder.Entity<SlaSetting>()
                .HasOne(s => s.UpdatedBy)
                .WithMany()
                .HasForeignKey(s => s.UpdatedById)
                .OnDelete(DeleteBehavior.Restrict);

            // AuditLog
            builder.Entity<AuditLog>()
                .HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.SetNull);

            // Indexes for high performance querying
            builder.Entity<Case>().HasIndex(c => c.Status);
            builder.Entity<Case>().HasIndex(c => c.Severity);
            builder.Entity<Case>().HasIndex(c => c.DateCreated);
            builder.Entity<Alert>().HasIndex(a => a.Status);
            builder.Entity<Alert>().HasIndex(a => a.Severity);
            builder.Entity<Alert>().HasIndex(a => a.DetectionTimestamp);
            builder.Entity<AuditLog>().HasIndex(a => a.TimestampUtc);
            builder.Entity<ResponseHistory>().HasIndex(r => r.TimestampUtc);
        }
    }
}
