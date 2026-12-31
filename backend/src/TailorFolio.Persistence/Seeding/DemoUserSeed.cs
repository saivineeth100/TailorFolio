using Microsoft.AspNetCore.Identity;
using TailorFolio.Persistence.Identity;

namespace TailorFolio.Persistence.Seeding;

public static class DemoUserSeed
{
    public static readonly Guid Team = Guid.Parse("86b7e456-4932-47ef-ac2e-02f4bf654941");
    public const string Administrator = "fe41944b-47b9-430f-ad9a-285fc872ea41";
    public const string Editor = "08ee4606-e0a0-4e91-8dfc-7585bfb21a32";
    public const string Reviewer = "42246d6c-26a8-448b-99cc-a578561aa718";
    public const string Viewer = "92111a73-0c16-4ab6-b270-e2df8ce3b7cf";

    public static bool PublicAccount(string id) =>
        id is AccountContext.SharedEditorId or Administrator or Editor or Reviewer or Viewer;

    // Fixed Identity values keep the model stable across builds. This public login has no admin privileges.
    internal static void Configure(ModelBuilder builder)
    {
        const string email = "demo@user.com";
        const string id = AccountContext.SharedEditorId;
        builder.Entity<IdentityUser>().HasData(new IdentityUser(email)
        {
            Id = id,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            EmailConfirmed = true,
            LockoutEnabled = true,
            ConcurrencyStamp = "d6e25877-9d30-4cfc-9272-722ff3c91ed7",
            SecurityStamp = "850da588-cbb5-48d5-a603-ba5ae84e2860",
            PasswordHash = "AQAAAAIAAYagAAAAEDj3585YNc1Re/Xmo9lIBM8i85lujMy+heAQ3xwMgtQrjlo9FDo4i99k6n4/vYacPw=="
        });
        builder.Entity<IdentityUserRole<string>>().HasData(new IdentityUserRole<string> { UserId = id, RoleId = "User" });
        builder.Entity<Workspace>().HasData(new Workspace(Guid.Parse("11a4f616-a05c-48e5-86b8-33ed129ef220"), id, 1));

        // These logins have no site-wide administration privileges.
        builder.Entity<Workspace>().HasData(new Workspace(Team, Administrator, 1) { Name = "TailorFolio Studio" });
        builder.Entity<WorkspaceMember>().HasData(
            new WorkspaceMember(Team, Editor, "Editor"),
            new WorkspaceMember(Team, Reviewer, "Reviewer"),
            new WorkspaceMember(Team, Viewer, "Viewer"),
            new WorkspaceMember(Team, id, "Editor"));
        Login(builder, Administrator, "admin@example.test",
            "b7b53aaf-c7d1-4ef6-bd1c-7715491fb2fa", "859005bf-4c79-44a4-b6c3-0604be3bde83",
            "AQAAAAIAAYagAAAAEEvAcNN4Lk46u/wtjQTGZ6NXW0DYcTWuGPX/ViCAMbxD+xlUKRM8kVsWxVtLJFt8MA==");
        Login(builder, Editor, "editor@example.test",
            "972d6969-74e3-4652-8010-9f855f5301a7", "fec8b332-4f8d-42b5-848d-19bb7728d7e5",
            "AQAAAAIAAYagAAAAEDlkii3xGPJq1120vyQ6sDs/rbeUP5rz6TpnNsxkIA7GMsacVsVNs1KKU3D07BsO9Q==");
        Login(builder, Reviewer, "reviewer@example.test",
            "78523b5f-3cd7-4d11-bdd0-7a4e9a685e88", "4e06caab-6a27-4d73-a4b6-fd0395ef2f07",
            "AQAAAAIAAYagAAAAENM5IqkQEqc02LekTaCJFVlFDmwa0unpfwEvp6fvijfPdyKi8qnZKEio0CnohMskkw==");
        Login(builder, Viewer, "viewer@example.test",
            "66e35c45-e047-4893-a991-60320fcd41a9", "0601182a-e636-4077-9245-bedf01356e8f",
            "AQAAAAIAAYagAAAAEE4iBhMzQCehNj3+rwXdhkqL8dt9QRbvAd5Aua6I0L4/i2hJMRguGrAmS2MaL+5IzA==");
    }

    private static void Login(ModelBuilder builder, string id, string email, string concurrency, string security, string hash)
    {
        builder.Entity<IdentityUser>().HasData(new IdentityUser(email)
        {
            Id = id,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            EmailConfirmed = true,
            LockoutEnabled = true,
            ConcurrencyStamp = concurrency,
            SecurityStamp = security,
            PasswordHash = hash
        });
        builder.Entity<IdentityUserRole<string>>().HasData(new IdentityUserRole<string> { UserId = id, RoleId = "User" });
    }
}
