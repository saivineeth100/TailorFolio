using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace TailorFolio.Persistence.Identity.Migrations;

/// <inheritdoc />
public partial class _20261228111305_InitialAccount : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "AspNetRoles",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoles", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUsers",
            columns: table => new
            {
                Id = table.Column<string>(type: "text", nullable: false),
                UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                PasswordHash = table.Column<string>(type: "text", nullable: true),
                SecurityStamp = table.Column<string>(type: "text", nullable: true),
                ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                PhoneNumber = table.Column<string>(type: "text", nullable: true),
                PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUsers", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PublishedResume",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false),
                Bundle = table.Column<string>(type: "jsonb", nullable: false),
                RevisionId = table.Column<Guid>(type: "uuid", nullable: true),
                PublicationId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PublishedResume", x => x.Id);
                table.CheckConstraint("published_resume_site_root", "\"Id\" = 1");
            });

        migrationBuilder.CreateTable(
            name: "RoleChanges",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Target = table.Column<string>(type: "text", nullable: false),
                Role = table.Column<string>(type: "text", nullable: false),
                Assign = table.Column<bool>(type: "boolean", nullable: false),
                Allowed = table.Column<bool>(type: "boolean", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoleChanges", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "AspNetRoleClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                RoleId = table.Column<string>(type: "text", nullable: false),
                ClaimType = table.Column<string>(type: "text", nullable: true),
                ClaimValue = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserClaims",
            columns: table => new
            {
                Id = table.Column<int>(type: "integer", nullable: false)
                    .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                UserId = table.Column<string>(type: "text", nullable: false),
                ClaimType = table.Column<string>(type: "text", nullable: true),
                ClaimValue = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                table.ForeignKey(
                    name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserLogins",
            columns: table => new
            {
                LoginProvider = table.Column<string>(type: "text", nullable: false),
                ProviderKey = table.Column<string>(type: "text", nullable: false),
                ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                UserId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                table.ForeignKey(
                    name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserRoles",
            columns: table => new
            {
                UserId = table.Column<string>(type: "text", nullable: false),
                RoleId = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                table.CheckConstraint("shared_editor_user_only", "\"UserId\" <> 'e7c502a9-33d0-4c7d-b738-bfae18fd9981' OR \"RoleId\" = 'User'");
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                    column: x => x.RoleId,
                    principalTable: "AspNetRoles",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "AspNetUserTokens",
            columns: table => new
            {
                UserId = table.Column<string>(type: "text", nullable: false),
                LoginProvider = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                table.ForeignKey(
                    name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Sessions",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                UserId = table.Column<string>(type: "text", nullable: false),
                Expires = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Sessions", x => x.Id);
                table.ForeignKey(
                    name: "FK_Sessions_AspNetUsers_UserId",
                    column: x => x.UserId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Workspaces",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                OwnerId = table.Column<string>(type: "text", nullable: false),
                PolicyVersion = table.Column<int>(type: "integer", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Workspaces", x => x.Id);
                table.ForeignKey(
                    name: "FK_Workspaces_AspNetUsers_OwnerId",
                    column: x => x.OwnerId,
                    principalTable: "AspNetUsers",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ClientGrants",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Client = table.Column<string>(type: "text", nullable: false),
                Issuer = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Expires = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Permissions = table.Column<string>(type: "jsonb", nullable: false),
                Revoked = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClientGrants", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ClientGrants_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "CustomComponentVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Definition = table.Column<string>(type: "jsonb", nullable: false),
                Archived = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CustomComponentVersions", x => new { x.WorkspaceId, x.Id, x.Version });
                table.ForeignKey(
                    name: "FK_CustomComponentVersions_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Defaults",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                Paper = table.Column<string>(type: "text", nullable: false),
                Orientation = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Defaults", x => x.WorkspaceId);
                table.ForeignKey(
                    name: "FK_Defaults_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DesignLibraryVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Body = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DesignLibraryVersions", x => new { x.WorkspaceId, x.Kind, x.Id, x.Version });
                table.ForeignKey(
                    name: "FK_DesignLibraryVersions_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "JobVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Label = table.Column<string>(type: "text", nullable: false),
                Role = table.Column<string>(type: "text", nullable: false),
                Date = table.Column<DateOnly>(type: "date", nullable: false),
                Company = table.Column<string>(type: "text", nullable: true),
                Description = table.Column<string>(type: "text", nullable: true),
                ExcludedRecords = table.Column<Guid[]>(type: "uuid[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_JobVersions", x => new { x.WorkspaceId, x.Id, x.Version });
                table.ForeignKey(
                    name: "FK_JobVersions_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProfileRecords",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                ParentId = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfileRecords", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ProfileRecords_ProfileRecords_WorkspaceId_ParentId",
                    columns: x => new { x.WorkspaceId, x.ParentId },
                    principalTable: "ProfileRecords",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ProfileRecords_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Receipts",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Client = table.Column<string>(type: "text", nullable: false),
                Operation = table.Column<string>(type: "text", nullable: false),
                Key = table.Column<Guid>(type: "uuid", nullable: false),
                Fingerprint = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                ResultId = table.Column<Guid>(type: "uuid", nullable: true),
                GrantId = table.Column<Guid>(type: "uuid", nullable: true),
                GrantVersion = table.Column<int>(type: "integer", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Receipts", x => new { x.WorkspaceId, x.Id });
                table.CheckConstraint("receipt_grant_pair", "(\"GrantId\" IS NULL) = (\"GrantVersion\" IS NULL)\nAND (\"GrantId\" IS NULL OR (\"GrantVersion\" > 0 AND \"ResultId\" IS NOT NULL))");
                table.ForeignKey(
                    name: "FK_Receipts_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "VocabularyVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Undo = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_VocabularyVersions", x => new { x.WorkspaceId, x.Version });
                table.ForeignKey(
                    name: "FK_VocabularyVersions_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "EvidenceVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Record = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Setting = table.Column<string>(type: "text", nullable: false),
                Roles = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                Projects = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                Excluded = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_EvidenceVersions", x => new { x.WorkspaceId, x.Record, x.Version });
                table.ForeignKey(
                    name: "FK_EvidenceVersions_ProfileRecords_WorkspaceId_Record",
                    columns: x => new { x.WorkspaceId, x.Record },
                    principalTable: "ProfileRecords",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProfileVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Client = table.Column<string>(type: "text", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                SchemaVersion = table.Column<int>(type: "integer", nullable: false),
                ManualOnly = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfileVersions", x => new { x.WorkspaceId, x.Id, x.Version });
                table.ForeignKey(
                    name: "FK_ProfileVersions_ProfileRecords_WorkspaceId_Id",
                    columns: x => new { x.WorkspaceId, x.Id },
                    principalTable: "ProfileRecords",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Audits",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Operation = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Audits", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_Audits_Receipts_WorkspaceId_Id",
                    columns: x => new { x.WorkspaceId, x.Id },
                    principalTable: "Receipts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Events",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                Version = table.Column<long>(type: "bigint", nullable: false),
                PolicyVersion = table.Column<int>(type: "integer", nullable: false),
                At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Events", x => new { x.WorkspaceId, x.Id, x.Kind });
                table.ForeignKey(
                    name: "FK_Events_Receipts_WorkspaceId_Id",
                    columns: x => new { x.WorkspaceId, x.Id },
                    principalTable: "Receipts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TagTerms",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Aliases = table.Column<string[]>(type: "text[]", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TagTerms", x => new { x.WorkspaceId, x.Version, x.Id });
                table.ForeignKey(
                    name: "FK_TagTerms_VocabularyVersions_WorkspaceId_Version",
                    columns: x => new { x.WorkspaceId, x.Version },
                    principalTable: "VocabularyVersions",
                    principalColumns: new[] { "WorkspaceId", "Version" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ProfileFields",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                Value = table.Column<string>(type: "text", nullable: false),
                Visibility = table.Column<string>(type: "text", nullable: false),
                ManualOnly = table.Column<bool>(type: "boolean", nullable: false),
                Label = table.Column<string>(type: "text", nullable: true),
                Descriptive = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ProfileFields", x => new { x.WorkspaceId, x.Id, x.Version, x.Key });
                table.ForeignKey(
                    name: "FK_ProfileFields_ProfileVersions_WorkspaceId_Id_Version",
                    columns: x => new { x.WorkspaceId, x.Id, x.Version },
                    principalTable: "ProfileVersions",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "Work",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Kind = table.Column<string>(type: "text", nullable: false),
                State = table.Column<string>(type: "text", nullable: false),
                Attempt = table.Column<int>(type: "integer", nullable: false),
                Available = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Worker = table.Column<string>(type: "text", nullable: true),
                LeaseToken = table.Column<Guid>(type: "uuid", nullable: true),
                Expires = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                Result = table.Column<Guid>(type: "uuid", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Work", x => new { x.WorkspaceId, x.Id, x.Kind });
                table.ForeignKey(
                    name: "FK_Work_Events_WorkspaceId_Id_Kind",
                    columns: x => new { x.WorkspaceId, x.Id, x.Kind },
                    principalTable: "Events",
                    principalColumns: new[] { "WorkspaceId", "Id", "Kind" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "TagLinks",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Term = table.Column<Guid>(type: "uuid", nullable: false),
                Record = table.Column<Guid>(type: "uuid", nullable: false),
                Approval = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TagLinks", x => new { x.WorkspaceId, x.Version, x.Term, x.Record });
                table.ForeignKey(
                    name: "FK_TagLinks_ProfileRecords_WorkspaceId_Record",
                    columns: x => new { x.WorkspaceId, x.Record },
                    principalTable: "ProfileRecords",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TagLinks_TagTerms_WorkspaceId_Version_Term",
                    columns: x => new { x.WorkspaceId, x.Version, x.Term },
                    principalTable: "TagTerms",
                    principalColumns: new[] { "WorkspaceId", "Version", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "WordingOptions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Record = table.Column<Guid>(type: "uuid", nullable: false),
                SourceVersion = table.Column<int>(type: "integer", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                Name = table.Column<string>(type: "text", nullable: false),
                Text = table.Column<string>(type: "text", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_WordingOptions", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_WordingOptions_ProfileFields_WorkspaceId_Record_SourceVersi~",
                    columns: x => new { x.WorkspaceId, x.Record, x.SourceVersion, x.Key },
                    principalTable: "ProfileFields",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version", "Key" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DistributionLinks",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Distribution = table.Column<Guid>(type: "uuid", nullable: false),
                Occurrence = table.Column<Guid>(type: "uuid", nullable: false),
                Slot = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Destination = table.Column<string>(type: "text", nullable: false),
                Mode = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                Reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                Disabled = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DistributionLinks", x => new { x.WorkspaceId, x.Distribution, x.Occurrence });
                table.CheckConstraint("distribution_link_reference_mode", "(\"Mode\" = 'Unmeasured') = (\"Reference\" IS NOT NULL)\nAND \"Mode\" IN ('Direct', 'Unmeasured', 'Disabled')");
            });

        migrationBuilder.CreateTable(
            name: "DraftDesignVersions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                SavedDraftVersion = table.Column<int>(type: "integer", nullable: false),
                Document = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DraftDesignVersions", x => new { x.WorkspaceId, x.DraftId, x.Version });
            });

        migrationBuilder.CreateTable(
            name: "DraftPlacements",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                DesignVersion = table.Column<int>(type: "integer", nullable: false),
                Placement = table.Column<string>(type: "text", nullable: false),
                Node = table.Column<string>(type: "text", nullable: false),
                Item = table.Column<Guid>(type: "uuid", nullable: false),
                Active = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DraftPlacements", x => new { x.WorkspaceId, x.DraftId, x.DesignVersion, x.Placement });
                table.ForeignKey(
                    name: "FK_DraftPlacements_DraftDesignVersions_WorkspaceId_DraftId_Des~",
                    columns: x => new { x.WorkspaceId, x.DraftId, x.DesignVersion },
                    principalTable: "DraftDesignVersions",
                    principalColumns: new[] { "WorkspaceId", "DraftId", "Version" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "ResumeRevisions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                Number = table.Column<int>(type: "integer", nullable: false),
                DraftVersion = table.Column<int>(type: "integer", nullable: false),
                DesignVersion = table.Column<int>(type: "integer", nullable: false),
                Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                RequestFingerprint = table.Column<string>(type: "text", nullable: false),
                Restoration = table.Column<string>(type: "jsonb", nullable: false),
                Bundle = table.Column<string>(type: "jsonb", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResumeRevisions", x => new { x.WorkspaceId, x.Id });
                table.ForeignKey(
                    name: "FK_ResumeRevisions_DraftDesignVersions_WorkspaceId_DraftId_Des~",
                    columns: x => new { x.WorkspaceId, x.DraftId, x.DesignVersion },
                    principalTable: "DraftDesignVersions",
                    principalColumns: new[] { "WorkspaceId", "DraftId", "Version" });
            });

        migrationBuilder.CreateTable(
            name: "Drafts",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Version = table.Column<int>(type: "integer", nullable: false),
                Title = table.Column<string>(type: "text", nullable: false),
                Application = table.Column<Guid>(type: "uuid", nullable: true),
                ApplicationVersion = table.Column<int>(type: "integer", nullable: true),
                Parent = table.Column<Guid>(type: "uuid", nullable: true),
                ParentVersion = table.Column<int>(type: "integer", nullable: true),
                Created = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RequestFingerprint = table.Column<string>(type: "text", nullable: false),
                DesignVersion = table.Column<int>(type: "integer", nullable: true),
                StartingRevision = table.Column<Guid>(type: "uuid", nullable: true),
                Pinned = table.Column<Guid[]>(type: "uuid[]", nullable: false, defaultValue: new Guid[0]),
                Preferred = table.Column<Guid[]>(type: "uuid[]", nullable: false, defaultValue: new Guid[0]),
                Excluded = table.Column<Guid[]>(type: "uuid[]", nullable: false, defaultValue: new Guid[0])
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Drafts", x => new { x.WorkspaceId, x.Id });
                table.CheckConstraint("draft_application_pair", "(\"Application\" IS NULL) = (\"ApplicationVersion\" IS NULL)");
                table.CheckConstraint("draft_parent_pair", "(\"Parent\" IS NULL) = (\"ParentVersion\" IS NULL)");
                table.ForeignKey(
                    name: "FK_Drafts_Drafts_WorkspaceId_Parent",
                    columns: x => new { x.WorkspaceId, x.Parent },
                    principalTable: "Drafts",
                    principalColumns: new[] { "WorkspaceId", "Id" });
                table.ForeignKey(
                    name: "FK_Drafts_JobVersions_WorkspaceId_Application_ApplicationVersi~",
                    columns: x => new { x.WorkspaceId, x.Application, x.ApplicationVersion },
                    principalTable: "JobVersions",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version" });
                table.ForeignKey(
                    name: "FK_Drafts_ResumeRevisions_WorkspaceId_StartingRevision",
                    columns: x => new { x.WorkspaceId, x.StartingRevision },
                    principalTable: "ResumeRevisions",
                    principalColumns: new[] { "WorkspaceId", "Id" });
                table.ForeignKey(
                    name: "FK_Drafts_Workspaces_WorkspaceId",
                    column: x => x.WorkspaceId,
                    principalTable: "Workspaces",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "draft_active_design",
                    columns: x => new { x.WorkspaceId, x.Id, x.DesignVersion },
                    principalTable: "DraftDesignVersions",
                    principalColumns: new[] { "WorkspaceId", "DraftId", "Version" });
            });

        migrationBuilder.CreateTable(
            name: "ResumeDistributions",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                Revision = table.Column<Guid>(type: "uuid", nullable: false),
                Reference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Bundle = table.Column<string>(type: "jsonb", nullable: false),
                ExpiresAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                RevokedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                AllowPdfDownload = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                PdfJob = table.Column<Guid>(type: "uuid", nullable: true),
                PdfReady = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                PrivateExport = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ResumeDistributions", x => new { x.WorkspaceId, x.Id });
                table.CheckConstraint("distribution_pdf_ready_requires_job", "NOT \"PdfReady\" OR \"PdfJob\" IS NOT NULL");
                table.ForeignKey(
                    name: "FK_ResumeDistributions_ResumeRevisions_WorkspaceId_Revision",
                    columns: x => new { x.WorkspaceId, x.Revision },
                    principalTable: "ResumeRevisions",
                    principalColumns: new[] { "WorkspaceId", "Id" });
            });

        migrationBuilder.CreateTable(
            name: "RevisionSources",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                RevisionId = table.Column<Guid>(type: "uuid", nullable: false),
                Record = table.Column<Guid>(type: "uuid", nullable: false),
                SourceVersion = table.Column<int>(type: "integer", nullable: false),
                Field = table.Column<string>(type: "text", nullable: false),
                Recipient = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RevisionSources", x => new { x.WorkspaceId, x.RevisionId, x.Record, x.SourceVersion, x.Field });
                table.ForeignKey(
                    name: "FK_RevisionSources_ProfileFields_WorkspaceId_Record_SourceVers~",
                    columns: x => new { x.WorkspaceId, x.Record, x.SourceVersion, x.Field },
                    principalTable: "ProfileFields",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version", "Key" });
                table.ForeignKey(
                    name: "FK_RevisionSources_ResumeRevisions_WorkspaceId_RevisionId",
                    columns: x => new { x.WorkspaceId, x.RevisionId },
                    principalTable: "ResumeRevisions",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "DraftFields",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                Item = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                Position = table.Column<int>(type: "integer", nullable: false),
                Origin = table.Column<Guid>(type: "uuid", nullable: false),
                SourceRecord = table.Column<Guid>(type: "uuid", nullable: true),
                SourceVersion = table.Column<int>(type: "integer", nullable: true),
                OriginalText = table.Column<string>(type: "text", nullable: true),
                Replacement = table.Column<string>(type: "text", nullable: true),
                Hidden = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                Locked = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DraftFields", x => new { x.WorkspaceId, x.DraftId, x.Item, x.Key });
                table.CheckConstraint("draft_field_content", "(\"SourceRecord\" IS NOT NULL AND \"SourceVersion\" IS NOT NULL AND \"OriginalText\" IS NULL)\nOR (\"SourceRecord\" IS NULL AND \"SourceVersion\" IS NULL AND \"OriginalText\" IS NOT NULL)");
                table.ForeignKey(
                    name: "FK_DraftFields_Drafts_WorkspaceId_DraftId",
                    columns: x => new { x.WorkspaceId, x.DraftId },
                    principalTable: "Drafts",
                    principalColumns: new[] { "WorkspaceId", "Id" },
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_DraftFields_ProfileFields_WorkspaceId_SourceRecord_SourceVe~",
                    columns: x => new { x.WorkspaceId, x.SourceRecord, x.SourceVersion, x.Key },
                    principalTable: "ProfileFields",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version", "Key" });
            });

        migrationBuilder.CreateTable(
            name: "DraftProposals",
            columns: table => new
            {
                WorkspaceId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DraftId = table.Column<Guid>(type: "uuid", nullable: false),
                Item = table.Column<Guid>(type: "uuid", nullable: false),
                Key = table.Column<string>(type: "text", nullable: false),
                SourceRecord = table.Column<Guid>(type: "uuid", nullable: false),
                SourceVersion = table.Column<int>(type: "integer", nullable: false),
                DraftVersion = table.Column<int>(type: "integer", nullable: false),
                Application = table.Column<Guid>(type: "uuid", nullable: false),
                JobVersion = table.Column<int>(type: "integer", nullable: false),
                DesignVersion = table.Column<int>(type: "integer", nullable: false),
                PolicyVersion = table.Column<int>(type: "integer", nullable: false),
                Actor = table.Column<string>(type: "text", nullable: false),
                Client = table.Column<string>(type: "text", nullable: false),
                GrantId = table.Column<Guid>(type: "uuid", nullable: true),
                GrantVersion = table.Column<int>(type: "integer", nullable: true),
                RequestId = table.Column<Guid>(type: "uuid", nullable: false),
                Fingerprint = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                Text = table.Column<string>(type: "character varying(5000)", maxLength: 5000, nullable: false),
                Reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                State = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                AppliedVersion = table.Column<int>(type: "integer", nullable: true),
                PreviousReplacement = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DraftProposals", x => new { x.WorkspaceId, x.Id });
                table.CheckConstraint("proposal_grant_pair", "(\"GrantId\" IS NULL) = (\"GrantVersion\" IS NULL)");
                table.CheckConstraint("proposal_state", "(\"State\" = 'Accepted') = (\"AppliedVersion\" IS NOT NULL)\nAND (\"AppliedVersion\" IS NOT NULL OR \"PreviousReplacement\" IS NULL)\nAND \"State\" IN ('Pending', 'Accepted', 'Rejected', 'Undone')");
                table.ForeignKey(
                    name: "FK_DraftProposals_ClientGrants_WorkspaceId_GrantId",
                    columns: x => new { x.WorkspaceId, x.GrantId },
                    principalTable: "ClientGrants",
                    principalColumns: new[] { "WorkspaceId", "Id" });
                table.ForeignKey(
                    name: "FK_DraftProposals_DraftFields_WorkspaceId_DraftId_Item_Key",
                    columns: x => new { x.WorkspaceId, x.DraftId, x.Item, x.Key },
                    principalTable: "DraftFields",
                    principalColumns: new[] { "WorkspaceId", "DraftId", "Item", "Key" });
                table.ForeignKey(
                    name: "FK_DraftProposals_ProfileFields_WorkspaceId_SourceRecord_Sourc~",
                    columns: x => new { x.WorkspaceId, x.SourceRecord, x.SourceVersion, x.Key },
                    principalTable: "ProfileFields",
                    principalColumns: new[] { "WorkspaceId", "Id", "Version", "Key" });
            });

        migrationBuilder.InsertData(
            table: "AspNetRoles",
            columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
            values: new object[,]
            {
                { "Admin", "Admin", "Admin", "ADMIN" },
                { "User", "User", "User", "USER" }
            });

        migrationBuilder.InsertData(
            table: "AspNetUsers",
            columns: new[] { "Id", "AccessFailedCount", "ConcurrencyStamp", "Email", "EmailConfirmed", "LockoutEnabled", "LockoutEnd", "NormalizedEmail", "NormalizedUserName", "PasswordHash", "PhoneNumber", "PhoneNumberConfirmed", "SecurityStamp", "TwoFactorEnabled", "UserName" },
            values: new object[] { "e7c502a9-33d0-4c7d-b738-bfae18fd9981", 0, "a372dd27-2e48-40cc-8caf-1db262365e14", "demo@user.com", true, true, null, "DEMO@USER.COM", "DEMO@USER.COM", "AQAAAAIAAYagAAAAELYsRr8rmNCXqjI9je/TfR+yYRGmzhqgiO7ycdSonmt+xK9xCwdvJAkfnTYpsPqkDA==", null, false, "752f2619-463b-423a-a10d-589628129832", false, "demo@user.com" });

        migrationBuilder.InsertData(
            table: "PublishedResume",
            columns: new[] { "Id", "Bundle", "PublicationId", "RevisionId" },
            values: new object[] { 1, "{\"formatVersion\":1,\"document\":{\"root\":{\"handle\":\"part-69\",\"role\":\"Document\",\"children\":[{\"handle\":\"part-68\",\"role\":\"Page\",\"children\":[{\"handle\":\"public-identity\",\"role\":\"Header\",\"children\":[{\"handle\":\"part-1\",\"role\":\"Heading\",\"children\":[],\"text\":\"Sai Vineeth Tallapudi\",\"level\":1,\"presentation\":\"DisplayHeading\",\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"serif\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":2.85,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":500},\"LineHeight\":{\"$type\":\"number\",\"value\":1.2}}},{\"handle\":\"part-3\",\"role\":\"Detail\",\"children\":[],\"text\":\"Full Stack Developer \\u0026 FinTech Systems Architect\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"BodySize\":{\"$type\":\"length\",\"value\":1.125,\"unit\":2},\"BodyWeight\":{\"$type\":\"number\",\"value\":600}}},{\"handle\":\"part-4\",\"role\":\"Detail\",\"children\":[],\"text\":\"Hyderabad, India\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"}}},{\"handle\":\"part-11\",\"role\":\"Group\",\"children\":[{\"handle\":\"part-8\",\"role\":\"Link\",\"children\":[],\"text\":\"Accounting Companion\",\"link\":\"link-1\",\"style\":{\"LinkColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"BodyWeight\":{\"$type\":\"number\",\"value\":600}}},{\"handle\":\"part-9\",\"role\":\"Link\",\"children\":[],\"text\":\"GitHub\",\"link\":\"link-2\",\"style\":{\"LinkColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"BodyWeight\":{\"$type\":\"number\",\"value\":600}}},{\"handle\":\"part-10\",\"role\":\"Link\",\"children\":[],\"text\":\"LinkedIn\",\"link\":\"link-3\",\"style\":{\"LinkColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"BodyWeight\":{\"$type\":\"number\",\"value\":600}}}],\"presentation\":\"WrappingRow\",\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.85,\"unit\":2}}}],\"presentation\":\"RuledBlock\",\"style\":{\"RuleColor\":{\"$type\":\"color\",\"hex\":\"#ABC1B6\"},\"ItemGap\":{\"$type\":\"length\",\"value\":0.32,\"unit\":2},\"RuleWidth\":{\"$type\":\"length\",\"value\":0.065,\"unit\":2}}},{\"handle\":\"part-6\",\"role\":\"Section\",\"children\":[{\"handle\":\"part-2\",\"role\":\"Heading\",\"children\":[],\"text\":\"Summary\",\"level\":2,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"serif\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1.52,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":600},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-5\",\"role\":\"Text\",\"children\":[],\"text\":\"I founded Accounting Companion and created TallyConnector. I build .NET tools that let developers query accounting records, reconcile ledgers and sync Tally data with SQL databases. My approach draws on three years of audit and tax work.\",\"style\":{}}],\"style\":{\"SectionGap\":{\"$type\":\"length\",\"value\":0.72,\"unit\":2}}},{\"handle\":\"public-columns\",\"role\":\"Columns\",\"children\":[{\"handle\":\"public-main\",\"role\":\"Column\",\"children\":[{\"handle\":\"part-35\",\"role\":\"Section\",\"children\":[{\"handle\":\"part-20\",\"role\":\"Heading\",\"children\":[],\"text\":\"Experience\",\"level\":2,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"serif\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1.52,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":600},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-21-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-21\",\"role\":\"Heading\",\"children\":[],\"text\":\"Founder \\u0026 Principal Full-Stack Architect\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-21-metadata\",\"role\":\"Group\",\"children\":[{\"handle\":\"part-22\",\"role\":\"Detail\",\"children\":[],\"text\":\"Accounting Companion\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}},{\"handle\":\"part-23\",\"role\":\"Date\",\"children\":[],\"text\":\"Apr 2022 \\u2013 Present\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}}],\"presentation\":\"DateRow\",\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.58,\"unit\":2}}},{\"handle\":\"part-25\",\"role\":\"Text\",\"children\":[],\"text\":\"Built local accounting tools for developers and auditors. Designed a query system that retrieves only the requested Tally fields, reducing XML payloads by 95%.\",\"style\":{}}],\"presentation\":\"Record\",\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}},{\"handle\":\"part-26-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-26\",\"role\":\"Heading\",\"children\":[],\"text\":\"Independent Full-Stack Developer \\u0026 FinTech Systems Consultant\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-26-metadata\",\"role\":\"Group\",\"children\":[{\"handle\":\"part-27\",\"role\":\"Detail\",\"children\":[],\"text\":\"Upwork \\u0026 direct clients\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}},{\"handle\":\"part-28\",\"role\":\"Date\",\"children\":[],\"text\":\"Apr 2021 \\u2013 Present\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}}],\"presentation\":\"DateRow\",\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.58,\"unit\":2}}},{\"handle\":\"part-30\",\"role\":\"Text\",\"children\":[],\"text\":\"Delivered 33\\u002B client projects, including Saudi e-invoicing software and two-way ERP integrations built with Django and React.\",\"style\":{}}],\"presentation\":\"Record\",\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}},{\"handle\":\"part-31-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-31\",\"role\":\"Heading\",\"children\":[],\"text\":\"CA Articled Assistant\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-31-metadata\",\"role\":\"Group\",\"children\":[{\"handle\":\"part-32\",\"role\":\"Detail\",\"children\":[],\"text\":\"N Tatia \\u0026 Associates\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}},{\"handle\":\"part-33\",\"role\":\"Date\",\"children\":[],\"text\":\"Jul 2017 \\u2013 Jul 2020\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}}],\"presentation\":\"DateRow\",\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.58,\"unit\":2}}},{\"handle\":\"part-34\",\"role\":\"Text\",\"children\":[],\"text\":\"Conducted statutory, internal and tax audits. Automated audit schedules and GST reconciliation with Excel VBA, cutting preparation time by over 60%.\",\"style\":{}}],\"presentation\":\"Record\",\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}}],\"style\":{\"SectionGap\":{\"$type\":\"length\",\"value\":0.72,\"unit\":2}}},{\"handle\":\"part-48\",\"role\":\"Section\",\"children\":[{\"handle\":\"part-36\",\"role\":\"Heading\",\"children\":[],\"text\":\"Projects\",\"level\":2,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"serif\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1.52,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":600},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-37-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-37\",\"role\":\"Heading\",\"children\":[],\"text\":\"TallyConnector\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-38\",\"role\":\"Link\",\"children\":[],\"text\":\"TallyConnector on GitHub\",\"link\":\"link-4\",\"style\":{\"LinkColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"}}},{\"handle\":\"part-39\",\"role\":\"Text\",\"children\":[],\"text\":\"Created an open-source .NET SDK that maps TallyPrime and Tally ERP 9 XML responses to typed C# models. Roslyn source generators produce TDL reports and XML serializers at build time.\",\"style\":{}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}},{\"handle\":\"part-40-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-40\",\"role\":\"Heading\",\"children\":[],\"text\":\"Tally Companion (TACOM)\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-41\",\"role\":\"Link\",\"children\":[],\"text\":\"Tally Companion website\",\"link\":\"link-5\",\"style\":{\"LinkColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"}}},{\"handle\":\"part-42\",\"role\":\"Text\",\"children\":[],\"text\":\"Built a local REST API and an MCP server with 27 tools for querying financial records and auditing trial balances without sending books off the device.\",\"style\":{}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}},{\"handle\":\"part-43-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-43\",\"role\":\"Heading\",\"children\":[],\"text\":\"SyncTally\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-44\",\"role\":\"Link\",\"children\":[],\"text\":\"SyncTally website\",\"link\":\"link-6\",\"style\":{\"LinkColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"}}},{\"handle\":\"part-45\",\"role\":\"Text\",\"children\":[],\"text\":\"Built an incremental sync engine that copies over 1,000 records per second from Tally to PostgreSQL, SQL Server, MySQL or SQLite.\",\"style\":{}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}},{\"handle\":\"part-46-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-46\",\"role\":\"Heading\",\"children\":[],\"text\":\"ERPNextDotNet and developer extensions\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-47\",\"role\":\"Text\",\"children\":[],\"text\":\"Built a .NET client for the ERPNext REST API and VS Code extensions for TDL and Frappe developers.\",\"style\":{}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}}],\"style\":{\"SectionGap\":{\"$type\":\"length\",\"value\":0.72,\"unit\":2}}}],\"weight\":2,\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":1.65,\"unit\":2}}},{\"handle\":\"public-supporting\",\"role\":\"Sidebar\",\"children\":[{\"handle\":\"part-19\",\"role\":\"Section\",\"children\":[{\"handle\":\"part-12\",\"role\":\"Heading\",\"children\":[],\"text\":\"Skills\",\"level\":2,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"serif\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1.52,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":600},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-13-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-13\",\"role\":\"Heading\",\"children\":[],\"text\":\"Languages and backend\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-14\",\"role\":\"Text\",\"children\":[],\"text\":\"C#, Python, TypeScript, SQL, TDL, .NET, ASP.NET Core, Entity Framework Core, Django\",\"style\":{}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}},{\"handle\":\"part-15-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-15\",\"role\":\"Heading\",\"children\":[],\"text\":\"Web, desktop and mobile\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-16\",\"role\":\"Text\",\"children\":[],\"text\":\"Angular, React, WinUI 3, WPF, Electron, .NET MAUI, Flutter\",\"style\":{}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}},{\"handle\":\"part-17-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-17\",\"role\":\"Heading\",\"children\":[],\"text\":\"Data and accounting\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-18\",\"role\":\"Text\",\"children\":[],\"text\":\"PostgreSQL, SQL Server, MySQL, SQLite, Power BI, TallyPrime, ERPNext, GST, ZATCA e-invoicing\",\"style\":{}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}}],\"style\":{\"SectionGap\":{\"$type\":\"length\",\"value\":0.72,\"unit\":2}}},{\"handle\":\"part-51\",\"role\":\"Section\",\"children\":[{\"handle\":\"part-49\",\"role\":\"Heading\",\"children\":[],\"text\":\"Achievements\",\"level\":2,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"serif\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1.52,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":600},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-50\",\"role\":\"Text\",\"children\":[],\"text\":\"TallyConnector packages have been downloaded more than 24,000 times on NuGet.\",\"style\":{}}],\"style\":{\"SectionGap\":{\"$type\":\"length\",\"value\":0.72,\"unit\":2}}},{\"handle\":\"part-62\",\"role\":\"Section\",\"children\":[{\"handle\":\"part-52\",\"role\":\"Heading\",\"children\":[],\"text\":\"Certifications\",\"level\":2,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"serif\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1.52,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":600},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-53-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-53\",\"role\":\"Heading\",\"children\":[],\"text\":\"Financial Business Accounting and MIS Reports\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-54\",\"role\":\"Detail\",\"children\":[],\"text\":\"Issuer: Tally Education and Distribution Services Pvt. Ltd.\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}},{\"handle\":\"part-55\",\"role\":\"Detail\",\"children\":[],\"text\":\"Issued: 2024-05\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}},{\"handle\":\"part-56-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-56\",\"role\":\"Heading\",\"children\":[],\"text\":\"Google IT Automation with Python Professional Certificate\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-57\",\"role\":\"Detail\",\"children\":[],\"text\":\"Issuer: Google\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}},{\"handle\":\"part-58\",\"role\":\"Detail\",\"children\":[],\"text\":\"Issued: 2020-09\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}},{\"handle\":\"part-59-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-59\",\"role\":\"Heading\",\"children\":[],\"text\":\"Getting Started with Google Gemini API\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-60\",\"role\":\"Detail\",\"children\":[],\"text\":\"Issuer: Google DeepMind\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}},{\"handle\":\"part-61\",\"role\":\"Detail\",\"children\":[],\"text\":\"Issued: 2026-05\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}}],\"style\":{\"SectionGap\":{\"$type\":\"length\",\"value\":0.72,\"unit\":2}}},{\"handle\":\"part-67\",\"role\":\"Section\",\"children\":[{\"handle\":\"part-63\",\"role\":\"Heading\",\"children\":[],\"text\":\"Education\",\"level\":2,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#12604E\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"serif\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1.52,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":600},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-64-entry\",\"role\":\"Article\",\"children\":[{\"handle\":\"part-64\",\"role\":\"Heading\",\"children\":[],\"text\":\"CA IPCC \\u0026 3-Year Audit Articleship\",\"level\":3,\"style\":{\"HeadingColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"HeadingFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"HeadingSize\":{\"$type\":\"length\",\"value\":1,\"unit\":2},\"HeadingWeight\":{\"$type\":\"number\",\"value\":650},\"LineHeight\":{\"$type\":\"number\",\"value\":1.25}}},{\"handle\":\"part-65\",\"role\":\"Detail\",\"children\":[],\"text\":\"Institution: The Institute of Chartered Accountants of India (ICAI)\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}},{\"handle\":\"part-66\",\"role\":\"Detail\",\"children\":[],\"text\":\"2017 - 2020\",\"style\":{\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#435951\"},\"BodySize\":{\"$type\":\"length\",\"value\":0.84,\"unit\":2}}}],\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":0.24,\"unit\":2}}}],\"style\":{\"SectionGap\":{\"$type\":\"length\",\"value\":0.72,\"unit\":2}}}],\"weight\":1,\"style\":{\"ItemGap\":{\"$type\":\"length\",\"value\":1.65,\"unit\":2}}}],\"style\":{\"ColumnGap\":{\"$type\":\"length\",\"value\":2.35,\"unit\":2}}}],\"style\":{\"Surface\":{\"$type\":\"color\",\"hex\":\"#FFFFFF\"},\"BodyColor\":{\"$type\":\"color\",\"hex\":\"#172E28\"},\"BodyFont\":{\"$type\":\"font\",\"face\":{\"id\":\"sans\",\"version\":1}},\"BodySize\":{\"$type\":\"length\",\"value\":0.96,\"unit\":2},\"LineHeight\":{\"$type\":\"number\",\"value\":1.52},\"ItemGap\":{\"$type\":\"length\",\"value\":1.55,\"unit\":2}}}],\"style\":{}},\"page\":{\"MarginTop\":{\"$type\":\"length\",\"value\":1.4,\"unit\":2},\"MarginRight\":{\"$type\":\"length\",\"value\":1.4,\"unit\":2},\"MarginBottom\":{\"$type\":\"length\",\"value\":1.4,\"unit\":2},\"MarginLeft\":{\"$type\":\"length\",\"value\":1.4,\"unit\":2}},\"destinations\":[{\"handle\":\"link-1\",\"destination\":\"https://accountingcompanion.com/\"},{\"handle\":\"link-2\",\"destination\":\"https://github.com/saivineeth100\"},{\"handle\":\"link-3\",\"destination\":\"https://www.linkedin.com/in/saivineeth/\"},{\"handle\":\"link-4\",\"destination\":\"https://github.com/Accounting-Companion/TallyConnector\"},{\"handle\":\"link-5\",\"destination\":\"https://tacom.accountingcompanion.com/\"},{\"handle\":\"link-6\",\"destination\":\"https://synctally.accountingcompanion.com/\"}]}}", null, null });

        migrationBuilder.InsertData(
            table: "AspNetUserRoles",
            columns: new[] { "RoleId", "UserId" },
            values: new object[] { "User", "e7c502a9-33d0-4c7d-b738-bfae18fd9981" });

        migrationBuilder.InsertData(
            table: "Workspaces",
            columns: new[] { "Id", "OwnerId", "PolicyVersion" },
            values: new object[] { new Guid("11a4f616-a05c-48e5-86b8-33ed129ef220"), "e7c502a9-33d0-4c7d-b738-bfae18fd9981", 1 });

        migrationBuilder.CreateIndex(
            name: "IX_AspNetRoleClaims_RoleId",
            table: "AspNetRoleClaims",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "RoleNameIndex",
            table: "AspNetRoles",
            column: "NormalizedName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserClaims_UserId",
            table: "AspNetUserClaims",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserLogins_UserId",
            table: "AspNetUserLogins",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_AspNetUserRoles_RoleId",
            table: "AspNetUserRoles",
            column: "RoleId");

        migrationBuilder.CreateIndex(
            name: "EmailIndex",
            table: "AspNetUsers",
            column: "NormalizedEmail");

        migrationBuilder.CreateIndex(
            name: "UserNameIndex",
            table: "AspNetUsers",
            column: "NormalizedUserName",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DistributionLinks_Reference",
            table: "DistributionLinks",
            column: "Reference",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DistributionLinks_WorkspaceId_Distribution_Slot",
            table: "DistributionLinks",
            columns: new[] { "WorkspaceId", "Distribution", "Slot" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DraftDesignVersions_WorkspaceId_DraftId_SavedDraftVersion",
            table: "DraftDesignVersions",
            columns: new[] { "WorkspaceId", "DraftId", "SavedDraftVersion" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DraftFields_WorkspaceId_DraftId_Position",
            table: "DraftFields",
            columns: new[] { "WorkspaceId", "DraftId", "Position" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DraftFields_WorkspaceId_SourceRecord_SourceVersion_Key",
            table: "DraftFields",
            columns: new[] { "WorkspaceId", "SourceRecord", "SourceVersion", "Key" });

        migrationBuilder.CreateIndex(
            name: "IX_DraftPlacements_WorkspaceId_DraftId_DesignVersion_Item",
            table: "DraftPlacements",
            columns: new[] { "WorkspaceId", "DraftId", "DesignVersion", "Item" });

        migrationBuilder.CreateIndex(
            name: "IX_DraftProposals_WorkspaceId_Actor_Client_RequestId",
            table: "DraftProposals",
            columns: new[] { "WorkspaceId", "Actor", "Client", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DraftProposals_WorkspaceId_DraftId_Item_Key",
            table: "DraftProposals",
            columns: new[] { "WorkspaceId", "DraftId", "Item", "Key" });

        migrationBuilder.CreateIndex(
            name: "IX_DraftProposals_WorkspaceId_GrantId",
            table: "DraftProposals",
            columns: new[] { "WorkspaceId", "GrantId" });

        migrationBuilder.CreateIndex(
            name: "IX_DraftProposals_WorkspaceId_SourceRecord_SourceVersion_Key",
            table: "DraftProposals",
            columns: new[] { "WorkspaceId", "SourceRecord", "SourceVersion", "Key" });

        migrationBuilder.CreateIndex(
            name: "IX_Drafts_WorkspaceId_Application_ApplicationVersion",
            table: "Drafts",
            columns: new[] { "WorkspaceId", "Application", "ApplicationVersion" });

        migrationBuilder.CreateIndex(
            name: "IX_Drafts_WorkspaceId_Id_DesignVersion",
            table: "Drafts",
            columns: new[] { "WorkspaceId", "Id", "DesignVersion" });

        migrationBuilder.CreateIndex(
            name: "IX_Drafts_WorkspaceId_Parent",
            table: "Drafts",
            columns: new[] { "WorkspaceId", "Parent" });

        migrationBuilder.CreateIndex(
            name: "IX_Drafts_WorkspaceId_StartingRevision",
            table: "Drafts",
            columns: new[] { "WorkspaceId", "StartingRevision" });

        migrationBuilder.CreateIndex(
            name: "IX_EvidenceVersions_WorkspaceId_RequestId",
            table: "EvidenceVersions",
            columns: new[] { "WorkspaceId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_JobVersions_WorkspaceId_RequestId",
            table: "JobVersions",
            columns: new[] { "WorkspaceId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ProfileRecords_WorkspaceId_ParentId",
            table: "ProfileRecords",
            columns: new[] { "WorkspaceId", "ParentId" });

        migrationBuilder.CreateIndex(
            name: "IX_ProfileVersions_WorkspaceId_Client_RequestId",
            table: "ProfileVersions",
            columns: new[] { "WorkspaceId", "Client", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Receipts_WorkspaceId_Actor_Client_Operation_Key",
            table: "Receipts",
            columns: new[] { "WorkspaceId", "Actor", "Client", "Operation", "Key" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ResumeDistributions_PdfJob",
            table: "ResumeDistributions",
            column: "PdfJob",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ResumeDistributions_Reference",
            table: "ResumeDistributions",
            column: "Reference",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ResumeDistributions_WorkspaceId_Revision",
            table: "ResumeDistributions",
            columns: new[] { "WorkspaceId", "Revision" });

        migrationBuilder.CreateIndex(
            name: "IX_ResumeRevisions_WorkspaceId_DraftId_DesignVersion",
            table: "ResumeRevisions",
            columns: new[] { "WorkspaceId", "DraftId", "DesignVersion" });

        migrationBuilder.CreateIndex(
            name: "IX_ResumeRevisions_WorkspaceId_DraftId_Number",
            table: "ResumeRevisions",
            columns: new[] { "WorkspaceId", "DraftId", "Number" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ResumeRevisions_WorkspaceId_RequestId",
            table: "ResumeRevisions",
            columns: new[] { "WorkspaceId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_RevisionSources_WorkspaceId_Record_RevisionId",
            table: "RevisionSources",
            columns: new[] { "WorkspaceId", "Record", "RevisionId" });

        migrationBuilder.CreateIndex(
            name: "IX_RevisionSources_WorkspaceId_Record_SourceVersion_Field",
            table: "RevisionSources",
            columns: new[] { "WorkspaceId", "Record", "SourceVersion", "Field" });

        migrationBuilder.CreateIndex(
            name: "IX_Sessions_UserId",
            table: "Sessions",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_TagLinks_WorkspaceId_Record",
            table: "TagLinks",
            columns: new[] { "WorkspaceId", "Record" });

        migrationBuilder.CreateIndex(
            name: "IX_VocabularyVersions_WorkspaceId_RequestId",
            table: "VocabularyVersions",
            columns: new[] { "WorkspaceId", "RequestId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_WordingOptions_WorkspaceId_Record_Key_Id",
            table: "WordingOptions",
            columns: new[] { "WorkspaceId", "Record", "Key", "Id" });

        migrationBuilder.CreateIndex(
            name: "IX_WordingOptions_WorkspaceId_Record_SourceVersion_Key",
            table: "WordingOptions",
            columns: new[] { "WorkspaceId", "Record", "SourceVersion", "Key" });

        migrationBuilder.CreateIndex(
            name: "IX_Work_WorkspaceId_State_Available",
            table: "Work",
            columns: new[] { "WorkspaceId", "State", "Available" });

        migrationBuilder.CreateIndex(
            name: "IX_Workspaces_OwnerId",
            table: "Workspaces",
            column: "OwnerId",
            unique: true);

        migrationBuilder.AddForeignKey(
            name: "FK_DistributionLinks_ResumeDistributions_WorkspaceId_Distribut~",
            table: "DistributionLinks",
            columns: new[] { "WorkspaceId", "Distribution" },
            principalTable: "ResumeDistributions",
            principalColumns: new[] { "WorkspaceId", "Id" });

        migrationBuilder.AddForeignKey(
            name: "FK_DraftDesignVersions_Drafts_WorkspaceId_DraftId",
            table: "DraftDesignVersions",
            columns: new[] { "WorkspaceId", "DraftId" },
            principalTable: "Drafts",
            principalColumns: new[] { "WorkspaceId", "Id" },
            onDelete: ReferentialAction.Cascade);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_Workspaces_AspNetUsers_OwnerId",
            table: "Workspaces");

        migrationBuilder.DropForeignKey(
            name: "FK_Drafts_Workspaces_WorkspaceId",
            table: "Drafts");

        migrationBuilder.DropForeignKey(
            name: "FK_JobVersions_Workspaces_WorkspaceId",
            table: "JobVersions");

        migrationBuilder.DropForeignKey(
            name: "FK_DraftDesignVersions_Drafts_WorkspaceId_DraftId",
            table: "DraftDesignVersions");

        migrationBuilder.DropTable(
            name: "AspNetRoleClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserClaims");

        migrationBuilder.DropTable(
            name: "AspNetUserLogins");

        migrationBuilder.DropTable(
            name: "AspNetUserRoles");

        migrationBuilder.DropTable(
            name: "AspNetUserTokens");

        migrationBuilder.DropTable(
            name: "Audits");

        migrationBuilder.DropTable(
            name: "CustomComponentVersions");

        migrationBuilder.DropTable(
            name: "Defaults");

        migrationBuilder.DropTable(
            name: "DesignLibraryVersions");

        migrationBuilder.DropTable(
            name: "DistributionLinks");

        migrationBuilder.DropTable(
            name: "DraftPlacements");

        migrationBuilder.DropTable(
            name: "DraftProposals");

        migrationBuilder.DropTable(
            name: "EvidenceVersions");

        migrationBuilder.DropTable(
            name: "PublishedResume");

        migrationBuilder.DropTable(
            name: "RevisionSources");

        migrationBuilder.DropTable(
            name: "RoleChanges");

        migrationBuilder.DropTable(
            name: "Sessions");

        migrationBuilder.DropTable(
            name: "TagLinks");

        migrationBuilder.DropTable(
            name: "WordingOptions");

        migrationBuilder.DropTable(
            name: "Work");

        migrationBuilder.DropTable(
            name: "AspNetRoles");

        migrationBuilder.DropTable(
            name: "ResumeDistributions");

        migrationBuilder.DropTable(
            name: "ClientGrants");

        migrationBuilder.DropTable(
            name: "DraftFields");

        migrationBuilder.DropTable(
            name: "TagTerms");

        migrationBuilder.DropTable(
            name: "Events");

        migrationBuilder.DropTable(
            name: "ProfileFields");

        migrationBuilder.DropTable(
            name: "VocabularyVersions");

        migrationBuilder.DropTable(
            name: "Receipts");

        migrationBuilder.DropTable(
            name: "ProfileVersions");

        migrationBuilder.DropTable(
            name: "ProfileRecords");

        migrationBuilder.DropTable(
            name: "AspNetUsers");

        migrationBuilder.DropTable(
            name: "Workspaces");

        migrationBuilder.DropTable(
            name: "Drafts");

        migrationBuilder.DropTable(
            name: "JobVersions");

        migrationBuilder.DropTable(
            name: "ResumeRevisions");

        migrationBuilder.DropTable(
            name: "DraftDesignVersions");
    }
}
