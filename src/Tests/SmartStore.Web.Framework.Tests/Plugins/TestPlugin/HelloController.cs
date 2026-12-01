using Microsoft.AspNetCore.Mvc;

namespace TestPlugin
{
    [Area("SmartStore.TestPlugin")]
    public class HelloController : Controller
    {
        /// <summary>
        /// Its view is a .cshtml file in the plugin folder, compiled at runtime.
        /// </summary>
        public IActionResult Index() => View(new HelloModel { Name = "deployed view" });

        /// <summary>
        /// Its view is compiled into this assembly.
        /// </summary>
        public IActionResult Compiled() => View(new HelloModel { Name = "compiled view" });
    }

    public class HelloModel
    {
        public string Name { get; set; }
    }
}
