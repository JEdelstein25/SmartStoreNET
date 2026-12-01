using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Data.Mapping.Conventions;

namespace SmartStore.Data.Mapping
{
    public static class MappingExtensions
    {
        /// <summary>
        /// Maps a many-to-many relationship to an EF6 implicit join table: the key is (<paramref name="ownerColumn"/>, <paramref name="otherColumn"/>),
        /// both foreign keys cascade, and the columns keep EF6's {EntityType}_Id names.
        /// </summary>
        /// <param name="ownerColumn">Column referencing the entity whose map declares the relationship, such as "Product_Id".</param>
        /// <param name="otherColumn">Column referencing the other entity, such as "ProductTag_Id".</param>
        public static EntityTypeBuilder<TOwner> UsingJoinTable<TOther, TOwner>(
            this CollectionCollectionBuilder<TOther, TOwner> builder,
            string table,
            string ownerColumn,
            string otherColumn)
            where TOther : class
            where TOwner : class
        {
            return builder.UsingEntity<Dictionary<string, object>>(
                table,
                r => r.HasOne<TOther>().WithMany().HasForeignKey(otherColumn).OnDelete(DeleteBehavior.Cascade),
                l => l.HasOne<TOwner>().WithMany().HasForeignKey(ownerColumn).OnDelete(DeleteBehavior.Cascade),
                j =>
                {
                    j.ToTable(table);
                    j.HasKey(ownerColumn, otherColumn);
                });
        }

        /// <summary>
        /// Maps the string or binary property to an unbounded column (nvarchar(max), text), like EF6's IsMaxLength.
        /// Without it, strings get EF6's default of nvarchar(4000) (see <see cref="ObjectContextBase"/>).
        /// </summary>
        public static PropertyBuilder<TProperty> IsMaxLength<TProperty>(this PropertyBuilder<TProperty> property)
        {
            property.Metadata.SetMaxLength(null);
            return property;
        }

        /// <summary>
        /// Declares the database default the 4.2 schema has for this column, so a new database gets it too.
        /// <paramref name="value"/> is converted to the property's type, so 0 works for an enum property.
        /// EF Core still writes the property's value on insert: EF6 never knew these defaults, and with a store-generated value
        /// EF Core would treat false, 0 or "" as "not set" and let the database substitute the default.
        /// </summary>
        public static PropertyBuilder HasLegacyDefaultValue(this PropertyBuilder property, object value)
        {
            var type = Nullable.GetUnderlyingType(property.Metadata.ClrType) ?? property.Metadata.ClrType;
            var converted = type.IsEnum ? Enum.ToObject(type, value) : Convert.ChangeType(value, type, CultureInfo.InvariantCulture);
            return property.HasDefaultValue(converted).ValueGeneratedNever();
        }

        /// <summary>
        /// Adds INCLUDE columns to the index on SQL Server and PostgreSQL.
        /// </summary>
        public static IndexBuilder<TEntity> IncludeColumns<TEntity>(this IndexBuilder<TEntity> index, Expression<Func<TEntity, object>> include)
        {
            SqlServerIndexBuilderExtensions.IncludeProperties(index, include);
            NpgsqlIndexBuilderExtensions.IncludeProperties(index, include);
            return index;
        }

        /// <summary>
        /// Tells <see cref="LegacySchemaConvention"/> not to add EF6's IX_{column} index for this foreign key,
        /// because the legacy database dropped it in favor of another index.
        /// </summary>
        public static ReferenceCollectionBuilder<TPrincipal, TDependent> WithoutLegacyIndex<TPrincipal, TDependent>(
            this ReferenceCollectionBuilder<TPrincipal, TDependent> builder)
            where TPrincipal : class
            where TDependent : class
        {
            return builder.HasAnnotation(LegacySchemaConvention.NoForeignKeyIndex, true);
        }
    }
}
