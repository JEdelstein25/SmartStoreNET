using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SmartStore.Core.Domain.Discounts;

namespace SmartStore.Data.Mapping.Discounts
{
    public partial class DiscountMap : IEntityTypeConfiguration<Discount>
    {
        public void Configure(EntityTypeBuilder<Discount> builder)
        {
            builder.ToTable("Discount");
            builder.HasKey(d => d.Id);
            builder.Property(d => d.Name).IsRequired().HasMaxLength(200);
            builder.Property(d => d.CouponCode).HasMaxLength(100);
            builder.Property(d => d.DiscountPercentage).HasPrecision(18, 4);
            builder.Property(d => d.DiscountAmount).HasPrecision(18, 4);

            builder.Ignore(d => d.DiscountType);
            builder.Ignore(d => d.DiscountLimitation);

            builder.HasMany(d => d.RuleSets)
                .WithMany(rs => rs.Discounts)
                .UsingJoinTable("RuleSet_Discount_Mapping", "Discount_Id", "RuleSetEntity_Id");

            builder.HasMany(dr => dr.AppliedToCategories)
                .WithMany(c => c.AppliedDiscounts)
                .UsingJoinTable("Discount_AppliedToCategories", "Discount_Id", "Category_Id");

            builder.HasMany(dr => dr.AppliedToManufacturers)
                .WithMany(x => x.AppliedDiscounts)
                .UsingJoinTable("Discount_AppliedToManufacturers", "Discount_Id", "Manufacturer_Id");

            builder.HasMany(dr => dr.AppliedToProducts)
                .WithMany(p => p.AppliedDiscounts)
                .UsingJoinTable("Discount_AppliedToProducts", "Discount_Id", "Product_Id");
        }
    }
}