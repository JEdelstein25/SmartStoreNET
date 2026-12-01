using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using SmartStore.Core;
using SmartStore.Data.Mapping;
using SmartStore.Data.Setup.Plugins;

namespace SmartStore.Data.Tests.Plugins
{
    public class TestPluginShipment : BaseEntity
    {
        public string Name { get; set; }

        public int StoreId { get; set; }

        public DateTime CreatedOnUtc { get; set; }

        public virtual ICollection<TestPluginShipmentItem> Items { get; set; } = new List<TestPluginShipmentItem>();
    }

    public class TestPluginShipmentItem : BaseEntity
    {
        public int ShipmentId { get; set; }

        public virtual TestPluginShipment Shipment { get; set; }

        public string Sku { get; set; }

        public decimal Weight { get; set; }
    }

    /// <summary>
    /// A plugin context of two related entities, as a plugin ported in #32-#34 or #41 declares it.
    /// </summary>
    public class TestPluginContext : PluginObjectContext
    {
        public TestPluginContext(DbContextOptions<TestPluginContext> options)
            : base(options)
        {
        }

        public override string ContextKey => "SmartStore.DataTestsPlugin";

        public override string HeadMigrationId => "202612011200000_Initial";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TestPluginShipment>(b =>
            {
                b.ToTable("TestPluginShipment");
                b.Property(x => x.Name).HasMaxLength(100);
            });

            modelBuilder.Entity<TestPluginShipmentItem>(b =>
            {
                b.ToTable("TestPluginShipmentItem");
                b.Property(x => x.Weight).HasPrecision(18, 4);
                b.HasOne(x => x.Shipment)
                    .WithMany(x => x.Items)
                    .HasForeignKey(x => x.ShipmentId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            base.OnModelCreating(modelBuilder);
        }
    }

    // The tables of the four plugins with a DbContext, mapped as their EF Core ports will map them, to check the install against
    // the 4.2 schema in Fixtures/legacy-columns.json. Entities and mappings follow src/Plugins/*/Domain and */Data.

    public class GoogleProductRecord : BaseEntity
    {
        public int ProductId { get; set; }
        public string Taxonomy { get; set; }
        public string Gender { get; set; }
        public string AgeGroup { get; set; }
        public string Color { get; set; }
        public string Size { get; set; }
        public string Material { get; set; }
        public string Pattern { get; set; }
        public string ItemGroupId { get; set; }
        public bool IsTouched { get; set; }
        public DateTime CreatedOnUtc { get; set; }
        public DateTime UpdatedOnUtc { get; set; }
        public bool Export { get; set; }
        public int Multipack { get; set; }
        public bool? IsBundle { get; set; }
        public bool? IsAdult { get; set; }
        public string EnergyEfficiencyClass { get; set; }
        public string CustomLabel0 { get; set; }
        public string CustomLabel1 { get; set; }
        public string CustomLabel2 { get; set; }
        public string CustomLabel3 { get; set; }
        public string CustomLabel4 { get; set; }
    }

    public class GoogleProductContext : PluginObjectContext
    {
        public GoogleProductContext(DbContextOptions<GoogleProductContext> options) : base(options) { }

        public override string ContextKey => "SmartStore.FeedGoogle";

        public override string HeadMigrationId => "201705250945238_Indexes";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<GoogleProductRecord>(b =>
            {
                b.ToTable("GoogleProduct");
                b.HasIndex(x => x.ProductId, "IX_ProductId");
                b.HasIndex(x => x.IsTouched, "IX_IsTouched");
                b.HasIndex(x => x.Export, "IX_Export");
                b.Property(x => x.IsTouched).HasLegacyDefaultValue(false);
                b.Property(x => x.Export).HasLegacyDefaultValue(true);
                b.Property(x => x.Multipack).HasLegacyDefaultValue(0);
                // 4.2 has the time its migration ran as the default; any date stands for it.
                b.Property(x => x.CreatedOnUtc).HasLegacyDefaultValue(new DateTime(1900, 1, 1));
                b.Property(x => x.UpdatedOnUtc).HasLegacyDefaultValue(new DateTime(1900, 1, 1));
                b.Property(x => x.EnergyEfficiencyClass).HasMaxLength(50);
                b.Property(x => x.CustomLabel0).HasMaxLength(100);
                b.Property(x => x.CustomLabel1).HasMaxLength(100);
                b.Property(x => x.CustomLabel2).HasMaxLength(100);
                b.Property(x => x.CustomLabel3).HasMaxLength(100);
                b.Property(x => x.CustomLabel4).HasMaxLength(100);
            });

            base.OnModelCreating(modelBuilder);
        }
    }

    public class ShippingByTotalRecord : BaseEntity
    {
        public int StoreId { get; set; }
        public int? CountryId { get; set; }
        public int? StateProvinceId { get; set; }
        public string Zip { get; set; }
        public int ShippingMethodId { get; set; }
        public decimal From { get; set; }
        public decimal? To { get; set; }
        public bool UsePercentage { get; set; }
        public decimal ShippingChargePercentage { get; set; }
        public decimal ShippingChargeAmount { get; set; }
        public decimal BaseCharge { get; set; }
        public decimal? MaxCharge { get; set; }
    }

    public class ShippingByTotalContext : PluginObjectContext
    {
        public ShippingByTotalContext(DbContextOptions<ShippingByTotalContext> options) : base(options) { }

        public override string ContextKey => "SmartStore.ShippingByTotal";

        public override string HeadMigrationId => "201403072202413_Initial";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ShippingByTotalRecord>(b =>
            {
                b.ToTable("ShippingByTotal");
                b.Property(x => x.Zip).HasMaxLength(400);
            });

            base.OnModelCreating(modelBuilder);
        }
    }

    public class ShippingByWeightRecord : BaseEntity
    {
        public int StoreId { get; set; }
        public int CountryId { get; set; }
        public string Zip { get; set; }
        public int ShippingMethodId { get; set; }
        public decimal From { get; set; }
        public decimal To { get; set; }
        public bool UsePercentage { get; set; }
        public decimal ShippingChargePercentage { get; set; }
        public decimal ShippingChargeAmount { get; set; }
        public decimal SmallQuantitySurcharge { get; set; }
        public decimal SmallQuantityThreshold { get; set; }
    }

    public class ShippingByWeightContext : PluginObjectContext
    {
        public ShippingByWeightContext(DbContextOptions<ShippingByWeightContext> options) : base(options) { }

        public override string ContextKey => "SmartStore.ShippingByWeight";

        public override string HeadMigrationId => "201506290747117_ZipCode";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<ShippingByWeightRecord>(b =>
            {
                b.ToTable("ShippingByWeight");
                b.Property(x => x.Zip).IsMaxLength();
                b.Property(x => x.SmallQuantitySurcharge).HasLegacyDefaultValue(0m);
                b.Property(x => x.SmallQuantityThreshold).HasLegacyDefaultValue(0m);
            });

            base.OnModelCreating(modelBuilder);
        }
    }

    public class TaxRateRecord : BaseEntity
    {
        public int TaxCategoryId { get; set; }
        public int CountryId { get; set; }
        public int StateProvinceId { get; set; }
        public string Zip { get; set; }
        public decimal Percentage { get; set; }
    }

    public class TaxRateContext : PluginObjectContext
    {
        public TaxRateContext(DbContextOptions<TaxRateContext> options) : base(options) { }

        public override string ContextKey => "SmartStore.TaxCountryStateZip";

        public override string HeadMigrationId => "201403112350417_Initial";

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<TaxRateRecord>(b =>
            {
                b.ToTable("TaxRate");
                b.Property(x => x.Percentage).HasPrecision(18, 4);
            });

            base.OnModelCreating(modelBuilder);
        }
    }
}
