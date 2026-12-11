using System;
using System.Threading.Tasks;

using ChatRoom.Data;

using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace ChatRoom.Tests.Common
{
    /// <summary>
    /// An isolated, seeded EF Core InMemory database. Create it with <see cref="CreateAsync"/>.
    /// </summary>
    public class TestDb
    {
        private readonly string uniqueDbName;

        private TestDb()
        {
            // A GUID guarantees a separate database per instance; timestamps can collide
            // when tests are created in quick succession.
            this.uniqueDbName = $"ChatRoom-TestDb-{Guid.NewGuid()}";
        }

        public ChatUser GuestUser { get; private set; } = null!;

        public ChatUser GuestUserTwo { get; private set; } = null!;

        public ChatUser UserMaria { get; private set; } = null!;

        public Data.ChatRoom LondonChatRoom { get; private set; } = null!;

        public Data.ChatRoom UniChatRoom { get; private set; } = null!;

        /// <summary>Creates a new isolated database and seeds it without blocking on async calls.</summary>
        public static async Task<TestDb> CreateAsync()
        {
            TestDb testDb = new TestDb();
            await testDb.SeedDatabaseAsync();

            return testDb;
        }

        public ApplicationDbContext CreateDbContext()
        {
            var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();

            optionsBuilder.UseInMemoryDatabase(this.uniqueDbName);

            return new ApplicationDbContext(optionsBuilder.Options, false);
        }

        private async Task SeedDatabaseAsync()
        {
            await using ApplicationDbContext dbContext = this.CreateDbContext();
            await dbContext.Database.EnsureCreatedAsync();

            using UserStore<ChatUser> userStore = new UserStore<ChatUser>(dbContext);
            using UserManager<ChatUser> userManager = new UserManager<ChatUser>(
                userStore,
                null!,
                new PasswordHasher<ChatUser>(),
                null!,
                null!,
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                null!,
                NullLogger<UserManager<ChatUser>>.Instance);

            string suffix = DateTime.Now.Ticks.ToString().Substring(10);

            // Create GuestUser
            this.GuestUser = new ChatUser
            {
                UserName = $"guest{suffix}",
                Email = "guest@mail.com",
            };
            await CreateUserAsync(userManager, this.GuestUser);

            // Create GuestUserTwo
            this.GuestUserTwo = new ChatUser
            {
                UserName = $"guestTwo{suffix}",
                Email = "guestTwo@mail.com",
            };
            await CreateUserAsync(userManager, this.GuestUserTwo);

            // Create UserMaria (not a member of any room)
            this.UserMaria = new ChatUser
            {
                UserName = $"Maria{suffix}",
                Email = "maria@mail.com",
            };
            await CreateUserAsync(userManager, this.UserMaria);

            // GuestUser has LondonChatRoom
            this.LondonChatRoom = new Data.ChatRoom
            {
                Id = 1,
                Name = "Our Journey to London",
                OwnerId = this.GuestUser.Id,
            };
            dbContext.Add(this.LondonChatRoom);

            // GuestUserTwo has UniChatRoom
            this.UniChatRoom = new Data.ChatRoom
            {
                Id = 2,
                Name = "Informatics University Group",
                OwnerId = this.GuestUserTwo.Id,
            };
            dbContext.Add(this.UniChatRoom);

            dbContext.AddRange(new ChatRoomUser
            {
                ChatRoomId = this.LondonChatRoom.Id,
                ChatUserId = this.GuestUser.Id,
            },
            new ChatRoomUser
            {
                ChatRoomId = this.LondonChatRoom.Id,
                ChatUserId = this.GuestUserTwo.Id,
            },
            new ChatRoomUser
            {
                ChatRoomId = this.UniChatRoom.Id,
                ChatUserId = this.GuestUser.Id,
            },
            new ChatRoomUser
            {
                ChatRoomId = this.UniChatRoom.Id,
                ChatUserId = this.GuestUserTwo.Id,
            });

            await dbContext.SaveChangesAsync();
        }

        private static async Task CreateUserAsync(UserManager<ChatUser> userManager, ChatUser user)
        {
            IdentityResult result = await userManager.CreateAsync(user, user.UserName!);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException($"Seeding test user '{user.UserName}' failed.");
            }
        }
    }
}
