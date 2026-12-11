using System.Linq;
using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Services.Contracts;
using ChatRoom.Services.Models.ChatRoom;

using Microsoft.EntityFrameworkCore;

namespace ChatRoom.Services
{
    public class UserService : IUserService
    {
        private readonly ApplicationDbContext dbContext;

        public UserService(ApplicationDbContext context)
        {
            this.dbContext = context;
        }

        public async Task<UserFormModel> GetUsersToAddAsync(int chatRoomId)
        {
            var room = await this.FindRoomAsync(chatRoomId);
            if (room == null)
            {
                return null;
            }

            var users = await this.dbContext.Users
                .AsNoTracking()
                .Where(u => !this.dbContext.ChatRoomsUsers
                    .Any(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId == u.Id))
                .OrderBy(u => u.UserName)
                .Select(u => new UserModel
                {
                    Id = u.Id,
                    UserName = u.UserName,
                })
                .ToListAsync();

            return new UserFormModel
            {
                Id = room.Id,
                RoomName = room.Name,
                Users = users,
            };
        }

        public async Task<UserFormModel> GetUsersToRemoveAsync(int chatRoomId)
        {
            var room = await this.FindRoomAsync(chatRoomId);
            if (room == null)
            {
                return null;
            }

            // The owner cannot be removed: they would lose access to their own room.
            var users = await this.dbContext.ChatRoomsUsers
                .AsNoTracking()
                .Where(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId != room.OwnerId)
                .OrderBy(cu => cu.ChatUser.UserName)
                .Select(cu => new UserModel
                {
                    Id = cu.ChatUserId,
                    UserName = cu.ChatUser.UserName,
                })
                .ToListAsync();

            return new UserFormModel
            {
                Id = room.Id,
                RoomName = room.Name,
                Users = users,
            };
        }

        public async Task<MembershipResult> AddUserToRoomAsync(int chatRoomId, string userId, string currentUserId)
        {
            MembershipResult? error = await this.ValidateRequestAsync(chatRoomId, userId, currentUserId);
            if (error.HasValue)
            {
                return error.Value;
            }

            bool isMember = await this.dbContext.ChatRoomsUsers
                .AnyAsync(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId == userId);
            if (isMember)
            {
                return MembershipResult.AlreadyMember;
            }

            ChatRoomUser membership = new ChatRoomUser
            {
                ChatRoomId = chatRoomId,
                ChatUserId = userId,
            };
            this.dbContext.ChatRoomsUsers.Add(membership);

            try
            {
                await this.dbContext.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                this.dbContext.Entry(membership).State = EntityState.Detached;

                // A concurrent request may have added the same membership first (composite key
                // violation). Only that case is reported as a duplicate; anything else is rethrown.
                bool addedConcurrently = await this.dbContext.ChatRoomsUsers
                    .AnyAsync(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId == userId);
                if (addedConcurrently)
                {
                    return MembershipResult.AlreadyMember;
                }

                throw;
            }

            return MembershipResult.Success;
        }

        public async Task<MembershipResult> RemoveUserFromRoomAsync(int chatRoomId, string userId, string currentUserId)
        {
            MembershipResult? error = await this.ValidateRequestAsync(chatRoomId, userId, currentUserId);
            if (error.HasValue)
            {
                return error.Value;
            }

            if (userId == currentUserId)
            {
                return MembershipResult.CannotRemoveOwner;
            }

            ChatRoomUser membership = await this.dbContext.ChatRoomsUsers
                .FirstOrDefaultAsync(cu => cu.ChatRoomId == chatRoomId && cu.ChatUserId == userId);
            if (membership == null)
            {
                return MembershipResult.NotMember;
            }

            this.dbContext.ChatRoomsUsers.Remove(membership);
            await this.dbContext.SaveChangesAsync();

            return MembershipResult.Success;
        }

        private Task<Data.ChatRoom> FindRoomAsync(int chatRoomId)
            => this.dbContext.ChatRooms
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == chatRoomId);

        /// <summary>
        /// Checks that the room exists, that the acting user owns it and that the target user exists.
        /// Returns null when the request is valid.
        /// </summary>
        private async Task<MembershipResult?> ValidateRequestAsync(int chatRoomId, string userId, string currentUserId)
        {
            var room = await this.FindRoomAsync(chatRoomId);
            if (room == null)
            {
                return MembershipResult.RoomNotFound;
            }

            if (string.IsNullOrEmpty(currentUserId) || room.OwnerId != currentUserId)
            {
                return MembershipResult.NotOwner;
            }

            if (string.IsNullOrEmpty(userId)
                || !await this.dbContext.Users.AnyAsync(u => u.Id == userId))
            {
                return MembershipResult.UserNotFound;
            }

            return null;
        }
    }
}
