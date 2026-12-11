using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services;
using ChatRoom.Services.Models.ChatRoom;
using ChatRoom.Services.Models.Message;
using ChatRoom.WebApp.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

using Moq;

using NUnit.Framework;

namespace ChatRoom.Tests
{
    /// <summary>
    /// Verifies that the controllers enforce authorization on the server and map
    /// service results to the correct HTTP responses, using the real services on TestDb.
    /// </summary>
    [TestFixture]
    public class ChatRoomControllerTests : UnitTestsBase
    {
        [Test]
        public async Task Test_AddUser_Get_NonOwner_ReturnsUnauthorized()
        {
            ChatRoomController controller = this.CreateChatRoomController(this.testDb.GuestUserTwo);

            IActionResult result = await controller.AddUser(this.testDb.LondonChatRoom.Id);

            Assert.That(result, Is.TypeOf<UnauthorizedResult>());
        }

        [Test]
        public async Task Test_RemoveUser_Get_Owner_ShowsMembersExceptOwner()
        {
            ChatRoomController controller = this.CreateChatRoomController(this.testDb.GuestUser);

            IActionResult result = await controller.RemoveUser(this.testDb.LondonChatRoom.Id);

            var view = result as ViewResult;
            Assert.That(view, Is.Not.Null);
            var model = view.Model as UserFormModel;
            Assert.That(model, Is.Not.Null);
            Assert.That(model.Users.Select(u => u.Id), Is.EqualTo(new[] { this.testDb.GuestUserTwo.Id }));
        }

        [Test]
        public async Task Test_AddUser_Post_Owner_AddsAndRedirectsToMemberList()
        {
            ChatRoomController controller = this.CreateChatRoomController(this.testDb.GuestUser);
            var form = new UserFormModel { Id = this.testDb.LondonChatRoom.Id };

            IActionResult result = await controller.AddUser(this.testDb.UserMaria.Id, form);

            var redirect = result as RedirectToActionResult;
            Assert.That(redirect, Is.Not.Null);
            Assert.That(redirect.ActionName, Is.EqualTo(nameof(ChatRoomController.Details)));
            Assert.That(redirect.RouteValues["id"], Is.EqualTo(this.testDb.LondonChatRoom.Id));

            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRoomsUsers.AnyAsync(cu =>
                cu.ChatRoomId == this.testDb.LondonChatRoom.Id && cu.ChatUserId == this.testDb.UserMaria.Id), Is.True);
        }

        [Test]
        public async Task Test_AddUser_Post_TamperedRoomId_NonOwner_ReturnsUnauthorized()
        {
            // GuestUser owns London but posts the id of UniChatRoom (owned by GuestUserTwo)
            ChatRoomController controller = this.CreateChatRoomController(this.testDb.GuestUser);
            var form = new UserFormModel { Id = this.testDb.UniChatRoom.Id };

            IActionResult result = await controller.AddUser(this.testDb.UserMaria.Id, form);

            Assert.That(result, Is.TypeOf<UnauthorizedResult>());
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRoomsUsers.AnyAsync(cu => cu.ChatUserId == this.testDb.UserMaria.Id), Is.False);
        }

        [Test]
        public async Task Test_AddUser_Post_Duplicate_RedirectsBackWithError()
        {
            ChatRoomController controller = this.CreateChatRoomController(this.testDb.GuestUser);
            var form = new UserFormModel { Id = this.testDb.LondonChatRoom.Id };

            IActionResult result = await controller.AddUser(this.testDb.GuestUserTwo.Id, form);

            var redirect = result as RedirectToActionResult;
            Assert.That(redirect, Is.Not.Null);
            Assert.That(redirect.ActionName, Is.EqualTo(nameof(ChatRoomController.AddUser)));
            Assert.That(controller.TempData["Error"], Is.Not.Null);
        }

        [Test]
        public async Task Test_AddUser_Post_InvalidRoomOrUser_ReturnsNotFound()
        {
            ChatRoomController controller = this.CreateChatRoomController(this.testDb.GuestUser);

            IActionResult invalidRoom = await controller.AddUser(this.testDb.UserMaria.Id, new UserFormModel { Id = -1 });
            IActionResult invalidUser = await controller.AddUser("missing", new UserFormModel { Id = this.testDb.LondonChatRoom.Id });

            Assert.That(invalidRoom, Is.TypeOf<NotFoundResult>());
            Assert.That(invalidUser, Is.TypeOf<NotFoundResult>());
        }

        [Test]
        public async Task Test_RemoveUser_Post_NonOwner_ReturnsUnauthorized()
        {
            // GuestUserTwo is a member, but not the owner, of London
            ChatRoomController controller = this.CreateChatRoomController(this.testDb.GuestUserTwo);
            var form = new UserFormModel { Id = this.testDb.LondonChatRoom.Id };

            IActionResult result = await controller.RemoveUser(this.testDb.GuestUser.Id, form);

            Assert.That(result, Is.TypeOf<UnauthorizedResult>());
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.ChatRoomsUsers.CountAsync(cu => cu.ChatRoomId == this.testDb.LondonChatRoom.Id), Is.EqualTo(2));
        }

        [Test]
        public async Task Test_Details_NonMember_ReturnsUnauthorized()
        {
            ChatRoomController controller = this.CreateChatRoomController(this.testDb.UserMaria);

            Assert.That(await controller.Details(this.testDb.LondonChatRoom.Id), Is.TypeOf<UnauthorizedResult>());
            Assert.That(await controller.Details(-1), Is.TypeOf<NotFoundResult>());
        }

        [Test]
        public async Task Test_MessagesCreate_NonMember_ReturnsUnauthorizedAndSavesNothing()
        {
            var controller = new MessagesController(new MessageService(this.dbContext), new ChatService(this.dbContext));
            this.SetUser(controller, this.testDb.UserMaria);

            IActionResult result = await controller.Create(this.testDb.LondonChatRoom.Id, new MessageFormModel { NewMessage = "intruder" });

            Assert.That(result, Is.TypeOf<UnauthorizedResult>());
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Assert.That(await assertContext.Messages.AnyAsync(), Is.False);
        }

        [Test]
        public async Task Test_EditAndDelete_NonOwner_ReturnsUnauthorized()
        {
            ChatRoomController controller = this.CreateChatRoomController(this.testDb.GuestUserTwo);
            int roomId = this.testDb.LondonChatRoom.Id;

            IActionResult edit = await controller.Edit(roomId, new ChatRoomFormModel { Name = "Hijacked" });
            IActionResult delete = await controller.Delete(new ChatRoomModel { Id = roomId });

            Assert.That(edit, Is.TypeOf<UnauthorizedResult>());
            Assert.That(delete, Is.TypeOf<UnauthorizedResult>());
            await using ApplicationDbContext assertContext = this.CreateAssertContext();
            Data.ChatRoom room = await assertContext.ChatRooms.FindAsync(roomId);
            Assert.That(room, Is.Not.Null);
            Assert.That(room.Name, Is.EqualTo(this.testDb.LondonChatRoom.Name));
        }

        private ChatRoomController CreateChatRoomController(ChatUser user)
        {
            var controller = new ChatRoomController(new ChatService(this.dbContext), new UserService(this.dbContext));
            this.SetUser(controller, user);

            return controller;
        }

        private void SetUser(Controller controller, ChatUser user)
        {
            var identity = new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id),
                    new Claim(ClaimTypes.Name, user.UserName),
                },
                "TestAuthentication");

            var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>());
        }
    }
}
