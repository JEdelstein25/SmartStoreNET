using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OData.Routing.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi;
using SmartStore.Core.Plugins;
using SmartStore.Web.Framework.WebApi;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Services.Swagger
{
    /// <summary>
    /// The Swagger documentation of the Web API: the document on /swagger/v1/swagger.json and the UI on /swagger,
    /// formerly Swashbuckle.Core's /swagger/docs/v1 and /swagger/ui/index, which redirects to the UI.
    /// </summary>
    public static class WebApiSwagger
    {
        public const string DocumentName = "v1";
        public const string RoutePrefix = "swagger";
        public const string ScriptsPath = "/swagger/smartstore";

        /// <summary>
        /// The HMAC scripts injected into the UI, in load order. Paths are relative to the plugin's Scripts folder.
        /// </summary>
        public static readonly string[] Scripts =
        {
            "CryptoJs/components/core-min.js",
            "CryptoJs/components/enc-base64-min.js",
            "CryptoJs/components/enc-utf16-min.js",
            "CryptoJs/rollups/hmac-md5.js",
            "CryptoJs/rollups/hmac-sha256.js",
            "smwapi-consumer.js",
            "swagger-auth.js"
        };

        /// <summary>
        /// Root namespace of the embedded scripts (the project's root namespace plus the Scripts folder).
        /// </summary>
        public const string ScriptsNamespace = "SmartStore.WebApi.Scripts";

        /// <summary>
        /// Signs each request of the UI with swagger-auth.js. Swashbuckle's index.js rebuilds the function from the text between its
        /// outer braces, so it must be a function with a braced body: an arrow function without braces becomes an empty function.
        /// </summary>
        public const string RequestInterceptor = "function (request) { return window.smNetSwaggerAuth ? window.smNetSwaggerAuth.sign(request) : request; }";

        public static void AddSwagger(IServiceCollection services)
        {
            services.AddSwaggerGen(o =>
            {
                o.SwaggerDoc(DocumentName, new OpenApiInfo
                {
                    Title = "Smartstore Web-API",
                    Version = DocumentName,
                    Description = "Click Authorize and enter the public and secret key of a Web API user. Requests are then signed with HMAC, as by the Web API clients."
                });

                // Only the Web API: OData controllers (also those of other plugins) and the api/v1 controllers. Not $metadata, the admin page or the storefront.
                o.DocInclusionPredicate((_, api) => IsWebApiAction(api.ActionDescriptor as ControllerActionDescriptor));

                // OData routes an action under several templates (such as Products({key}) and Products/{key}). The first one is documented.
                o.ResolveConflictingActions(x => x.First());

                // Entity and model names repeat across namespaces.
                o.CustomSchemaIds(x => x.FullName.Replace('+', '.'));

                o.DocumentFilter<SwaggerOdataDocumentFilter>();
                o.OperationFilter<SwaggerDefaultValueFilter>();

                // swagger-auth.js signs the requests with both keys. The schemes only show them in the Authorize dialog,
                // so no operation requires them and the secret key is never sent.
                o.AddSecurityDefinition("PublicKey", new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Header,
                    Name = WebApiGlobal.Header.PublicKey,
                    Description = "Public key of the Web API user."
                });
                o.AddSecurityDefinition("SecretKey", new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.ApiKey,
                    In = ParameterLocation.Header,
                    Name = "SecretKey",
                    Description = "Secret key of the Web API user. It signs the request and is not sent."
                });

                var xmlCommentPath = GetXmlCommentPath();
                if (xmlCommentPath != null)
                {
                    o.IncludeXmlComments(xmlCommentPath);
                }
            });
        }

        public static void UseSwagger(IApplicationBuilder app)
        {
            // The former URL of the UI.
            app.Use((context, next) =>
            {
                var path = context.Request.Path;
                if (path.Equals("/swagger/ui/index", StringComparison.OrdinalIgnoreCase) || path.Equals("/swagger/ui/index.html", StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.Redirect(context.Request.PathBase + "/" + RoutePrefix + "/index.html", permanent: true);
                    return Task.CompletedTask;
                }

                return next(context);
            });

            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new EmbeddedFileProvider(typeof(WebApiSwagger).Assembly, ScriptsNamespace),
                RequestPath = ScriptsPath
            });

            app.UseSwagger(o => o.RouteTemplate = RoutePrefix + "/{documentName}/swagger.json");
            app.UseSwaggerUI(o =>
            {
                o.RoutePrefix = RoutePrefix;
                o.DocumentTitle = "Smartstore Web-API";
                o.SwaggerEndpoint(DocumentName + "/swagger.json", "Smartstore Web-API " + DocumentName);

                foreach (var script in Scripts)
                {
                    o.InjectJavascript(ScriptsPath + "/" + script);
                }

                o.UseRequestInterceptor(RequestInterceptor);
            });
        }

        private static bool IsWebApiAction(ControllerActionDescriptor action)
        {
            if (action == null)
                return false;

            var type = action.ControllerTypeInfo;
            return (type.IsSubclassOf(typeof(ODataController)) && type != typeof(MetadataController)) || type.Namespace == WebApiControllerConvention.ApiNamespace;
        }

        /// <summary>
        /// SmartStore.WebApi.xml in the plugin folder. The loaded assembly may be a shadow copy without it.
        /// </summary>
        private static string GetXmlCommentPath()
        {
            var fileName = typeof(WebApiSwagger).Assembly.GetName().Name + ".xml";
            var folders = new[]
            {
                PluginManager.ReferencedPlugins.FirstOrDefault(x => x.SystemName.Equals(WebApiGlobal.PluginSystemName, StringComparison.OrdinalIgnoreCase))?.PhysicalPath,
                AppContext.BaseDirectory,
                Path.GetDirectoryName(typeof(WebApiSwagger).Assembly.Location)
            };

            return folders
                .Where(x => x.HasValue())
                .Select(x => Path.Combine(x, fileName))
                .FirstOrDefault(File.Exists);
        }
    }
}
