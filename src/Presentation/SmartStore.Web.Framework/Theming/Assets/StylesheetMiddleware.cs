using System;
using System.Threading.Tasks;
using DartSassHost;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Themes;
using SmartStore.Web.Framework.Bundling;

namespace SmartStore.Web.Framework.Theming.Assets
{
    /// <summary>
    /// Serves a request for a .scss or .sass file as compiled CSS (replaces SassCssHttpHandler).
    /// </summary>
    /// <remarks>
    /// For stylesheets in a theme, "?theme=" and "?storeId=" pick the theme and store (the admin uses them to
    /// validate theme variables), and "?validate" compiles without the cache and answers a Sass error with
    /// status 500 and the error message. Before install, stylesheets compile without a theme (see <see cref="StylesheetCompiler"/>).
    /// </remarks>
    public class StylesheetMiddleware
    {
        private readonly RequestDelegate _next;

        public StylesheetMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task Invoke(HttpContext context)
        {
            var path = context.Request.Path.Value;
            if (!(HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
                || path == null
                || !(path.EndsWith(".scss", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".sass", StringComparison.OrdinalIgnoreCase)))
            {
                await _next(context);
                return;
            }

            var services = context.RequestServices;
            var fileProvider = services.GetRequiredService<AssetFileProvider>();
            if (!fileProvider.GetFileInfo(path).Exists)
            {
                await _next(context);
                return;
            }

            // The theme and store overrides need the database; before install, a theme stylesheet compiles without them.
            if (ThemeHelper.PathIsInheritableThemeFile(path) && DataSettings.DatabaseIsInstalled())
            {
                var query = context.Request.Query;
                if (query.TryGetValue("theme", out var theme) && theme.ToString().HasValue())
                {
                    services.GetRequiredService<IThemeContext>().SetRequestTheme(theme);
                }
                if (query.TryGetValue("storeId", out var storeId) && storeId.ToString().HasValue())
                {
                    services.GetRequiredService<IStoreContext>().SetRequestStore(storeId.ToString().ToInt());
                }
            }

            var validationMode = ThemeHelper.IsStyleValidationRequest(context);
            string css;

            try
            {
                var minify = !validationMode && AssetOptimization.IsEnabled(services);
                css = services.GetRequiredService<StylesheetCompiler>().Compile(path, minify);
            }
            catch (SassCompilationException ex) when (validationMode)
            {
                context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                context.Response.ContentType = "text/plain; charset=utf-8";
                await context.Response.WriteAsync(ex.Message);
                return;
            }

            context.Response.ContentType = "text/css; charset=utf-8";
            context.Response.Headers.CacheControl = "no-cache";
            await BundleMiddleware.WriteWithETagAsync(context, css);
        }
    }
}
