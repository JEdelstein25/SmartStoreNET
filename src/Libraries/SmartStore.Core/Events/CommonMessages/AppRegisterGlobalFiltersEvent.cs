using Microsoft.AspNetCore.Mvc.Filters;

namespace SmartStore.Core.Events
{
    /// <summary>
    /// Published while the host configures MVC, so that consumers can add global filters
    /// (for example from <c>services.AddControllersWithViews(o => publisher.Publish(new AppRegisterGlobalFiltersEvent { Filters = o.Filters }))</c>).
    /// </summary>
    public class AppRegisterGlobalFiltersEvent
    {
        public FilterCollection Filters { get; set; }
    }
}
