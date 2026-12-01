using SmartStore.Admin.Models.Topics;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Topics;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Topics models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Topics

        public static TopicModel ToModel(this Topic entity)
        {
            return MapperFactory.Map<Topic, TopicModel>(entity);
        }

        public static Topic ToEntity(this TopicModel model)
        {
            return MapperFactory.Map<TopicModel, Topic>(model);
        }

        public static Topic ToEntity(this TopicModel model, Topic entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
