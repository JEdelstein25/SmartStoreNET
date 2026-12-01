using NUnit.Framework;
using SmartStore.Core;

namespace SmartStore.Data.Tests
{
    /// <summary>
    /// Base of the tests that save entities to SQL Server or PostgreSQL. See <see cref="TestDatabase"/>.
    /// </summary>
    [TestFixture]
    public abstract class PersistenceTest
    {
        protected SmartObjectContext context;

        [OneTimeSetUp]
        public void CreateDatabase()
        {
            _ = TestDatabase.Shared;
        }

        [SetUp]
        public virtual void SetUp()
        {
            context = TestDatabase.Shared.CreateContext();
        }

        [TearDown]
        public virtual void TearDown()
        {
            context?.Dispose();
        }

        /// <summary>
        /// Persistance test helper
        /// </summary>
        /// <typeparam name="T">Entity type</typeparam>
        /// <param name="entity">Entity</param>
        /// <param name="disposeContext">A value indicating whether to dispose context</param>
        protected T SaveAndLoadEntity<T>(T entity, bool disposeContext = true) where T : BaseEntity
        {
            context.Set<T>().Add(entity);
            context.SaveChanges();

            object id = entity.Id;

            if (disposeContext)
            {
                ReloadContext();
            }

            var fromDb = context.Set<T>().Find(id);
            return fromDb;
        }

        protected void ReloadContext()
        {
            context.Dispose();
            context = TestDatabase.Shared.CreateContext();
        }
    }
}
