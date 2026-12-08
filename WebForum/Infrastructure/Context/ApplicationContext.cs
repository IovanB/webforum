using Domain.Entities;
using Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Context;

public sealed class ApplicationContext(DbContextOptions<ApplicationContext> options) : IdentityDbContext<ForumUser>(options)
{
    public DbSet<Category> Category => Set<Category>();
    public DbSet<Topic> Topic => Set<Topic>();
    public DbSet<Post> Post => Set<Post>();
    public DbSet<Comment> Comment => Set<Comment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.HasDefaultSchema("webforum");
        Configure<Category>(builder, "Category");
        Configure<Topic>(builder, "Topic");
        Configure<Post>(builder, "Post");
        Configure<Comment>(builder, "Comment");
        builder.Entity<Category>().Property(x => x.Name).HasMaxLength(255).IsRequired();
        builder.Entity<Topic>().Property(x => x.Name).HasColumnType("text").HasMaxLength(255).IsRequired();
        builder.Entity<Post>().Property(x => x.Title).HasMaxLength(255).IsRequired();
        builder.Entity<Post>().Property(x => x.Content).HasColumnType("text").HasMaxLength(20000).IsRequired();
        builder.Entity<Comment>().Property(x => x.Content).HasColumnType("text").HasMaxLength(10000).IsRequired();
        builder.Entity<Topic>().HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Post>().HasOne<Topic>().WithMany().HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Comment>().HasOne<Post>().WithMany().HasForeignKey(x => x.PostId).OnDelete(DeleteBehavior.Cascade);
        builder.Entity<Post>().HasOne<ForumUser>().WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
        builder.Entity<Comment>().HasOne<ForumUser>().WithMany().HasForeignKey(x => x.AuthorId).OnDelete(DeleteBehavior.Restrict);
    }

    private static void Configure<T>(ModelBuilder builder, string table) where T : Entity
    {
        builder.Entity<T>().ToTable(table);
        builder.Entity<T>().HasKey(x => x.Id);
        builder.Entity<T>().Property(x => x.Id).ValueGeneratedOnAdd();
        builder.Entity<T>().Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
        builder.Entity<T>().Property(x => x.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP");
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
                entry.Entity.Stamp(now, entry.State == EntityState.Added);
        }
        return base.SaveChangesAsync(cancellationToken);
    }
}
