using System.Collections.Generic;

namespace SmartStore.Web.Framework.UI
{
    public interface IWidgetSelector
    {
        IEnumerable<WidgetInfo> GetWidgets(string widgetZone, object model);
    }
}
