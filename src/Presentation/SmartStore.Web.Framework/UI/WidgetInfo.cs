using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Web.Framework.UI
{
    /// <summary>
    /// Something a widget zone renders: a controller action (<see cref="WidgetRouteInfo"/>), a view component (<see cref="ComponentWidget"/>)
    /// or a partial view (<see cref="PartialViewWidget"/>).
    /// </summary>
    public abstract class WidgetInfo : ModelBase
    {
        /// <summary>
        /// Sort order within the widget zone.
        /// </summary>
        public int Order { get; set; }

        /// <summary>
        /// Renders the widget in the view of <paramref name="viewContext"/>.
        /// </summary>
        public abstract Task<IHtmlContent> InvokeAsync(ViewContext viewContext);
    }

    /// <summary>
    /// A widget that renders a view component.
    /// </summary>
    public class ComponentWidget : WidgetInfo
    {
        /// <param name="componentName">The view component name, such as "SearchBox" for <c>SearchBoxViewComponent</c>.</param>
        /// <param name="arguments">The arguments of the component's <c>Invoke</c> or <c>InvokeAsync</c>, as an anonymous object or a dictionary.</param>
        public ComponentWidget(string componentName, object arguments = null)
        {
            Guard.NotEmpty(componentName, nameof(componentName));

            ComponentName = componentName;
            Arguments = arguments;
        }

        public ComponentWidget(Type componentType, object arguments = null)
        {
            Guard.NotNull(componentType, nameof(componentType));

            ComponentType = componentType;
            Arguments = arguments;
        }

        public string ComponentName { get; }
        public Type ComponentType { get; }
        public object Arguments { get; }

        public override Task<IHtmlContent> InvokeAsync(ViewContext viewContext)
        {
            var helper = viewContext.HttpContext.RequestServices.GetRequiredService<IViewComponentHelper>();
            ((IViewContextAware)helper).Contextualize(viewContext);

            return ComponentType != null
                ? helper.InvokeAsync(ComponentType, Arguments)
                : helper.InvokeAsync(ComponentName, Arguments);
        }
    }

    /// <summary>
    /// A widget that renders a partial view.
    /// </summary>
    public class PartialViewWidget : WidgetInfo
    {
        /// <param name="partialName">The partial view name or path, found as by <c>Html.PartialAsync</c>.</param>
        /// <param name="model">The partial's model, or <c>null</c> for the model of the view that renders the zone.</param>
        public PartialViewWidget(string partialName, object model = null)
        {
            Guard.NotEmpty(partialName, nameof(partialName));

            PartialName = partialName;
            Model = model;
        }

        public string PartialName { get; }
        public object Model { get; }

        public override Task<IHtmlContent> InvokeAsync(ViewContext viewContext)
        {
            var helper = viewContext.HttpContext.RequestServices.GetRequiredService<IHtmlHelper>();
            ((IViewContextAware)helper).Contextualize(viewContext);

            return Model != null
                ? helper.PartialAsync(PartialName, Model)
                : helper.PartialAsync(PartialName);
        }
    }
}
