using System;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartStore.Core.Domain.Themes;

namespace SmartStore.Web.Framework.Bundling
{
    public static class AssetOptimization
    {
        /// <summary>
        /// Whether page assets are bundled and minified: <see cref="ThemeSettings.BundleOptimizationEnabled"/>
        /// (1 = off, 2 = on), and by default everywhere but in the Development environment.
        /// </summary>
        public static bool IsEnabled(IServiceProvider services)
        {
            var setting = services.GetService<ThemeSettings>()?.BundleOptimizationEnabled ?? 0;
            if (setting > 0)
            {
                return setting == 2;
            }

            return services.GetService<IWebHostEnvironment>()?.IsDevelopment() != true;
        }
    }
}
