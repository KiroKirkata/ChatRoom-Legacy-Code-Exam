using System.Collections.Generic;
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
    public class UserServiceTests : UnitTestsBase
    {
        private IUserService userService;

        [SetUp]
        public void SetUp()
        {
            this.userService = new UserService(this.dbContext);
        }

        [Test]
        public async Task Test_GetUsersToAdd_ReturnsCorrectUsers()
        {
            // Act
            UserFormModel model = await this.userService.GetUsersToAddAsync(this.testDb.LondonChatRoom.Id);

            // Assert: only Maria is not yet a member of London
            Assert.That(model, Is.Not.Null);
            Assert.That(model.Id, Is.EqualTo(this.testDb.LondonChatRoom.Id));
            Assert.That(model.RoomName, Is.EqualTo(this.testDb.LondonChatRoom.Name));
            Assert.That(model.Users.Select(u => u.Id), Is.EqualTo(new[] { this.testDb.UserMaria.Id }));
            Assert.That(model.Users.Single().UserName, Is.EqualTo(this.testDb.UserMaria.UserName));
        }

        [Test]
        public async Task Test_GetUsersToAdd_InvalidRoom_ReturnsNull()
        {
            Assert.That(await this.userService.GetUsersToAddAsync(-1), Is.Null);
        }

        [Test]
        public async Task Test_AddUserToRoom_AddsCorrectly()
        {
            // Arrange
            int roomId = this.testDb.LondonChatRoom.Id;

            // Act: the owner adds Maria
            MembershipResult result = await this.userService
                .AddUserToRoomAsync(roomId, this.testDb.UserMaria.Id, this.testDb.GuestUser.Id);

            // Assert
            Assert.That(result, Is.EqualTo(MembershipResult.Success));
            Assert.That(await this.GetMemberIdsAsync(roomId), Is.EquivalentTo(new[]
            {
                this.testDb.GuestUser.Id, this.testDb.GuestUserTwo.Id, this.testDb.UserMaria.Id,
            }));

            // Maria is no longer a candidate to add, but is now a candidate to remove
            UserFormModel toAdd = await this.userService.GetUsersToAddAsync(roomId);
            Assert.That(toAdd.Users, Is.Empty);
            UserFormModel toRemove = await this.userService.GetUsersToRemoveAsync(roomId);
            Assert.That(toRemove.Users.Select(u => u.Id), Does.Contain(this.testDb.UserMaria.Id));
        }

        [Test]
        public async Task Test_AddUserToRoom_DuplicateMember_DoesNotDuplicate()
        {
            int roomId = this.testDb.LondonChatRoom.Id;

            MembershipResult result = await this.userService
                .AddUserToRoomAsync(roomId, this.testDb.GuestUserTwo.Id, this.testDb.GuestUser.Id);

            Assert.That(result, Is.EqualTo(MembershipResult.AlreadyMember));
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRoomsUsers
                .CountAsync(cu => cu.ChatRoomId == roomId && cu.ChatUserId == this.testDb.GuestUserTwo.Id), Is.EqualTo(1));
            Assert.That(await assertContext.ChatRoomsUsers.CountAsync(cu => cu.ChatRoomId == roomId), Is.EqualTo(2));
        }

        [Test]
        public async Task Test_AddUserToRoom_AddingTwice_SecondAttemptIsRejected()
        {
            int roomId = this.testDb.LondonChatRoom.Id;

            MembershipResult first = await this.userService
                .AddUserToRoomAsync(roomId, this.testDb.UserMaria.Id, this.testDb.GuestUser.Id);
            MembershipResult second = await this.userService
                .AddUserToRoomAsync(roomId, this.testDb.UserMaria.Id, this.testDb.GuestUser.Id);

            Assert.That(first, Is.EqualTo(MembershipResult.Success));
            Assert.That(second, Is.EqualTo(MembershipResult.AlreadyMember));
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRoomsUsers
                .CountAsync(cu => cu.ChatRoomId == roomId && cu.ChatUserId == this.testDb.UserMaria.Id), Is.EqualTo(1));
        }

        [Test]
        public async Task Test_AddUserToRoom_NonOwner_IsRejected()
        {
            // GuestUserTwo is a member of London but not its owner
            int roomId = this.testDb.LondonChatRoom.Id;

            MembershipResult result = await this.userService
                .AddUserToRoomAsync(roomId, this.testDb.UserMaria.Id, this.testDb.GuestUserTwo.Id);

            Assert.That(result, Is.EqualTo(MembershipResult.NotOwner));
            Assert.That(await this.GetMemberIdsAsync(roomId), Does.Not.Contain(this.testDb.UserMaria.Id));
        }

        [Test]
        public async Task Test_AddUserToRoom_InvalidRoomOrUser_IsRejected()
        {
            int membershipsBefore = await this.dbContext.ChatRoomsUsers.CountAsync();

            MembershipResult invalidRoom = await this.userService
                .AddUserToRoomAsync(-1, this.testDb.UserMaria.Id, this.testDb.GuestUser.Id);
            MembershipResult invalidUser = await this.userService
                .AddUserToRoomAsync(this.testDb.LondonChatRoom.Id, "non-existing-user-id", this.testDb.GuestUser.Id);
            MembershipResult missingUser = await this.userService
                .AddUserToRoomAsync(this.testDb.LondonChatRoom.Id, null, this.testDb.GuestUser.Id);

            Assert.That(invalidRoom, Is.EqualTo(MembershipResult.RoomNotFound));
            Assert.That(invalidUser, Is.EqualTo(MembershipResult.UserNotFound));
            Assert.That(missingUser, Is.EqualTo(MembershipResult.UserNotFound));

            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRoomsUsers.CountAsync(), Is.EqualTo(membershipsBefore));
        }

        [Test]
        public async Task Test_GetUsersToRemove_ReturnsCorrectUsers()
        {
            // Act
            UserFormModel model = await this.userService.GetUsersToRemoveAsync(this.testDb.UniChatRoom.Id);

            // Assert: members of Uni except its owner (GuestUserTwo); never non-members
            Assert.That(model, Is.Not.Null);
            Assert.That(model.Id, Is.EqualTo(this.testDb.UniChatRoom.Id));
            Assert.That(model.RoomName, Is.EqualTo(this.testDb.UniChatRoom.Name));
            Assert.That(model.Users.Select(u => u.Id), Is.EqualTo(new[] { this.testDb.GuestUser.Id }));
            Assert.That(model.Users.Single().UserName, Is.EqualTo(this.testDb.GuestUser.UserName));
            Assert.That(await this.userService.GetUsersToRemoveAsync(-1), Is.Null);
        }

        [Test]
        public async Task Test_RemoveUserFromRoom_RemovesCorrectly()
        {
            // Arrange
            int roomId = this.testDb.LondonChatRoom.Id;

            // Act: the owner removes GuestUserTwo
            MembershipResult result = await this.userService
                .RemoveUserFromRoomAsync(roomId, this.testDb.GuestUserTwo.Id, this.testDb.GuestUser.Id);

            // Assert: only the owner remains; other rooms are not affected
            Assert.That(result, Is.EqualTo(MembershipResult.Success));
            Assert.That(await this.GetMemberIdsAsync(roomId), Is.EqualTo(new[] { this.testDb.GuestUser.Id }));
            Assert.That(await this.GetMemberIdsAsync(this.testDb.UniChatRoom.Id), Does.Contain(this.testDb.GuestUserTwo.Id));

            // The removed user can be added again
            UserFormModel toAdd = await this.userService.GetUsersToAddAsync(roomId);
            Assert.That(toAdd.Users.Select(u => u.Id), Does.Contain(this.testDb.GuestUserTwo.Id));
        }

        [Test]
        public async Task Test_RemoveUserFromRoom_NonOwner_IsRejected()
        {
            // GuestUser is a member of Uni but not its owner
            int roomId = this.testDb.UniChatRoom.Id;

            MembershipResult result = await this.userService
                .RemoveUserFromRoomAsync(roomId, this.testDb.GuestUserTwo.Id, this.testDb.GuestUser.Id);

            Assert.That(result, Is.EqualTo(MembershipResult.NotOwner));
            Assert.That(await this.GetMemberIdsAsync(roomId), Has.Count.EqualTo(2));
        }

        [Test]
        public async Task Test_RemoveUserFromRoom_InvalidRequests_DoNotChangeMembership()
        {
            int roomId = this.testDb.LondonChatRoom.Id;
            string ownerId = this.testDb.GuestUser.Id;
            int membershipsBefore = await this.dbContext.ChatRoomsUsers.CountAsync();

            Assert.That(await this.userService.RemoveUserFromRoomAsync(-1, this.testDb.GuestUserTwo.Id, ownerId),
                Is.EqualTo(MembershipResult.RoomNotFound));
            Assert.That(await this.userService.RemoveUserFromRoomAsync(roomId, "non-existing-user-id", ownerId),
                Is.EqualTo(MembershipResult.UserNotFound));
            Assert.That(await this.userService.RemoveUserFromRoomAsync(roomId, this.testDb.UserMaria.Id, ownerId),
                Is.EqualTo(MembershipResult.NotMember));
            Assert.That(await this.userService.RemoveUserFromRoomAsync(roomId, ownerId, ownerId),
                Is.EqualTo(MembershipResult.CannotRemoveOwner));

            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRoomsUsers.CountAsync(), Is.EqualTo(membershipsBefore));
        }

        private async Task<List<string>> GetMemberIdsAsync(int roomId)
        {
            await using ApplicationDbContext assertContext = this.CreateAssertContext();

            return await assertContext.ChatRoomsUsers
                .Where(cu => cu.ChatRoomId == roomId)
                .Select(cu => cu.ChatUserId)
                .ToListAsync();
        }
    }
}
