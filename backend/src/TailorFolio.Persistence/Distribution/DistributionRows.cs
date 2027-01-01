using TailorFolio.Persistence.Drafts;

namespace TailorFolio.Persistence.Distribution;

internal static class DistributionRows
{
    internal static void ConfigureDistributions(this ModelBuilder builder)
    {
        var shares = builder.Entity<DistributionRow>().ToTable("ResumeDistributions", table =>
        {
            table.HasCheckConstraint("distribution_pdf_ready_requires_job", """NOT "PdfReady" OR "PdfJob" IS NOT NULL""");
            table.HasCheckConstraint("distribution_measurement_versions", """
                "MeasurementRequested" BETWEEN 0 AND 31
                AND ("MeasurementPolicyVersion" IS NULL OR ("MeasurementPolicyVersion" > 0 AND "MeasurementRequested" <> 0))
                AND (NOT "PrivateExport" OR "MeasurementRequested" = 0)
                AND (("MeasurementDisabledAt" IS NULL AND "CollectionVersion" = 1)
                     OR ("MeasurementDisabledAt" IS NOT NULL AND "CollectionVersion" = 2 AND "MeasurementRequested" <> 0))
                """);
        });
        shares.Property(row => row.CollectionVersion).HasDefaultValue(1);
        shares.HasKey(row => new { row.WorkspaceId, row.Id });
        shares.HasIndex(row => row.Reference).IsUnique();
        shares.HasIndex(row => row.PdfJob).IsUnique();
        shares.Property(row => row.Reference).HasMaxLength(64);
        shares.Property(row => row.Bundle).HasColumnType("jsonb");
        shares.Property(row => row.AllowPdfDownload).HasDefaultValue(false);
        shares.Property(row => row.PdfReady).HasDefaultValue(false);
        shares.Property(row => row.PrivateExport).HasDefaultValue(false);
        shares.HasOne<RevisionRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, Id = row.Revision }).OnDelete(DeleteBehavior.NoAction);

        var links = builder.Entity<DistributionLinkRow>().ToTable("DistributionLinks", table =>
            table.HasCheckConstraint("distribution_link_reference_mode", """
                ("Mode" = 'Unmeasured') = ("Reference" IS NOT NULL)
                AND "Mode" IN ('Direct', 'Unmeasured', 'Disabled')
                """));
        links.HasKey(row => new { row.WorkspaceId, row.Distribution, row.Occurrence });
        links.HasIndex(row => new { row.WorkspaceId, row.Distribution, row.Slot }).IsUnique();
        links.HasIndex(row => row.Reference).IsUnique();
        links.Property(row => row.Slot).HasMaxLength(64);
        links.Property(row => row.Reference).HasMaxLength(64);
        links.Property(row => row.Mode).HasConversion<string>().HasMaxLength(16);
        links.HasOne<DistributionRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, Id = row.Distribution }).OnDelete(DeleteBehavior.NoAction);

        var requests = builder.Entity<WebPageRequest>().ToTable("WebPageRequests", table =>
        {
            table.HasCheckConstraint("web_page_request_retention",
                """ "ObservedAt" < "DetailUntil" AND "DetailUntil" <= "AggregateUntil" """);
            table.HasCheckConstraint("web_page_visibility_window", """
                "VisibleAt" IS NULL OR
                    ("VisibleAt" >= "ObservedAt" + interval '1 second' AND "VisibleAt" < "DetailUntil")
                """);
            table.HasCheckConstraint("web_page_pixel_window",
                """ "PixelAt" IS NULL OR ("PixelAt" >= "ObservedAt" AND "PixelAt" < "DetailUntil") """);
        });
        requests.HasKey(row => new { row.WorkspaceId, row.Distribution, row.Navigation });
        requests.HasIndex(row => row.DetailUntil);
        requests.HasOne<DistributionRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, Id = row.Distribution }).OnDelete(DeleteBehavior.Cascade);

        var linkRequests = builder.Entity<WebLinkRequest>().ToTable("WebLinkRequests", table =>
            table.HasCheckConstraint("web_link_request_retention",
                """ "ObservedAt" < "DetailUntil" AND "DetailUntil" <= "AggregateUntil" """));
        linkRequests.HasKey(row => new { row.WorkspaceId, row.Distribution, row.Occurrence, row.Intent });
        linkRequests.HasIndex(row => row.DetailUntil);
        linkRequests.HasIndex(row => row.ObservedAt).HasFilter(""" "Pending" """);
        linkRequests.Property(row => row.Pending).HasDefaultValue(false);
        // Send false explicitly. RETURNING a generated value would require recipient read access to events.
        linkRequests.Property(row => row.FromPdf).HasDefaultValue(false).ValueGeneratedNever();
        builder.Entity<CurrentWebLink>().HasNoKey().ToView("worker_measurement_links", "public");
        linkRequests.HasOne<DistributionLinkRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, row.Distribution, row.Occurrence }).OnDelete(DeleteBehavior.Cascade);

        var viewers = builder.Entity<PdfViewerRequest>().ToTable("PdfViewerRequests", table =>
            table.HasCheckConstraint("pdf_viewer_request_retention",
                """ "ObservedAt" < "DetailUntil" AND "DetailUntil" <= "AggregateUntil" """));
        viewers.HasKey(row => new { row.WorkspaceId, row.Distribution, row.Session });
        viewers.HasIndex(row => row.DetailUntil);
        viewers.HasOne<DistributionRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, Id = row.Distribution }).OnDelete(DeleteBehavior.Cascade);

        var downloads = builder.Entity<PdfDownloadRequest>().ToTable("PdfDownloadRequests", table =>
            table.HasCheckConstraint("pdf_download_request_retention",
                """ "ObservedAt" < "DetailUntil" AND "DetailUntil" <= "AggregateUntil" """));
        downloads.HasKey(row => new { row.WorkspaceId, row.Distribution, row.Intent });
        downloads.HasIndex(row => row.DetailUntil);
        downloads.HasOne<DistributionRow>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, Id = row.Distribution }).OnDelete(DeleteBehavior.Cascade);

        var viewerPages = builder.Entity<PdfViewerPage>().ToTable("PdfViewerPages", table =>
            table.HasCheckConstraint("pdf_viewer_page_number", """ "Page" >= 1 """));
        viewerPages.HasKey(row => new { row.WorkspaceId, row.Distribution, row.Session, row.Page });
        viewerPages.HasOne<PdfViewerRequest>().WithMany()
            .HasForeignKey(row => new { row.WorkspaceId, row.Distribution, row.Session }).OnDelete(DeleteBehavior.Cascade);

        var published = builder.Entity<PublishedResume>().ToTable("PublishedResume", table =>
            table.HasCheckConstraint("published_resume_site_root", $"\"Id\" = {PublishedResume.Homepage}"));
        published.Property(row => row.Id).ValueGeneratedNever();
        published.Property(row => row.Bundle).HasColumnType("jsonb");
    }
}
