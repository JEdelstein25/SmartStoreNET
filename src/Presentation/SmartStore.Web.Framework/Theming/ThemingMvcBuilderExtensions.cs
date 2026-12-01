using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Razor;
using Microsoft.AspNetCore.Mvc.Razor.RuntimeCompilation;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Themes;

namespace SmartStore.Web.Framework.Theming
{
    public static class ThemingMvcBuilderExtensions
    {
        /// <summary>
        /// Finds views in the current theme and its base themes, the app and the plugins (<see cref="ThemeViewLocationExpander"/>),
        /// and compiles theme and plugin views at runtime from the content root, where a child theme
        /// falls back to its base theme's files (<see cref="ThemeFileProvider"/>).
        /// Call it on <c>services.AddControllersWithViews()</c>.
        /// </summary>
        public static IMvcBuilder AddSmartStoreTheming(this IMvcBuilder mvc)
        {
            // Themes and plugins ship their views as .cshtml files, as they did on MVC 5.
            mvc.AddRazorRuntimeCompilation();

            mvc.Services.Configure<RazorViewEngineOptions>(o => o.ViewLocationExpanders.Add(new ThemeViewLocationExpander()));

            // ASPDEPR003: runtime compilation is obsolete in .NET 10, but theme and plugin views are deployed as files
            // (decision filed on #154). Build-time compiled views keep theme inheritance through the expander alone.
#pragma warning disable ASPDEPR003
            mvc.Services.AddOptions<MvcRazorRuntimeCompilationOptions>()
                .Configure<IWebHostEnvironment, IThemeRegistry>((o, env, themeRegistry) =>
                {
                    // Runtime compilation adds the content root; serve it through the theme chain instead.
                    o.FileProviders.Clear();
                    o.FileProviders.Add(new ThemeFileProvider(env.ContentRootFileProvider, themeRegistry));
                });
#pragma warning restore ASPDEPR003

            return mvc;
        }
    }
}
