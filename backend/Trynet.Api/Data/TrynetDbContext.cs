using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Trynet.Api.Candidates;

namespace Trynet.Api.Data;

public class TrynetDbContext(DbContextOptions<TrynetDbContext> options) : DbContext(options)
{
    public DbSet<Assignment> Assignments => Set<Assignment>();

    public DbSet<VocabularyTermEntity> VocabularyTerms => Set<VocabularyTermEntity>();

    public DbSet<VocabularySynonymEntity> VocabularySynonyms => Set<VocabularySynonymEntity>();

    public DbSet<CandidateProfileEntity> CandidateProfiles => Set<CandidateProfileEntity>();

    public DbSet<SavedAssignmentEntity> SavedAssignments => Set<SavedAssignmentEntity>();

    public DbSet<SavedSearchEntity> SavedSearches => Set<SavedSearchEntity>();

    public DbSet<AiAnalysisEntity> AiAnalyses => Set<AiAnalysisEntity>();

    public DbSet<AiAnalysisCandidateEntity> AiAnalysisCandidates => Set<AiAnalysisCandidateEntity>();

    public DbSet<AiCandidateRatingEntity> AiCandidateRatings => Set<AiCandidateRatingEntity>();

    public DbSet<AiAnalysisCommentEntity> AiAnalysisComments => Set<AiAnalysisCommentEntity>();

    public DbSet<MailMessageEntity> MailMessages => Set<MailMessageEntity>();

    public DbSet<AssignmentMailRefEntity> AssignmentMailRefs => Set<AssignmentMailRefEntity>();

    public DbSet<UserDisplayNameEntity> UserDisplayNames => Set<UserDisplayNameEntity>();

    public DbSet<NoticeEntity> Notices => Set<NoticeEntity>();
    public DbSet<NoticeReadEntity> NoticeReads => Set<NoticeReadEntity>();

    public DbSet<TrynetFeedbackEntity> TrynetFeedback => Set<TrynetFeedbackEntity>();

    public DbSet<JobRunEntity> JobRuns => Set<JobRunEntity>();

    public DbSet<TrynetEventEntity> TrynetEvents => Set<TrynetEventEntity>();

    public DbSet<RoleEntity> Roles => Set<RoleEntity>();

    public DbSet<RoleSynonymEntity> RoleSynonyms => Set<RoleSynonymEntity>();

    public DbSet<LocationEntity> Locations => Set<LocationEntity>();

    public DbSet<LocationSynonymEntity> LocationSynonyms => Set<LocationSynonymEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {

        modelBuilder.HasSequence<long>(PostgresConsultantIdAllocator.SequenceName)
            .StartsAt(CandidateProfileEntity.FirstConsultantNumber)
            .HasMin(CandidateProfileEntity.FirstConsultantNumber);
        modelBuilder.Entity<CandidateProfileEntity>(entity =>
        {
            entity.HasIndex(p => p.ConsultantId).IsUnique();
            entity.Property(p => p.ConsultantId).HasMaxLength(34)
                .Metadata.SetAfterSaveBehavior(Microsoft.EntityFrameworkCore.Metadata.PropertySaveBehavior.Throw);
            entity.Property(p => p.Name).HasMaxLength(200);
            entity.Property(p => p.HomeLocation).HasMaxLength(CandidateProfileEntity.HomeLocationMaxLength);
            entity.Property(p => p.UpdatedBy).HasMaxLength(200);
            entity.Property(p => p.Version).IsConcurrencyToken();

            entity.Property(p => p.OwnerUserId).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.HasIndex(p => p.OwnerUserId).IsUnique();
            entity.HasMany(p => p.Skills).WithOne().HasForeignKey(s => s.CandidateId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.Navigation(p => p.Skills).UsePropertyAccessMode(PropertyAccessMode.Field);

            entity.Property(p => p.WorkExperiences).HasColumnType("jsonb").HasConversion(JsonList<WorkExperienceEntry>(), ListComparer<WorkExperienceEntry>());
            entity.Property(p => p.Educations).HasColumnType("jsonb").HasConversion(JsonList<string>(), ListComparer<string>());
            entity.Property(p => p.Certificates).HasColumnType("jsonb").HasConversion(JsonList<string>(), ListComparer<string>());
        });
        modelBuilder.Entity<CandidateSkillEntity>(entity =>
        {
            entity.ToTable("candidate_skills");
            entity.HasKey(s => new { s.CandidateId, s.TermId });
            entity.HasOne(s => s.Term).WithMany().HasForeignKey(s => s.TermId)
                .OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SavedSearchEntity>(entity =>
        {
            entity.ToTable("saved_searches");
            entity.Property(s => s.UserId).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.Property(s => s.Name).HasMaxLength(SavedSearchEntity.NameMaxLength);
            entity.Property(s => s.Query).HasMaxLength(SavedSearchEntity.QueryMaxLength);
            entity.HasIndex(s => s.UserId);
        });
        modelBuilder.Entity<SavedAssignmentEntity>(entity =>
        {
            entity.ToTable("saved_assignments");
            entity.HasKey(s => new { s.UserId, s.AssignmentId });
            entity.Property(s => s.UserId).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.HasOne<Assignment>().WithMany().HasForeignKey(s => s.AssignmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AiAnalysisEntity>(entity =>
        {
            entity.ToTable("ai_analyses");
            entity.Property(a => a.RequestedBy).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.Property(a => a.ListingBasis).HasConversion<string>();
            entity.Property(a => a.InputFingerprint).HasMaxLength(64);

            entity.Property(a => a.SubjectConsultantId).HasMaxLength(34);
            entity.HasIndex(a => new { a.SubjectConsultantId, a.AssignmentId });

            entity.HasOne<Assignment>().WithMany().HasForeignKey(a => a.AssignmentId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(a => a.Candidates).WithOne().HasForeignKey(c => c.AnalysisId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AiAnalysisCandidateEntity>(entity =>
        {
            entity.ToTable("ai_analysis_candidates");
            entity.HasKey(c => new { c.AnalysisId, c.ConsultantId });

            entity.Property(c => c.ConsultantId).HasMaxLength(34);
            entity.Property(c => c.Recommendation).HasConversion<string>();
            entity.HasIndex(c => c.ConsultantId);
        });
        modelBuilder.Entity<AiCandidateRatingEntity>(entity =>
        {
            entity.ToTable("ai_candidate_ratings");
            entity.HasKey(r => new { r.AnalysisId, r.ConsultantId, r.UserId });
            entity.Property(r => r.ConsultantId).HasMaxLength(34);
            entity.Property(r => r.UserId).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.Property(r => r.Rating).HasConversion<string>();

            entity.HasOne<AiAnalysisCandidateEntity>().WithMany()
                .HasForeignKey(r => new { r.AnalysisId, r.ConsultantId })
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<AiAnalysisCommentEntity>(entity =>
        {
            entity.ToTable("ai_analysis_comments");
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => c.AnalysisId);
            entity.Property(c => c.UserId).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.Property(c => c.Text).HasMaxLength(AiAnalysisCommentEntity.TextMaxLength);
            entity.HasOne<AiAnalysisEntity>().WithMany().HasForeignKey(c => c.AnalysisId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<MailMessageEntity>(entity =>
        {

            entity.ToTable("mail_messages", table =>
            {
                table.HasCheckConstraint("ck_mail_messages_subject_only_when_not_interpreted",
                    "subject IS NULL OR status IN ('NotInterpreted', 'PartiallyInterpreted')");
                table.HasCheckConstraint("ck_mail_messages_assignment_count", "assignment_count >= 0");
            });
            entity.Property(m => m.MessageIdHash).HasMaxLength(64);
            entity.HasIndex(m => m.MessageIdHash).IsUnique();
            entity.Property(m => m.SourceMessageId).HasMaxLength(MailMessageEntity.SourceMessageIdMaxLength);
            entity.Property(m => m.SenderDomain).HasMaxLength(MailMessageEntity.SenderDomainMaxLength);
            entity.Property(m => m.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(m => m.Parser).HasMaxLength(MailMessageEntity.ParserMaxLength);
            entity.Property(m => m.Subject).HasMaxLength(MailMessageEntity.SubjectMaxLength);

            entity.HasIndex(m => m.ReceivedAt);
        });
        modelBuilder.Entity<UserDisplayNameEntity>(entity =>
        {
            entity.ToTable("user_display_names");
            entity.HasKey(u => u.UserId);
            entity.Property(u => u.UserId).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.Property(u => u.DisplayName).HasMaxLength(UserDisplayNameEntity.DisplayNameMaxLength);
            entity.HasIndex(u => u.AccountKey).IsUnique();
        });
        modelBuilder.Entity<NoticeEntity>(entity =>
        {
            entity.ToTable("notices");
            entity.Property(n => n.Kind).HasMaxLength(20);
            entity.Property(n => n.Audience).HasMaxLength(20);
            entity.Property(n => n.Version).HasMaxLength(NoticeEntity.VersionMaxLength);
            entity.Property(n => n.Text).HasMaxLength(NoticeEntity.TextMaxLength);
            entity.Property(n => n.CreatedBy).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);

            entity.HasIndex(n => n.Version).IsUnique();
            entity.HasIndex(n => n.PublishAt);
            entity.HasIndex(n => n.EventId);
        });
        modelBuilder.Entity<TrynetFeedbackEntity>(entity =>
        {
            entity.ToTable("trynet_feedback");
            entity.HasKey(f => f.Id);
            entity.Property(f => f.Text).HasMaxLength(TrynetFeedbackEntity.TextMaxLength);
            entity.Property(f => f.UserId).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.HasIndex(f => f.CreatedAt);
        });
        modelBuilder.Entity<NoticeReadEntity>(entity =>
        {
            entity.ToTable("notice_reads");
            entity.HasKey(r => r.UserId);
            entity.Property(r => r.UserId).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
        });
        modelBuilder.Entity<AssignmentMailRefEntity>(entity =>
        {
            entity.ToTable("assignment_mail_refs");
            entity.HasKey(r => new { r.AssignmentId, r.MailMessageId });
            entity.HasOne<Assignment>().WithMany().HasForeignKey(r => r.AssignmentId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<MailMessageEntity>().WithMany().HasForeignKey(r => r.MailMessageId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Assignment>(entity =>
        {
            entity.Property(a => a.Source).HasConversion<string>();
            entity.Property(a => a.SourceRef).HasMaxLength(512);
            entity.Property(a => a.MailBroker).HasMaxLength(255);
            entity.Property(a => a.SourceRefKind).HasConversion<string>();

            entity.HasIndex(a => new { a.Source, a.SourceRef }).IsUnique();

            entity.Property(a => a.PriceStatus).HasMaxLength(20);
            entity.Property(a => a.PriceMin).HasPrecision(12, 2);
            entity.Property(a => a.PriceMax).HasPrecision(12, 2);
            entity.Property(a => a.PriceCurrency).HasMaxLength(10);
            entity.Property(a => a.PriceUnit).HasMaxLength(10);
            entity.Property(a => a.PriceKind).HasMaxLength(10);
            entity.Property(a => a.PriceQuote).HasMaxLength(Ai.Price.PriceExtractPrompt.QuoteMaxLength);
            entity.Property(a => a.PricePromptVersion).HasMaxLength(40);
            entity.Property(a => a.PriceTextHash).HasMaxLength(64);
        });

        modelBuilder.Entity<VocabularyTermEntity>(entity =>
        {

            entity.HasIndex(t => t.NormalizedName).IsUnique();

            entity.HasMany(t => t.Synonyms)
                .WithOne()
                .HasForeignKey(s => s.TermId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<VocabularySynonymEntity>(entity =>
        {

            entity.HasIndex(s => s.NormalizedName).IsUnique();
        });

        modelBuilder.Entity<TrynetEventEntity>(entity =>
        {
            entity.ToTable("trynet_events");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Code).HasMaxLength(TrynetEventEntity.CodeMaxLength);
            entity.Property(e => e.Source).HasMaxLength(TrynetEventEntity.ShortMaxLength);
            entity.Property(e => e.Reason).HasMaxLength(TrynetEventEntity.ShortMaxLength);
            entity.Property(e => e.ConsultantId).HasMaxLength(TrynetEventEntity.ShortMaxLength);
            entity.Property(e => e.AdUrl).HasMaxLength(TrynetEventEntity.UrlMaxLength);
            entity.Property(e => e.Host).HasMaxLength(TrynetEventEntity.ShortMaxLength);
            entity.Property(e => e.Route).HasMaxLength(TrynetEventEntity.ShortMaxLength);
            entity.Property(e => e.Function).HasMaxLength(TrynetEventEntity.ShortMaxLength);
            entity.Property(e => e.State).HasMaxLength(20);
            entity.Property(e => e.StateChangedBy).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.Property(e => e.DedupeKey).HasMaxLength(TrynetEventEntity.DedupeKeyMaxLength);

            entity.HasIndex(e => e.DedupeKey).IsUnique();
            entity.HasIndex(e => e.LastSeenAt);
        });

        modelBuilder.Entity<JobRunEntity>(entity =>
        {
            entity.ToTable("job_runs");

            entity.HasKey(r => new { r.JobName, r.RunDate });
            entity.Property(r => r.JobName).HasMaxLength(JobRunEntity.JobNameMaxLength);
        });

        modelBuilder.Entity<VocabularyImportEntity>(entity =>
        {
            entity.ToTable("vocabulary_imports");
            entity.HasKey(i => i.Id);
            entity.Property(i => i.UserId).HasMaxLength(SavedAssignmentEntity.UserIdMaxLength);
            entity.HasIndex(i => i.CreatedAt);
        });

        modelBuilder.Entity<RoleEntity>(entity =>
        {

            entity.HasIndex(r => r.NormalizedName).IsUnique();

            entity.HasMany(r => r.Synonyms)
                .WithOne()
                .HasForeignKey(s => s.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RoleSynonymEntity>(entity =>
        {

            entity.HasIndex(s => s.NormalizedName);
        });
        modelBuilder.Entity<LocationEntity>(entity =>
        {
            entity.ToTable("locations");
            entity.Property(l => l.Name).HasMaxLength(LocationEntity.NameMaxLength);
            entity.Property(l => l.Kind).HasMaxLength(20);
            entity.Property(l => l.Code).HasMaxLength(10);

            entity.HasIndex(l => l.NormalizedName);
            entity.HasOne<LocationEntity>().WithMany().HasForeignKey(l => l.CountyId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(l => l.Synonyms).WithOne().HasForeignKey(s => s.LocationId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<LocationSynonymEntity>(entity =>
        {
            entity.ToTable("location_synonyms");
            entity.Property(s => s.Name).HasMaxLength(LocationEntity.NameMaxLength);
            entity.HasIndex(s => s.NormalizedName).IsUnique();
        });
    }

    private static ValueConverter<IReadOnlyList<T>, string> JsonList<T>() => new(
        list => JsonSerializer.Serialize(list, (JsonSerializerOptions?)null),
        json => JsonSerializer.Deserialize<List<T>>(json, (JsonSerializerOptions?)null) ?? new List<T>());

    private static ValueComparer<IReadOnlyList<T>> ListComparer<T>() => new(
        (a, b) => a!.SequenceEqual(b!),
        list => list.Aggregate(0, (hash, item) => HashCode.Combine(hash, item)),
        list => list.ToList());
}
