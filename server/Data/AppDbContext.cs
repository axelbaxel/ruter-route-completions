using Microsoft.EntityFrameworkCore;
using server.Data.Entities;

namespace server.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<TransitLine> TransitLines => Set<TransitLine>();
    public DbSet<RoutePattern> RoutePatterns => Set<RoutePattern>();
    public DbSet<Stop> Stops => Set<Stop>();
    public DbSet<PatternStop> PatternStops => Set<PatternStop>();
    public DbSet<RouteSegment> RouteSegments => Set<RouteSegment>();
    public DbSet<UserSegmentCompletion> UserSegmentCompletions => Set<UserSegmentCompletion>();
    public DbSet<UserTripLog> UserTripLogs => Set<UserTripLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.HasPostgresExtension("postgis");

        modelBuilder.Entity<TransitLine>(entity =>
        {
            entity.HasIndex(e => e.GtfsRouteId).IsUnique();
            entity.HasIndex(e => e.Mode);
        });

        modelBuilder.Entity<RoutePattern>(entity =>
        {
            entity.HasIndex(e => new { e.TransitLineId, e.DirectionId }).IsUnique();
            entity.HasOne(e => e.TransitLine)
                .WithMany(l => l.Patterns)
                .HasForeignKey(e => e.TransitLineId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Stop>(entity =>
        {
            entity.HasIndex(e => e.GtfsStopId).IsUnique();
            entity.Property(e => e.Location).HasColumnType("geometry(Point, 4326)");
            entity.HasIndex(e => e.Location).HasMethod("gist");
        });

        modelBuilder.Entity<PatternStop>(entity =>
        {
            entity.HasIndex(e => new { e.RoutePatternId, e.SequenceIndex }).IsUnique();
            entity.HasOne(e => e.RoutePattern)
                .WithMany(p => p.PatternStops)
                .HasForeignKey(e => e.RoutePatternId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Stop)
                .WithMany(s => s.PatternStops)
                .HasForeignKey(e => e.StopId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RouteSegment>(entity =>
        {
            entity.HasIndex(e => new { e.RoutePatternId, e.SequenceIndex }).IsUnique();
            entity.Property(e => e.Geometry).HasColumnType("geometry(LineString, 4326)");
            entity.HasIndex(e => e.Geometry).HasMethod("gist");

            entity.HasOne(e => e.RoutePattern)
                .WithMany(p => p.Segments)
                .HasForeignKey(e => e.RoutePatternId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.FromStop)
                .WithMany()
                .HasForeignKey(e => e.FromStopId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.ToStop)
                .WithMany()
                .HasForeignKey(e => e.ToStopId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserSegmentCompletion>(entity =>
        {
            entity.HasIndex(e => new { e.UserId, e.RouteSegmentId }).IsUnique();
            entity.HasOne(e => e.RouteSegment)
                .WithMany()
                .HasForeignKey(e => e.RouteSegmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserTripLog>(entity =>
        {
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            entity.HasOne(e => e.RoutePattern)
                .WithMany()
                .HasForeignKey(e => e.RoutePatternId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.BoardingStop)
                .WithMany()
                .HasForeignKey(e => e.BoardingStopId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.DeboardingStop)
                .WithMany()
                .HasForeignKey(e => e.DeboardingStopId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
