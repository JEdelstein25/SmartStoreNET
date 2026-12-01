using System;
using SmartStore.Core.Domain.Tasks;
using SmartStore.Core.Plugins;

namespace SmartStore.Services.Tasks
{
    public static class TaskExtensions
    {
        /// <summary>
        /// Gets whether the schedule task is visible or not.
        /// </summary>
        /// <param name="task">Scheduled task.</param>
        /// <returns><c>true</c> task is visible, <c>false</c> task is not visible.</returns>
        public static bool IsVisible(this ScheduleTask task)
        {
            Guard.NotNull(task, nameof(task));
            if (task.IsHidden)
            {
                return false;
            }

            try
            {
                var type = Type.GetType(task.Type);
                if (type != null)
                {
                    return PluginManager.IsActivePluginAssembly(type.Assembly);
                }
            }
            catch
            {
                // The task's assembly fails to load, e.g. a removed plugin. Hide it like a task whose type does not resolve.
            }

            return false;
        }
    }
}
