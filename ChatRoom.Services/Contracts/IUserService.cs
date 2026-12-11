using System.Threading.Tasks;

using ChatRoom.Services.Models.ChatRoom;

namespace ChatRoom.Services.Contracts
{
    public interface IUserService
    {
        /// <summary>Users that are not members of the room, or null if the room does not exist.</summary>
        Task<UserFormModel> GetUsersToAddAsync(int chatRoomId);

        /// <summary>Members of the room that can be removed (everyone but the owner), or null if the room does not exist.</summary>
        Task<UserFormModel> GetUsersToRemoveAsync(int chatRoomId);

        /// <summary>Adds <paramref name="userId"/> to the room if <paramref name="currentUserId"/> owns it.</summary>
        Task<MembershipResult> AddUserToRoomAsync(int chatRoomId, string userId, string currentUserId);

        /// <summary>Removes <paramref name="userId"/> from the room if <paramref name="currentUserId"/> owns it.</summary>
        Task<MembershipResult> RemoveUserFromRoomAsync(int chatRoomId, string userId, string currentUserId);
    }
}
