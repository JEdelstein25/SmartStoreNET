using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Razor.Hosting;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core.Plugins;

namespace SmartStore.Web.Framework.Plugins
{
    public static class PluginMvcBuilderExtensions
    {
        /// <summary>
        /// Adds every loaded plugin assembly (<see cref="PluginManager.PluginAssemblies"/>) as an application part,
        /// so that MVC finds the plugins' controllers, view components, tag helpers and build-time compiled views.
        /// Call it on <c>services.AddControllersWithViews()</c> after <see cref="PluginManager.Initialize"/>.
        /// Plugin views deployed as .cshtml files resolve through <c>AddSmartStoreTheming()</c>,
        /// with the plugin's system name as area.
        /// </summary>
        public static IMvcBuilder AddSmartStorePlugins(this IMvcBuilder mvc)
        {
            return mvc.ConfigureApplicationPartManager(manager =>
            {
                foreach (var assembly in PluginManager.PluginAssemblies)
                {
                    AddApplicationParts(manager, assembly);
                }
            });
        }

        private static void AddApplicationParts(ApplicationPartManager manager, Assembly assembly)
        {
            if (manager.ApplicationParts.OfType<AssemblyPart>().Any(x => x.Assembly == assembly))
            {
                return;
            }

            manager.ApplicationParts.Add(new AssemblyPart(assembly));

            // Views that the Razor SDK compiled into the assembly. A Razor class library without
            // AddRazorSupportForMvc does not declare a part factory that would add this part.
            if (assembly.IsDefined(typeof(RazorCompiledItemAttribute)))
            {
                manager.ApplicationParts.Add(new CompiledRazorAssemblyPart(assembly));
            }
        }
    }
}
