using SmartStore.Admin.Models.Themes;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Themes;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Themes models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Theme settings

        public static ThemeListModel ToModel(this ThemeSettings entity)
        {
            return MapperFactory.Map<ThemeSettings, ThemeListModel>(entity);
        }
        public static ThemeSettings ToEntity(this ThemeListModel model)
        {
            return MapperFactory.Map<ThemeListModel, ThemeSettings>(model);
        }
        public static ThemeSettings ToEntity(this ThemeListModel model, ThemeSettings entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
