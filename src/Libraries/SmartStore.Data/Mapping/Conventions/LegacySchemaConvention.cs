using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Reflection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;

namespace SmartStore.Data.Mapping.Conventions
{
    /// <summary>
    /// Reproduces the names and defaults EF6 and its migrations gave the schema of SmartStoreNET 4.x:
    /// <list type="bullet">
    ///   <item>strings without a configured length are nvarchar(4000) (<see cref="MappingExtensions.IsMaxLength{TProperty}"/> and [MaxLength] make them unbounded),</item>
    ///   <item>PK_dbo.{Table}, FK_dbo.{Table}_dbo.{PrincipalTable}_{Columns}, and a non-unique IX_{Columns} index per foreign key.</item>
    /// </list>
    /// Names and lengths set in a mapping or by data annotations win.
    /// </summary>
    /// <remarks>
    /// Replaces EF Core's ForeignKeyIndexConvention, which the context removes: EF6 indexed every foreign key,
    /// even one already covered by another index, and never made the index of a one-to-one key unique.
    /// </remarks>
    public class LegacySchemaConvention : IPropertyAddedConvention, IModelFinalizingConvention
    {
        /// <summary>
        /// Foreign key annotation: the legacy database has no IX_{Columns} index for this key.
        /// </summary>
        public const string NoForeignKeyIndex = "SmartStore:NoForeignKeyIndex";

        public const int DefaultStringLength = 4000;

        public void ProcessPropertyAdded(IConventionPropertyBuilder propertyBuilder, IConventionContext<IConventionPropertyBuilder> context)
        {
            var property = propertyBuilder.Metadata;
            if (property.ClrType != typeof(string))
            {
                return;
            }

            // [MaxLength] without a length means unbounded, as in EF6.
            if (property.PropertyInfo?.GetCustomAttribute<MaxLengthAttribute>() is { Length: <= 0 })
            {
                return;
            }

            propertyBuilder.HasMaxLength(DefaultStringLength);
        }

        public void ProcessModelFinalizing(IConventionModelBuilder modelBuilder, IConventionContext<IConventionModelBuilder> context)
        {
            foreach (var entityType in modelBuilder.Metadata.GetEntityTypes())
            {
                var table = entityType.GetTableName();
                if (table == null)
                {
                    continue;
                }

                // EF Core gives a key one name in every table of a TPT hierarchy (CustomerContent and its subtypes), and one
                // shared name would collide in the schema. Those tables keep EF Core's per-table default PK_{Table}.
                var isTptRoot = entityType.GetDerivedTypes().Any(x => x.GetTableName() != table);
                if (entityType.BaseType == null && !isTptRoot)
                {
                    entityType.FindPrimaryKey()?.Builder.HasName("PK_dbo." + table);
                }

                foreach (var fk in entityType.GetDeclaredForeignKeys())
                {
                    var columns = string.Join("_", fk.Properties.Select(p => p.GetColumnName()));
                    var principalTable = fk.PrincipalEntityType.GetTableName();

                    fk.Builder.HasConstraintName($"FK_dbo.{table}_dbo.{principalTable}_{columns}");

                    // The key of a TPT table referencing its base table: EF6 created it without cascade, and with an IX_Id index
                    // that EF Core would put on the base table as well, so the model leaves that index out.
                    var isTptLink = fk.PrincipalEntityType.IsAssignableFrom(entityType)
                        && fk.Properties.SequenceEqual(entityType.FindPrimaryKey().Properties);
                    if (isTptLink)
                    {
                        fk.Builder.OnDelete(DeleteBehavior.NoAction);
                    }

                    var indexName = "IX_" + columns;
                    if (!isTptLink && fk[NoForeignKeyIndex] is not true && entityType.FindIndex(indexName) == null)
                    {
                        entityType.Builder.HasIndex(fk.Properties, indexName);
                    }
                }
            }
        }
    }
}
