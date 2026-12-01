using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Query.SqlExpressions;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace SmartStore.Data
{
    /// <summary>
    /// Translates DateTime.UtcNow in LINQ queries to (now() AT TIME ZONE 'UTC'), a timestamp without time zone like the
    /// DateTime columns. Npgsql translates it to now(), a timestamptz, which it refuses to compare with those columns.
    /// DateTime.Now and Today already become timestamp without time zone (now()::timestamp).
    /// </summary>
    public class PostgreSqlUtcNowTranslator : IMemberTranslator, IMemberTranslatorPlugin
    {
        private readonly ISqlExpressionFactory _sqlExpressionFactory;
        private readonly RelationalTypeMapping _timestampMapping;
        private readonly RelationalTypeMapping _timestampTzMapping;
        private readonly RelationalTypeMapping _textMapping;

        public PostgreSqlUtcNowTranslator(ISqlExpressionFactory sqlExpressionFactory, IRelationalTypeMappingSource typeMappingSource)
        {
            _sqlExpressionFactory = sqlExpressionFactory;
            _timestampMapping = typeMappingSource.FindMapping(typeof(DateTime), "timestamp without time zone");
            _timestampTzMapping = typeMappingSource.FindMapping(typeof(DateTime), "timestamp with time zone");
            _textMapping = typeMappingSource.FindMapping(typeof(string), "text");
        }

        public IEnumerable<IMemberTranslator> Translators => new[] { this };

        public SqlExpression Translate(SqlExpression instance, MemberInfo member, Type returnType, IDiagnosticsLogger<DbLoggerCategory.Query> logger)
        {
            if (instance != null || member.DeclaringType != typeof(DateTime) || member.Name != nameof(DateTime.UtcNow))
            {
                return null;
            }

            var now = _sqlExpressionFactory.Function("now", Array.Empty<SqlExpression>(), nullable: false, argumentsPropagateNullability: Array.Empty<bool>(), typeof(DateTime), _timestampTzMapping);

            return new AtTimeZoneExpression(now, _sqlExpressionFactory.Constant("UTC", _textMapping), typeof(DateTime), _timestampMapping);
        }

        /// <summary>
        /// Registers the translator with a context's internal services. Added by <see cref="PostgreSqlDataProvider.ConfigureDbContext"/>.
        /// </summary>
        public sealed class OptionsExtension : IDbContextOptionsExtension
        {
            public DbContextOptionsExtensionInfo Info => new ExtensionInfo(this);

            public void ApplyServices(IServiceCollection services)
            {
                new EntityFrameworkRelationalServicesBuilder(services).TryAdd<IMemberTranslatorPlugin, PostgreSqlUtcNowTranslator>();
            }

            public void Validate(IDbContextOptions options)
            {
            }

            private sealed class ExtensionInfo : DbContextOptionsExtensionInfo
            {
                public ExtensionInfo(IDbContextOptionsExtension extension) : base(extension)
                {
                }

                public override bool IsDatabaseProvider => false;

                public override string LogFragment => "PostgreSqlUtcNowTranslator ";

                public override int GetServiceProviderHashCode() => 0;

                public override bool ShouldUseSameServiceProvider(DbContextOptionsExtensionInfo other) => other is ExtensionInfo;

                public override void PopulateDebugInfo(IDictionary<string, string> debugInfo)
                {
                    debugInfo["SmartStore:PostgreSqlUtcNowTranslator"] = "1";
                }
            }
        }
    }
}
