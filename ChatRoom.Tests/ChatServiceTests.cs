using System.Linq;
using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services;
using ChatRoom.Services.Contracts;
using ChatRoom.Services.Models.ChatRoom;

using Microsoft.EntityFrameworkCore;

using NUnit.Framework;

namespace ChatRoom.Tests
{
    [TestFixture]
    public class ChatServiceTests : UnitTestsBase
    {
        private IChatService chatService;

        [SetUp]
        public void SetUp()
        {
            this.chatService = new ChatService(this.dbContext);
        }

        [Test]
        public async Task Test_GetChatDetails_ReturnsCorrectInfo()
        {
            // Arrange: two messages in a known order
            this.dbContext.Messages.AddRange(
                new Message { Content = "First", ChatRoomId = this.testDb.LondonChatRoom.Id, OwnerId = this.testDb.GuestUser.Id },
                new Message { Content = "Second", ChatRoomId = this.testDb.LondonChatRoom.Id, OwnerId = this.testDb.GuestUserTwo.Id });
            await this.dbContext.SaveChangesAsync();

            // Act
            ChatRoomViewModel details = await this.chatService
                .GetChatDetailsAsync(this.testDb.LondonChatRoom.Id, this.testDb.GuestUserTwo.Id);

            // Assert
            Assert.That(details, Is.Not.Null);
            Assert.That(details.Id, Is.EqualTo(this.testDb.LondonChatRoom.Id));
            Assert.That(details.OwnerId, Is.EqualTo(this.testDb.GuestUser.Id));
            Assert.That(details.CurrentUser, Is.EqualTo(this.testDb.GuestUserTwo.UserName));
            Assert.That(details.Members, Is.EquivalentTo(new[] { this.testDb.GuestUser.UserName, this.testDb.GuestUserTwo.UserName }));
            Assert.That(details.Messages.Select(m => m.Content), Is.EqualTo(new[] { "First", "Second" }));
            Assert.That(details.Messages.Select(m => m.Owner), Is.EqualTo(new[] { this.testDb.GuestUser.UserName, this.testDb.GuestUserTwo.UserName }));
        }

        [Test]
        public async Task Test_GetChatDetails_InvalidRoom_ReturnsNull()
        {
            ChatRoomViewModel details = await this.chatService.GetChatDetailsAsync(-1, this.testDb.GuestUser.Id);

            Assert.That(details, Is.Null);
        }

        [Test]
        public async Task Test_GetChatRoom_ReturnsRoomWithOwner()
        {
            ChatRoomModel room = await this.chatService.GetChatRoomAsync(this.testDb.UniChatRoom.Id);

            Assert.That(room, Is.Not.Null);
            Assert.That(room.Name, Is.EqualTo(this.testDb.UniChatRoom.Name));
            Assert.That(room.OwnerId, Is.EqualTo(this.testDb.GuestUserTwo.Id));
            Assert.That(room.Owner, Is.EqualTo(this.testDb.GuestUserTwo.UserName));
            Assert.That(await this.chatService.GetChatRoomAsync(-1), Is.Null);
        }

        [Test]
        public async Task Test_IsMember_ReturnsCorrectResult()
        {
            Assert.That(await this.chatService.IsMemberAsync(this.testDb.LondonChatRoom.Id, this.testDb.GuestUserTwo.Id), Is.True);
            Assert.That(await this.chatService.IsMemberAsync(this.testDb.LondonChatRoom.Id, this.testDb.UserMaria.Id), Is.False);
            Assert.That(await this.chatService.IsMemberAsync(-1, this.testDb.GuestUser.Id), Is.False);
            Assert.That(await this.chatService.IsMemberAsync(this.testDb.LondonChatRoom.Id, null), Is.False);
        }

        [Test]
        public async Task Test_SaveChatRoom_AddsCorrectly()
        {
            // Arrange
            int roomsBefore = await this.dbContext.ChatRooms.CountAsync();
            ChatRoomFormModel model = new ChatRoomFormModel { Name = "Maria's Room" };

            // Act
            int newRoomId = await this.chatService.SaveChatRoomAsync(model, this.testDb.UserMaria.Id);

            // Assert: verify persisted data through a separate context
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRooms.CountAsync(), Is.EqualTo(roomsBefore + 1));

            Data.ChatRoom room = await assertContext.ChatRooms.FindAsync(newRoomId);
            Assert.That(room, Is.Not.Null);
            Assert.That(room.Name, Is.EqualTo("Maria's Room"));
            Assert.That(room.OwnerId, Is.EqualTo(this.testDb.UserMaria.Id));

            // The owner automatically becomes the only member
            var memberIds = await assertContext.ChatRoomsUsers
                .Where(cu => cu.ChatRoomId == newRoomId)
                .Select(cu => cu.ChatUserId)
                .ToListAsync();
            Assert.That(memberIds, Is.EqualTo(new[] { this.testDb.UserMaria.Id }));
        }

        [Test]
        public async Task Test_DeleteChatRoom_RemovesCorrectly()
        {
            // Arrange
            int roomId = this.testDb.LondonChatRoom.Id;
            this.dbContext.Messages.Add(new Message { Content = "Bye", ChatRoomId = roomId, OwnerId = this.testDb.GuestUser.Id });
            await this.dbContext.SaveChangesAsync();
            this.dbContext.ChangeTracker.Clear();

            // Act
            bool result = await this.chatService.DeleteChatRoomAsync(roomId);

            // Assert
            Assert.That(result, Is.True);
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRooms.AnyAsync(c => c.Id == roomId), Is.False);
            Assert.That(await assertContext.ChatRoomsUsers.AnyAsync(cu => cu.ChatRoomId == roomId), Is.False);
            Assert.That(await assertContext.Messages.AnyAsync(m => m.ChatRoomId == roomId), Is.False);

            // The other room and its members are untouched
            Assert.That(await assertContext.ChatRooms.AnyAsync(c => c.Id == this.testDb.UniChatRoom.Id), Is.True);
            Assert.That(await assertContext.ChatRoomsUsers.CountAsync(cu => cu.ChatRoomId == this.testDb.UniChatRoom.Id), Is.EqualTo(2));
        }

        [Test]
        public async Task Test_DeleteChatRoom_InvalidRoom_ReturnsFalse()
        {
            int roomsBefore = await this.dbContext.ChatRooms.CountAsync();

            bool result = await this.chatService.DeleteChatRoomAsync(-1);

            Assert.That(result, Is.False);
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRooms.CountAsync(), Is.EqualTo(roomsBefore));
        }

        [Test]
        public async Task Test_EditChatRoom_ChangesCorrectly()
        {
            // Arrange
            int roomId = this.testDb.UniChatRoom.Id;
            ChatRoomFormModel model = new ChatRoomFormModel { Name = "Renamed Room" };

            // Act
            bool result = await this.chatService.EditChatRoomAsync(roomId, model);

            // Assert
            Assert.That(result, Is.True);
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Data.ChatRoom room = await assertContext.ChatRooms.FindAsync(roomId);
            Assert.That(room.Name, Is.EqualTo("Renamed Room"));
            Assert.That(room.OwnerId, Is.EqualTo(this.testDb.GuestUserTwo.Id));

            // Editing a non-existing room changes nothing
            Assert.That(await this.chatService.EditChatRoomAsync(-1, model), Is.False);
        }
    }
}
