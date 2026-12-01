using System;
using System.IO;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace SmartStore.Web.Framework.UI
{
    public abstract class ComponentRenderer<TComponent> : IHtmlContent where TComponent : Component
    {
        private IUrlHelper _urlHelper;

        protected ComponentRenderer()
        {
        }

        protected ComponentRenderer(TComponent component)
        {
            this.Component = component;
        }

        protected internal TComponent Component
        {
            get;
            set;
        }

        protected internal IHtmlHelper HtmlHelper
        {
            get;
            internal set;
        }

        protected internal ViewContext ViewContext
        {
            get;
            internal set;
        }

        protected internal ViewDataDictionary ViewData
        {
            get;
            internal set;
        }

        /// <summary>
        /// The URL helper of the view (MVC 5's <c>new UrlHelper(ViewContext.RequestContext)</c>).
        /// </summary>
        protected IUrlHelper Url => _urlHelper ??= ViewContext.GetUrlHelper();

        public virtual void VerifyState()
        {
            Guard.NotNull(this.Component, nameof(this.Component));

            if (this.Component.NameIsRequired && !this.Component.Id.HasValue())
            {
                throw Error.InvalidOperation("A component must have a unique 'Name'. Please provide a name.");
            }
        }

        protected string SanitizeId(string id)
        {
            return id.SanitizeHtmlId();
        }

        /// <summary>
        /// Writes the component in place of the calling view code (<c>@{ Html.SmartStore().Window()...Render(); }</c>).
        /// The markup is rendered to a string and appended to the view's buffer, which Razor writes to the response
        /// asynchronously; writing or flushing the response synchronously throws under Kestrel.
        /// </summary>
        public virtual void Render()
        {
            ViewContext.Writer.Write(ToHtmlString());
        }

        public virtual string ToHtmlString()
        {
            using (var stringWriter = new StringWriter())
            {
                WriteTo(stringWriter, HtmlEncoder.Default);
                return stringWriter.ToString();
            }
        }

        public virtual void WriteTo(TextWriter writer, HtmlEncoder encoder)
        {
            this.VerifyState();
            this.Component.Id = SanitizeId(this.Component.Id);

            // Neither disposed nor flushed: HtmlTextWriter writes straight through, and flushing the view's writer
            // (or the response writer Razor passes when it writes its buffer) writes to the response synchronously.
            WriteHtmlCore(new HtmlTextWriter(writer));
        }

        protected virtual void WriteHtmlCore(HtmlTextWriter writer)
        {
            throw new NotImplementedException();
        }
    }
}
