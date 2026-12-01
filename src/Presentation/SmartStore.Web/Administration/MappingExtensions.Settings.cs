using SmartStore.Admin.Models.Settings;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Blogs;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Forums;
using SmartStore.Core.Domain.Media;
using SmartStore.Core.Domain.News;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Shipping;
using SmartStore.Core.Domain.Tax;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Settings models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Settings

        public static TaxSettingsModel ToModel(this TaxSettings entity)
        {
            return MapperFactory.Map<TaxSettings, TaxSettingsModel>(entity);
        }
        public static TaxSettings ToEntity(this TaxSettingsModel model)
        {
            return MapperFactory.Map<TaxSettingsModel, TaxSettings>(model);
        }
        public static TaxSettings ToEntity(this TaxSettingsModel model, TaxSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static ShippingSettingsModel ToModel(this ShippingSettings entity)
        {
            return MapperFactory.Map<ShippingSettings, ShippingSettingsModel>(entity);
        }
        public static ShippingSettings ToEntity(this ShippingSettingsModel model)
        {
            return MapperFactory.Map<ShippingSettingsModel, ShippingSettings>(model);
        }
        public static ShippingSettings ToEntity(this ShippingSettingsModel model, ShippingSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static ForumSettingsModel ToModel(this ForumSettings entity)
        {
            return MapperFactory.Map<ForumSettings, ForumSettingsModel>(entity);
        }
        public static ForumSettings ToEntity(this ForumSettingsModel model)
        {
            return MapperFactory.Map<ForumSettingsModel, ForumSettings>(model);
        }
        public static ForumSettings ToEntity(this ForumSettingsModel model, ForumSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static BlogSettingsModel ToModel(this BlogSettings entity)
        {
            return MapperFactory.Map<BlogSettings, BlogSettingsModel>(entity);
        }
        public static BlogSettings ToEntity(this BlogSettingsModel model)
        {
            return MapperFactory.Map<BlogSettingsModel, BlogSettings>(model);
        }
        public static BlogSettings ToEntity(this BlogSettingsModel model, BlogSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static NewsSettingsModel ToModel(this NewsSettings entity)
        {
            return MapperFactory.Map<NewsSettings, NewsSettingsModel>(entity);
        }
        public static NewsSettings ToEntity(this NewsSettingsModel model)
        {
            return MapperFactory.Map<NewsSettingsModel, NewsSettings>(model);
        }
        public static NewsSettings ToEntity(this NewsSettingsModel model, NewsSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static CatalogSettingsModel ToModel(this CatalogSettings entity)
        {
            return MapperFactory.Map<CatalogSettings, CatalogSettingsModel>(entity);
        }
        public static CatalogSettings ToEntity(this CatalogSettingsModel model)
        {
            return MapperFactory.Map<CatalogSettingsModel, CatalogSettings>(model);
        }
        public static CatalogSettings ToEntity(this CatalogSettingsModel model, CatalogSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static RewardPointsSettingsModel ToModel(this RewardPointsSettings entity)
        {
            return MapperFactory.Map<RewardPointsSettings, RewardPointsSettingsModel>(entity);
        }
        public static RewardPointsSettings ToEntity(this RewardPointsSettingsModel model)
        {
            return MapperFactory.Map<RewardPointsSettingsModel, RewardPointsSettings>(model);
        }
        public static RewardPointsSettings ToEntity(this RewardPointsSettingsModel model, RewardPointsSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static OrderSettingsModel ToModel(this OrderSettings entity)
        {
            return MapperFactory.Map<OrderSettings, OrderSettingsModel>(entity);
        }
        public static OrderSettings ToEntity(this OrderSettingsModel model)
        {
            return MapperFactory.Map<OrderSettingsModel, OrderSettings>(model);
        }
        public static OrderSettings ToEntity(this OrderSettingsModel model, OrderSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static ShoppingCartSettingsModel ToModel(this ShoppingCartSettings entity)
        {
            return MapperFactory.Map<ShoppingCartSettings, ShoppingCartSettingsModel>(entity);
        }
        public static ShoppingCartSettings ToEntity(this ShoppingCartSettingsModel model)
        {
            return MapperFactory.Map<ShoppingCartSettingsModel, ShoppingCartSettings>(model);
        }
        public static ShoppingCartSettings ToEntity(this ShoppingCartSettingsModel model, ShoppingCartSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static MediaSettingsModel ToModel(this MediaSettings entity)
        {
            return MapperFactory.Map<MediaSettings, MediaSettingsModel>(entity);
        }
        public static MediaSettings ToEntity(this MediaSettingsModel model)
        {
            return MapperFactory.Map<MediaSettingsModel, MediaSettings>(model);
        }
        public static MediaSettings ToEntity(this MediaSettingsModel model, MediaSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static CustomerUserSettingsModel.CustomerSettingsModel ToModel(this CustomerSettings entity)
        {
            return MapperFactory.Map<CustomerSettings, CustomerUserSettingsModel.CustomerSettingsModel>(entity);
        }
        public static CustomerSettings ToEntity(this CustomerUserSettingsModel.CustomerSettingsModel model)
        {
            return MapperFactory.Map<CustomerUserSettingsModel.CustomerSettingsModel, CustomerSettings>(model);
        }
        public static CustomerSettings ToEntity(this CustomerUserSettingsModel.CustomerSettingsModel model, CustomerSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static CustomerUserSettingsModel.AddressSettingsModel ToModel(this AddressSettings entity)
        {
            return MapperFactory.Map<AddressSettings, CustomerUserSettingsModel.AddressSettingsModel>(entity);
        }
        public static AddressSettings ToEntity(this CustomerUserSettingsModel.AddressSettingsModel model)
        {
            return MapperFactory.Map<CustomerUserSettingsModel.AddressSettingsModel, AddressSettings>(model);
        }
        public static AddressSettings ToEntity(this CustomerUserSettingsModel.AddressSettingsModel model, AddressSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static CustomerUserSettingsModel.PrivacySettingsModel ToModel(this PrivacySettings entity)
        {
            return MapperFactory.Map<PrivacySettings, CustomerUserSettingsModel.PrivacySettingsModel>(entity);
        }
        public static PrivacySettings ToEntity(this CustomerUserSettingsModel.PrivacySettingsModel model)
        {
            return MapperFactory.Map<CustomerUserSettingsModel.PrivacySettingsModel, PrivacySettings>(model);
        }
        public static PrivacySettings ToEntity(this CustomerUserSettingsModel.PrivacySettingsModel model, PrivacySettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
