using Microsoft.Data.SqlClient;
using NUnit.Framework;
using SmartStore.Data.Setup;

namespace SmartStore.Data.Tests.Legacy
{
    [TestFixture]
    public class LegacySchemaCheckTests
    {
        private LegacyDatabase _db;

        [SetUp]
        public void SetUp()
        {
            _db = LegacyDatabase.CreateFromFixture();
        }

        [TearDown]
        public void TearDown()
        {
            _db?.Dispose();
            _db = null;
        }

        [Test]
        public void Accepts_a_4_2_database_for_core_and_every_plugin_context_key()
        {
            var heads = LegacyDatabase.FixtureHeads();
            Assert.That(heads[LegacySchemaCheck.CoreContextKey], Is.EqualTo(LegacySchemaCheck.CoreHeadMigrationId));

            using var connection = new SqlConnection(_db.ConnectionString);
            foreach (var (contextKey, head) in heads)
            {
                Assert.That(LegacySchemaCheck.ReadHead(connection, contextKey), Is.EqualTo(head), contextKey);
                Assert.DoesNotThrow(() => LegacySchemaCheck.EnsureAtHead(connection, contextKey, head), contextKey);
            }

            Assert.That(heads, Has.Count.EqualTo(5));
        }

        [Test]
        public void Rejects_an_older_head_and_tells_the_admin_to_upgrade_with_4_2_first()
        {
            // A 4.1.1 shop: its latest core migration is the one before the 4.2 head. Plugin rows stay, and their ids are older still.
            _db.Execute($"DELETE FROM __MigrationHistory WHERE ContextKey = 'SmartStore.Core' AND MigrationId = '{LegacySchemaCheck.CoreHeadMigrationId}'");

            using var connection = new SqlConnection(_db.ConnectionString);
            var ex = Assert.Throws<LegacySchemaException>(() =>
                LegacySchemaCheck.EnsureAtHead(connection, LegacySchemaCheck.CoreContextKey, LegacySchemaCheck.CoreHeadMigrationId));

            Assert.That(ex.ActualHead, Is.EqualTo("202101251149352_V411Resources"));
            Assert.That(ex.ContextKey, Is.EqualTo("SmartStore.Core"));
            Assert.That(ex.Message, Does.Contain("'202101251149352_V411Resources'"));
            Assert.That(ex.Message, Does.Contain("older than the SmartStoreNET 4.2 schema ('202112171231491_V420Resources')"));
            Assert.That(ex.Message, Does.Contain("Upgrade the shop with the old SmartStoreNET 4.2 release first"));

            // The check changed nothing: the old head stays the latest row.
            Assert.That(_db.Scalar("SELECT MAX(MigrationId) FROM __MigrationHistory WHERE ContextKey = 'SmartStore.Core'"), Is.EqualTo("202101251149352_V411Resources"));
        }

        [Test]
        public void Rejects_a_database_without_history_rows_for_the_context_key()
        {
            _db.Execute("DELETE FROM __MigrationHistory WHERE ContextKey = 'SmartStore.Core'");

            using var connection = new SqlConnection(_db.ConnectionString);
            var ex = Assert.Throws<LegacySchemaException>(() =>
                LegacySchemaCheck.EnsureAtHead(connection, LegacySchemaCheck.CoreContextKey, LegacySchemaCheck.CoreHeadMigrationId));

            Assert.That(ex.ActualHead, Is.Null);
            Assert.That(ex.Message, Does.Contain("has no __MigrationHistory rows for 'SmartStore.Core'"));
            Assert.That(ex.Message, Does.Contain("Upgrade the shop with the old SmartStoreNET 4.2 release first"));
        }

        [Test]
        public void Rejects_a_database_without_history_table()
        {
            _db.Execute("DROP TABLE __MigrationHistory");

            using var connection = new SqlConnection(_db.ConnectionString);
            Assert.That(LegacySchemaCheck.ReadHead(connection, LegacySchemaCheck.CoreContextKey), Is.Null);

            var ex = Assert.Throws<LegacySchemaException>(() =>
                LegacySchemaCheck.EnsureAtHead(connection, LegacySchemaCheck.CoreContextKey, LegacySchemaCheck.CoreHeadMigrationId));
            Assert.That(ex.Message, Does.Contain("has no __MigrationHistory table"));
            Assert.That(ex.Message, Does.Contain("Upgrade the shop with the old SmartStoreNET 4.2 release first"));

            // Nothing was created.
            Assert.That(_db.Scalar("SELECT OBJECT_ID(N'dbo.__MigrationHistory')"), Is.EqualTo(System.DBNull.Value));
        }

        [Test]
        public void Rejects_a_newer_head()
        {
            _db.Execute("INSERT INTO __MigrationHistory (MigrationId, ContextKey, Model, ProductVersion) VALUES ('203001010000000_Future', 'SmartStore.Core', 0x, '6.4.4')");

            using var connection = new SqlConnection(_db.ConnectionString);
            var ex = Assert.Throws<LegacySchemaException>(() =>
                LegacySchemaCheck.EnsureAtHead(connection, LegacySchemaCheck.CoreContextKey, LegacySchemaCheck.CoreHeadMigrationId));
            Assert.That(ex.ActualHead, Is.EqualTo("203001010000000_Future"));
            Assert.That(ex.Message, Does.Contain("newer than the SmartStoreNET 4.2 schema"));
        }
    }
}
