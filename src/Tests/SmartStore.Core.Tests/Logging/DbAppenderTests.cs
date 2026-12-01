using Microsoft.Data.SqlClient;
using Npgsql;
using NUnit.Framework;
using SmartStore.Core.Logging;

namespace SmartStore.Core.Tests.Logging
{
    [TestFixture]
    public class DbAppenderTests
    {
        private const string CommandText = "INSERT INTO [Log] ([LogLevelId],[ShortMessage]) VALUES (@level, @message)";

        [Test]
        public void QuoteIdentifiers_uses_double_quotes_on_PostgreSql()
        {
            var result = DbAppender.QuoteIdentifiers(CommandText, typeof(NpgsqlConnection));

            Assert.That(result, Is.EqualTo("INSERT INTO \"Log\" (\"LogLevelId\",\"ShortMessage\") VALUES (@level, @message)"));
        }

        [Test]
        public void QuoteIdentifiers_keeps_brackets_on_SqlServer()
        {
            var result = DbAppender.QuoteIdentifiers(CommandText, typeof(SqlConnection));

            Assert.That(result, Is.EqualTo(CommandText));
        }
    }
}
