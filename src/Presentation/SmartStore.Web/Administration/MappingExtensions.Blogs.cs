using SmartStore.Admin.Models.Blogs;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Blogs;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Blogs models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Blog

        public static BlogPostModel ToModel(this BlogPost entity)
        {
            return MapperFactory.Map<BlogPost, BlogPostModel>(entity);
        }

        public static BlogPost ToEntity(this BlogPostModel model)
        {
            return MapperFactory.Map<BlogPostModel, BlogPost>(model);
        }

        public static BlogPost ToEntity(this BlogPostModel model, BlogPost entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
