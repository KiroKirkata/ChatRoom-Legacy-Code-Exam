using System.Threading.Tasks;

using ChatRoom.Services.Models.ChatRoom;

namespace ChatRoom.Services.Contracts
{
    public interface IChatService
    {
        /// <summary>Returns basic room data (including the owner id) or null if the room does not exist.</summary>
        Task<ChatRoomModel> GetChatRoomAsync(int chatRoomId);

        Task<bool> IsMemberAsync(int chatRoomId, string userId);

        /// <summary>Returns the room details for the current user or null if the room does not exist.</summary>
        Task<ChatRoomViewModel> GetChatDetailsAsync(int chatRoomId, string currentUserId);

        /// <summary>Creates a room owned by <paramref name="ownerId"/> and adds the owner as a member. Returns the new room id.</summary>
        Task<int> SaveChatRoomAsync(ChatRoomFormModel model, string ownerId);

        /// <summary>Deletes the room together with its memberships and messages. Returns false if it does not exist.</summary>
        Task<bool> DeleteChatRoomAsync(int chatRoomId);

        /// <summary>Renames the room. Returns false if it does not exist.</summary>
        Task<bool> EditChatRoomAsync(int chatRoomId, ChatRoomFormModel model);
    }
}
