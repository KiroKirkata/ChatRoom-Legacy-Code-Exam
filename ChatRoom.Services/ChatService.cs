using System.Linq;
using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services.Contracts;
using ChatRoom.Services.Models.ChatRoom;
using ChatRoom.Services.Models.Message;

using Microsoft.EntityFrameworkCore;

namespace ChatRoom.Services
{
    public class ChatService : IChatService
    {
        private readonly ApplicationDbContext dbContext;

        public ChatService(ApplicationDbContext context)
        {
            this.dbContext = context;
        }

        public async Task<ChatRoomModel> GetChatRoomAsync(int chatRoomId)
        {
            return await this.dbContext.ChatRooms
                .AsNoTracking()
                .Where(c => c.Id == chatRoomId)
                .Select(c => new ChatRoomModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    Owner = c.Owner.UserName,
                    OwnerId = c.OwnerId,
                })
                .FirstOrDefaultAsync();
        }

        public async Task<bool> IsMemberAsync(int chatRoomId, string userId)
        {
            if (string.IsNullOrEmpty(userId))
            {
                return false;
            }

            return await this.dbContext.ChatRoomsUsers
                .AnyAsync(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId == userId);
        }

        public async Task<ChatRoomViewModel> GetChatDetailsAsync(int chatRoomId, string currentUserId)
        {
            string currentUserName = await this.dbContext.Users
                .Where(u => u.Id == currentUserId)
                .Select(u => u.UserName)
                .FirstOrDefaultAsync();

            return await this.dbContext.ChatRooms
                .AsNoTracking()
                .AsSplitQuery()
                .Where(c => c.Id == chatRoomId)
                .Select(c => new ChatRoomViewModel
                {
                    Id = c.Id,
                    CurrentUser = currentUserName,
                    OwnerId = c.OwnerId,
                    Messages = c.Messages
                        .OrderBy(m => m.Id)
                        .Select(m => new MessageViewModel
                        {
                            Content = m.Content,
                            Owner = m.Owner.UserName,
                        })
                        .ToList(),
                    Members = c.Members
                        .OrderBy(m => m.ChatUser.UserName)
                        .Select(m => m.ChatUser.UserName)
                        .ToList(),
                })
                .FirstOrDefaultAsync();
        }

        public async Task<int> SaveChatRoomAsync(ChatRoomFormModel model, string ownerId)
        {
            Data.ChatRoom room = new Data.ChatRoom
            {
                Name = model.Name,
                OwnerId = ownerId,
            };

            // The owner is always a member of their own room.
            room.Members.Add(new ChatRoomUser
            {
                ChatUserId = ownerId,
            });

            await this.dbContext.ChatRooms.AddAsync(room);
            await this.dbContext.SaveChangesAsync();

            return room.Id;
        }

        public async Task<bool> DeleteChatRoomAsync(int chatRoomId)
        {
            Data.ChatRoom room = await this.dbContext.ChatRooms
                .Include(c => c.Members)
                .Include(c => c.Messages)
                .AsSplitQuery()
                .FirstOrDefaultAsync(c => c.Id == chatRoomId);

            if (room == null)
            {
                return false;
            }

            // Remove dependents explicitly so no orphaned memberships or messages
            // are left behind, regardless of the provider's cascade support.
            this.dbContext.ChatRoomsUsers.RemoveRange(room.Members);
            this.dbContext.Messages.RemoveRange(room.Messages);
            this.dbContext.ChatRooms.Remove(room);
            await this.dbContext.SaveChangesAsync();

            return true;
        }

        public async Task<bool> EditChatRoomAsync(int chatRoomId, ChatRoomFormModel model)
        {
            Data.ChatRoom room = await this.dbContext.ChatRooms.FindAsync(chatRoomId);
            if (room == null)
            {
                return false;
            }

            room.Name = model.Name;
            await this.dbContext.SaveChangesAsync();

            return true;
        }
    }
}
