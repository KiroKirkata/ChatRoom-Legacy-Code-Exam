using System.Threading.Tasks;

namespace ChatRoom.Services.Contracts
{
    public interface IMessageService
    {
        /// <summary>
        /// Saves a message in a room. Returns false (and saves nothing) if the room does not exist,
        /// the author is not a member of the room or the content is empty.
        /// </summary>
        Task<bool> SaveMessageAsync(int chatRoomId, string ownerId, string content);
    }
}
