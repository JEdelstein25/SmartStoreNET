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

        public virtual void Render()
        {
            WriteTo(ViewContext.Writer, HtmlEncoder.Default);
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

            // Not disposed: disposing would not close the inner writer anyway, which may be the view's writer.
            var htmlWriter = new HtmlTextWriter(writer);
            WriteHtmlCore(htmlWriter);
            htmlWriter.Flush();
        }

        protected virtual void WriteHtmlCore(HtmlTextWriter writer)
        {
            throw new NotImplementedException();
        }
    }
}
