using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace ChatRoom.Data
{
    /// <summary>
    /// Caches separate EF Core models for seeded and unseeded <see cref="ApplicationDbContext"/> instances.
    /// </summary>
    public class SeedAwareModelCacheKeyFactory : IModelCacheKeyFactory
    {
        public object Create(DbContext context, bool designTime)
            => context is ApplicationDbContext applicationDbContext
                ? (context.GetType(), applicationDbContext.SeedDb, designTime)
                : (object)(context.GetType(), designTime);
    }
}
