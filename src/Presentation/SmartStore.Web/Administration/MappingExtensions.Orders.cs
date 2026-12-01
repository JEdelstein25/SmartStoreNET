using SmartStore.Admin.Models.Orders;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Orders;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Orders models.
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Checkout attributes

        public static CheckoutAttributeModel ToModel(this CheckoutAttribute entity)
        {
            return MapperFactory.Map<CheckoutAttribute, CheckoutAttributeModel>(entity);
        }

        public static CheckoutAttribute ToEntity(this CheckoutAttributeModel model)
        {
            return MapperFactory.Map<CheckoutAttributeModel, CheckoutAttribute>(model);
        }

        public static CheckoutAttribute ToEntity(this CheckoutAttributeModel model, CheckoutAttribute entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static CheckoutAttributeValueModel ToModel(this CheckoutAttributeValue entity)
        {
            return MapperFactory.Map<CheckoutAttributeValue, CheckoutAttributeValueModel>(entity);
        }

        public static CheckoutAttributeValue ToEntity(this CheckoutAttributeValueModel model)
        {
            return MapperFactory.Map<CheckoutAttributeValueModel, CheckoutAttributeValue>(model);
        }

        public static CheckoutAttributeValue ToEntity(this CheckoutAttributeValueModel model, CheckoutAttributeValue entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion

        #region Gift Cards

        public static GiftCardModel ToModel(this GiftCard entity)
        {
            return MapperFactory.Map<GiftCard, GiftCardModel>(entity);
        }

        public static GiftCard ToEntity(this GiftCardModel model)
        {
            return MapperFactory.Map<GiftCardModel, GiftCard>(model);
        }

        public static GiftCard ToEntity(this GiftCardModel model, GiftCard entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
