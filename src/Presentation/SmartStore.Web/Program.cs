using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Resources;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Server.IIS;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using Newtonsoft.Json;
using SmartStore.ComponentModel;
using SmartStore.Core;
using SmartStore.Core.Async;
using SmartStore.Core.Data;
using SmartStore.Core.Infrastructure;
using SmartStore.Core.Infrastructure.DependencyManagement;
using SmartStore.Core.Plugins;
using SmartStore.Core.Themes;
using SmartStore.Data;
using SmartStore.Data.Setup;
using SmartStore.Utilities;
using SmartStore.Web.Framework;
using SmartStore.Web.Framework.Bundling;
using SmartStore.Web.Framework.Modelling;
using SmartStore.Web.Framework.Plugins;
using SmartStore.Web.Framework.Routing;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Framework.Session;
using SmartStore.Web.Framework.Theming;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.Web.Models.Search;

namespace SmartStore.Web
{
    /// <summary>
    /// The storefront host. Replaces Global.asax (Application_Start) and Web.config.
    /// </summary>
    public class Program
    {
        /// <summary>
        /// 2 GB, the former httpRuntime maxRequestLength and IIS maxAllowedContentLength.
        /// </summary>
        private const long MaxRequestSize = 2147483648;

        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // The startup order matters: hosting first, then plugins, then the engine (in Build).
            CommonHelper.InitializeHosting(builder.Environment, builder.Configuration);
            PluginManager.Initialize();

            var installed = DataSettings.DatabaseIsInstalled();

            ConfigureServices(builder, installed);

            // Builds the engine's Autofac container (EngineContext.Initialize) and makes it the host's service provider.
            builder.Host.UseSmartStoreEngine();
            var app = builder.Build();

            var logger = app.Services.GetRequiredService<ILogger<Program>>();
            logger.LogInformation(
                "SmartStore engine initialized. Database installed: {Installed}. Plugins loaded: {PluginCount}.",
                installed,
                PluginManager.ReferencedPlugins.Count());

            if (installed)
            {
                InitializeDatabase(app);
            }
            else
            {
                logger.LogInformation("The database is not installed. Every request redirects to the installer.");
            }

            AsyncRunner.RegisterApplicationLifetime(app.Lifetime);

            Configure(app);

            app.Run();
        }

        private static void ConfigureServices(WebApplicationBuilder builder, bool installed)
        {
            var services = builder.Services;

            // Request size limits of the former Web.config (httpRuntime, requestLimits).
            builder.WebHost.ConfigureKestrel(o =>
            {
                o.Limits.MaxRequestBodySize = MaxRequestSize;
                // maxQueryStringLength was 16384; the request line also holds the method and path.
                o.Limits.MaxRequestLineSize = 32 * 1024;
            });
            services.Configure<IISServerOptions>(o => o.MaxRequestBodySize = MaxRequestSize);
            services.Configure<FormOptions>(o => o.MultipartBodyLengthLimit = MaxRequestSize);

            // Behind a reverse proxy, the client's address (IsLocal and the admin IP allowlist check it) and the URL the client saw
            // (the Web API signs it). Only trusted proxies may set them.
            services.Configure<ForwardedHeadersOptions>(o =>
            {
                o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost | ForwardedHeaders.XForwardedPrefix;
                ConfigureTrustedProxies(o, builder.Configuration.GetSection("sm:ForwardedHeaders"));
            });

            // The customer cookie (SMARTSTORE.AUTH, 30 days sliding) is the default scheme; the Web API's HMAC scheme is separate.
            services.AddSmartAuthentication();
            services.AddSmartStoreWebApiAuthentication();
            services.AddSmartSession();

            // VaryByCustom "theme", "store" and "theme_store" of the former GetVaryByCustomString, as output cache policies.
            services.AddOutputCache(o =>
            {
                o.AddPolicy("theme", b => b.VaryByValue(ctx => new KeyValuePair<string, string>("theme", GetThemeName(ctx))));
                o.AddPolicy("store", b => b.VaryByValue(ctx => new KeyValuePair<string, string>("store", GetStoreId(ctx))));
                o.AddPolicy("theme_store", b => b.VaryByValue(ctx => new KeyValuePair<string, string>("theme_store", GetThemeName(ctx) + "-" + GetStoreId(ctx))));
            });

            // The Admin area (SmartStore.Admin, a project reference) is an application part by default: the SDK lists it in this
            // assembly's ApplicationPart attributes, so MVC loads its controllers and compiled views, and loading it here lets the
            // engine find its DependencyRegistrar (the Admin area convention) and RouteProvider. AddApplicationPart would add it twice.
            var mvcResources = new ResourceManager("SmartStore.Web.App_GlobalResources.MvcLocalization", typeof(Program).Assembly);

            services
                .AddControllersWithViews(o =>
                {
                    if (installed)
                    {
                        // Runs the IPostApplicationStart modules with the first requests, then turns itself off.
                        // SmartMvcOptionsSetup adds the other global filters (or the install filter) and publishes AppRegisterGlobalFiltersEvent.
                        o.Filters.Add(typeof(PostApplicationStartFilter), int.MinValue);
                    }

                    o.ModelBinderProviders.Insert(0, new SearchResultModelBinderProvider());
                })
                .AddSmartModelBinding(name => mvcResources.GetString(name, CultureInfo.CurrentUICulture))
                .AddSmartStoreTheming()
                .AddSmartStorePlugins();

            // Used by JsonConvert.SerializeObject/DeserializeObject.
            JsonConvert.DefaultSettings = () => new JsonSerializerSettings
            {
                ContractResolver = SmartContractResolver.Instance
            };
        }

        private static void Configure(WebApplication app)
        {
            app.UseForwardedHeaders();
            app.UseMiddleware<RequestLifetimeMiddleware>();

            UseStaticContent(app);

            // Compiled Sass, bundles, and the static files of themes and plugins.
            app.UseSmartStoreAssets();

            app.UseSmartUrlRouting();
            app.UseRouting();
            app.UseCookiePolicy();
            app.UseAuthentication();
            app.UseAuthorization();
            app.UseSmartSession();
            app.UseOutputCache();

            // Routes of the storefront, the Admin area and plugins (every IRouteProvider).
            app.Services.GetRequiredService<IRoutePublisher>().RegisterRoutes(app);
        }

        /// <summary>
        /// Serves /Content, /Scripts and /favicon.ico, and the same of /Administration, from their folders in the content root (not wwwroot), as IIS did,
        /// and the static error pages; a 404 or 500 without a body for a file request answers with 404.html or 500.html (formerly httpErrors of Web.config).
        /// /Themes is served by <see cref="AssetsApplicationBuilderExtensions.UseSmartStoreAssets"/>.
        /// </summary>
        private static void UseStaticContent(WebApplication app)
        {
            var contentTypes = new FileExtensionContentTypeProvider();
            // Never serve code, views or configuration files (formerly the BlockViewHandler and BlockDllHandler of the Web.config files).
            foreach (var extension in new[] { ".cs", ".cshtml", ".config", ".dll", ".pdb" })
            {
                contentTypes.Mappings.Remove(extension);
            }
            contentTypes.Mappings[".less"] = "text/css";

            var root = app.Environment.ContentRootPath;
            var rootFiles = new PhysicalFileProvider(root);

            app.UseStatusCodePages(async ctx =>
            {
                var http = ctx.HttpContext;
                var status = http.Response.StatusCode;

                // Only unmanaged (static) resources, such as /Content/missing.png. Pages and APIs answer with their own content.
                if ((status != StatusCodes.Status404NotFound && status != StatusCodes.Status500InternalServerError) || !Path.HasExtension(http.Request.Path.Value))
                {
                    return;
                }

                var page = rootFiles.GetFileInfo(status + ".html");
                if (page.Exists)
                {
                    http.Response.ContentType = "text/html; charset=utf-8";
                    await http.Response.SendFileAsync(page);
                }
            });

            UseFolder("Content");
            UseFolder("Scripts");
            UseFavicon("");

            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new RootFilesProvider(rootFiles, "404.html", "500.html", "Refresh.html"),
                ContentTypeProvider = contentTypes,
                OnPrepareResponse = SetClientCache
            });

            // The Admin area's own static files, from its project folder.
            UseFolder("Administration/Content");
            UseFolder("Administration/Scripts");
            UseFavicon("Administration");

            void UseFolder(string name)
            {
                app.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = new PhysicalFileProvider(Path.Combine(root, name)),
                    RequestPath = "/" + name,
                    ContentTypeProvider = contentTypes,
                    OnPrepareResponse = SetClientCache
                });
            }

            void UseFavicon(string folder)
            {
                app.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = new RootFilesProvider(new PhysicalFileProvider(Path.Combine(root, folder)), "favicon.ico"),
                    RequestPath = folder.Length > 0 ? "/" + folder : PathString.Empty,
                    ContentTypeProvider = contentTypes,
                    OnPrepareResponse = SetClientCache
                });
            }
        }

        /// <summary>
        /// The former staticContent clientCache of 7 days.
        /// </summary>
        private static void SetClientCache(StaticFileResponseContext ctx)
        {
            ctx.Context.Response.Headers.CacheControl = "public,max-age=604800";
        }

        private static void ConfigureTrustedProxies(ForwardedHeadersOptions options, IConfiguration section)
        {
            // Loopback is trusted by default (KnownProxies ::1, KnownIPNetworks 127.0.0.0/8).
            foreach (var proxy in section.GetSection("KnownProxies").Get<string[]>() ?? Array.Empty<string>())
            {
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }

            foreach (var network in section.GetSection("KnownNetworks").Get<string[]>() ?? Array.Empty<string>())
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        }

        /// <summary>
        /// Checks the schema of an existing shop (and refuses one older than 4.2) and seeds the locale resources and settings of this version.
        /// </summary>
        private static void InitializeDatabase(WebApplication app)
        {
            using var scope = app.Services.CreateScope();
            var context = (SmartObjectContext)scope.ServiceProvider.GetRequiredService<IDbContext>();
            new StartupDatabaseInitializer().InitializeDatabase(context);
        }

        private static string GetThemeName(HttpContext context)
        {
            return DataSettings.DatabaseIsInstalled()
                ? context.RequestServices.GetRequiredService<IThemeContext>().CurrentTheme.ThemeName
                : string.Empty;
        }

        private static string GetStoreId(HttpContext context)
        {
            return DataSettings.DatabaseIsInstalled()
                ? context.RequestServices.GetRequiredService<IStoreContext>().CurrentStore.Id.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
        }

        /// <summary>
        /// Exposes the named files of a folder, such as favicon.ico, and nothing else.
        /// </summary>
        private sealed class RootFilesProvider : IFileProvider
        {
            private readonly IFileProvider _inner;
            private readonly HashSet<string> _paths;

            public RootFilesProvider(IFileProvider inner, params string[] fileNames)
            {
                _inner = inner;
                _paths = new HashSet<string>(fileNames.Select(x => "/" + x), StringComparer.OrdinalIgnoreCase);
            }

            public IFileInfo GetFileInfo(string subpath)
            {
                return _paths.Contains(subpath) ? _inner.GetFileInfo(subpath) : new NotFoundFileInfo(subpath);
            }

            public IDirectoryContents GetDirectoryContents(string subpath) => NotFoundDirectoryContents.Singleton;

            public IChangeToken Watch(string filter) => NullChangeToken.Singleton;
        }
    }
}
