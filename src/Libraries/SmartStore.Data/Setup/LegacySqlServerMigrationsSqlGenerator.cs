using System;
using System.Globalization;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Update;

namespace SmartStore.Data.Setup
{
    /// <summary>
    /// Writes column defaults as EF6 did, so that a database created from the model stores the same default definitions
    /// as a 4.2 shop: ((0)) and ('') instead of EF Core's (CONVERT([bit],(0))), ((0.0)) and (N'').
    /// Only creating tables uses it (see <see cref="InstallDatabaseInitializer"/>); the values are the same either way.
    /// </summary>
    public class LegacySqlServerMigrationsSqlGenerator : SqlServerMigrationsSqlGenerator
    {
        public LegacySqlServerMigrationsSqlGenerator(MigrationsSqlGeneratorDependencies dependencies, ICommandBatchPreparer commandBatchPreparer)
            : base(dependencies, commandBatchPreparer)
        {
        }

        protected override void DefaultValue(object defaultValue, string defaultValueSql, string columnType, string constraintName, MigrationCommandListBuilder builder)
        {
            // Passing the literal as SQL keeps the base class's handling of the constraint name.
            base.DefaultValue(defaultValue, defaultValueSql ?? GetLegacyLiteral(defaultValue), columnType, constraintName, builder);
        }

        private static string GetLegacyLiteral(object value)
        {
            return value switch
            {
                bool b => b ? "1" : "0",
                string s => "'" + s.Replace("'", "''") + "'",
                Enum e => Convert.ToInt64(e, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
                byte or short or int or long or decimal => Convert.ToDecimal(value, CultureInfo.InvariantCulture).ToString("0.############################", CultureInfo.InvariantCulture),
                _ => null
            };
        }
    }
}
