using SmartStore.Admin.Models.Logging;
using SmartStore.Core.Domain.Logging;
using SmartStore.ComponentModel;

namespace SmartStore.Admin
{
    /// <summary>
    /// Mappings of the ported Models/Logging models (see MappingExtensions.Directory.cs).
    /// </summary>
    public static partial class MappingExtensions
    {
        #region Log

        public static LogModel ToModel(this Log entity)
        {
            return MapperFactory.Map<Log, LogModel>(entity);
        }

        public static Log ToEntity(this LogModel model)
        {
            return MapperFactory.Map<LogModel, Log>(model);
        }

        public static Log ToEntity(this LogModel model, Log entity)
        {
            MapperFactory.Map(model, entity);
            return entity;
        }

        public static ActivityLogTypeModel ToModel(this ActivityLogType entity)
        {
            return MapperFactory.Map<ActivityLogType, ActivityLogTypeModel>(entity);
        }

        public static ActivityLogModel ToModel(this ActivityLog entity)
        {
            return MapperFactory.Map<ActivityLog, ActivityLogModel>(entity);
        }

        #endregion
    }
}
