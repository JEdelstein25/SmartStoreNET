using System;
using System.ComponentModel;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Localization;
using SmartStore.Services.Localization;

namespace SmartStore.Web.Framework.UI
{
    public class ComponentFactory<TModel> : IHideObjectMembers
    {
        public ComponentFactory(IHtmlHelper<TModel> helper)
        {
            this.HtmlHelper = helper;
        }

        [EditorBrowsable(EditorBrowsableState.Never)]
        public IHtmlHelper<TModel> HtmlHelper
        {
            get;
            set;
        }

        private IServiceProvider Services => this.HtmlHelper.ViewContext.HttpContext.RequestServices;

        #region Builders

        public virtual TabStripBuilder<TModel> TabStrip()
        {
            return new TabStripBuilder<TModel>(new TabStrip(), this.HtmlHelper);
        }

        public virtual WindowBuilder<TModel> Window()
        {
            return new WindowBuilder<TModel>(new Window(), this.HtmlHelper);
        }

        public virtual PagerBuilder<TModel> Pager(string viewDataKey)
        {
            var dataSource = this.HtmlHelper.ViewContext.ViewData.Eval(viewDataKey) as IPageable;

            if (dataSource == null)
            {
                throw new InvalidOperationException(string.Format("Item in ViewData with key '{0}' is not an IPageable.", viewDataKey));
            }

            return Pager(dataSource);
        }

        public virtual PagerBuilder<TModel> Pager(int pageIndex, int pageSize, int totalItemsCount)
        {
            return Pager(new PagedList(pageIndex, pageSize, totalItemsCount));
        }

        public virtual PagerBuilder<TModel> Pager(int pageCount)
        {
            // for simple pagers without active state (e.g. forum topic mini pager)
            return Pager(new PagedList(0, 1, pageCount));
        }

        public virtual PagerBuilder<TModel> Pager(IPageable model)
        {
            Guard.NotNull(model, nameof(model));
            return new PagerBuilder<TModel>(new Pager(Services.GetService<ILocalizationService>()), this.HtmlHelper).Model(model);
        }

        public virtual EntityPickerBuilder<TModel> EntityPicker()
        {
            return new EntityPickerBuilder<TModel>(new EntityPicker(), this.HtmlHelper);
        }

        public virtual FileUploaderBuilder<TModel> FileUploader()
        {
            return new FileUploaderBuilder<TModel>(new FileUploader(Services.GetService<Localizer>()), this.HtmlHelper);
        }

        public virtual MenuBuilder<TModel> Menu()
        {
            return new MenuBuilder<TModel>(new Menu(), this.HtmlHelper).WithRenderer(new MenuRenderer());
        }

        #endregion
    }
}
