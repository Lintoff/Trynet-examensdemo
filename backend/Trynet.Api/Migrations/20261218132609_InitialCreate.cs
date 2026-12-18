using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore.Migrations;
using Trynet.Api.Candidates.Vocabulary;
using Trynet.Api.Matching;

#nullable disable

namespace Trynet.Api.Migrations
{
    public partial class InitialCreate : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "candidate_consultant_number_seq",
                startValue: 10L,
                minValue: 10L);

            migrationBuilder.CreateTable(
                name: "assignments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    source = table.Column<string>(type: "text", nullable: false),
                    source_ref = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    source_ref_kind = table.Column<string>(type: "text", nullable: false),
                    url = table.Column<string>(type: "text", nullable: true),
                    title = table.Column<string>(type: "text", nullable: false),
                    company = table.Column<string>(type: "text", nullable: true),
                    mail_broker = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    company_normalized = table.Column<string>(type: "text", nullable: true),
                    description = table.Column<string>(type: "text", nullable: true),
                    location = table.Column<string>(type: "text", nullable: true),
                    published_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    price_status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    price_min = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    price_max = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    price_currency = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    price_unit = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    price_kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    price_quote = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    price_prompt_version = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    price_read_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    price_text_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assignments", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "candidate_profiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    consultant_id = table.Column<string>(type: "character varying(34)", maxLength: 34, nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    description = table.Column<string>(type: "text", nullable: false),
                    home_location = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    work_experiences = table.Column<string>(type: "jsonb", nullable: false),
                    educations = table.Column<string>(type: "jsonb", nullable: false),
                    certificates = table.Column<string>(type: "jsonb", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_subcontractor = table.Column<bool>(type: "boolean", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    version = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_candidate_profiles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "job_runs",
                columns: table => new
                {
                    job_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    run_date = table.Column<DateOnly>(type: "date", nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    finished_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    profile_count = table.Column<int>(type: "integer", nullable: false),
                    new_analysis_count = table.Column<int>(type: "integer", nullable: false),
                    existing_analysis_count = table.Column<int>(type: "integer", nullable: false),
                    failure_count = table.Column<int>(type: "integer", nullable: false),
                    input_tokens = table.Column<long>(type: "bigint", nullable: false),
                    output_tokens = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_job_runs", x => new { x.job_name, x.run_date });
                });

            migrationBuilder.CreateTable(
                name: "locations",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    normalized_name = table.Column<string>(type: "text", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    county_id = table.Column<Guid>(type: "uuid", nullable: true),
                    case_sensitive = table.Column<bool>(type: "boolean", nullable: false),
                    updated_by = table.Column<string>(type: "text", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_locations", x => x.id);
                    table.ForeignKey(
                        name: "fk_locations_locations_county_id",
                        column: x => x.county_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "mail_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    message_id_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    source_message_id = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: false),
                    received_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    sender_domain = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    parser = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    assignment_count = table.Column<int>(type: "integer", nullable: false),
                    subject = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    imported_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mail_messages", x => x.id);
                    table.CheckConstraint("ck_mail_messages_assignment_count", "assignment_count >= 0");
                    table.CheckConstraint("ck_mail_messages_subject_only_when_not_interpreted", "subject IS NULL OR status IN ('NotInterpreted', 'PartiallyInterpreted')");
                });

            migrationBuilder.CreateTable(
                name: "notice_reads",
                columns: table => new
                {
                    user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    last_opened_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notice_reads", x => x.user_id);
                });

            migrationBuilder.CreateTable(
                name: "notices",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    audience = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    version_date = table.Column<DateOnly>(type: "date", nullable: true),
                    text = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    publish_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: true),
                    candidate_profile_id = table.Column<Guid>(type: "uuid", nullable: true),
                    profile_created = table.Column<bool>(type: "boolean", nullable: false),
                    assignment_count = table.Column<int>(type: "integer", nullable: true),
                    event_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notices", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "roles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    normalized_name = table.Column<string>(type: "text", nullable: false),
                    area = table.Column<string>(type: "text", nullable: false),
                    updated_by = table.Column<string>(type: "text", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_roles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "saved_searches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    query = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_saved_searches", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "trynet_events",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    source = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    http_status = table.Column<int>(type: "integer", nullable: true),
                    reason = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    assignment_id = table.Column<Guid>(type: "uuid", nullable: true),
                    mail_message_id = table.Column<Guid>(type: "uuid", nullable: true),
                    consultant_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ad_url = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    host = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    route = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    function = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    number = table.Column<int>(type: "integer", nullable: true),
                    count = table.Column<int>(type: "integer", nullable: false),
                    first_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    last_seen_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    state_changed_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    state_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    dedupe_key = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trynet_events", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "trynet_feedback",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    text = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_trynet_feedback", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "user_display_names",
                columns: table => new
                {
                    user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    display_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    account_key = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_user_display_names", x => x.user_id);
                });

            migrationBuilder.CreateTable(
                name: "vocabulary_imports",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    added_count = table.Column<int>(type: "integer", nullable: false),
                    renamed_count = table.Column<int>(type: "integer", nullable: false),
                    removed_count = table.Column<int>(type: "integer", nullable: false),
                    merged_count = table.Column<int>(type: "integer", nullable: false),
                    synonyms_added_count = table.Column<int>(type: "integer", nullable: false),
                    synonyms_removed_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vocabulary_imports", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "vocabulary_terms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    normalized_name = table.Column<string>(type: "text", nullable: false),
                    case_sensitive = table.Column<bool>(type: "boolean", nullable: false),
                    updated_by = table.Column<string>(type: "text", nullable: true),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vocabulary_terms", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ai_analyses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    requested_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    model_id = table.Column<string>(type: "text", nullable: false),
                    prompt_version = table.Column<string>(type: "text", nullable: false),
                    is_fake = table.Column<bool>(type: "boolean", nullable: false),
                    includes_subcontractors = table.Column<bool>(type: "boolean", nullable: false),
                    subject_consultant_id = table.Column<string>(type: "character varying(34)", maxLength: 34, nullable: true),
                    listing_basis = table.Column<string>(type: "text", nullable: false),
                    listing_gaps = table.Column<List<string>>(type: "text[]", nullable: false),
                    abstain_all = table.Column<bool>(type: "boolean", nullable: false),
                    abstain_reason = table.Column<string>(type: "text", nullable: true),
                    analyzed_candidate_count = table.Column<int>(type: "integer", nullable: false),
                    ranked_candidate_count = table.Column<int>(type: "integer", nullable: false),
                    input_fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_analyses", x => x.id);
                    table.ForeignKey(
                        name: "fk_ai_analyses_assignments_assignment_id",
                        column: x => x.assignment_id,
                        principalTable: "assignments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "saved_assignments",
                columns: table => new
                {
                    user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    saved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_saved_assignments", x => new { x.user_id, x.assignment_id });
                    table.ForeignKey(
                        name: "fk_saved_assignments_assignments_assignment_id",
                        column: x => x.assignment_id,
                        principalTable: "assignments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "location_synonyms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    normalized_name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_location_synonyms", x => x.id);
                    table.ForeignKey(
                        name: "fk_location_synonyms_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "locations",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "assignment_mail_refs",
                columns: table => new
                {
                    assignment_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mail_message_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_assignment_mail_refs", x => new { x.assignment_id, x.mail_message_id });
                    table.ForeignKey(
                        name: "fk_assignment_mail_refs_assignments_assignment_id",
                        column: x => x.assignment_id,
                        principalTable: "assignments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_assignment_mail_refs_mail_messages_mail_message_id",
                        column: x => x.mail_message_id,
                        principalTable: "mail_messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "role_synonyms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    role_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    normalized_name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_role_synonyms", x => x.id);
                    table.ForeignKey(
                        name: "fk_role_synonyms_roles_role_id",
                        column: x => x.role_id,
                        principalTable: "roles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "candidate_skills",
                columns: table => new
                {
                    candidate_id = table.Column<Guid>(type: "uuid", nullable: false),
                    term_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_candidate_skills", x => new { x.candidate_id, x.term_id });
                    table.ForeignKey(
                        name: "fk_candidate_skills_candidate_profiles_candidate_id",
                        column: x => x.candidate_id,
                        principalTable: "candidate_profiles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_candidate_skills_vocabulary_terms_term_id",
                        column: x => x.term_id,
                        principalTable: "vocabulary_terms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "vocabulary_synonyms",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    term_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "text", nullable: false),
                    normalized_name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vocabulary_synonyms", x => x.id);
                    table.ForeignKey(
                        name: "fk_vocabulary_synonyms_vocabulary_terms_term_id",
                        column: x => x.term_id,
                        principalTable: "vocabulary_terms",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ai_analysis_candidates",
                columns: table => new
                {
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    consultant_id = table.Column<string>(type: "character varying(34)", maxLength: 34, nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    keyword_score = table.Column<int>(type: "integer", nullable: false),
                    recommendation = table.Column<string>(type: "text", nullable: false),
                    rationale = table.Column<string>(type: "text", nullable: false),
                    supporting_skills = table.Column<List<string>>(type: "text[]", nullable: false),
                    gaps = table.Column<List<string>>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_analysis_candidates", x => new { x.analysis_id, x.consultant_id });
                    table.ForeignKey(
                        name: "fk_ai_analysis_candidates_ai_analyses_analysis_id",
                        column: x => x.analysis_id,
                        principalTable: "ai_analyses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ai_analysis_comments",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    text = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_analysis_comments", x => x.id);
                    table.ForeignKey(
                        name: "fk_ai_analysis_comments_ai_analyses_analysis_id",
                        column: x => x.analysis_id,
                        principalTable: "ai_analyses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ai_candidate_ratings",
                columns: table => new
                {
                    analysis_id = table.Column<Guid>(type: "uuid", nullable: false),
                    consultant_id = table.Column<string>(type: "character varying(34)", maxLength: 34, nullable: false),
                    user_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    rating = table.Column<string>(type: "text", nullable: false),
                    rated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ai_candidate_ratings", x => new { x.analysis_id, x.consultant_id, x.user_id });
                    table.ForeignKey(
                        name: "fk_ai_candidate_ratings_ai_analysis_candidates_analysis_id_con",
                        columns: x => new { x.analysis_id, x.consultant_id },
                        principalTable: "ai_analysis_candidates",
                        principalColumns: new[] { "analysis_id", "consultant_id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ai_analyses_assignment_id",
                table: "ai_analyses",
                column: "assignment_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_analyses_subject_consultant_id_assignment_id",
                table: "ai_analyses",
                columns: new[] { "subject_consultant_id", "assignment_id" });

            migrationBuilder.CreateIndex(
                name: "ix_ai_analysis_candidates_consultant_id",
                table: "ai_analysis_candidates",
                column: "consultant_id");

            migrationBuilder.CreateIndex(
                name: "ix_ai_analysis_comments_analysis_id",
                table: "ai_analysis_comments",
                column: "analysis_id");

            migrationBuilder.CreateIndex(
                name: "ix_assignment_mail_refs_mail_message_id",
                table: "assignment_mail_refs",
                column: "mail_message_id");

            migrationBuilder.CreateIndex(
                name: "ix_assignments_source_source_ref",
                table: "assignments",
                columns: new[] { "source", "source_ref" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_candidate_profiles_consultant_id",
                table: "candidate_profiles",
                column: "consultant_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_candidate_profiles_owner_user_id",
                table: "candidate_profiles",
                column: "owner_user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_candidate_skills_term_id",
                table: "candidate_skills",
                column: "term_id");

            migrationBuilder.CreateIndex(
                name: "ix_location_synonyms_location_id",
                table: "location_synonyms",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "ix_location_synonyms_normalized_name",
                table: "location_synonyms",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_locations_county_id",
                table: "locations",
                column: "county_id");

            migrationBuilder.CreateIndex(
                name: "ix_locations_normalized_name",
                table: "locations",
                column: "normalized_name");

            migrationBuilder.CreateIndex(
                name: "ix_mail_messages_message_id_hash",
                table: "mail_messages",
                column: "message_id_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_mail_messages_received_at",
                table: "mail_messages",
                column: "received_at");

            migrationBuilder.CreateIndex(
                name: "ix_notices_event_id",
                table: "notices",
                column: "event_id");

            migrationBuilder.CreateIndex(
                name: "ix_notices_publish_at",
                table: "notices",
                column: "publish_at");

            migrationBuilder.CreateIndex(
                name: "ix_notices_version",
                table: "notices",
                column: "version",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_role_synonyms_normalized_name",
                table: "role_synonyms",
                column: "normalized_name");

            migrationBuilder.CreateIndex(
                name: "ix_role_synonyms_role_id",
                table: "role_synonyms",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "ix_roles_normalized_name",
                table: "roles",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_saved_assignments_assignment_id",
                table: "saved_assignments",
                column: "assignment_id");

            migrationBuilder.CreateIndex(
                name: "ix_saved_searches_user_id",
                table: "saved_searches",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "ix_trynet_events_dedupe_key",
                table: "trynet_events",
                column: "dedupe_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_trynet_events_last_seen_at",
                table: "trynet_events",
                column: "last_seen_at");

            migrationBuilder.CreateIndex(
                name: "ix_trynet_feedback_created_at",
                table: "trynet_feedback",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_user_display_names_account_key",
                table: "user_display_names",
                column: "account_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vocabulary_imports_created_at",
                table: "vocabulary_imports",
                column: "created_at");

            migrationBuilder.CreateIndex(
                name: "ix_vocabulary_synonyms_normalized_name",
                table: "vocabulary_synonyms",
                column: "normalized_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vocabulary_synonyms_term_id",
                table: "vocabulary_synonyms",
                column: "term_id");

            migrationBuilder.CreateIndex(
                name: "ix_vocabulary_terms_normalized_name",
                table: "vocabulary_terms",
                column: "normalized_name",
                unique: true);

            SeedVocabulary(migrationBuilder);
            SeedRoles(migrationBuilder);
            SeedLocations(migrationBuilder);
        }

        private static readonly DateTimeOffset SeededAt = new(2026, 12, 18, 0, 0, 0, TimeSpan.Zero);

        // Fyller kompetenslistan från den inbäddade kompetenslista.json.
        private static void SeedVocabulary(MigrationBuilder migrationBuilder)
        {
            const string seedActor = "kompetenslista.json (första fyllning)";
            var (_, entries, _) = EmbeddedCompetenceVocabulary.Parse(EmbeddedCompetenceVocabulary.ReadEmbeddedResourceBytes());

            var termRows = new List<object[]>();
            var synonymRows = new List<object[]>();

            foreach (var entry in entries.OrderBy(e => e.Term, StringComparer.Ordinal))
            {
                var termId = DeterministicGuid("term:" + entry.Term);
                termRows.Add([termId, entry.Term, VocabularyNormalizedName(entry.Term), entry.CaseSensitive, seedActor, SeededAt]);

                foreach (var synonym in entry.Synonyms.OrderBy(s => s, StringComparer.Ordinal))
                {
                    synonymRows.Add([DeterministicGuid("synonym:" + synonym), termId, synonym, VocabularyNormalizedName(synonym)]);
                }
            }

            migrationBuilder.InsertData(
                table: "vocabulary_terms",
                columns: ["id", "name", "normalized_name", "case_sensitive", "updated_by", "updated_at"],
                values: ToValuesArray(termRows));

            migrationBuilder.InsertData(
                table: "vocabulary_synonyms",
                columns: ["id", "term_id", "name", "normalized_name"],
                values: ToValuesArray(synonymRows));
        }

        // Fyller rollistan från den inbäddade rollista.json.
        private static void SeedRoles(MigrationBuilder migrationBuilder)
        {
            const string seedActor = "rollista.json (första fyllning)";
            var roleRows = new List<object[]>();
            var synonymRows = new List<object[]>();

            foreach (var entry in RoleList.ReadEmbedded())
            {
                var roleId = DeterministicGuid("role:" + entry.Role);
                roleRows.Add([roleId, entry.Role, FoldedNormalizedName(entry.Role), entry.Area, seedActor, SeededAt]);

                foreach (var synonym in entry.Synonyms)
                {
                    synonymRows.Add([DeterministicGuid("role-synonym:" + entry.Role + ":" + synonym), roleId, synonym, FoldedNormalizedName(synonym)]);
                }
            }

            migrationBuilder.InsertData(
                table: "roles",
                columns: ["id", "name", "normalized_name", "area", "updated_by", "updated_at"],
                values: ToValuesArray(roleRows));

            migrationBuilder.InsertData(
                table: "role_synonyms",
                columns: ["id", "role_id", "name", "normalized_name"],
                values: ToValuesArray(synonymRows));
        }

        // Fyller ortlistan från den inbäddade orter.json. Län läggs in före orter och kommuner,
        // eftersom kommunerna pekar på sitt län via county_id.
        private static void SeedLocations(MigrationBuilder migrationBuilder)
        {
            const string seedActor = "SCB:s kommunlista (första fyllning)";
            var seed = LocationList.ReadEmbedded();
            var counties = new List<object[]>();
            var places = new List<object[]>();
            var synonyms = new List<object[]>();
            var countyIds = new Dictionary<string, Guid>();

            void AddSynonyms(Guid locationId, string key, IEnumerable<string> names)
            {
                foreach (var name in names)
                {
                    synonyms.Add([DeterministicGuid("location-synonym:" + key + ":" + name), locationId, name, FoldedNormalizedName(name)]);
                }
            }

            foreach (var county in seed.Counties)
            {
                var id = DeterministicGuid("location:county:" + county.Code);
                countyIds[county.Code] = id;
                counties.Add([id, county.Name, FoldedNormalizedName(county.Name), "county", county.Code, null!, false, seedActor, SeededAt]);
                AddSynonyms(id, county.Code, county.Synonyms);
            }

            foreach (var special in seed.Special)
            {
                var id = DeterministicGuid("location:" + special.Kind);
                places.Add([id, special.Name, FoldedNormalizedName(special.Name), special.Kind, null!, null!, false, seedActor, SeededAt]);
                AddSynonyms(id, special.Kind, special.Synonyms);
            }

            foreach (var municipality in seed.Municipalities)
            {
                var id = DeterministicGuid("location:municipality:" + municipality.Code);
                places.Add([id, municipality.Name, FoldedNormalizedName(municipality.Name), "place", municipality.Code,
                    countyIds[municipality.County], municipality.CaseSensitive, seedActor, SeededAt]);
                AddSynonyms(id, municipality.Code, municipality.Synonyms);
            }

            string[] columns = ["id", "name", "normalized_name", "kind", "code", "county_id", "case_sensitive", "updated_by", "updated_at"];
            migrationBuilder.InsertData(table: "locations", columns: columns, values: ToValuesArray(counties));
            migrationBuilder.InsertData(table: "locations", columns: columns, values: ToValuesArray(places));
            migrationBuilder.InsertData(
                table: "location_synonyms",
                columns: ["id", "location_id", "name", "normalized_name"],
                values: ToValuesArray(synonyms));
        }

        // Kompetenser jämförs skiftlägesokänsligt: trimmat och med versaler.
        private static string VocabularyNormalizedName(string name) => name.Trim().ToUpperInvariant();

        // Roller och orter jämförs utan accenter, med gemener och med bindestreck som mellanslag.
        private static string FoldedNormalizedName(string name)
        {
            var folded = new StringBuilder();
            foreach (var c in name.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    folded.Append(c);
                }
            }

            return string.Join(' ', folded.ToString().ToLowerInvariant().Split([' ', '-'], StringSplitOptions.RemoveEmptyEntries));
        }

        // Samma namn ger alltid samma id, så att fyllningen blir likadan varje gång.
        private static Guid DeterministicGuid(string seed) =>
            new(SHA256.HashData(Encoding.UTF8.GetBytes(seed))[..16]);

        private static object[,] ToValuesArray(List<object[]> rows)
        {
            if (rows.Count == 0)
            {
                return new object[0, 0];
            }

            var result = new object[rows.Count, rows[0].Length];
            for (var r = 0; r < rows.Count; r++)
            {
                for (var c = 0; c < rows[r].Length; c++)
                {
                    result[r, c] = rows[r][c];
                }
            }

            return result;
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_analysis_comments");

            migrationBuilder.DropTable(
                name: "ai_candidate_ratings");

            migrationBuilder.DropTable(
                name: "assignment_mail_refs");

            migrationBuilder.DropTable(
                name: "candidate_skills");

            migrationBuilder.DropTable(
                name: "job_runs");

            migrationBuilder.DropTable(
                name: "location_synonyms");

            migrationBuilder.DropTable(
                name: "notice_reads");

            migrationBuilder.DropTable(
                name: "notices");

            migrationBuilder.DropTable(
                name: "role_synonyms");

            migrationBuilder.DropTable(
                name: "saved_assignments");

            migrationBuilder.DropTable(
                name: "saved_searches");

            migrationBuilder.DropTable(
                name: "trynet_events");

            migrationBuilder.DropTable(
                name: "trynet_feedback");

            migrationBuilder.DropTable(
                name: "user_display_names");

            migrationBuilder.DropTable(
                name: "vocabulary_imports");

            migrationBuilder.DropTable(
                name: "vocabulary_synonyms");

            migrationBuilder.DropTable(
                name: "ai_analysis_candidates");

            migrationBuilder.DropTable(
                name: "mail_messages");

            migrationBuilder.DropTable(
                name: "candidate_profiles");

            migrationBuilder.DropTable(
                name: "locations");

            migrationBuilder.DropTable(
                name: "roles");

            migrationBuilder.DropTable(
                name: "vocabulary_terms");

            migrationBuilder.DropTable(
                name: "ai_analyses");

            migrationBuilder.DropTable(
                name: "assignments");

            migrationBuilder.DropSequence(
                name: "candidate_consultant_number_seq");
        }
    }
}
