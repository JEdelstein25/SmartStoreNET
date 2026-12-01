using System;
using System.Data.Common;
using System.Text.RegularExpressions;
using log4net.Appender;
using log4net.Core;
using log4net.Layout;
using SmartStore.Core.Data;

namespace SmartStore.Core.Logging
{
    /// <summary>
    /// Writes log events to the shop's database. The connection comes from <see cref="DataSettings"/> when the appender
    /// is activated, and identifiers written in [brackets] in <see cref="AdoNetAppender.CommandText"/> are quoted
    /// the way the database provider quotes them, such as "Log" on PostgreSQL.
    /// Until the shop is installed, the appender stays inactive and drops events.
    /// </summary>
    public class DbAppender : AdoNetAppender
    {
        private static readonly Regex _bracketedIdentifier = new Regex(@"\[([^\[\]]+)\]", RegexOptions.Compiled);

        public override void ActivateOptions()
        {
            if (!DataSettings.DatabaseIsInstalled())
                return;

            ConnectionString = DataSettings.Current.DataConnectionString;
            ConnectionType = DataSettings.Current.DataConnectionType;
            CommandText = QuoteIdentifiers(CommandText, ResolveConnectionType());

            base.ActivateOptions();
        }

        /// <summary>
        /// Replaces each [identifier] in <paramref name="commandText"/> with the identifier quoted by the command builder
        /// of the provider that <paramref name="connectionType"/> belongs to.
        /// </summary>
        public static string QuoteIdentifiers(string commandText, Type connectionType)
        {
            if (string.IsNullOrEmpty(commandText))
                return commandText;

            using var connection = (DbConnection)Activator.CreateInstance(connectionType);
            using var commandBuilder = DbProviderFactories.GetFactory(connection).CreateCommandBuilder();

            return _bracketedIdentifier.Replace(commandText, x => commandBuilder.QuoteIdentifier(x.Groups[1].Value));
        }
    }

    /// <summary>
    /// The event's UTC time stamp with Kind=Unspecified. Npgsql refuses Kind=Utc for timestamp without time zone,
    /// the type of every DateTime column on PostgreSQL; SQL Server's datetime ignores the Kind.
    /// </summary>
    public class UnspecifiedUtcTimeStampLayout : IRawLayout
    {
        public object Format(LoggingEvent loggingEvent)
        {
            return DateTime.SpecifyKind(loggingEvent.TimeStampUtc, DateTimeKind.Unspecified);
        }
    }
}
