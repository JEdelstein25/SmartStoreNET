using System;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Themes;

namespace SmartStore.Web.Framework.Bundling
{
    public static class AssetOptimization
    {
        /// <summary>
        /// Whether page assets are bundled and minified: <see cref="ThemeSettings.BundleOptimizationEnabled"/>
        /// (1 = off, 2 = on), and by default everywhere but in the Development environment.
        /// Before install, the settings are not read (they are in the database), so the default applies.
        /// </summary>
        public static bool IsEnabled(IServiceProvider services)
        {
            var setting = DataSettings.DatabaseIsInstalled() ? services.GetService<ThemeSettings>()?.BundleOptimizationEnabled ?? 0 : 0;
            if (setting > 0)
            {
                return setting == 2;
            }

            return services.GetService<IWebHostEnvironment>()?.IsDevelopment() != true;
        }
    }
}
