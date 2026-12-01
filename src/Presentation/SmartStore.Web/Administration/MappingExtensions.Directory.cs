using SmartStore.Admin.Models.Directory;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Directory;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Directory models. MappingExtensions.cs stays excluded until every model it maps is ported,
    /// so a port task moves its models' regions out of it into a MappingExtensions.{ModelFolder}.cs partial like this one.
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Quantity units

        public static QuantityUnitModel ToModel(this QuantityUnit entity)
        {
            return MapperFactory.Map<QuantityUnit, QuantityUnitModel>(entity);
        }

        public static QuantityUnit ToEntity(this QuantityUnitModel model)
        {
            return MapperFactory.Map<QuantityUnitModel, QuantityUnit>(model);
        }

        public static QuantityUnit ToEntity(this QuantityUnitModel model, QuantityUnit entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion

        #region Currencies

        public static CurrencyModel ToModel(this Currency entity)
        {
            return MapperFactory.Map<Currency, CurrencyModel>(entity);
        }

        public static Currency ToEntity(this CurrencyModel model)
        {
            return MapperFactory.Map<CurrencyModel, Currency>(model);
        }

        public static Currency ToEntity(this CurrencyModel model, Currency entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion

        #region Delivery Times

        public static DeliveryTimeModel ToModel(this DeliveryTime entity)
        {
            return MapperFactory.Map<DeliveryTime, DeliveryTimeModel>(entity);
        }

        public static DeliveryTime ToEntity(this DeliveryTimeModel model)
        {
            return MapperFactory.Map<DeliveryTimeModel, DeliveryTime>(model);
        }

        public static DeliveryTime ToEntity(this DeliveryTimeModel model, DeliveryTime entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion

        #region Measure weights

        public static MeasureWeightModel ToModel(this MeasureWeight entity)
        {
            return MapperFactory.Map<MeasureWeight, MeasureWeightModel>(entity);
        }

        public static MeasureWeight ToEntity(this MeasureWeightModel model)
        {
            return MapperFactory.Map<MeasureWeightModel, MeasureWeight>(model);
        }

        public static MeasureWeight ToEntity(this MeasureWeightModel model, MeasureWeight entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion

        #region Measure dimension

        public static MeasureDimensionModel ToModel(this MeasureDimension entity)
        {
            return MapperFactory.Map<MeasureDimension, MeasureDimensionModel>(entity);
        }

        public static MeasureDimension ToEntity(this MeasureDimensionModel model)
        {
            return MapperFactory.Map<MeasureDimensionModel, MeasureDimension>(model);
        }

        public static MeasureDimension ToEntity(this MeasureDimensionModel model, MeasureDimension entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion

        #region Countries / states

        public static CountryModel ToModel(this Country entity)
        {
            return MapperFactory.Map<Country, CountryModel>(entity);
        }

        public static Country ToEntity(this CountryModel model)
        {
            return MapperFactory.Map<CountryModel, Country>(model);
        }

        public static Country ToEntity(this CountryModel model, Country entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static StateProvinceModel ToModel(this StateProvince entity)
        {
            return MapperFactory.Map<StateProvince, StateProvinceModel>(entity);
        }

        public static StateProvince ToEntity(this StateProvinceModel model)
        {
            return MapperFactory.Map<StateProvinceModel, StateProvince>(model);
        }

        public static StateProvince ToEntity(this StateProvinceModel model, StateProvince entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
