using System.Threading.Tasks;

using ChatRoom.Data;
using ChatRoom.Tests.Common;

using NUnit.Framework;

namespace ChatRoom.Tests
{
    public class UnitTestsBase
    {
        protected TestDb testDb;
        protected ApplicationDbContext dbContext;

        [SetUp]
        public async Task SetUpBase()
        {
            // Instantiate a fresh, isolated testing db with a db context for every test
            this.testDb = await TestDb.CreateAsync();
            this.dbContext = this.testDb.CreateDbContext();
        }

        [TearDown]
        public async Task TearDownBase()
        {
            await this.dbContext.DisposeAsync();
        }

        /// <summary>
        /// A new context on the same database, used to assert on persisted data
        /// rather than on entities still tracked by the context under test.
        /// </summary>
        protected ApplicationDbContext CreateAssertContext()
            => this.testDb.CreateDbContext();
    }
}
