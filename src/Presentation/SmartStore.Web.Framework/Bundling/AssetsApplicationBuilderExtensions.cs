using System;
using System.Linq;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using SmartStore.Web.Framework.Theming.Assets;

namespace SmartStore.Web.Framework.Bundling
{
    public static class AssetsApplicationBuilderExtensions
    {
        /// <summary>
        /// Adds the Sass compiler, the bundle collection and the theme-aware asset file provider.
        /// <see cref="IAssetCache"/>, <see cref="IBundlePublisher"/> and <see cref="UI.IBundleBuilder"/> are registered by the DependencyRegistrar.
        /// </summary>
        public static IServiceCollection AddSmartStoreAssets(this IServiceCollection services)
        {
            services.AddHttpContextAccessor();
            services.AddMemoryCache();
            services.AddSingleton<AssetFileProvider>();
            services.AddSingleton<ISassCompiler>(sp => new DartSassCompiler(sp.GetRequiredService<AssetFileProvider>()));
            services.AddSingleton<BundleCollection>();
            services.AddScoped<StylesheetCompiler>();

            return services;
        }

        /// <summary>
        /// Registers the bundles of all <see cref="IBundleProvider"/>s, then serves compiled Sass stylesheets,
        /// bundles, and the static files of themes (with theme inheritance) and of plugins' Content folders.
        /// Call it before routing.
        /// </summary>
        public static IApplicationBuilder UseSmartStoreAssets(this IApplicationBuilder app)
        {
            var services = app.ApplicationServices;
            services.GetService<IBundlePublisher>()?.RegisterBundles(services.GetRequiredService<BundleCollection>());

            app.UseMiddleware<StylesheetMiddleware>();
            app.UseMiddleware<BundleMiddleware>();
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new ThemeAndPluginContentFileProvider(services.GetRequiredService<AssetFileProvider>())
            });

            return app;
        }

        /// <summary>
        /// Serves only "/Themes/**" and "/Plugins/{plugin}/Content/**" of the content root, without views and configuration files.
        /// </summary>
        internal class ThemeAndPluginContentFileProvider : IFileProvider
        {
            private static readonly string[] s_blockedExtensions = new[] { ".cshtml", ".config", ".cs", ".dll", ".pdb", ".json" };

            private readonly IFileProvider _inner;

            public ThemeAndPluginContentFileProvider(IFileProvider inner)
            {
                _inner = inner;
            }

            internal static bool IsServed(string subpath)
            {
                if (subpath.IsEmpty() || subpath.Contains("..") || s_blockedExtensions.Any(x => subpath.EndsWith(x, StringComparison.OrdinalIgnoreCase)))
                {
                    return false;
                }

                var segments = subpath.Trim('/').Split('/');

                if (segments.Length >= 3 && segments[0].Equals("Themes", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                return segments.Length >= 4
                    && segments[0].Equals("Plugins", StringComparison.OrdinalIgnoreCase)
                    && segments[2].Equals("Content", StringComparison.OrdinalIgnoreCase);
            }

            public IFileInfo GetFileInfo(string subpath)
            {
                return IsServed(subpath) ? _inner.GetFileInfo(subpath) : new NotFoundFileInfo(subpath);
            }

            public IDirectoryContents GetDirectoryContents(string subpath)
            {
                return NotFoundDirectoryContents.Singleton;
            }

            public IChangeToken Watch(string filter)
            {
                return IsServed(filter) ? _inner.Watch(filter) : NullChangeToken.Singleton;
            }
        }
    }
}
