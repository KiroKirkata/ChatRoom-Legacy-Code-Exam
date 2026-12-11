using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services.Contracts;

using Microsoft.EntityFrameworkCore;

namespace ChatRoom.Services
{
    public class MessageService : IMessageService
    {
        private readonly ApplicationDbContext dbContext;

        public MessageService(ApplicationDbContext context)
        {
            this.dbContext = context;
        }

        public async Task<bool> SaveMessageAsync(int chatRoomId, string ownerId, string content)
        {
            if (string.IsNullOrWhiteSpace(content) || string.IsNullOrEmpty(ownerId))
            {
                return false;
            }

            // Only members of an existing room may post in it.
            bool isMember = await this.dbContext.ChatRoomsUsers
                .AnyAsync(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId == ownerId);
            if (!isMember)
            {
                return false;
            }

            Message message = new Message
            {
                Content = content,
                ChatRoomId = chatRoomId,
                OwnerId = ownerId,
            };

            await this.dbContext.Messages.AddAsync(message);
            await this.dbContext.SaveChangesAsync();

            return true;
        }
    }
}
