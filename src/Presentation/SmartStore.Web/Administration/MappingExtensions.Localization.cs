using SmartStore.Admin.Models.Localization;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Localization;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Localization models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Languages

        public static LanguageModel ToModel(this Language entity)
        {
            return MapperFactory.Map<Language, LanguageModel>(entity);
        }

        public static Language ToEntity(this LanguageModel model)
        {
            return MapperFactory.Map<LanguageModel, Language>(model);
        }

        public static Language ToEntity(this LanguageModel model, Language entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
