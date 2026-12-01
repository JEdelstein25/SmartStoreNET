using SmartStore.Admin.Models.News;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.News;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/News models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region News

        public static NewsItemModel ToModel(this NewsItem entity)
        {
            return MapperFactory.Map<NewsItem, NewsItemModel>(entity);
        }

        public static NewsItem ToEntity(this NewsItemModel model)
        {
            return MapperFactory.Map<NewsItemModel, NewsItem>(model);
        }

        public static NewsItem ToEntity(this NewsItemModel model, NewsItem entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
