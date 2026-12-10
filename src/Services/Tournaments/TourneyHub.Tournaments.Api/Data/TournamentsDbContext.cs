using Microsoft.EntityFrameworkCore;
using TourneyHub.Messaging;
using TourneyHub.Tournaments.Api.Domain;

namespace TourneyHub.Tournaments.Api.Data;

public class TournamentsDbContext(DbContextOptions<TournamentsDbContext> options) : DbContext(options)
{
    public DbSet<Tournament> Tournaments => Set<Tournament>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.Entity<Tournament>(tournament =>
        {
            tournament.HasKey(t => t.Id);
            tournament.Property(t => t.Name).HasMaxLength(100).IsRequired();
            tournament.Property(t => t.Format).HasConversion<string>().HasMaxLength(20);
            tournament.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);
            tournament.Property(t => t.Version).IsRowVersion();
            tournament.Ignore(t => t.AllowsDraws);
            tournament.HasIndex(t => t.Status);

            tournament.HasMany(t => t.Participants).WithOne()
                .HasForeignKey(p => p.TournamentId).OnDelete(DeleteBehavior.Cascade);
            tournament.HasMany(t => t.Pairings).WithOne()
                .HasForeignKey(p => p.TournamentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Participant>(participant =>
        {
            participant.HasKey(p => new { p.TournamentId, p.PlayerId });
            participant.Property(p => p.DisplayName).HasMaxLength(50);
        });

        builder.Entity<Pairing>(pairing =>
        {
            pairing.HasKey(p => p.Id);
            // Id задаётся в коде: так EF понимает, что новые пары в коллекции турнира нужно вставить, а не обновить
            pairing.Property(p => p.Id).ValueGeneratedNever();
            pairing.Property(p => p.Status).HasConversion<string>().HasMaxLength(20);
            pairing.Property(p => p.NextSlot).HasConversion<string>().HasMaxLength(1);
            pairing.Property(p => p.ScoreA).HasPrecision(3, 1);
            pairing.Property(p => p.ScoreB).HasPrecision(3, 1);
            pairing.HasIndex(p => new { p.TournamentId, p.Round, p.Position }).IsUnique();
        });

        builder.AddMessagingEntities();
    }
}