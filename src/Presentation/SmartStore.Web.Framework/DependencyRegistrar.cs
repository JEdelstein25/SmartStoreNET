using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using Autofac;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SmartStore.ComponentModel;
using SmartStore.Core;
using SmartStore.Core.Async;
using SmartStore.Core.Caching;
using SmartStore.Core.Configuration;
using SmartStore.Core.Data;
using SmartStore.Core.Data.Hooks;
using SmartStore.Core.Domain.DataExchange;
using SmartStore.Core.Email;
using SmartStore.Core.Events;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Core.IO;
using SmartStore.Core.Localization;
using SmartStore.Core.Logging;
using SmartStore.Core.Packaging;
using SmartStore.Core.Plugins;
using SmartStore.Core.Search;
using SmartStore.Core.Security;
using SmartStore.Core.Themes;
using SmartStore.Data;
using SmartStore.Data.Caching;
using SmartStore.Rules;
using SmartStore.Services;
using SmartStore.Services.Affiliates;
using SmartStore.Services.Authentication;
using SmartStore.Services.Authentication.External;
using SmartStore.Services.Blogs;
using SmartStore.Services.Cart.Rules;
using SmartStore.Services.Catalog;
using SmartStore.Services.Catalog.Extensions;
using SmartStore.Services.Catalog.Importer;
using SmartStore.Services.Catalog.Modelling;
using SmartStore.Services.Catalog.Rules;
using SmartStore.Services.Cms;
using SmartStore.Services.Common;
using SmartStore.Services.Configuration;
using SmartStore.Services.Customers;
using SmartStore.Services.Customers.Importer;
using SmartStore.Services.DataExchange;
using SmartStore.Services.DataExchange.Export;
using SmartStore.Services.DataExchange.Import;
using SmartStore.Services.Directory;
using SmartStore.Services.Discounts;
using SmartStore.Services.Events;
using SmartStore.Services.Forums;
using SmartStore.Services.Helpers;
using SmartStore.Services.Localization;
using SmartStore.Services.Logging;
using SmartStore.Services.Media;
using SmartStore.Services.Media.Storage;
using SmartStore.Services.Messages;
using SmartStore.Services.Messages.Importer;
using SmartStore.Services.News;
using SmartStore.Services.Orders;
using SmartStore.Services.Payments;
using SmartStore.Services.Pdf;
using SmartStore.Services.Polls;
using SmartStore.Services.Rules;
using SmartStore.Services.Search;
using SmartStore.Services.Search.Extensions;
using SmartStore.Services.Search.Modelling;
using SmartStore.Services.Search.Rendering;
using SmartStore.Services.Security;
using SmartStore.Services.Seo;
using SmartStore.Services.Shipping;
using SmartStore.Services.Stores;
using SmartStore.Services.Tasks;
using SmartStore.Services.Tax;
using SmartStore.Services.Themes;
using SmartStore.Services.Topics;
using SmartStore.Templating;
using SmartStore.Templating.Liquid;
using SmartStore.Utilities;
using SmartStore.Web.Framework.Bundling;
using SmartStore.Web.Framework.Filters;
using SmartStore.Web.Framework.Plugins;
using SmartStore.Web.Framework.Routing;
using SmartStore.Web.Framework.Theming;
using SmartStore.Web.Framework.Theming.Assets;
using SmartStore.Web.Framework.UI;
using SmartStore.Web.Framework.WebApi.Caching;
using Module = Autofac.Module;

// Registrations for types in folders that are not ported to ASP.NET Core yet are commented out
// with the task that ports them: #149 controllers and filters, #151 routing,
// #152 localization helpers, #154 theming, #155 bundling and assets,
// #159 and section #22 Web API.
namespace SmartStore.Web.Framework
{
    public class DependencyRegistrar : IDependencyRegistrar
    {
        public virtual void Register(ContainerBuilder builder, ITypeFinder typeFinder, bool isActiveModule)
        {
            // plugins
            var pluginFinder = PluginFinder.Current;
            builder.RegisterInstance(pluginFinder);
            builder.RegisterType<PluginMediator>();

            // modules
            builder.RegisterModule(new CoreModule(typeFinder));
            builder.RegisterModule(new MediaModule(typeFinder));
            builder.RegisterModule(new DbModule(typeFinder));
            builder.RegisterModule(new CachingModule());
            builder.RegisterModule(new SearchModule());
            builder.RegisterModule(new LocalizationModule());
            builder.RegisterModule(new MessagingModule());
            builder.RegisterModule(new WebModule(typeFinder));
            // Section #22 registers the API controllers, WebApiConfigurationPublisher and the Repository and Service
            // properties of WebApiEntityController<,> in the WebApi plugin (see git history of the former WebApiModule).
            builder.RegisterModule(new WebApiModule());
            builder.RegisterModule(new UiModule(typeFinder));
            builder.RegisterModule(new IOModule());
            builder.RegisterModule(new PackagingModule());
            builder.RegisterModule(new ProvidersModule(typeFinder, pluginFinder));
            builder.RegisterModule(new TasksModule(typeFinder));
            builder.RegisterModule(new DataExchangeModule(typeFinder));
            builder.RegisterModule(new EventModule(typeFinder, pluginFinder));
            builder.RegisterModule(new RuleModule(typeFinder));
        }

        public int Order => -100;
    }

    #region Modules

    internal class CoreModule : Module
    {
        private readonly ITypeFinder _typeFinder;

        public CoreModule(ITypeFinder typeFinder)
        {
            _typeFinder = typeFinder;
        }

        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<ApplicationEnvironment>().As<IApplicationEnvironment>().SingleInstance();

            // sources
            builder.RegisterGeneric(typeof(WorkValues<>)).InstancePerLifetimeScope();
            builder.RegisterSource(new SettingsSource());
            builder.RegisterSource(new WorkSource());

            // Logging stuff
            builder.RegisterType<Notifier>().As<INotifier>().InstancePerLifetimeScope();
            builder.RegisterType<DbLogService>().As<ILogService>().InstancePerLifetimeScope();
            builder.RegisterType<CustomerActivityService>().As<ICustomerActivityService>().InstancePerLifetimeScope();

            // web helper
            builder.RegisterType<WebHelper>().As<IWebHelper>().InstancePerLifetimeScope();

            // work context
            builder.RegisterType<WebWorkContext>().As<IWorkContext>().InstancePerLifetimeScope();

            // store context
            builder.RegisterType<WebStoreContext>().As<IStoreContext>().InstancePerLifetimeScope();

            // services
            builder.RegisterType<CategoryService>().As<ICategoryService>().As<IXmlSitemapPublisher>().InstancePerLifetimeScope();

            builder.RegisterType<ManufacturerService>().As<IManufacturerService>()
                .As<IXmlSitemapPublisher>()
                .WithNullCache()
                .InstancePerLifetimeScope();

            builder.RegisterType<ProductService>().As<IProductService>().InstancePerLifetimeScope();

            builder.RegisterType<BackInStockSubscriptionService>().As<IBackInStockSubscriptionService>().InstancePerLifetimeScope();
            builder.RegisterType<CompareProductsService>().As<ICompareProductsService>().InstancePerLifetimeScope();
            builder.RegisterType<RecentlyViewedProductsService>().As<IRecentlyViewedProductsService>().InstancePerLifetimeScope();
            builder.RegisterType<PriceCalculationService>().As<IPriceCalculationService>().InstancePerLifetimeScope();
            builder.RegisterType<PriceFormatter>().As<IPriceFormatter>().InstancePerLifetimeScope();
            builder.RegisterType<ProductAttributeFormatter>().As<IProductAttributeFormatter>().InstancePerLifetimeScope();
            builder.RegisterType<ProductAttributeParser>().As<IProductAttributeParser>().InstancePerLifetimeScope();
            builder.RegisterType<ProductAttributeService>().As<IProductAttributeService>().InstancePerLifetimeScope();
            builder.RegisterType<CopyProductService>().As<ICopyProductService>().InstancePerLifetimeScope();
            builder.RegisterType<SpecificationAttributeService>().As<ISpecificationAttributeService>().InstancePerLifetimeScope();
            builder.RegisterType<ProductTemplateService>().As<IProductTemplateService>().InstancePerLifetimeScope();
            builder.RegisterType<CategoryTemplateService>().As<ICategoryTemplateService>().InstancePerLifetimeScope();
            builder.RegisterType<ManufacturerTemplateService>().As<IManufacturerTemplateService>().InstancePerLifetimeScope();
            builder.RegisterType<ProductTagService>().As<IProductTagService>().InstancePerLifetimeScope();
            builder.RegisterType<ProductVariantQueryFactory>().As<IProductVariantQueryFactory>().InstancePerLifetimeScope();
            builder.RegisterType<ProductUrlHelper>().InstancePerLifetimeScope();

            builder.RegisterType<AffiliateService>().As<IAffiliateService>().InstancePerLifetimeScope();
            builder.RegisterType<AddressService>().As<IAddressService>().InstancePerLifetimeScope();
            builder.RegisterType<GenericAttributeService>().As<IGenericAttributeService>().InstancePerLifetimeScope();
            builder.RegisterType<MaintenanceService>().As<IMaintenanceService>().InstancePerLifetimeScope();

            builder.RegisterType<CustomerContentService>().As<ICustomerContentService>().InstancePerLifetimeScope();
            builder.RegisterType<CustomerService>().As<ICustomerService>().InstancePerLifetimeScope();
            builder.RegisterType<CustomerRegistrationService>().As<ICustomerRegistrationService>().InstancePerLifetimeScope();
            builder.RegisterType<CustomerReportService>().As<ICustomerReportService>().InstancePerLifetimeScope();

            builder.RegisterType<PermissionService>().As<IPermissionService>().InstancePerLifetimeScope();
            builder.RegisterType<AclService>().As<IAclService>().InstancePerLifetimeScope();
            builder.RegisterType<GdprTool>().As<IGdprTool>().InstancePerLifetimeScope();
            builder.RegisterType<CookieManager>().As<ICookieManager>().InstancePerLifetimeScope();

            builder.RegisterType<GeoCountryLookup>().As<IGeoCountryLookup>().SingleInstance();
            builder.RegisterType<CountryService>().As<ICountryService>().InstancePerLifetimeScope();
            builder.RegisterType<CurrencyService>().As<ICurrencyService>().InstancePerLifetimeScope();

            builder.RegisterType<DeliveryTimeService>().As<IDeliveryTimeService>().InstancePerLifetimeScope();
            builder.RegisterType<QuantityUnitService>().As<IQuantityUnitService>().InstancePerLifetimeScope();
            builder.RegisterType<MeasureService>().As<IMeasureService>().InstancePerLifetimeScope();
            builder.RegisterType<StateProvinceService>().As<IStateProvinceService>().InstancePerLifetimeScope();

            builder.RegisterType<StoreService>().As<IStoreService>().InstancePerLifetimeScope();
            builder.RegisterType<StoreMappingService>().As<IStoreMappingService>().InstancePerLifetimeScope();

            builder.RegisterType<DiscountService>().As<IDiscountService>().InstancePerLifetimeScope();

            builder.RegisterType<SettingService>().As<ISettingService>().InstancePerLifetimeScope();

            builder.RegisterType<CheckoutAttributeFormatter>().As<ICheckoutAttributeFormatter>().InstancePerLifetimeScope();
            builder.RegisterType<CheckoutAttributeParser>().As<ICheckoutAttributeParser>().InstancePerLifetimeScope();
            builder.RegisterType<CheckoutAttributeService>().As<ICheckoutAttributeService>().InstancePerLifetimeScope();
            builder.RegisterType<GiftCardService>().As<IGiftCardService>().InstancePerLifetimeScope();
            builder.RegisterType<OrderService>().As<IOrderService>().InstancePerLifetimeScope();
            builder.RegisterType<OrderReportService>().As<IOrderReportService>().InstancePerLifetimeScope();
            builder.RegisterType<OrderProcessingService>().As<IOrderProcessingService>().InstancePerLifetimeScope();
            builder.RegisterType<OrderTotalCalculationService>().As<IOrderTotalCalculationService>().InstancePerLifetimeScope();
            builder.RegisterType<ShoppingCartService>().As<IShoppingCartService>().InstancePerLifetimeScope();

            builder.RegisterType<PaymentService>().As<IPaymentService>().InstancePerLifetimeScope();

            builder.RegisterType<EncryptionService>().As<IEncryptionService>().InstancePerLifetimeScope();
            builder.RegisterType<CookieAuthenticationService>().As<IAuthenticationService>().InstancePerLifetimeScope();

            builder.RegisterType<UrlRecordService>().As<IUrlRecordService>().InstancePerLifetimeScope();

            builder.RegisterType<ShipmentService>().As<IShipmentService>().InstancePerLifetimeScope();
            builder.RegisterType<ShippingService>().As<IShippingService>().InstancePerLifetimeScope();

            builder.RegisterType<TaxCategoryService>().As<ITaxCategoryService>().InstancePerLifetimeScope();
            builder.RegisterType<TaxService>().As<ITaxService>().InstancePerLifetimeScope();

            builder.RegisterType<ForumService>().As<IForumService>().As<IXmlSitemapPublisher>().InstancePerLifetimeScope();

            builder.RegisterType<PollService>().As<IPollService>().InstancePerLifetimeScope();
            builder.RegisterType<BlogService>().As<IBlogService>().As<IXmlSitemapPublisher>().InstancePerLifetimeScope();
            builder.RegisterType<TopicService>().As<ITopicService>().As<IXmlSitemapPublisher>().InstancePerLifetimeScope();
            builder.RegisterType<NewsService>().As<INewsService>().As<IXmlSitemapPublisher>().InstancePerLifetimeScope();

            builder.RegisterType<WidgetService>().As<IWidgetService>().InstancePerLifetimeScope();
            builder.RegisterType<MenuStorage>().As<IMenuStorage>().InstancePerLifetimeScope();
            builder.RegisterType<LinkResolver>().As<ILinkResolver>().InstancePerLifetimeScope();

            builder.RegisterType<DateTimeHelper>().As<IDateTimeHelper>().InstancePerLifetimeScope();
            builder.RegisterType<XmlSitemapGenerator>().As<IXmlSitemapGenerator>().InstancePerLifetimeScope();
            builder.RegisterType<PageAssetsBuilder>().As<IPageAssetsBuilder>().InstancePerLifetimeScope();

            builder.RegisterType<ScheduleTaskService>().As<IScheduleTaskService>().InstancePerLifetimeScope();
            builder.RegisterType<SyncMappingService>().As<ISyncMappingService>().InstancePerLifetimeScope();

            builder.RegisterType<MobileDeviceHelper>().As<IMobileDeviceHelper>().InstancePerLifetimeScope();
            builder.RegisterType<UAParserUserAgent>().As<IUserAgent>().InstancePerLifetimeScope();
            builder.RegisterType<WkHtmlToPdfConverter>().As<IPdfConverter>().InstancePerLifetimeScope();

            builder.RegisterType<ExternalAuthorizer>().As<IExternalAuthorizer>().InstancePerLifetimeScope();
            builder.RegisterType<OpenAuthenticationService>().As<IOpenAuthenticationService>().InstancePerLifetimeScope();

            builder.RegisterType<CommonServices>().As<ICommonServices>().InstancePerLifetimeScope();
        }

        protected override void AttachToComponentRegistration(IComponentRegistryBuilder componentRegistry, IComponentRegistration registration)
        {
            // Look for first settable property of type "ICommonServices" and inject
            var servicesProperty = FindCommonServicesProperty(registration.Activator.LimitType);

            if (servicesProperty == null)
                return;

            var prop = FastProperty.Create(servicesProperty);

            OnActivated(registration, ctx =>
            {
                if (DataSettings.DatabaseIsInstalled())
                {
                    prop.SetValue(ctx.Instance, ctx.Resolve<ICommonServices>());
                }
            });
        }

        /// <summary>
        /// Runs <paramref name="action"/> when the resolve operation that activated a new instance of the component completes,
        /// as the Activated event did before Autofac 6.
        /// </summary>
        internal static void OnActivated(IComponentRegistration registration, Action<ResolveRequestContext> action)
        {
            registration.PipelineBuilding += (sender, pipeline) =>
            {
                pipeline.Use(PipelinePhase.Activation, MiddlewareInsertionMode.StartOfPhase, (ctx, next) =>
                {
                    next(ctx);

                    if (ctx.NewInstanceActivated)
                    {
                        ctx.RequestCompleting += (s, e) => action(ctx);
                    }
                });
            };
        }

        private static PropertyInfo FindCommonServicesProperty(Type type)
        {
            var prop = type
                .GetProperties(BindingFlags.SetProperty | BindingFlags.Public | BindingFlags.Instance)
                .Select(p => new
                {
                    PropertyInfo = p,
                    p.PropertyType,
                    IndexParameters = p.GetIndexParameters(),
                    Accessors = p.GetAccessors(false)
                })
                .Where(x => x.PropertyType == typeof(ICommonServices)) // must be ICommonServices
                .Where(x => x.IndexParameters.Count() == 0) // must not be an indexer
                .Where(x => x.Accessors.Length != 1 || x.Accessors[0].ReturnType == typeof(void)) //must have get/set, or only set
                .Select(x => x.PropertyInfo)
                .FirstOrDefault();

            return prop;
        }

        private IEnumerable<Action<IComponentContext, object>> BuildLoggerInjectors(Type componentType)
        {
            // Look for first settable property of type "ICommonServices" 
            var loggerProperties = componentType
                .GetProperties(BindingFlags.SetProperty | BindingFlags.Public | BindingFlags.Instance)
                .Select(p => new
                {
                    PropertyInfo = p,
                    p.PropertyType,
                    IndexParameters = p.GetIndexParameters(),
                    Accessors = p.GetAccessors(false)
                })
                .Where(x => x.PropertyType == typeof(ILogger)) // must be a logger
                .Where(x => x.IndexParameters.Count() == 0) // must not be an indexer
                .Where(x => x.Accessors.Length != 1 || x.Accessors[0].ReturnType == typeof(void)) //must have get/set, or only set
                .Select(x => FastProperty.Create(x.PropertyInfo));

            // Return an array of actions that resolve a logger and assign the property
            foreach (var prop in loggerProperties)
            {
                yield return (ctx, instance) =>
                {
                    string component = componentType.ToString();
                    var logger = ctx.Resolve<ILogger>();
                    prop.SetValue(instance, logger);
                };
            }
        }
    }

    internal class DbModule : Module
    {
        private readonly ITypeFinder _typeFinder;

        public DbModule(ITypeFinder typeFinder)
        {
            _typeFinder = typeFinder;
        }

        private static (Type ContextType, Type EntityType) DiscoverHookTypes(Type type)
        {
            var x = type.BaseType;
            while (x != null && x != typeof(object))
            {
                if (x.IsGenericType)
                {
                    var gtd = x.GetGenericTypeDefinition();
                    if (gtd == typeof(DbSaveHook<>))
                    {
                        return (typeof(SmartObjectContext), x.GetGenericArguments()[0]);
                    }
                    if (gtd == typeof(DbSaveHook<,>))
                    {
                        var args = x.GetGenericArguments();
                        return (args[0], args[1]);
                    }
                }

                x = x.BaseType;
            }

            foreach (var intface in type.GetInterfaces())
            {
                if (intface.IsGenericType)
                {
                    var gtd = intface.GetGenericTypeDefinition();
                    if (gtd == typeof(IDbSaveHook<>))
                    {
                        return (intface.GetGenericArguments()[0], typeof(BaseEntity));
                    }
                }
            }

            return (typeof(SmartObjectContext), typeof(BaseEntity));
        }

        protected override void Load(ContainerBuilder builder)
        {
            builder.Register(c => DataSettings.Current).As<DataSettings>().InstancePerDependency();
            builder.Register(x => new EfDataProviderFactory(x.Resolve<DataSettings>())).As<DataProviderFactory>().InstancePerDependency();

            builder.Register(x => x.Resolve<DataProviderFactory>().LoadDataProvider()).As<IDataProvider>().InstancePerDependency();
            builder.Register(x => (IEfDataProvider)x.Resolve<DataProviderFactory>().LoadDataProvider()).As<IEfDataProvider>().InstancePerDependency();

            builder.RegisterType<DefaultDbHookHandler>().As<IDbHookHandler>().InstancePerLifetimeScope();

            // The EF6 second-level query cache was dropped (decision #127); the *Cached query extensions run the query.
            builder.RegisterType<NullDbCache>().As<IDbCache>().SingleInstance();

            if (DataSettings.DatabaseIsInstalled())
            {
                // Register DB Hooks (only when app was installed properly)

                var hookTypes = _typeFinder.FindClassesOfType<IDbSaveHook>(ignoreInactivePlugins: true);
                foreach (var hookType in hookTypes)
                {
                    var types = DiscoverHookTypes(hookType);

                    var registration = builder.RegisterType(hookType)
                        .As<IDbSaveHook>()
                        .InstancePerLifetimeScope()
                        .WithMetadata<HookMetadata>(m =>
                        {
                            m.For(em => em.HookedType, types.EntityType);
                            m.For(em => em.ImplType, hookType);
                            m.For(em => em.DbContextType, types.ContextType ?? typeof(SmartObjectContext));
                            m.For(em => em.Important, hookType.HasAttribute<ImportantAttribute>(false));
                        });
                }

                builder.Register<IDbContext>(CreateObjectContext)
                    .PropertiesAutowired(new DbContextPropertySelector(), false)
                    .InstancePerLifetimeScope();
            }
            else
            {
                // Before installation there is no provider to configure the context with, so resolving IDbContext throws.
                // (EF6 returned null here, which Autofac no longer accepts from a delegate.)
                builder.Register<IDbContext>(CreateObjectContext).InstancePerLifetimeScope();
            }

            builder.Register<Func<string, IDbContext>>(c =>
            {
                var cc = c.Resolve<IComponentContext>();
                return named => cc.ResolveNamed<IDbContext>(named);
            });

            builder.RegisterGeneric(typeof(EfRepository<>)).As(typeof(IRepository<>)).InstancePerLifetimeScope();

            builder.Register(c =>
            {
                var storeService = c.Resolve<IStoreService>();
                var aclService = c.Resolve<IAclService>();

                return new DbQuerySettings(!aclService.HasActiveAcl, storeService.IsSingleStoreMode());
            })
            .InstancePerLifetimeScope();
        }

        /// <summary>
        /// Creates the context from options that the data provider of the current <see cref="DataSettings"/> configures.
        /// Creating it does not open a connection.
        /// </summary>
        private static IDbContext CreateObjectContext(IComponentContext c)
        {
            var options = new DbContextOptionsBuilder<SmartObjectContext>();
            c.Resolve<IEfDataProvider>().ConfigureDbContext(options, c.Resolve<DataSettings>().DataConnectionString);
            return new SmartObjectContext(options.Options);
        }

        protected override void AttachToComponentRegistration(IComponentRegistryBuilder componentRegistry, IComponentRegistration registration)
        {
            var querySettingsProperty = FindQuerySettingsProperty(registration.Activator.LimitType);

            if (querySettingsProperty == null)
                return;

            var prop = FastProperty.Create(querySettingsProperty);

            CoreModule.OnActivated(registration, ctx =>
            {
                if (DataSettings.DatabaseIsInstalled())
                {
                    prop.SetValue(ctx.Instance, ctx.Resolve<DbQuerySettings>());
                }
            });
        }

        private static PropertyInfo FindQuerySettingsProperty(Type type)
        {
            return type.GetProperty("QuerySettings", typeof(DbQuerySettings));
        }

        private class DbContextPropertySelector : IPropertySelector
        {
            public bool InjectProperty(PropertyInfo propertyInfo, object instance)
            {
                // Prevent Autofac circularity exception & never trigger hooks during tooling or tests
                return CommonHelper.IsHosted && typeof(IDbHookHandler).IsAssignableFrom(propertyInfo.PropertyType);
            }
        }
    }

    internal class LocalizationModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {

            builder.RegisterType<LanguageService>().As<ILanguageService>().InstancePerLifetimeScope();
            builder.RegisterType<LocalizationService>().As<ILocalizationService>().InstancePerLifetimeScope();

            builder.RegisterType<Localization.Text>().As<Localization.IText>().InstancePerLifetimeScope();
            builder.Register<Localizer>(c => c.Resolve<Localization.IText>().Get).InstancePerLifetimeScope();
            builder.Register<LocalizerEx>(c => c.Resolve<Localization.IText>().GetEx).InstancePerLifetimeScope();

            builder.RegisterType<LocalizationFileResolver>().As<ILocalizationFileResolver>().InstancePerLifetimeScope();
            builder.RegisterType<LocalizedEntityService>().As<ILocalizedEntityService>().InstancePerLifetimeScope();
            builder.RegisterType<LocalizedEntityHelper>().InstancePerLifetimeScope();
        }

        protected override void AttachToComponentRegistration(IComponentRegistryBuilder componentRegistry, IComponentRegistration registration)
        {
            var userProperty = FindUserProperty(registration.Activator.LimitType);

            if (userProperty == null)
                return;

            var prop = FastProperty.Create(userProperty);

            CoreModule.OnActivated(registration, ctx =>
            {
                if (DataSettings.DatabaseIsInstalled() && ctx.Resolve<IEngine>().IsFullyInitialized)
                {
                    try
                    {
                        // Localizer or LocalizerEx, both resolved from IText.
                        if (ctx.TryResolve(prop.Property.PropertyType, out var localizer))
                        {
                            prop.SetValue(ctx.Instance, localizer);
                        }
                    }
                    catch { }
                }
            });
        }

        private static PropertyInfo FindUserProperty(Type type)
        {
            return type.GetProperty("T", typeof(Localizer)) ?? type.GetProperty("T", typeof(LocalizerEx));
        }
    }

    internal class CachingModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            // Output cache
            builder.RegisterType<DisplayControl>().As<IDisplayControl>().InstancePerLifetimeScope();
            builder.Register(c => NullOutputCacheInvalidationObserver.Instance).SingleInstance();
            builder.RegisterType<NullCacheableRouteRegistrar>().As<ICacheableRouteRegistrar>().InstancePerLifetimeScope();

            // Request cache
            builder.RegisterType<RequestCache>().As<IRequestCache>().InstancePerLifetimeScope();

            // Model/Business cache (application scoped)
            builder.RegisterType<CacheScopeAccessor>().As<ICacheScopeAccessor>().InstancePerLifetimeScope();
            builder.RegisterType<MemoryCacheManager>().As<ICacheManager>().SingleInstance();
            builder.RegisterType<NullCache>().Named<ICacheManager>("null").SingleInstance();

            // Register MemoryCacheManager twice, this time explicitly named.
            // We may need this later in decorator classes as a kind of fallback.
            builder.RegisterType<MemoryCacheManager>().Named<ICacheManager>("memory").SingleInstance();

            // Asset cache (compiled Sass in the tenant folder).
            if (DataSettings.DatabaseIsInstalled())
            {
                builder.RegisterType<DefaultAssetCache>().As<IAssetCache>().InstancePerLifetimeScope();
            }
            else
            {
                builder.Register<IAssetCache>(c => DefaultAssetCache.Null).SingleInstance();
            }
        }
    }

    internal class SearchModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            // General.
            builder.RegisterType<DefaultIndexManager>().As<IIndexManager>().InstancePerLifetimeScope();
            builder.RegisterType<FacetUrlHelper>().InstancePerLifetimeScope();
            builder.RegisterType<FacetTemplateProvider>().As<IFacetTemplateProvider>().InstancePerLifetimeScope();

            // Catalog.
            builder.RegisterType<CatalogSearchService>().As<ICatalogSearchService>().As<IXmlSitemapPublisher>().InstancePerLifetimeScope();
            builder.RegisterType<LinqCatalogSearchService>().Named<ICatalogSearchService>("linq").InstancePerLifetimeScope();
            builder.RegisterType<CatalogSearchQueryFactory>().As<ICatalogSearchQueryFactory>().InstancePerLifetimeScope();
            builder.RegisterType<CatalogSearchQueryAliasMapper>().As<ICatalogSearchQueryAliasMapper>().InstancePerLifetimeScope();

            // Forum.
            builder.RegisterType<ForumSearchService>().As<IForumSearchService>().InstancePerLifetimeScope();
            builder.RegisterType<LinqForumSearchService>().Named<IForumSearchService>("linq").InstancePerLifetimeScope();
            builder.RegisterType<ForumSearchQueryFactory>().As<IForumSearchQueryFactory>().InstancePerLifetimeScope();
            builder.RegisterType<ForumSearchQueryAliasMapper>().As<IForumSearchQueryAliasMapper>().InstancePerLifetimeScope();
        }
    }

    internal class EventModule : Module
    {
        private readonly ITypeFinder _typeFinder;
        private readonly IPluginFinder _pluginFinder;

        public EventModule(ITypeFinder typeFinder, IPluginFinder pluginFinder)
        {
            _typeFinder = typeFinder;
            _pluginFinder = pluginFinder;
        }

        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<DefaultMessageBus>().As<IMessageBus>().SingleInstance();

            builder.RegisterType<EventPublisher>().As<IEventPublisher>().SingleInstance();
            builder.RegisterType<ConsumerRegistry>().As<IConsumerRegistry>().SingleInstance();
            builder.RegisterType<ConsumerResolver>().As<IConsumerResolver>().SingleInstance();
            builder.RegisterType<ConsumerInvoker>().As<IConsumerInvoker>().SingleInstance();

            var consumerTypes = _typeFinder.FindClassesOfType(typeof(IConsumer));
            foreach (var type in consumerTypes)
            {
                var registration = builder
                    .RegisterType(type)
                    .As<IConsumer>()
                    .Keyed<IConsumer>(type)
                    .InstancePerLifetimeScope();

                var pluginDescriptor = _pluginFinder.GetPluginDescriptorByAssembly(type.Assembly);
                var isActive = PluginManager.IsActivePluginAssembly(type.Assembly);

                registration.WithMetadata<EventConsumerMetadata>(m =>
                {
                    m.For(em => em.IsActive, isActive);
                    m.For(em => em.ContainerType, type);
                    m.For(em => em.PluginDescriptor, pluginDescriptor);
                });
            }
        }
    }

    internal class MessagingModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            // Templating
            builder.RegisterType<LiquidTemplateEngine>().As<ITemplateEngine>().SingleInstance();
            builder.RegisterType<DefaultTemplateManager>().As<ITemplateManager>().SingleInstance();

            builder.RegisterType<MessageModelProvider>().As<IMessageModelProvider>().InstancePerLifetimeScope();
            builder.RegisterType<MessageFactory>().As<IMessageFactory>().InstancePerLifetimeScope();

            builder.RegisterType<MessageTemplateService>().As<IMessageTemplateService>().InstancePerLifetimeScope();
            builder.RegisterType<QueuedEmailService>().As<IQueuedEmailService>().InstancePerLifetimeScope();
            builder.RegisterType<NewsLetterSubscriptionService>().As<INewsLetterSubscriptionService>().InstancePerLifetimeScope();
            builder.RegisterType<CampaignService>().As<ICampaignService>().InstancePerLifetimeScope();
            builder.RegisterType<EmailAccountService>().As<IEmailAccountService>().InstancePerLifetimeScope();
            builder.RegisterType<DefaultEmailSender>().As<IEmailSender>().InstancePerLifetimeScope();
            builder.RegisterType<LocalAsyncState>().As<IAsyncState>().SingleInstance();
        }
    }

    internal class WebModule : Module
    {
        private readonly ITypeFinder _typeFinder;

        public WebModule(ITypeFinder typeFinder)
        {
            _typeFinder = typeFinder;
        }

        protected override void Load(ContainerBuilder builder)
        {
            // HttpContextBase and HttpRequestBase (AutofacWebTypesModule) are gone: components take IHttpContextAccessor.
            // The host adds it to the service collection; register it here too for containers built without a host.
            builder.RegisterType<HttpContextAccessor>().As<IHttpContextAccessor>().SingleInstance().IfNotRegistered(typeof(IHttpContextAccessor));

            // Controllers of active assemblies come from the container, so that Logger, T and Services are injected.
            var controllerTypes = _typeFinder.FindClassesOfType<ControllerBase>(ignoreInactivePlugins: true).ToArray();
            builder.RegisterTypes(controllerTypes).InstancePerDependency();
            builder.RegisterType<ServiceBasedControllerActivator>().As<IControllerActivator>().SingleInstance();

            // Global and per-controller MVC filters (SmartMvcOptionsSetup).
            builder.RegisterType<SmartMvcOptionsSetup>().As<IConfigureOptions<MvcOptions>>().SingleInstance();
            // Child actions (Html.Action, route widgets): captures their results and binds route value models.
            builder.RegisterType<Controllers.ChildActionMvcOptionsSetup>().As<IPostConfigureOptions<MvcOptions>>().SingleInstance();
            builder.RegisterType<HandleExceptionFilter>().InstancePerLifetimeScope();
            builder.RegisterType<CookieConsentFilter>().InstancePerLifetimeScope();
            builder.RegisterType<Localization.SetWorkingCultureAttribute>().InstancePerLifetimeScope();

            // The MVC 5 model binders are replaced by SmartModelBinderProvider (AddSmartModelBinding on the MVC builder).
            builder.RegisterType<RoutePublisher>().As<IRoutePublisher>().SingleInstance();
            builder.RegisterType<BundlePublisher>().As<IBundlePublisher>().SingleInstance();
            builder.RegisterType<BundleBuilder>().As<IBundleBuilder>().InstancePerLifetimeScope();
            builder.RegisterType<FileDownloadManager>().InstancePerLifetimeScope();

            var pageHelperRegistration = builder.RegisterType<WebViewPageHelper>().InstancePerLifetimeScope();
            if (DataSettings.DatabaseIsInstalled())
            {
                pageHelperRegistration.PropertiesAutowired(PropertyWiringOptions.None);
            }
        }
    }

    internal class WebApiModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            // Read by the HMAC authentication handler and the WebApi plugin; both keep their data in IMemoryCache.
            builder.RegisterType<WebApiCachingControllingData>().SingleInstance();
            builder.RegisterType<WebApiCachingUserData>().SingleInstance();
        }
    }

    internal class UiModule : Module
    {
        private readonly ITypeFinder _typeFinder;

        public UiModule(ITypeFinder typeFinder)
        {
            _typeFinder = typeFinder;
        }

        protected override void Load(ContainerBuilder builder)
        {
            // register theming services
            builder.Register(x => new DefaultThemeRegistry(x.Resolve<IEventPublisher>(), x.Resolve<IApplicationEnvironment>(), null, null, true)).As<IThemeRegistry>().SingleInstance();
            builder.RegisterType<DefaultThemeFileResolver>().As<IThemeFileResolver>().SingleInstance();
            builder.RegisterType<ThemeContext>().As<IThemeContext>().InstancePerLifetimeScope();
            builder.RegisterType<ThemeVariablesService>().As<IThemeVariablesService>().InstancePerLifetimeScope();

            // register UI component renderers
            builder.RegisterType<TabStripRenderer>().As<ComponentRenderer<TabStrip>>();
            builder.RegisterType<PagerRenderer>().As<ComponentRenderer<Pager>>();
            builder.RegisterType<WindowRenderer>().As<ComponentRenderer<Window>>();
            builder.RegisterType<GridRenderer>().As<ComponentRenderer<Grid>>();
            builder.RegisterType<NumericTextBoxRenderer>().As<ComponentRenderer<NumericTextBox>>();
            builder.RegisterType<TreeViewRenderer>().As<ComponentRenderer<TreeView>>();

            builder.RegisterType<DefaultBreadcrumb>().As<IBreadcrumb>().InstancePerLifetimeScope();
            builder.RegisterType<IconExplorer>().As<IIconExplorer>().SingleInstance();

            builder.RegisterType<MenuRenderer>().As<ComponentRenderer<Menu>>();

            // Widgets
            builder.RegisterType<WidgetProvider>().As<IWidgetProvider>().InstancePerLifetimeScope();

            // Menus
            builder.RegisterType<MenuPublisher>().As<IMenuPublisher>().InstancePerLifetimeScope();
            builder.RegisterType<MenuService>().As<IMenuService>().InstancePerLifetimeScope();

            foreach (var type in _typeFinder.FindClassesOfType<IMenuResolver>(ignoreInactivePlugins: true))
            {
                builder.RegisterType(type).As<IMenuResolver>().PropertiesAutowired(PropertyWiringOptions.None).InstancePerLifetimeScope();
            }

            builder.RegisterType<DatabaseMenu>().Named<IMenu>("database").InstancePerDependency();

            foreach (var type in _typeFinder.FindClassesOfType<IMenu>(ignoreInactivePlugins: true))
            {
                builder.RegisterType(type).As<IMenu>().PropertiesAutowired(PropertyWiringOptions.None).InstancePerLifetimeScope();
            }

            foreach (var type in _typeFinder.FindClassesOfType<IMenuItemProvider>(ignoreInactivePlugins: true))
            {
                var attribute = type.GetAttribute<MenuItemProviderAttribute>(false);
                builder.RegisterType(type).As<IMenuItemProvider>().PropertiesAutowired(PropertyWiringOptions.None).InstancePerLifetimeScope()
                    .WithMetadata<MenuItemProviderMetadata>(m =>
                    {
                        m.For(em => em.ProviderName, attribute.ProviderName);
                        m.For(em => em.AppendsMultipleItems, attribute.AppendsMultipleItems);
                    });
            }

            // Added to every SmartController by SmartMvcOptionsSetup.
            builder.RegisterType<MenuActionFilter>().InstancePerLifetimeScope();
            builder.RegisterType<MenuResultFilter>().InstancePerLifetimeScope();
        }
    }

    internal class IOModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<LocalFileSystem>().As<IFileSystem>().SingleInstance();
            builder.RegisterType<MediaFileSystem>().As<IMediaFileSystem>().SingleInstance();

            // Register IFileSystem twice, this time explicitly named.
            // We may need this later in decorator classes as a kind of fallback.
            builder.RegisterType<LocalFileSystem>().Named<IFileSystem>("local").SingleInstance();
            builder.RegisterType<MediaFileSystem>().Named<IMediaFileSystem>("local").SingleInstance();

            builder.RegisterType<DefaultVirtualPathProvider>().As<IVirtualPathProvider>().SingleInstance();
            builder.RegisterType<LockFileManager>().As<ILockFileManager>().SingleInstance();
        }
    }

    internal class PackagingModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<PackageBuilder>().As<IPackageBuilder>().InstancePerLifetimeScope();
            builder.RegisterType<PackageInstaller>().As<IPackageInstaller>().InstancePerLifetimeScope();
            builder.RegisterType<PackageManager>().As<IPackageManager>().InstancePerLifetimeScope();
            builder.RegisterType<FolderUpdater>().As<IFolderUpdater>().InstancePerLifetimeScope();
        }
    }

    internal class ProvidersModule : Module
    {
        private readonly ITypeFinder _typeFinder;
        private readonly IPluginFinder _pluginFinder;

        public ProvidersModule(ITypeFinder typeFinder, IPluginFinder pluginFinder)
        {
            _typeFinder = typeFinder;
            _pluginFinder = pluginFinder;
        }

        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<ProviderManager>().As<IProviderManager>().InstancePerLifetimeScope();

            if (!DataSettings.DatabaseIsInstalled())
                return;

            var providerTypes = _typeFinder.FindClassesOfType<IProvider>(ignoreInactivePlugins: true).ToList();

            foreach (var type in providerTypes)
            {
                var pluginDescriptor = _pluginFinder.GetPluginDescriptorByAssembly(type.Assembly);
                var groupName = ProviderTypeToKnownGroupName(type);
                var systemName = GetSystemName(type, pluginDescriptor);
                var friendlyName = GetFriendlyName(type, pluginDescriptor);
                var displayOrder = GetDisplayOrder(type, pluginDescriptor);
                var dependentWidgets = GetDependentWidgets(type);
                var resPattern = (pluginDescriptor != null ? "Plugins" : "Providers") + ".{1}.{0}"; // e.g. Plugins.FriendlyName.MySystemName
                var settingPattern = (pluginDescriptor != null ? "Plugins" : "Providers") + ".{0}.{1}"; // e.g. Plugins.MySystemName.DisplayOrder
                var isConfigurable = typeof(IConfigurable).IsAssignableFrom(type);
                var isEditable = typeof(IUserEditable).IsAssignableFrom(type);
                var isHidden = GetIsHidden(type);
                var exportFeature = GetExportFeature(type);

                var registration = builder.RegisterType(type).Named<IProvider>(systemName).InstancePerLifetimeScope().PropertiesAutowired(PropertyWiringOptions.None);
                registration.WithMetadata<ProviderMetadata>(m =>
                {
                    m.For(em => em.PluginDescriptor, pluginDescriptor);
                    m.For(em => em.GroupName, groupName);
                    m.For(em => em.SystemName, systemName);
                    m.For(em => em.ResourceKeyPattern, resPattern);
                    m.For(em => em.SettingKeyPattern, settingPattern);
                    m.For(em => em.FriendlyName, friendlyName.Item1);
                    m.For(em => em.Description, friendlyName.Item2);
                    m.For(em => em.DisplayOrder, displayOrder);
                    m.For(em => em.DependentWidgets, dependentWidgets);
                    m.For(em => em.IsConfigurable, isConfigurable);
                    m.For(em => em.IsEditable, isEditable);
                    m.For(em => em.IsHidden, isHidden);
                    m.For(em => em.ExportFeatures, exportFeature);
                });

                // Register specific provider type.
                RegisterAsSpecificProvider<ITaxProvider>(type, systemName, registration);
                RegisterAsSpecificProvider<IExchangeRateProvider>(type, systemName, registration);
                RegisterAsSpecificProvider<IShippingRateComputationMethod>(type, systemName, registration);
                RegisterAsSpecificProvider<IWidget>(type, systemName, registration);
                RegisterAsSpecificProvider<IExternalAuthenticationMethod>(type, systemName, registration);
                RegisterAsSpecificProvider<IPaymentMethod>(type, systemName, registration);
                RegisterAsSpecificProvider<IExportProvider>(type, systemName, registration);
                RegisterAsSpecificProvider<IOutputCacheProvider>(type, systemName, registration);
                RegisterAsSpecificProvider<IMediaStorageProvider>(type, systemName, registration);
            }
        }

        #region Helpers

        private void RegisterAsSpecificProvider<T>(Type implType, string systemName, IRegistrationBuilder<object, ConcreteReflectionActivatorData, SingleRegistrationStyle> registration) where T : IProvider
        {
            if (typeof(T).IsAssignableFrom(implType))
            {
                try
                {
                    registration.As<T>().Named<T>(systemName);
                    registration.WithMetadata<ProviderMetadata>(m =>
                    {
                        m.For(em => em.ProviderType, typeof(T));
                    });
                }
                catch (Exception) { }
            }
        }

        private string GetSystemName(Type type, PluginDescriptor descriptor)
        {
            var attr = type.GetAttribute<SystemNameAttribute>(false);
            if (attr != null)
            {
                return attr.Name;
            }

            if (typeof(IPlugin).IsAssignableFrom(type) && descriptor != null)
            {
                return descriptor.SystemName;
            }

            return type.FullName;
            //throw Error.Application("The 'SystemNameAttribute' must be applied to a provider type if the provider does not implement 'IPlugin' (provider type: {0}, plugin: {1})".FormatInvariant(type.FullName, descriptor != null ? descriptor.SystemName : "-"));
        }

        private int GetDisplayOrder(Type type, PluginDescriptor descriptor)
        {
            var attr = type.GetAttribute<DisplayOrderAttribute>(false);
            if (attr != null)
            {
                return attr.DisplayOrder;
            }

            if (typeof(IPlugin).IsAssignableFrom(type) && descriptor != null)
            {
                return descriptor.DisplayOrder;
            }

            return 0;
        }

        private bool GetIsHidden(Type type)
        {
            var attr = type.GetAttribute<IsHiddenAttribute>(false);
            if (attr != null)
            {
                return attr.IsHidden;
            }

            return false;
        }

        private ExportFeatures GetExportFeature(Type type)
        {
            var attr = type.GetAttribute<ExportFeaturesAttribute>(false);

            if (attr != null)
            {
                return attr.Features;
            }

            return ExportFeatures.None;
        }

        private Tuple<string/*Name*/, string/*Description*/> GetFriendlyName(Type type, PluginDescriptor descriptor)
        {
            string name = null;
            string description = name;

            var attr = type.GetAttribute<FriendlyNameAttribute>(false);
            if (attr != null)
            {
                name = attr.Name;
                description = attr.Description;
            }
            else if (typeof(IPlugin).IsAssignableFrom(type) && descriptor != null)
            {
                name = descriptor.FriendlyName;
                description = descriptor.Description;
            }
            else
            {
                name = Inflector.Titleize(type.Name);
                //throw Error.Application("The 'FriendlyNameAttribute' must be applied to a provider type if the provider does not implement 'IPlugin' (provider type: {0}, plugin: {1})".FormatInvariant(type.FullName, descriptor != null ? descriptor.SystemName : "-"));
            }

            return new Tuple<string, string>(name, description);
        }

        private string[] GetDependentWidgets(Type type)
        {
            if (!typeof(IWidget).IsAssignableFrom(type))
            {
                // don't let widgets depend on other widgets
                var attr = type.GetAttribute<DependentWidgetsAttribute>(false);
                if (attr != null)
                {
                    return attr.WidgetSystemNames;
                }
            }

            return new string[] { };
        }

        private string ProviderTypeToKnownGroupName(Type implType)
        {
            if (typeof(ITaxProvider).IsAssignableFrom(implType))
            {
                return "Tax";
            }
            else if (typeof(IExchangeRateProvider).IsAssignableFrom(implType))
            {
                return "Payment";
            }
            else if (typeof(IShippingRateComputationMethod).IsAssignableFrom(implType))
            {
                return "Shipping";
            }
            else if (typeof(IPaymentMethod).IsAssignableFrom(implType))
            {
                return "Payment";
            }
            else if (typeof(IExternalAuthenticationMethod).IsAssignableFrom(implType))
            {
                return "Security";
            }
            else if (typeof(IWidget).IsAssignableFrom(implType))
            {
                return "CMS";
            }
            else if (typeof(IExportProvider).IsAssignableFrom(implType))
            {
                return "Exporting";
            }
            else if (typeof(IOutputCacheProvider).IsAssignableFrom(implType))
            {
                return "OutputCache";
            }

            return null;
        }

        #endregion
    }

    internal class TasksModule : Module
    {
        private readonly ITypeFinder _typeFinder;

        public TasksModule(ITypeFinder typeFinder)
        {
            _typeFinder = typeFinder;
        }

        protected override void Load(ContainerBuilder builder)
        {
            if (!DataSettings.DatabaseIsInstalled())
                return;

            builder.RegisterType<DefaultTaskScheduler>().As<ITaskScheduler>().SingleInstance();
            builder.RegisterType<TaskExecutor>().As<ITaskExecutor>().InstancePerLifetimeScope();

            var taskTypes = _typeFinder.FindClassesOfType<ITask>(ignoreInactivePlugins: true).ToList();

            foreach (var type in taskTypes)
            {
                var typeName = type.FullName;
                builder.RegisterType(type).Named<ITask>(typeName).Keyed<ITask>(type).InstancePerLifetimeScope();
            }

            // Register resolving delegate
            builder.Register<Func<Type, ITask>>(c =>
            {
                var cc = c.Resolve<IComponentContext>();
                return keyed => cc.ResolveKeyed<ITask>(keyed);
            });

            builder.Register<Func<string, ITask>>(c =>
            {
                var cc = c.Resolve<IComponentContext>();
                return named => cc.ResolveNamed<ITask>(named);
            });

        }
    }

    internal class DataExchangeModule : Module
    {
        private readonly ITypeFinder _typeFinder;

        public DataExchangeModule(ITypeFinder typeFinder)
        {
            _typeFinder = typeFinder;
        }

        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<ExportProfileService>().As<IExportProfileService>().InstancePerLifetimeScope();
            builder.RegisterType<ImportProfileService>().As<IImportProfileService>().InstancePerLifetimeScope();

            if (!DataSettings.DatabaseIsInstalled())
                return;

            builder.RegisterType<DataExporter>().As<IDataExporter>().InstancePerLifetimeScope();
            builder.RegisterType<DataImporter>().As<IDataImporter>().InstancePerLifetimeScope();

            // IEntityImporter implementations
            builder.RegisterType<ProductImporter>().Keyed<IEntityImporter>(ImportEntityType.Product).InstancePerLifetimeScope();
            builder.RegisterType<CategoryImporter>().Keyed<IEntityImporter>(ImportEntityType.Category).InstancePerLifetimeScope();
            builder.RegisterType<CustomerImporter>().Keyed<IEntityImporter>(ImportEntityType.Customer).InstancePerLifetimeScope();
            builder.RegisterType<NewsLetterSubscriptionImporter>().Keyed<IEntityImporter>(ImportEntityType.NewsLetterSubscription).InstancePerLifetimeScope();

            // Register resolving delegate
            builder.Register<Func<ImportEntityType, IEntityImporter>>(c =>
            {
                var cc = c.Resolve<IComponentContext>();
                return keyed => cc.ResolveKeyed<IEntityImporter>(keyed);
            });
        }
    }

    internal class RuleModule : SmartStore.Rules.RuleModule
    {
        private readonly ITypeFinder _typeFinder;

        public RuleModule(ITypeFinder typeFinder)
        {
            _typeFinder = typeFinder;
        }

        protected override void Load(ContainerBuilder builder)
        {
            var cartRuleTypes = _typeFinder.FindClassesOfType<IRule>(ignoreInactivePlugins: true).ToList();
            foreach (var ruleType in cartRuleTypes)
            {
                builder.RegisterType(ruleType).Keyed<IRule>(ruleType).InstancePerLifetimeScope();
            }

            builder.RegisterType<CartRuleProvider>()
                .As<ICartRuleProvider>()
                .Keyed<IRuleProvider>(RuleScope.Cart)
                .InstancePerLifetimeScope();

            builder.RegisterType<TargetGroupService>()
                .As<ITargetGroupService>()
                .Keyed<IRuleProvider>(RuleScope.Customer)
                .InstancePerLifetimeScope();

            builder.RegisterType<ProductRuleProvider>()
                .As<IProductRuleProvider>()
                .Keyed<IRuleProvider>(RuleScope.Product)
                .InstancePerLifetimeScope();

            builder.RegisterType<DefaultRuleOptionsProvider>().As<IRuleOptionsProvider>().InstancePerLifetimeScope();

            base.Load(builder);
        }
    }

    #endregion

    #region Sources

    class SettingsSource : IRegistrationSource
    {
        static readonly MethodInfo BuildMethod = typeof(SettingsSource).GetMethod(
            "BuildRegistration",
            BindingFlags.Static | BindingFlags.NonPublic);

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrations)
        {
            if (service is TypedService ts && typeof(ISettings).IsAssignableFrom(ts.ServiceType))
            {
                var buildMethod = BuildMethod.MakeGenericMethod(ts.ServiceType);
                yield return (IComponentRegistration)buildMethod.Invoke(null, null);
            }
        }

        [SuppressMessage("CodeQuality", "IDE0051", Justification = "Called by reflection")]
        static IComponentRegistration BuildRegistration<TSettings>() where TSettings : ISettings, new()
        {
            return RegistrationBuilder
                .ForDelegate((c, p) =>
                {
                    int currentStoreId = 0;
                    if (EngineContext.Current.IsFullyInitialized)
                    {
                        try
                        {
                            if (c.TryResolve(out IStoreContext storeContext))
                            {
                                currentStoreId = storeContext.CurrentStore.Id;
                            }
                        }
                        catch { }
                    }

                    try
                    {
                        return c.Resolve<ISettingService>().LoadSetting<TSettings>(currentStoreId);
                    }
                    catch
                    {
                        // Unit tests & tooling
                        return new TSettings();
                    }
                })
                .InstancePerLifetimeScope()
                .CreateRegistration();
        }

        public bool IsAdapterForIndividualComponents => false;
    }

    class WorkSource : IRegistrationSource
    {
        static readonly MethodInfo CreateMetaRegistrationMethod = typeof(WorkSource).GetMethod(
            "CreateMetaRegistration", BindingFlags.Static | BindingFlags.NonPublic);

        private static bool IsClosingTypeOf(Type type, Type openGenericType)
        {
            return type.IsGenericType && type.GetGenericTypeDefinition() == openGenericType;
        }

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (!(service is IServiceWithType swt) || !IsClosingTypeOf(swt.ServiceType, typeof(Work<>)))
                return Enumerable.Empty<IComponentRegistration>();

            var valueType = swt.ServiceType.GetGenericArguments()[0];

            var valueService = swt.ChangeType(valueType);

            var registrationCreator = CreateMetaRegistrationMethod.MakeGenericMethod(valueType);

            return registrationAccessor(valueService)
                .Select(v => registrationCreator.Invoke(null, new object[] { service, valueService, v }))
                .Cast<IComponentRegistration>();
        }

        public bool IsAdapterForIndividualComponents => true;

        [SuppressMessage("CodeQuality", "IDE0051", Justification = "Called by reflection")]
        static IComponentRegistration CreateMetaRegistration<T>(Service providedService, Service valueService, ServiceRegistration valueRegistration) where T : class
        {
            var rb = RegistrationBuilder.ForDelegate(
                (c, p) =>
                {
                    var accessor = c.Resolve<ILifetimeScopeAccessor>();
                    return new Work<T>(w =>
                    {
                        var scope = accessor.GetLifetimeScope(null);
                        if (scope == null)
                            return default(T);

                        var workValues = scope.Resolve<WorkValues<T>>();

                        if (!workValues.Values.TryGetValue(w, out T value))
                        {
                            var request = new ResolveRequest(valueService, valueRegistration, p);
                            value = (T)workValues.ComponentContext.ResolveComponent(request);
                            workValues.Values[w] = value;
                        }

                        return value;

                        ////T value = default(T); // accessor.GetLifetimeScope(null).Resolve<T>();
                        //return accessor.GetLifetimeScope(null).Resolve<T>();
                    });
                })
                .As(providedService)
                .SingleInstance();

            return rb.CreateRegistration();
        }
    }

    class WorkValues<T> where T : class
    {
        public WorkValues(IComponentContext componentContext)
        {
            ComponentContext = componentContext;
            Values = new Dictionary<Work<T>, T>();
        }

        public IComponentContext ComponentContext { get; private set; }
        public IDictionary<Work<T>, T> Values { get; private set; }
    }

    #endregion

}
