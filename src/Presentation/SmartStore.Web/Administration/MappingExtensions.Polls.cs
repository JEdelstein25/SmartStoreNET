using SmartStore.Admin.Models.Polls;
using SmartStore.ComponentModel;
using SmartStore.Core.Domain.Polls;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Polls models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Polls

        public static PollModel ToModel(this Poll entity)
        {
            return MapperFactory.Map<Poll, PollModel>(entity);
        }

        public static Poll ToEntity(this PollModel model)
        {
            return MapperFactory.Map<PollModel, Poll>(model);
        }

        public static Poll ToEntity(this PollModel model, Poll entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        #endregion
    }
}
