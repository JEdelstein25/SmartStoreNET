using Microsoft.AspNetCore.Hosting;
using SmartStore.Core.Themes;

namespace SmartStore.Web.Framework.Theming.Assets
{
    /// <summary>
    /// The app's files below the content root, with theme inheritance (<see cref="ThemeFileProvider"/>).
    /// Sass compiles, bundles and the static files of themes and plugins read through it.
    /// </summary>
    public class AssetFileProvider : ThemeFileProvider
    {
        public AssetFileProvider(IWebHostEnvironment env, IThemeRegistry themeRegistry)
            : base(env.ContentRootFileProvider, themeRegistry)
        {
        }
    }
}
