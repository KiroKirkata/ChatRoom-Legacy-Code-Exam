using System.Threading.Tasks;

using ChatRoom.Services.Contracts;
using ChatRoom.Services.Models.ChatRoom;
using ChatRoom.WebApp.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ChatRoom.WebApp.Controllers
{
    [Authorize]
    public class ChatRoomController : Controller
    {
        private readonly IChatService chatService;
        private readonly IUserService userService;

        public ChatRoomController(
            IChatService chatService,
            IUserService userService)
        {
            this.chatService = chatService;
            this.userService = userService;
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            if (await this.chatService.GetChatRoomAsync(id) == null)
            {
                return this.NotFound();
            }

            string currentUserId = this.User.Id();
            if (!await this.chatService.IsMemberAsync(id, currentUserId))
            {
                return this.Unauthorized();
            }

            ChatRoomViewModel model = await this.chatService.GetChatDetailsAsync(id, currentUserId);
            if (model == null)
            {
                return this.NotFound();
            }

            return this.View(model);
        }

        [HttpGet]
        public IActionResult Create()
        {
            ChatRoomFormModel model = new ChatRoomFormModel();

            return this.View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Create(ChatRoomFormModel model)
        {
            if (!this.ModelState.IsValid)
            {
                return this.View(model);
            }

            await this.chatService.SaveChatRoomAsync(model, this.User.Id());

            return this.RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public async Task<IActionResult> Delete(int id)
        {
            ChatRoomModel room = await this.chatService.GetChatRoomAsync(id);
            if (room == null)
            {
                return this.NotFound();
            }

            if (this.User.Id() != room.OwnerId)
            {
                return this.Unauthorized();
            }

            return this.View(room);
        }

        [HttpPost]
        public async Task<IActionResult> Delete(ChatRoomModel model)
        {
            ChatRoomModel room = await this.chatService.GetChatRoomAsync(model.Id);
            if (room == null)
            {
                return this.NotFound();
            }

            if (this.User.Id() != room.OwnerId)
            {
                return this.Unauthorized();
            }

            if (!await this.chatService.DeleteChatRoomAsync(room.Id))
            {
                return this.NotFound();
            }

            return this.RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            ChatRoomModel room = await this.chatService.GetChatRoomAsync(id);
            if (room == null)
            {
                return this.NotFound();
            }

            if (this.User.Id() != room.OwnerId)
            {
                return this.Unauthorized();
            }

            ChatRoomFormModel model = new ChatRoomFormModel
            {
                Name = room.Name,
            };

            return this.View(model);
        }

        [HttpPost]
        public async Task<IActionResult> Edit(int id, ChatRoomFormModel model)
        {
            ChatRoomModel room = await this.chatService.GetChatRoomAsync(id);
            if (room == null)
            {
                return this.NotFound();
            }

            if (this.User.Id() != room.OwnerId)
            {
                return this.Unauthorized();
            }

            if (!this.ModelState.IsValid)
            {
                return this.View(model);
            }

            if (!await this.chatService.EditChatRoomAsync(id, model))
            {
                return this.NotFound();
            }

            return this.RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public async Task<IActionResult> AddUser(int chatRoomId)
        {
            IActionResult error = await this.CheckOwnerAsync(chatRoomId);
            if (error != null)
            {
                return error;
            }

            UserFormModel model = await this.userService.GetUsersToAddAsync(chatRoomId);
            if (model == null)
            {
                return this.NotFound();
            }

            return this.View(model);
        }

        [HttpPost]
        public async Task<IActionResult> AddUser(string userId, UserFormModel model)
        {
            if (!this.ModelState.IsValid)
            {
                return this.BadRequest(this.ModelState);
            }

            MembershipResult result = await this.userService
                .AddUserToRoomAsync(model.Id, userId, this.User.Id());

            return this.HandleMembershipResult(result, model.Id, nameof(this.AddUser));
        }

        [HttpGet]
        public async Task<IActionResult> RemoveUser(int chatRoomId)
        {
            IActionResult error = await this.CheckOwnerAsync(chatRoomId);
            if (error != null)
            {
                return error;
            }

            UserFormModel model = await this.userService.GetUsersToRemoveAsync(chatRoomId);
            if (model == null)
            {
                return this.NotFound();
            }

            return this.View(model);
        }

        [HttpPost]
        public async Task<IActionResult> RemoveUser(string userId, UserFormModel model)
        {
            if (!this.ModelState.IsValid)
            {
                return this.BadRequest(this.ModelState);
            }

            MembershipResult result = await this.userService
                .RemoveUserFromRoomAsync(model.Id, userId, this.User.Id());

            return this.HandleMembershipResult(result, model.Id, nameof(this.RemoveUser));
        }

        private async Task<IActionResult> CheckOwnerAsync(int chatRoomId)
        {
            ChatRoomModel room = await this.chatService.GetChatRoomAsync(chatRoomId);
            if (room == null)
            {
                return this.NotFound();
            }

            if (this.User.Id() != room.OwnerId)
            {
                return this.Unauthorized();
            }

            return null;
        }

        private IActionResult HandleMembershipResult(MembershipResult result, int chatRoomId, string formAction)
        {
            switch (result)
            {
                case MembershipResult.Success:
                    // Show the up-to-date member list of the room.
                    return this.RedirectToAction(nameof(this.Details), new { id = chatRoomId });
                case MembershipResult.RoomNotFound:
                case MembershipResult.UserNotFound:
                    return this.NotFound();
                case MembershipResult.NotOwner:
                    return this.Unauthorized();
                case MembershipResult.AlreadyMember:
                    this.TempData["Error"] = "The selected user is already a member of this room.";
                    break;
                case MembershipResult.NotMember:
                    this.TempData["Error"] = "The selected user is not a member of this room.";
                    break;
                case MembershipResult.CannotRemoveOwner:
                    this.TempData["Error"] = "The owner cannot be removed from their own room.";
                    break;
            }

            return this.RedirectToAction(formAction, new { chatRoomId });
        }
    }
}
