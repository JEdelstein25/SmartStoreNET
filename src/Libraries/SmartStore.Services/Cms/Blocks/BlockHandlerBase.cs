using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using SmartStore.ComponentModel;
using SmartStore.Core.Logging;
using SmartStore.Services.Localization;
using SmartStore.Utilities;

namespace SmartStore.Services.Cms.Blocks
{
    public abstract class BlockHandlerBase<T> : IBlockHandler<T> where T : IBlock
    {
        public ICommonServices Services { get; set; }

        public ILogger Logger { get; set; }

        public ILocalizedEntityService LocalizedEntityService { get; set; }

        public virtual T Create(IBlockEntity entity)
        {
            return Activator.CreateInstance<T>();
        }

        public virtual T Load(IBlockEntity entity, StoryViewMode viewMode)
        {
            Guard.NotNull(entity, nameof(entity));

            var block = Create(entity);
            var json = entity.Model;

            if (json.IsEmpty())
            {
                return block;
            }

            JsonConvert.PopulateObject(json, block);

            if (block is IBindableBlock bindableBlock)
            {
                bindableBlock.BindEntityName = entity.BindEntityName;
                bindableBlock.BindEntityId = entity.BindEntityId;
            }

            return block;
        }

        public virtual bool IsValid(T block)
        {
            return true;
        }

        public virtual void Save(T block, IBlockEntity entity)
        {
            Guard.NotNull(entity, nameof(entity));

            if (block == null)
            {
                return;
            }

            var settings = new JsonSerializerSettings
            {
                ContractResolver = SmartContractResolver.Instance,
                TypeNameHandling = TypeNameHandling.Objects,
                ReferenceLoopHandling = ReferenceLoopHandling.Ignore,
                ObjectCreationHandling = ObjectCreationHandling.Replace,
                NullValueHandling = NullValueHandling.Ignore
            };

            entity.Model = JsonConvert.SerializeObject(block, Formatting.None, settings);

            // save BindEntintyName & BindEntintyId
            if (block is IBindableBlock bindableBlock)
            {
                entity.BindEntityId = bindableBlock.BindEntityId;
                entity.BindEntityName = bindableBlock.BindEntityName;
            }
        }

        public virtual void AfterSave(IBlockContainer container, IBlockEntity entity)
        {
            // Default impl does nothing.
        }

        public virtual void BeforeRender(IBlockContainer container, StoryViewMode viewMode, IBlockHtmlParts htmlParts)
        {
            // Default impl does nothing.
        }

        public virtual string Clone(IBlockEntity sourceEntity, IBlockEntity clonedEntity)
        {
            return sourceEntity.Model;
        }

        public Task RenderAsync(IBlockContainer element, IEnumerable<string> templates, IHtmlHelper htmlHelper)
        {
            return RenderCoreAsync(element, templates, htmlHelper, htmlHelper.ViewContext.Writer);
        }

        public async Task<IHtmlContent> ToHtmlStringAsync(IBlockContainer element, IEnumerable<string> templates, IHtmlHelper htmlHelper)
        {
            using (var writer = new StringWriter(CultureInfo.CurrentCulture))
            {
                await RenderCoreAsync(element, templates, htmlHelper, writer);
                return new HtmlString(writer.ToString());
            }
        }

        protected virtual Task RenderCoreAsync(IBlockContainer element, IEnumerable<string> templates, IHtmlHelper htmlHelper, TextWriter textWriter)
        {
            return RenderByViewAsync(element, templates, htmlHelper, textWriter);
        }

        protected async Task RenderByViewAsync(IBlockContainer element, IEnumerable<string> templates, IHtmlHelper htmlHelper, TextWriter textWriter)
        {
            Guard.NotNull(element, nameof(element));
            Guard.NotNull(templates, nameof(templates));
            Guard.NotNull(htmlHelper, nameof(htmlHelper));
            Guard.NotNull(textWriter, nameof(textWriter));

            var viewContext = htmlHelper.ViewContext;
            var actionContext = new ActionContext(viewContext.HttpContext, GetBlockRouteData(element, viewContext), viewContext.ActionDescriptor);

            var viewResult = FindFirstView(element.Metadata, templates, actionContext, out var searchedLocations);

            if (viewResult == null)
            {
                var msg = string.Format("No template found for '{0}'. Searched locations:\n{1}.", string.Join(", ", templates), string.Join("\n", searchedLocations));
                Logger.Debug(msg);
                throw new FileNotFoundException(msg);
            }

            var viewData = new ViewDataDictionary(htmlHelper.MetadataProvider, viewContext.ModelState)
            {
                Model = element.Block
            };
            viewData.TemplateInfo.HtmlFieldPrefix = "Block";

            var blockViewContext = new ViewContext(viewContext, viewResult.View, viewData, textWriter);

            await viewResult.View.RenderAsync(blockViewContext);
        }

        private ViewEngineResult FindFirstView(IBlockMetadata blockMetadata, IEnumerable<string> templates, ActionContext actionContext, out ICollection<string> searchedLocations)
        {
            searchedLocations = new List<string>();

            var viewEngine = actionContext.HttpContext.RequestServices.GetRequiredService<ICompositeViewEngine>();

            foreach (var template in templates)
            {
                var viewName = string.Concat("BlockTemplates/", blockMetadata.SystemName, "/", template);
                var viewResult = viewEngine.FindView(actionContext, viewName, isMainPage: false);
                searchedLocations.AddRange(viewResult.SearchedLocations);
                if (viewResult.View != null)
                {
                    return viewResult;
                }
            }

            return null;
        }

        protected async Task RenderByViewComponentAsync(IBlockContainer element, IEnumerable<string> templates, IHtmlHelper htmlHelper, TextWriter textWriter)
        {
            Guard.NotNull(element, nameof(element));
            Guard.NotNull(templates, nameof(templates));
            Guard.NotNull(htmlHelper, nameof(htmlHelper));
            Guard.NotNull(textWriter, nameof(textWriter));

            var component = templates.Select(x => GetViewComponent(element, x)).FirstOrDefault();
            if (component == null)
            {
                throw new InvalidOperationException("The return value of the 'GetViewComponent()' method cannot be NULL.");
            }

            var viewContext = new ViewContext(htmlHelper.ViewContext, htmlHelper.ViewContext.View, htmlHelper.ViewData, textWriter)
            {
                RouteData = GetBlockRouteData(element, htmlHelper.ViewContext)
            };

            var services = viewContext.HttpContext.RequestServices;
            var viewComponentHelper = services.GetRequiredService<IViewComponentHelper>();
            ((IViewContextAware)viewComponentHelper).Contextualize(viewContext);

            var content = component.ViewComponentType != null
                ? await viewComponentHelper.InvokeAsync(component.ViewComponentType, component.Arguments)
                : await viewComponentHelper.InvokeAsync(component.ViewComponentName, component.Arguments);

            content.WriteTo(textWriter, services.GetRequiredService<HtmlEncoder>());
        }

        /// <summary>
        /// Gets the view component that renders the block for <see cref="RenderByViewComponentAsync"/>.
        /// Set either <see cref="ViewComponentResult.ViewComponentName"/> or <see cref="ViewComponentResult.ViewComponentType"/>,
        /// and pass the component's arguments in <see cref="ViewComponentResult.Arguments"/>.
        /// </summary>
        protected virtual ViewComponentResult GetViewComponent(IBlockContainer element, string template)
        {
            throw new NotImplementedException();
        }

        /// <summary>
        /// Plugin blocks search their views in the plugin's area, so the "area" route value is changed for them.
        /// </summary>
        private static RouteData GetBlockRouteData(IBlockContainer element, ViewContext viewContext)
        {
            if (element.Metadata.IsInbuilt)
            {
                return viewContext.RouteData;
            }

            var routeData = new RouteData(viewContext.RouteData);
            routeData.Values["area"] = element.Metadata.AreaName;
            return routeData;
        }
    }
}
