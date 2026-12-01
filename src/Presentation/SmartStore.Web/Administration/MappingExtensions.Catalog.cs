using SmartStore.Admin.Models.Catalog;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Catalog;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Catalog models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Products

        public static ProductModel ToModel(this Product entity)
        {
            return MapperFactory.Map<Product, ProductModel>(entity);
        }

        public static Product ToEntity(this ProductModel model)
        {
            return MapperFactory.Map<ProductModel, Product>(model);
        }

        public static Product ToEntity(this ProductModel model, Product entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion

        #region Product attributes

        public static ProductAttributeModel ToModel(this ProductAttribute entity)
        {
            return MapperFactory.Map<ProductAttribute, ProductAttributeModel>(entity);
        }

        public static ProductAttribute ToEntity(this ProductAttributeModel model)
        {
            return MapperFactory.Map<ProductAttributeModel, ProductAttribute>(model);
        }

        public static ProductAttribute ToEntity(this ProductAttributeModel model, ProductAttribute entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static ProductAttributeOptionModel ToModel(this ProductAttributeOption entity)
        {
            return MapperFactory.Map<ProductAttributeOption, ProductAttributeOptionModel>(entity);
        }

        public static ProductAttributeOption ToEntity(this ProductAttributeOptionModel model)
        {
            return MapperFactory.Map<ProductAttributeOptionModel, ProductAttributeOption>(model);
        }

        public static ProductAttributeOption ToEntity(this ProductAttributeOptionModel model, ProductAttributeOption entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion

        #region Product bundle items

        public static ProductBundleItemModel ToModel(this ProductBundleItem entity)
        {
            return MapperFactory.Map<ProductBundleItem, ProductBundleItemModel>(entity);
        }

        public static ProductBundleItem ToEntity(this ProductBundleItemModel model)
        {
            return MapperFactory.Map<ProductBundleItemModel, ProductBundleItem>(model);
        }

        public static ProductBundleItem ToEntity(this ProductBundleItemModel model, ProductBundleItem entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion

        #region Attribute combinations

        public static ProductVariantAttributeCombinationModel ToModel(this ProductVariantAttributeCombination entity)
        {
            return MapperFactory.Map<ProductVariantAttributeCombination, ProductVariantAttributeCombinationModel>(entity);
        }

        public static ProductVariantAttributeCombination ToEntity(this ProductVariantAttributeCombinationModel model)
        {
            return MapperFactory.Map<ProductVariantAttributeCombinationModel, ProductVariantAttributeCombination>(model);
        }

        public static ProductVariantAttributeCombination ToEntity(this ProductVariantAttributeCombinationModel model, ProductVariantAttributeCombination entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
