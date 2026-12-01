using SmartStore.Admin.Models.Plugins;
using SmartStore.ComponentModel;
using SmartStore.Core.Plugins;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Plugins models.
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Plugins

        public static PluginModel ToModel(this PluginDescriptor entity)
        {
            return MapperFactory.Map<PluginDescriptor, PluginModel>(entity);
        }

        #endregion
    }
}
