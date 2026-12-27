using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Reflection.Emit;

namespace Infrastructure.Data;

public class CorrespondenceDbContext : DbContext
{
    public CorrespondenceDbContext(DbContextOptions<CorrespondenceDbContext> options)
        : base(options)
    {
    }
    public DbSet<DocumentTemplate> DocumentTemplates => Set<DocumentTemplate>();

    public DbSet<RetentionPolicy> RetentionPolicies => Set<RetentionPolicy>();
    public DbSet<ChatMessage> ChatMessages { get; set; }
    public DbSet<UserFunctionPermission> UserFunctionPermissions { get; set; }
    public DbSet<CorrespondenceTask> CorrespondenceTasks => Set<CorrespondenceTask>();
    public DbSet<Meeting> Meetings => Set<Meeting>();
    public DbSet<MeetingAttendee> MeetingAttendees => Set<MeetingAttendee>();
    public DbSet<Domain.Entities.Correspondence> Correspondences => Set<Domain.Entities.Correspondence>();
    public DbSet<CorrespondenceAction> CorrespondenceActions => Set<CorrespondenceAction>();
    public DbSet<CorrespondenceAttachment> CorrespondenceAttachments => Set<CorrespondenceAttachment>();
    public DbSet<CorrespondenceRecipient> CorrespondenceRecipients => Set<CorrespondenceRecipient>();
    public DbSet<CorrespondenceRelation> CorrespondenceRelations => Set<CorrespondenceRelation>();
    public DbSet<ExternalOrganization> ExternalOrganizations => Set<ExternalOrganization>();
    public DbSet<DelegationRule> DelegationRules => Set<DelegationRule>();
    public DbSet<CorrespondenceAuditLog> CorrespondenceAuditLogs => Set<CorrespondenceAuditLog>();
    public DbSet<CorrespondenceSequence> CorrespondenceSequences => Set<CorrespondenceSequence>();
    public DbSet<CorrespondenceAiInsight> CorrespondenceAiInsights => Set<CorrespondenceAiInsight>();
    public DbSet<AiSnippet> AiSnippets => Set<AiSnippet>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
       
        modelBuilder.Entity<UserFunctionPermission>(entity =>
        {
            entity.HasIndex(e => new { e.EmpCode, e.FunctionKey }).IsUnique();
        });
        modelBuilder.Entity<Domain.Entities.Correspondence>(entity =>
        {
            entity.ToTable("Correspondences");
            entity.HasKey(x => x.Id);

            entity.HasIndex(x => x.ReferenceNumber).IsUnique();
            entity.HasIndex(x => new { x.Direction, x.Status, x.CreatedAt });
            entity.HasIndex(x => new { x.CurrentDepartmentId, x.CurrentAssignedEmpCode });

            entity.Property(x => x.ReferenceNumber).HasMaxLength(50).IsRequired();
            entity.Property(x => x.ExternalReferenceNumber).HasMaxLength(100);
            entity.Property(x => x.Language).HasMaxLength(10).HasDefaultValue("ar");
            entity.Property(x => x.SubjectAr).HasMaxLength(500).IsRequired();
            entity.Property(x => x.SubjectEn).HasMaxLength(500);
            entity.Property(x => x.SubjectFr).HasMaxLength(500);
            entity.Property(x => x.HandlingCaveats).HasMaxLength(250);
            entity.Property(x => x.DispatchMethod).HasMaxLength(100);
            entity.Property(x => x.VerificationQrToken).HasMaxLength(100);

            entity.HasOne(x => x.ExternalOrganization)
                  .WithMany()
                  .HasForeignKey(x => x.ExternalOrganizationId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Correspondence>()
    .HasOne(c => c.ParentCorrespondence)
    .WithMany()
    .HasForeignKey(c => c.ParentCorrespondenceId)
    .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CorrespondenceAction>(entity =>
        {
            entity.ToTable("CorrespondenceActions");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.ToEmpCode, x.IsCompleted });
            entity.HasIndex(x => new { x.ToDepartmentId, x.IsCompleted });

            entity.HasOne(x => x.Correspondence)
                  .WithMany(x => x.Actions)
                  .HasForeignKey(x => x.CorrespondenceId)
                  .OnDelete(DeleteBehavior.Cascade);
        });



        modelBuilder.Entity<Correspondence>(entity =>
        {
            entity.HasOne(c => c.ParentCorrespondence)
                  .WithMany()
                  .HasForeignKey(c => c.ParentCorrespondenceId)
                  .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<CorrespondenceAttachment>(entity =>
        {
            entity.ToTable("CorrespondenceAttachments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OriginalFileName).HasMaxLength(260).IsRequired();
            entity.Property(x => x.StoragePath).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Sha256Hash).HasMaxLength(64).IsRequired();

            entity.HasOne(x => x.Correspondence)
                  .WithMany(x => x.Attachments)
                  .HasForeignKey(x => x.CorrespondenceId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CorrespondenceRecipient>(entity =>
        {
            entity.ToTable("CorrespondenceRecipients");
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.Correspondence)
                  .WithMany(x => x.Recipients)
                  .HasForeignKey(x => x.CorrespondenceId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.ExternalOrganization)
                  .WithMany()
                  .HasForeignKey(x => x.ExternalOrganizationId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CorrespondenceRelation>(entity =>
        {
            entity.ToTable("CorrespondenceRelations");
            entity.HasKey(x => x.Id);

            entity.HasOne(x => x.ParentCorrespondence)
                  .WithMany(x => x.ChildRelations)
                  .HasForeignKey(x => x.ParentCorrespondenceId)
                  .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(x => x.ChildCorrespondence)
                  .WithMany(x => x.ParentRelations)
                  .HasForeignKey(x => x.ChildCorrespondenceId)
                  .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ExternalOrganization>(entity =>
        {
            entity.ToTable("ExternalOrganizations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.NameAr).HasMaxLength(300).IsRequired();
            entity.Property(x => x.NameEn).HasMaxLength(300);
            entity.Property(x => x.NameFr).HasMaxLength(300);
            entity.Property(x => x.CountryCode).HasMaxLength(10);
            entity.Property(x => x.OfficialEmail).HasMaxLength(200);
        });

        modelBuilder.Entity<DelegationRule>(entity =>
        {
            entity.ToTable("DelegationRules");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.DelegateEmpCode, x.IsActive });
        });

        modelBuilder.Entity<CorrespondenceAuditLog>(entity =>
        {
            entity.ToTable("CorrespondenceAuditLogs");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.CorrespondenceId, x.Timestamp });
            entity.Property(x => x.Action).HasMaxLength(100).IsRequired();
            entity.Property(x => x.IpAddress).HasMaxLength(64);
        });

        modelBuilder.Entity<CorrespondenceSequence>(entity =>
        {
            entity.ToTable("CorrespondenceSequences");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.Year, x.Prefix }).IsUnique();
            entity.Property(x => x.Prefix).HasMaxLength(20).IsRequired();
            entity.Property(x => x.RowVersion).IsRowVersion();
        });
    }
}