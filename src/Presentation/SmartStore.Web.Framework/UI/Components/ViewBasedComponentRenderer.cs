using System.IO;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SmartStore.Web.Framework.UI
{
    public class ViewBasedComponentRenderer<TComponent> : ComponentRenderer<TComponent> where TComponent : Component
    {
        private readonly string _viewName;

        public ViewBasedComponentRenderer()
            : this(typeof(TComponent).Name)
        {
        }

        public ViewBasedComponentRenderer(string viewName)
        {
            Guard.NotEmpty(viewName, nameof(viewName));

            _viewName = viewName;
        }

        protected virtual string GetViewName()
        {
            return "Components/" + _viewName;
        }

        public override void Render()
        {
            HtmlHelper.RenderPartialAsync(GetViewName(), Component).GetAwaiter().GetResult();
        }

        public override void WriteTo(TextWriter writer, HtmlEncoder encoder)
        {
            HtmlHelper.PartialAsync(GetViewName(), Component).GetAwaiter().GetResult().WriteTo(writer, encoder);
        }
    }
}
