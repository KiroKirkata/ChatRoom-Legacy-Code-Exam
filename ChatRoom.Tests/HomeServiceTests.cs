using System.Linq;
using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services;
using ChatRoom.Services.Contracts;
using ChatRoom.Services.Models.Home;

using NUnit.Framework;

namespace ChatRoom.Tests
{
    [TestFixture]
    public class HomeServiceTests : UnitTestsBase
    {
        private IHomeService homeService;

        [SetUp]
        public void SetUp()
        {
            this.homeService = new HomeService(this.dbContext);
        }

        [Test]
        public async Task Test_GetUserChatRooms_ReturnsCorrectChatRooms()
        {
            // Arrange: a room Maria owns but GuestUser is not a member of
            Data.ChatRoom mariaRoom = new Data.ChatRoom { Name = "Maria Only", OwnerId = this.testDb.UserMaria.Id };
            mariaRoom.Members.Add(new ChatRoomUser { ChatUserId = this.testDb.UserMaria.Id });
            this.dbContext.ChatRooms.Add(mariaRoom);
            await this.dbContext.SaveChangesAsync();

            // Act
            HomeViewModel guestRooms = await this.homeService.GetUserChatRoomsAsync(this.testDb.GuestUser.Id);
            HomeViewModel mariaRooms = await this.homeService.GetUserChatRoomsAsync(this.testDb.UserMaria.Id);

            // Assert
            Assert.That(guestRooms.ChatRooms.Select(c => c.Id),
                Is.EqualTo(new[] { this.testDb.LondonChatRoom.Id, this.testDb.UniChatRoom.Id }));

            var london = guestRooms.ChatRooms.Single(c => c.Id == this.testDb.LondonChatRoom.Id);
            Assert.That(london.Name, Is.EqualTo(this.testDb.LondonChatRoom.Name));
            Assert.That(london.Owner, Is.EqualTo(this.testDb.GuestUser.UserName));

            var uni = guestRooms.ChatRooms.Single(c => c.Id == this.testDb.UniChatRoom.Id);
            Assert.That(uni.Owner, Is.EqualTo(this.testDb.GuestUserTwo.UserName));

            Assert.That(mariaRooms.ChatRooms, Has.Count.EqualTo(1));
            Assert.That(mariaRooms.ChatRooms[0].Name, Is.EqualTo("Maria Only"));
        }

        [Test]
        public async Task Test_GetUserChatRooms_UserWithoutRooms_ReturnsEmpty()
        {
            HomeViewModel result = await this.homeService.GetUserChatRoomsAsync(this.testDb.UserMaria.Id);

            Assert.That(result.ChatRooms, Is.Not.Null);
            Assert.That(result.ChatRooms, Is.Empty);
        }
    }
}
