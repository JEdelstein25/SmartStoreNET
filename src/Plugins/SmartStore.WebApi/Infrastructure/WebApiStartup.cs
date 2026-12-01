using System;
using System.Linq;
using System.Threading;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.OData;
using Microsoft.AspNetCore.OData.Routing.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Microsoft.OData.ModelBuilder;
using Microsoft.OData.UriParser;
using SmartStore.Web.Framework.WebApi;
using SmartStore.WebApi.Services.Swagger;

namespace SmartStore.WebApi.Infrastructure
{
    /// <summary>
    /// The Web API's services: OData on odata/v1, the api/v1 routes and formatters, CORS, error details and the Swagger documentation.
    /// Formerly the WebApiStartupTask of SmartStore.Web.Framework, which configured Web API 2's HttpConfiguration.
    /// </summary>
    public static class WebApiStartup
    {
        public const string CorsPolicyName = "SmartStore.WebApi";

        /// <summary>
        /// 2 GB, the request limit of the former web.config (httpRuntime maxRequestLength, IIS maxAllowedContentLength), for the upload actions.
        /// </summary>
        public const long MaxUploadSize = 2147483648;

        /// <summary>
        /// Adds the Web API services to <paramref name="services"/>, which already contains the MVC core services.
        /// </summary>
        public static void AddWebApi(IServiceCollection services)
        {
            services.AddMvcCore().AddOData((options, sp) => ConfigureOData(options, sp));

            services.Configure<MvcOptions>(o => o.Conventions.Add(new WebApiControllerConvention()));

            // CORS for all origins, exposing the HMAC result headers.
            services.AddCors(o => o.AddPolicy(CorsPolicyName, p => p
                .AllowAnyOrigin()
                .AllowAnyHeader()
                .AllowAnyMethod()
                .WithExposedHeaders(WebApiGlobal.Header.CorsExposed.Split(','))));
            services.AddSingleton<ODataPartChangeProvider>();
            services.AddSingleton<IActionDescriptorChangeProvider>(sp => sp.GetRequiredService<ODataPartChangeProvider>());
            services.AddTransient<IStartupFilter, WebApiStartupFilter>();

            WebApiSwagger.AddSwagger(services);
        }

        public static void ConfigureOData(ODataOptions options, IServiceProvider services)
        {
            var configBroadcaster = new WebApiConfigurationBroadcaster
            {
                Services = services,
                ModelBuilder = new ODataConventionModelBuilder(),
                RoutingConventions = options.Conventions
            };

            services.GetRequiredService<IWebApiConfigurationPublisher>().Configure(configBroadcaster);

            // Query options are allowed as with Web API 2 OData; WebApiQueryableAttribute limits $top and $expand.
            options.Select().Filter().OrderBy().Expand().Count().SetMaxTop(null);

            // OData V4 uses DateTimeOffset to represent DateTime. Without UTC, OData would convert date values to the server's local time
            // and overwrite the UTC values in the database. See https://docs.microsoft.com/en-us/odata/webapi/datetime-support
            options.TimeZone = TimeZoneInfo.Utc;

            // Allow OData actions and functions without namespaces (OData V3 backward compatibility), e.g. /Products(123)/FinalPrice.
            options.RouteOptions.EnableUnqualifiedOperationCall = true;

            // Functions without parameters were callable without parentheses, e.g. /MediaFolders/GetRootNode.
            options.RouteOptions.EnableNonParenthesisForEmptyParameterFunction = true;

            options.AddRouteComponents(
                WebApiGlobal.MostRecentOdataPath,
                configBroadcaster.ModelBuilder.GetEdmModel(),
                s => s.AddSingleton<ODataUriResolver>(new UnqualifiedODataUriResolver { EnableCaseInsensitive = true }));
        }

        public static bool IsWebApiRequest(HttpContext context)
        {
            var path = context.Request.Path;
            return path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase) || path.StartsWithSegments("/odata", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Runs when the host builds its pipeline, before the first request:
        /// adds OData's own controllers ($metadata and the service document) to the host's application parts, because the plugin's
        /// DependencyRegistrar only adds services, and runs the CORS middleware for api/ and odata/ requests ahead of the host's pipeline,
        /// so that it also answers preflight requests.
        /// </summary>
        private class WebApiStartupFilter : IStartupFilter
        {
            public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
            {
                return app =>
                {
                    var partManager = app.ApplicationServices.GetRequiredService<ApplicationPartManager>();
                    var odataAssembly = typeof(MetadataController).Assembly;
                    if (!partManager.ApplicationParts.OfType<AssemblyPart>().Any(x => x.Assembly == odataAssembly))
                    {
                        partManager.ApplicationParts.Add(new AssemblyPart(odataAssembly));

                        // The host may have built its actions already.
                        app.ApplicationServices.GetRequiredService<ODataPartChangeProvider>().Signal();
                    }

                    app.UseWhen(IsWebApiRequest, branch => branch.UseCors(CorsPolicyName));
                    WebApiSwagger.UseSwagger(app);
                    next(app);
                };
            }
        }
    }

    /// <summary>
    /// Makes MVC rebuild its actions once the OData controllers are added to the application parts.
    /// </summary>
    internal sealed class ODataPartChangeProvider : IActionDescriptorChangeProvider
    {
        private CancellationTokenSource _cts = new CancellationTokenSource();

        public IChangeToken GetChangeToken() => new CancellationChangeToken(_cts.Token);

        public void Signal()
        {
            Interlocked.Exchange(ref _cts, new CancellationTokenSource()).Cancel();
        }
    }
}
