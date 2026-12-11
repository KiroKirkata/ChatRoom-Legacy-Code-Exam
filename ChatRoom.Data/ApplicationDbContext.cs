using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace ChatRoom.Data
{
    public class ApplicationDbContext : IdentityDbContext<ChatUser>
    {
        private readonly bool seedDb;

        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, bool seedDb = true)
            : base(options)
        {
            // Database creation is no longer done here: a constructor cannot await, and running
            // EnsureCreated on every context instance meant a blocking database call per request.
            // The web app creates the database once at startup and TestDb creates its in-memory one.
            this.seedDb = seedDb;
        }

        /// <summary>Whether the model contains the demonstration seed data.</summary>
        public bool SeedDb => this.seedDb;

        public DbSet<ChatRoom> ChatRooms { get; set; }

        public DbSet<Message> Messages { get; set; }

        public DbSet<ChatRoomUser> ChatRoomsUsers { get; set; }

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            // EF Core caches one model per context type. The model differs depending on seedDb,
            // so the cache key must include it; otherwise whichever instance is created first
            // decides whether every later context in the process has seed data.
            optionsBuilder.ReplaceService<IModelCacheKeyFactory, SeedAwareModelCacheKeyFactory>();

            base.OnConfiguring(optionsBuilder);
        }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<ChatRoomUser>()
                .HasKey(cu => new { cu.ChatRoomId, cu.ChatUserId });

            builder
                .Entity<ChatRoom>()
                .HasOne(r => r.Owner)
                .WithMany(u => u.IsOwnerOf)
                .HasForeignKey(t => t.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);

            builder
                .Entity<ChatRoom>()
                .HasMany(r => r.Members)
                .WithOne()
                .HasForeignKey(cu => cu.ChatRoomId)
                .OnDelete(DeleteBehavior.Cascade);

            builder
                .Entity<Message>()
                .HasOne(t => t.ChatRoom)
                .WithMany(b => b.Messages)
                .HasForeignKey(t => t.ChatRoomId)
                .OnDelete(DeleteBehavior.Cascade);

            if (this.seedDb)
            {
                ChatRoomSeed.SeedDatabase(builder);
            }

            base.OnModelCreating(builder);
        }
    }
}
