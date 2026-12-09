using Microsoft.EntityFrameworkCore;
using TourneyHub.Rating.Api.Domain;
using TourneyHub.Messaging;

namespace TourneyHub.Rating.Api.Data;

public class RatingDbContext(DbContextOptions<RatingDbContext> options) : DbContext(options)
{
    public DbSet<Season> Seasons => Set<Season>();
    public DbSet<PlayerRating> PlayerRatings => Set<PlayerRating>();
    public DbSet<RatingChange> RatingChanges => Set<RatingChange>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Season>(season =>
        {
            season.HasKey(s => s.Id);
            season.Property(s => s.Name).HasMaxLength(50).IsRequired();
        });

        builder.Entity<PlayerRating>(rating =>
        {
            rating.HasKey(r => new { r.PlayerId, r.SeasonId });
            rating.Property(r => r.DisplayName).HasMaxLength(50);
            rating.Property(r => r.Version).IsRowVersion();
            rating.HasIndex(r => new { r.SeasonId, r.Value });
        });

        builder.Entity<RatingChange>(change =>
        {
            change.HasKey(c => c.Id);
            // Один матч не может изменить рейтинг игрока в одной области дважды
            change.HasIndex(c => new { c.MatchId, c.PlayerId, c.SeasonId }).IsUnique();
            change.HasIndex(c => new { c.PlayerId, c.CreatedAt });
        });
        builder.AddMessagingEntities(); 
    }
}