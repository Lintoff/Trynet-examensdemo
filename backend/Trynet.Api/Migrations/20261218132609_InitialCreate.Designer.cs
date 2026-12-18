
using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using Trynet.Api.Data;

#nullable disable

namespace Trynet.Api.Migrations
{
    [DbContext(typeof(TrynetDbContext))]
    [Migration("20261218132609_InitialCreate")]
    partial class InitialCreate
    {
        protected override void BuildTargetModel(ModelBuilder modelBuilder)
        {
#pragma warning disable 612, 618
            modelBuilder
                .HasAnnotation("ProductVersion", "10.0.4")
                .HasAnnotation("Relational:MaxIdentifierLength", 63);

            NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

            modelBuilder.HasSequence("candidate_consultant_number_seq")
                .StartsAt(10L)
                .HasMin(10L);

            modelBuilder.Entity("Trynet.Api.Data.AiAnalysisCandidateEntity", b =>
                {
                    b.Property<Guid>("AnalysisId")
                        .HasColumnType("uuid")
                        .HasColumnName("analysis_id");

                    b.Property<string>("ConsultantId")
                        .HasMaxLength(34)
                        .HasColumnType("character varying(34)")
                        .HasColumnName("consultant_id");

                    b.PrimitiveCollection<List<string>>("Gaps")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("gaps");

                    b.Property<int>("KeywordScore")
                        .HasColumnType("integer")
                        .HasColumnName("keyword_score");

                    b.Property<int>("Position")
                        .HasColumnType("integer")
                        .HasColumnName("position");

                    b.Property<string>("Rationale")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("rationale");

                    b.Property<string>("Recommendation")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("recommendation");

                    b.PrimitiveCollection<List<string>>("SupportingSkills")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("supporting_skills");

                    b.HasKey("AnalysisId", "ConsultantId")
                        .HasName("pk_ai_analysis_candidates");

                    b.HasIndex("ConsultantId")
                        .HasDatabaseName("ix_ai_analysis_candidates_consultant_id");

                    b.ToTable("ai_analysis_candidates", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.AiAnalysisCommentEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("AnalysisId")
                        .HasColumnType("uuid")
                        .HasColumnName("analysis_id");

                    b.Property<string>("Text")
                        .IsRequired()
                        .HasMaxLength(4000)
                        .HasColumnType("character varying(4000)")
                        .HasColumnName("text");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at");

                    b.Property<string>("UserId")
                        .IsRequired()
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_ai_analysis_comments");

                    b.HasIndex("AnalysisId")
                        .HasDatabaseName("ix_ai_analysis_comments_analysis_id");

                    b.ToTable("ai_analysis_comments", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.AiAnalysisEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<bool>("AbstainAll")
                        .HasColumnType("boolean")
                        .HasColumnName("abstain_all");

                    b.Property<string>("AbstainReason")
                        .HasColumnType("text")
                        .HasColumnName("abstain_reason");

                    b.Property<int>("AnalyzedCandidateCount")
                        .HasColumnType("integer")
                        .HasColumnName("analyzed_candidate_count");

                    b.Property<Guid>("AssignmentId")
                        .HasColumnType("uuid")
                        .HasColumnName("assignment_id");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<bool>("IncludesSubcontractors")
                        .HasColumnType("boolean")
                        .HasColumnName("includes_subcontractors");

                    b.Property<string>("InputFingerprint")
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("input_fingerprint");

                    b.Property<bool>("IsFake")
                        .HasColumnType("boolean")
                        .HasColumnName("is_fake");

                    b.Property<string>("ListingBasis")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("listing_basis");

                    b.PrimitiveCollection<List<string>>("ListingGaps")
                        .IsRequired()
                        .HasColumnType("text[]")
                        .HasColumnName("listing_gaps");

                    b.Property<string>("ModelId")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("model_id");

                    b.Property<string>("PromptVersion")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("prompt_version");

                    b.Property<int>("RankedCandidateCount")
                        .HasColumnType("integer")
                        .HasColumnName("ranked_candidate_count");

                    b.Property<string>("RequestedBy")
                        .IsRequired()
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("requested_by");

                    b.Property<string>("SubjectConsultantId")
                        .HasMaxLength(34)
                        .HasColumnType("character varying(34)")
                        .HasColumnName("subject_consultant_id");

                    b.HasKey("Id")
                        .HasName("pk_ai_analyses");

                    b.HasIndex("AssignmentId")
                        .HasDatabaseName("ix_ai_analyses_assignment_id");

                    b.HasIndex("SubjectConsultantId", "AssignmentId")
                        .HasDatabaseName("ix_ai_analyses_subject_consultant_id_assignment_id");

                    b.ToTable("ai_analyses", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.AiCandidateRatingEntity", b =>
                {
                    b.Property<Guid>("AnalysisId")
                        .HasColumnType("uuid")
                        .HasColumnName("analysis_id");

                    b.Property<string>("ConsultantId")
                        .HasMaxLength(34)
                        .HasColumnType("character varying(34)")
                        .HasColumnName("consultant_id");

                    b.Property<string>("UserId")
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("user_id");

                    b.Property<DateTimeOffset>("RatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("rated_at");

                    b.Property<string>("Rating")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("rating");

                    b.HasKey("AnalysisId", "ConsultantId", "UserId")
                        .HasName("pk_ai_candidate_ratings");

                    b.ToTable("ai_candidate_ratings", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.Assignment", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Company")
                        .HasColumnType("text")
                        .HasColumnName("company");

                    b.Property<string>("CompanyNormalized")
                        .HasColumnType("text")
                        .HasColumnName("company_normalized");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<string>("Description")
                        .HasColumnType("text")
                        .HasColumnName("description");

                    b.Property<DateTimeOffset>("FirstSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("first_seen_at");

                    b.Property<DateTimeOffset>("LastSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_seen_at");

                    b.Property<string>("Location")
                        .HasColumnType("text")
                        .HasColumnName("location");

                    b.Property<string>("MailBroker")
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("mail_broker");

                    b.Property<string>("PriceCurrency")
                        .HasMaxLength(10)
                        .HasColumnType("character varying(10)")
                        .HasColumnName("price_currency");

                    b.Property<string>("PriceKind")
                        .HasMaxLength(10)
                        .HasColumnType("character varying(10)")
                        .HasColumnName("price_kind");

                    b.Property<decimal?>("PriceMax")
                        .HasPrecision(12, 2)
                        .HasColumnType("numeric(12,2)")
                        .HasColumnName("price_max");

                    b.Property<decimal?>("PriceMin")
                        .HasPrecision(12, 2)
                        .HasColumnType("numeric(12,2)")
                        .HasColumnName("price_min");

                    b.Property<string>("PricePromptVersion")
                        .HasMaxLength(40)
                        .HasColumnType("character varying(40)")
                        .HasColumnName("price_prompt_version");

                    b.Property<string>("PriceQuote")
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("price_quote");

                    b.Property<DateTimeOffset?>("PriceReadAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("price_read_at");

                    b.Property<string>("PriceStatus")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("price_status");

                    b.Property<string>("PriceTextHash")
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("price_text_hash");

                    b.Property<string>("PriceUnit")
                        .HasMaxLength(10)
                        .HasColumnType("character varying(10)")
                        .HasColumnName("price_unit");

                    b.Property<DateTimeOffset?>("PublishedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("published_at");

                    b.Property<string>("Source")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("source");

                    b.Property<string>("SourceRef")
                        .IsRequired()
                        .HasMaxLength(512)
                        .HasColumnType("character varying(512)")
                        .HasColumnName("source_ref");

                    b.Property<string>("SourceRefKind")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("source_ref_kind");

                    b.Property<string>("Title")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("title");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at");

                    b.Property<string>("Url")
                        .HasColumnType("text")
                        .HasColumnName("url");

                    b.HasKey("Id")
                        .HasName("pk_assignments");

                    b.HasIndex("Source", "SourceRef")
                        .IsUnique()
                        .HasDatabaseName("ix_assignments_source_source_ref");

                    b.ToTable("assignments", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.AssignmentMailRefEntity", b =>
                {
                    b.Property<Guid>("AssignmentId")
                        .HasColumnType("uuid")
                        .HasColumnName("assignment_id");

                    b.Property<Guid>("MailMessageId")
                        .HasColumnType("uuid")
                        .HasColumnName("mail_message_id");

                    b.HasKey("AssignmentId", "MailMessageId")
                        .HasName("pk_assignment_mail_refs");

                    b.HasIndex("MailMessageId")
                        .HasDatabaseName("ix_assignment_mail_refs_mail_message_id");

                    b.ToTable("assignment_mail_refs", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.CandidateProfileEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Certificates")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("certificates");

                    b.Property<string>("ConsultantId")
                        .IsRequired()
                        .HasMaxLength(34)
                        .HasColumnType("character varying(34)")
                        .HasColumnName("consultant_id");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<string>("Description")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("description");

                    b.Property<string>("Educations")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("educations");

                    b.Property<string>("HomeLocation")
                        .IsRequired()
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("home_location");

                    b.Property<bool>("IsActive")
                        .HasColumnType("boolean")
                        .HasColumnName("is_active");

                    b.Property<bool>("IsSubcontractor")
                        .HasColumnType("boolean")
                        .HasColumnName("is_subcontractor");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("name");

                    b.Property<string>("OwnerUserId")
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("owner_user_id");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at");

                    b.Property<string>("UpdatedBy")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("updated_by");

                    b.Property<Guid>("Version")
                        .IsConcurrencyToken()
                        .HasColumnType("uuid")
                        .HasColumnName("version");

                    b.Property<string>("WorkExperiences")
                        .IsRequired()
                        .HasColumnType("jsonb")
                        .HasColumnName("work_experiences");

                    b.HasKey("Id")
                        .HasName("pk_candidate_profiles");

                    b.HasIndex("ConsultantId")
                        .IsUnique()
                        .HasDatabaseName("ix_candidate_profiles_consultant_id");

                    b.HasIndex("OwnerUserId")
                        .IsUnique()
                        .HasDatabaseName("ix_candidate_profiles_owner_user_id");

                    b.ToTable("candidate_profiles", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.CandidateSkillEntity", b =>
                {
                    b.Property<Guid>("CandidateId")
                        .HasColumnType("uuid")
                        .HasColumnName("candidate_id");

                    b.Property<Guid>("TermId")
                        .HasColumnType("uuid")
                        .HasColumnName("term_id");

                    b.HasKey("CandidateId", "TermId")
                        .HasName("pk_candidate_skills");

                    b.HasIndex("TermId")
                        .HasDatabaseName("ix_candidate_skills_term_id");

                    b.ToTable("candidate_skills", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.JobRunEntity", b =>
                {
                    b.Property<string>("JobName")
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("job_name");

                    b.Property<DateOnly>("RunDate")
                        .HasColumnType("date")
                        .HasColumnName("run_date");

                    b.Property<int>("ExistingAnalysisCount")
                        .HasColumnType("integer")
                        .HasColumnName("existing_analysis_count");

                    b.Property<int>("FailureCount")
                        .HasColumnType("integer")
                        .HasColumnName("failure_count");

                    b.Property<DateTimeOffset?>("FinishedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("finished_at");

                    b.Property<long>("InputTokens")
                        .HasColumnType("bigint")
                        .HasColumnName("input_tokens");

                    b.Property<int>("NewAnalysisCount")
                        .HasColumnType("integer")
                        .HasColumnName("new_analysis_count");

                    b.Property<long>("OutputTokens")
                        .HasColumnType("bigint")
                        .HasColumnName("output_tokens");

                    b.Property<int>("ProfileCount")
                        .HasColumnType("integer")
                        .HasColumnName("profile_count");

                    b.Property<DateTimeOffset>("StartedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("started_at");

                    b.HasKey("JobName", "RunDate")
                        .HasName("pk_job_runs");

                    b.ToTable("job_runs", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.LocationEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<bool>("CaseSensitive")
                        .HasColumnType("boolean")
                        .HasColumnName("case_sensitive");

                    b.Property<string>("Code")
                        .HasMaxLength(10)
                        .HasColumnType("character varying(10)")
                        .HasColumnName("code");

                    b.Property<Guid?>("CountyId")
                        .HasColumnType("uuid")
                        .HasColumnName("county_id");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("kind");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("name");

                    b.Property<string>("NormalizedName")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("normalized_name");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at");

                    b.Property<string>("UpdatedBy")
                        .HasColumnType("text")
                        .HasColumnName("updated_by");

                    b.HasKey("Id")
                        .HasName("pk_locations");

                    b.HasIndex("CountyId")
                        .HasDatabaseName("ix_locations_county_id");

                    b.HasIndex("NormalizedName")
                        .HasDatabaseName("ix_locations_normalized_name");

                    b.ToTable("locations", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.LocationSynonymEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid>("LocationId")
                        .HasColumnType("uuid")
                        .HasColumnName("location_id");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("name");

                    b.Property<string>("NormalizedName")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("normalized_name");

                    b.HasKey("Id")
                        .HasName("pk_location_synonyms");

                    b.HasIndex("LocationId")
                        .HasDatabaseName("ix_location_synonyms_location_id");

                    b.HasIndex("NormalizedName")
                        .IsUnique()
                        .HasDatabaseName("ix_location_synonyms_normalized_name");

                    b.ToTable("location_synonyms", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.MailMessageEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<int>("AssignmentCount")
                        .HasColumnType("integer")
                        .HasColumnName("assignment_count");

                    b.Property<DateTimeOffset>("ImportedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("imported_at");

                    b.Property<string>("MessageIdHash")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("message_id_hash");

                    b.Property<string>("Parser")
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("parser");

                    b.Property<DateTimeOffset>("ReceivedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("received_at");

                    b.Property<string>("SenderDomain")
                        .HasMaxLength(255)
                        .HasColumnType("character varying(255)")
                        .HasColumnName("sender_domain");

                    b.Property<string>("SourceMessageId")
                        .IsRequired()
                        .HasMaxLength(512)
                        .HasColumnType("character varying(512)")
                        .HasColumnName("source_message_id");

                    b.Property<string>("Status")
                        .IsRequired()
                        .HasMaxLength(32)
                        .HasColumnType("character varying(32)")
                        .HasColumnName("status");

                    b.Property<string>("Subject")
                        .HasMaxLength(300)
                        .HasColumnType("character varying(300)")
                        .HasColumnName("subject");

                    b.HasKey("Id")
                        .HasName("pk_mail_messages");

                    b.HasIndex("MessageIdHash")
                        .IsUnique()
                        .HasDatabaseName("ix_mail_messages_message_id_hash");

                    b.HasIndex("ReceivedAt")
                        .HasDatabaseName("ix_mail_messages_received_at");

                    b.ToTable("mail_messages", null, t =>
                        {
                            t.HasCheckConstraint("ck_mail_messages_assignment_count", "assignment_count >= 0");

                            t.HasCheckConstraint("ck_mail_messages_subject_only_when_not_interpreted", "subject IS NULL OR status IN ('NotInterpreted', 'PartiallyInterpreted')");
                        });
                });

            modelBuilder.Entity("Trynet.Api.Data.NoticeEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<Guid?>("AnalysisId")
                        .HasColumnType("uuid")
                        .HasColumnName("analysis_id");

                    b.Property<int?>("AssignmentCount")
                        .HasColumnType("integer")
                        .HasColumnName("assignment_count");

                    b.Property<string>("Audience")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("audience");

                    b.Property<Guid?>("CandidateProfileId")
                        .HasColumnType("uuid")
                        .HasColumnName("candidate_profile_id");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<string>("CreatedBy")
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("created_by");

                    b.Property<Guid?>("EventId")
                        .HasColumnType("uuid")
                        .HasColumnName("event_id");

                    b.Property<string>("Kind")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("kind");

                    b.Property<bool>("ProfileCreated")
                        .HasColumnType("boolean")
                        .HasColumnName("profile_created");

                    b.Property<DateTimeOffset>("PublishAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("publish_at");

                    b.Property<string>("Text")
                        .HasMaxLength(500)
                        .HasColumnType("character varying(500)")
                        .HasColumnName("text");

                    b.Property<string>("Version")
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("version");

                    b.Property<DateOnly?>("VersionDate")
                        .HasColumnType("date")
                        .HasColumnName("version_date");

                    b.HasKey("Id")
                        .HasName("pk_notices");

                    b.HasIndex("EventId")
                        .HasDatabaseName("ix_notices_event_id");

                    b.HasIndex("PublishAt")
                        .HasDatabaseName("ix_notices_publish_at");

                    b.HasIndex("Version")
                        .IsUnique()
                        .HasDatabaseName("ix_notices_version");

                    b.ToTable("notices", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.NoticeReadEntity", b =>
                {
                    b.Property<string>("UserId")
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("user_id");

                    b.Property<DateTimeOffset>("LastOpenedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_opened_at");

                    b.HasKey("UserId")
                        .HasName("pk_notice_reads");

                    b.ToTable("notice_reads", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.RoleEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Area")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("area");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<string>("NormalizedName")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("normalized_name");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at");

                    b.Property<string>("UpdatedBy")
                        .HasColumnType("text")
                        .HasColumnName("updated_by");

                    b.HasKey("Id")
                        .HasName("pk_roles");

                    b.HasIndex("NormalizedName")
                        .IsUnique()
                        .HasDatabaseName("ix_roles_normalized_name");

                    b.ToTable("roles", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.RoleSynonymEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<string>("NormalizedName")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("normalized_name");

                    b.Property<Guid>("RoleId")
                        .HasColumnType("uuid")
                        .HasColumnName("role_id");

                    b.HasKey("Id")
                        .HasName("pk_role_synonyms");

                    b.HasIndex("NormalizedName")
                        .HasDatabaseName("ix_role_synonyms_normalized_name");

                    b.HasIndex("RoleId")
                        .HasDatabaseName("ix_role_synonyms_role_id");

                    b.ToTable("role_synonyms", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.SavedAssignmentEntity", b =>
                {
                    b.Property<string>("UserId")
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("user_id");

                    b.Property<Guid>("AssignmentId")
                        .HasColumnType("uuid")
                        .HasColumnName("assignment_id");

                    b.Property<DateTimeOffset>("SavedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("saved_at");

                    b.HasKey("UserId", "AssignmentId")
                        .HasName("pk_saved_assignments");

                    b.HasIndex("AssignmentId")
                        .HasDatabaseName("ix_saved_assignments_assignment_id");

                    b.ToTable("saved_assignments", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.SavedSearchEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<string>("Name")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("name");

                    b.Property<string>("Query")
                        .IsRequired()
                        .HasMaxLength(8000)
                        .HasColumnType("character varying(8000)")
                        .HasColumnName("query");

                    b.Property<string>("UserId")
                        .IsRequired()
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_saved_searches");

                    b.HasIndex("UserId")
                        .HasDatabaseName("ix_saved_searches_user_id");

                    b.ToTable("saved_searches", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.TrynetEventEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("AdUrl")
                        .HasMaxLength(2000)
                        .HasColumnType("character varying(2000)")
                        .HasColumnName("ad_url");

                    b.Property<Guid?>("AssignmentId")
                        .HasColumnType("uuid")
                        .HasColumnName("assignment_id");

                    b.Property<string>("Code")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("code");

                    b.Property<string>("ConsultantId")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("consultant_id");

                    b.Property<int>("Count")
                        .HasColumnType("integer")
                        .HasColumnName("count");

                    b.Property<string>("DedupeKey")
                        .IsRequired()
                        .HasMaxLength(64)
                        .HasColumnType("character varying(64)")
                        .HasColumnName("dedupe_key");

                    b.Property<DateTimeOffset>("FirstSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("first_seen_at");

                    b.Property<string>("Function")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("function");

                    b.Property<string>("Host")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("host");

                    b.Property<int?>("HttpStatus")
                        .HasColumnType("integer")
                        .HasColumnName("http_status");

                    b.Property<DateTimeOffset>("LastSeenAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("last_seen_at");

                    b.Property<Guid?>("MailMessageId")
                        .HasColumnType("uuid")
                        .HasColumnName("mail_message_id");

                    b.Property<int?>("Number")
                        .HasColumnType("integer")
                        .HasColumnName("number");

                    b.Property<string>("Reason")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("reason");

                    b.Property<string>("Route")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("route");

                    b.Property<string>("Source")
                        .HasMaxLength(100)
                        .HasColumnType("character varying(100)")
                        .HasColumnName("source");

                    b.Property<string>("State")
                        .IsRequired()
                        .HasMaxLength(20)
                        .HasColumnType("character varying(20)")
                        .HasColumnName("state");

                    b.Property<DateTimeOffset?>("StateChangedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("state_changed_at");

                    b.Property<string>("StateChangedBy")
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("state_changed_by");

                    b.HasKey("Id")
                        .HasName("pk_trynet_events");

                    b.HasIndex("DedupeKey")
                        .IsUnique()
                        .HasDatabaseName("ix_trynet_events_dedupe_key");

                    b.HasIndex("LastSeenAt")
                        .HasDatabaseName("ix_trynet_events_last_seen_at");

                    b.ToTable("trynet_events", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.TrynetFeedbackEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<string>("Text")
                        .IsRequired()
                        .HasMaxLength(2000)
                        .HasColumnType("character varying(2000)")
                        .HasColumnName("text");

                    b.Property<string>("UserId")
                        .IsRequired()
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_trynet_feedback");

                    b.HasIndex("CreatedAt")
                        .HasDatabaseName("ix_trynet_feedback_created_at");

                    b.ToTable("trynet_feedback", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.UserDisplayNameEntity", b =>
                {
                    b.Property<string>("UserId")
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("user_id");

                    b.Property<Guid>("AccountKey")
                        .HasColumnType("uuid")
                        .HasColumnName("account_key");

                    b.Property<string>("DisplayName")
                        .IsRequired()
                        .HasMaxLength(200)
                        .HasColumnType("character varying(200)")
                        .HasColumnName("display_name");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at");

                    b.HasKey("UserId")
                        .HasName("pk_user_display_names");

                    b.HasIndex("AccountKey")
                        .IsUnique()
                        .HasDatabaseName("ix_user_display_names_account_key");

                    b.ToTable("user_display_names", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.VocabularyImportEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<int>("AddedCount")
                        .HasColumnType("integer")
                        .HasColumnName("added_count");

                    b.Property<DateTimeOffset>("CreatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("created_at");

                    b.Property<int>("MergedCount")
                        .HasColumnType("integer")
                        .HasColumnName("merged_count");

                    b.Property<int>("RemovedCount")
                        .HasColumnType("integer")
                        .HasColumnName("removed_count");

                    b.Property<int>("RenamedCount")
                        .HasColumnType("integer")
                        .HasColumnName("renamed_count");

                    b.Property<int>("SynonymsAddedCount")
                        .HasColumnType("integer")
                        .HasColumnName("synonyms_added_count");

                    b.Property<int>("SynonymsRemovedCount")
                        .HasColumnType("integer")
                        .HasColumnName("synonyms_removed_count");

                    b.Property<string>("UserId")
                        .IsRequired()
                        .HasMaxLength(128)
                        .HasColumnType("character varying(128)")
                        .HasColumnName("user_id");

                    b.HasKey("Id")
                        .HasName("pk_vocabulary_imports");

                    b.HasIndex("CreatedAt")
                        .HasDatabaseName("ix_vocabulary_imports_created_at");

                    b.ToTable("vocabulary_imports", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.VocabularySynonymEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<string>("NormalizedName")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("normalized_name");

                    b.Property<Guid>("TermId")
                        .HasColumnType("uuid")
                        .HasColumnName("term_id");

                    b.HasKey("Id")
                        .HasName("pk_vocabulary_synonyms");

                    b.HasIndex("NormalizedName")
                        .IsUnique()
                        .HasDatabaseName("ix_vocabulary_synonyms_normalized_name");

                    b.HasIndex("TermId")
                        .HasDatabaseName("ix_vocabulary_synonyms_term_id");

                    b.ToTable("vocabulary_synonyms", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.VocabularyTermEntity", b =>
                {
                    b.Property<Guid>("Id")
                        .ValueGeneratedOnAdd()
                        .HasColumnType("uuid")
                        .HasColumnName("id");

                    b.Property<bool>("CaseSensitive")
                        .HasColumnType("boolean")
                        .HasColumnName("case_sensitive");

                    b.Property<string>("Name")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("name");

                    b.Property<string>("NormalizedName")
                        .IsRequired()
                        .HasColumnType("text")
                        .HasColumnName("normalized_name");

                    b.Property<DateTimeOffset>("UpdatedAt")
                        .HasColumnType("timestamp with time zone")
                        .HasColumnName("updated_at");

                    b.Property<string>("UpdatedBy")
                        .HasColumnType("text")
                        .HasColumnName("updated_by");

                    b.HasKey("Id")
                        .HasName("pk_vocabulary_terms");

                    b.HasIndex("NormalizedName")
                        .IsUnique()
                        .HasDatabaseName("ix_vocabulary_terms_normalized_name");

                    b.ToTable("vocabulary_terms", (string)null);
                });

            modelBuilder.Entity("Trynet.Api.Data.AiAnalysisCandidateEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.AiAnalysisEntity", null)
                        .WithMany("Candidates")
                        .HasForeignKey("AnalysisId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_ai_analysis_candidates_ai_analyses_analysis_id");
                });

            modelBuilder.Entity("Trynet.Api.Data.AiAnalysisCommentEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.AiAnalysisEntity", null)
                        .WithMany()
                        .HasForeignKey("AnalysisId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_ai_analysis_comments_ai_analyses_analysis_id");
                });

            modelBuilder.Entity("Trynet.Api.Data.AiAnalysisEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.Assignment", null)
                        .WithMany()
                        .HasForeignKey("AssignmentId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_ai_analyses_assignments_assignment_id");
                });

            modelBuilder.Entity("Trynet.Api.Data.AiCandidateRatingEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.AiAnalysisCandidateEntity", null)
                        .WithMany()
                        .HasForeignKey("AnalysisId", "ConsultantId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_ai_candidate_ratings_ai_analysis_candidates_analysis_id_con");
                });

            modelBuilder.Entity("Trynet.Api.Data.AssignmentMailRefEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.Assignment", null)
                        .WithMany()
                        .HasForeignKey("AssignmentId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_assignment_mail_refs_assignments_assignment_id");

                    b.HasOne("Trynet.Api.Data.MailMessageEntity", null)
                        .WithMany()
                        .HasForeignKey("MailMessageId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_assignment_mail_refs_mail_messages_mail_message_id");
                });

            modelBuilder.Entity("Trynet.Api.Data.CandidateSkillEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.CandidateProfileEntity", null)
                        .WithMany("Skills")
                        .HasForeignKey("CandidateId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_candidate_skills_candidate_profiles_candidate_id");

                    b.HasOne("Trynet.Api.Data.VocabularyTermEntity", "Term")
                        .WithMany()
                        .HasForeignKey("TermId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .IsRequired()
                        .HasConstraintName("fk_candidate_skills_vocabulary_terms_term_id");

                    b.Navigation("Term");
                });

            modelBuilder.Entity("Trynet.Api.Data.LocationEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.LocationEntity", null)
                        .WithMany()
                        .HasForeignKey("CountyId")
                        .OnDelete(DeleteBehavior.Restrict)
                        .HasConstraintName("fk_locations_locations_county_id");
                });

            modelBuilder.Entity("Trynet.Api.Data.LocationSynonymEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.LocationEntity", null)
                        .WithMany("Synonyms")
                        .HasForeignKey("LocationId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_location_synonyms_locations_location_id");
                });

            modelBuilder.Entity("Trynet.Api.Data.RoleSynonymEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.RoleEntity", null)
                        .WithMany("Synonyms")
                        .HasForeignKey("RoleId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_role_synonyms_roles_role_id");
                });

            modelBuilder.Entity("Trynet.Api.Data.SavedAssignmentEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.Assignment", null)
                        .WithMany()
                        .HasForeignKey("AssignmentId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_saved_assignments_assignments_assignment_id");
                });

            modelBuilder.Entity("Trynet.Api.Data.VocabularySynonymEntity", b =>
                {
                    b.HasOne("Trynet.Api.Data.VocabularyTermEntity", null)
                        .WithMany("Synonyms")
                        .HasForeignKey("TermId")
                        .OnDelete(DeleteBehavior.Cascade)
                        .IsRequired()
                        .HasConstraintName("fk_vocabulary_synonyms_vocabulary_terms_term_id");
                });

            modelBuilder.Entity("Trynet.Api.Data.AiAnalysisEntity", b =>
                {
                    b.Navigation("Candidates");
                });

            modelBuilder.Entity("Trynet.Api.Data.CandidateProfileEntity", b =>
                {
                    b.Navigation("Skills");
                });

            modelBuilder.Entity("Trynet.Api.Data.LocationEntity", b =>
                {
                    b.Navigation("Synonyms");
                });

            modelBuilder.Entity("Trynet.Api.Data.RoleEntity", b =>
                {
                    b.Navigation("Synonyms");
                });

            modelBuilder.Entity("Trynet.Api.Data.VocabularyTermEntity", b =>
                {
                    b.Navigation("Synonyms");
                });
#pragma warning restore 612, 618
        }
    }
}
