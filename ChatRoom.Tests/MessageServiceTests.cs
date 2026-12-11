using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services;
using ChatRoom.Services.Contracts;

using Microsoft.EntityFrameworkCore;

using NUnit.Framework;

namespace ChatRoom.Tests
{
    [TestFixture]
    public class MessageServiceTests : UnitTestsBase
    {
        private IMessageService messageService;

        [SetUp]
        public void SetUp()
        {
            this.messageService = new MessageService(this.dbContext);
        }

        [Test]
        public async Task Test_SaveComment_AddsCorrectly()
        {
            // Arrange
            int roomId = this.testDb.UniChatRoom.Id;
            int messagesBefore = await this.dbContext.Messages.CountAsync();

            // Act
            bool result = await this.messageService
                .SaveMessageAsync(roomId, this.testDb.GuestUser.Id, "Hello from the tests!");

            // Assert
            Assert.That(result, Is.True);
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.Messages.CountAsync(), Is.EqualTo(messagesBefore + 1));

            Message message = await assertContext.Messages.SingleAsync();
            Assert.That(message.Content, Is.EqualTo("Hello from the tests!"));
            Assert.That(message.ChatRoomId, Is.EqualTo(roomId));
            Assert.That(message.OwnerId, Is.EqualTo(this.testDb.GuestUser.Id));
        }

        [Test]
        public async Task Test_SaveComment_NonMember_IsRejected()
        {
            // Maria is not a member of any room
            bool result = await this.messageService
                .SaveMessageAsync(this.testDb.LondonChatRoom.Id, this.testDb.UserMaria.Id, "Let me in");

            Assert.That(result, Is.False);
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.Messages.AnyAsync(), Is.False);
        }

        [Test]
        public async Task Test_SaveComment_InvalidRoomOrContent_IsRejected()
        {
            Assert.That(await this.messageService.SaveMessageAsync(-1, this.testDb.GuestUser.Id, "No room"), Is.False);
            Assert.That(await this.messageService.SaveMessageAsync(this.testDb.LondonChatRoom.Id, this.testDb.GuestUser.Id, "   "), Is.False);

            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.Messages.AnyAsync(), Is.False);
        }
    }
}
