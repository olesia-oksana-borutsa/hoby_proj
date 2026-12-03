using Microsoft.EntityFrameworkCore;
using HobbyPlatform.Shared.Entities;

namespace HobbyPlatform.API.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<HobbyEntity> Hobbies => Set<HobbyEntity>();
    public DbSet<TaskEntity> Tasks => Set<TaskEntity>();
    public DbSet<UserProgressEntity> UserProgresses => Set<UserProgressEntity>();
    public DbSet<UserOnboardingEntity> UserOnboardings => Set<UserOnboardingEntity>();
    public DbSet<UserMediaEntity> UserMedias { get; set; }
    public DbSet<UserHobbySubscriptionEntity> HobbySubscriptions => Set<UserHobbySubscriptionEntity>();
    public DbSet<HobbyCommentEntity> HobbyComments => Set<HobbyCommentEntity>();
    public DbSet<UserFavoriteHobbyEntity> FavoriteHobbies => Set<UserFavoriteHobbyEntity>();
    public DbSet<HobbyRatingEntity> HobbyRatings => Set<HobbyRatingEntity>();
    public DbSet<UserProjectEntity> UserProjects => Set<UserProjectEntity>();
    public DbSet<ProjectLikeEntity> ProjectLikes => Set<ProjectLikeEntity>();
    public DbSet<ProjectCommentEntity> ProjectComments => Set<ProjectCommentEntity>();
    public DbSet<UserPromoCodeEntity> UserPromoCodes => Set<UserPromoCodeEntity>();
    public DbSet<UserFollowEntity> UserFollows => Set<UserFollowEntity>();
    public DbSet<DirectMessageEntity> DirectMessages => Set<DirectMessageEntity>();



    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserEntity>()
            .HasOne(u => u.Onboarding)
            .WithOne(o => o.User)
            .HasForeignKey<UserOnboardingEntity>(o => o.UserId);

        modelBuilder.Entity<HobbyEntity>()
            .HasMany(h => h.Tasks)
            .WithOne(t => t.Hobby)
            .HasForeignKey(t => t.HobbyId);

        modelBuilder.Entity<UserFollowEntity>()
            .HasIndex(follow => new { follow.FollowerId, follow.FollowedUserId })
            .IsUnique();
        modelBuilder.Entity<UserFollowEntity>()
            .HasIndex(follow => follow.FollowedUserId);
        modelBuilder.Entity<DirectMessageEntity>()
            .HasIndex(message => new
            {
                message.SenderId,
                message.ReceiverId,
                message.CreatedAt
            });
        modelBuilder.Entity<DirectMessageEntity>()
            .HasIndex(message => new
            {
                message.ReceiverId,
                message.SenderId,
                message.CreatedAt
            });
    }
}