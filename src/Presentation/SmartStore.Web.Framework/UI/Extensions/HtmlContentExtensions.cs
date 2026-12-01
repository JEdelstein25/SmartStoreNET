using System;
using System.IO;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;

namespace SmartStore.Web.Framework
{
    public static class HtmlContentExtensions
    {
        /// <summary>
        /// Renders the content to a string (what MVC 5's <c>IHtmlString.ToHtmlString()</c> returned).
        /// </summary>
        public static string ToHtmlString(this IHtmlContent content)
        {
            if (content == null)
            {
                return string.Empty;
            }

            if (content is HtmlString str)
            {
                return str.Value ?? string.Empty;
            }

            using (var writer = new StringWriter())
            {
                content.WriteTo(writer, HtmlEncoder.Default);
                return writer.ToString();
            }
        }

        /// <summary>
        /// Creates a <see cref="HelperResult"/> that writes <paramref name="write"/> synchronously
        /// (MVC 5's <c>new HelperResult(writer => ...)</c>).
        /// </summary>
        public static HelperResult CreateHelperResult(Action<TextWriter> write)
        {
            Guard.NotNull(write, nameof(write));

            return new HelperResult(writer =>
            {
                write(writer);
                return Task.CompletedTask;
            });
        }

        /// <summary>
        /// Gets an <see cref="IUrlHelper"/> for the view (MVC 5's <c>new UrlHelper(ViewContext.RequestContext)</c>).
        /// </summary>
        public static IUrlHelper GetUrlHelper(this ViewContext viewContext)
        {
            Guard.NotNull(viewContext, nameof(viewContext));

            return viewContext.HttpContext.RequestServices.GetRequiredService<IUrlHelperFactory>().GetUrlHelper(viewContext);
        }

        /// <summary>
        /// Renders a view component in place of an MVC 5 child action (<c>Html.Action</c>).
        /// The component runs when the returned content is written.
        /// </summary>
        public static IHtmlContent ViewComponent(this IHtmlHelper html, string componentName, object arguments = null)
        {
            Guard.NotNull(html, nameof(html));
            Guard.NotEmpty(componentName, nameof(componentName));

            var viewContext = html.ViewContext;

            return new HelperResult(async writer =>
            {
                var helper = viewContext.HttpContext.RequestServices.GetRequiredService<IViewComponentHelper>();
                ((IViewContextAware)helper).Contextualize(viewContext);

                var content = await helper.InvokeAsync(componentName, arguments);
                content.WriteTo(writer, HtmlEncoder.Default);
            });
        }
    }
}
