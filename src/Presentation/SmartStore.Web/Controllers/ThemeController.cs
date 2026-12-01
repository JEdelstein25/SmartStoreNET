using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Core;
using SmartStore.Core.Themes;
using SmartStore.Services.Themes;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Infrastructure;

namespace SmartStore.Web.Controllers
{
    [AdminAuthorize]
    public partial class ThemeController : PublicControllerBase
    {
        #region Fields

        private readonly IThemeRegistry _themeRegistry;
        private readonly IThemeVariablesService _themeVarService;
        private readonly IThemeContext _themeContext;
        private readonly IStoreContext _storeContext;

        #endregion

        #region Constructors

        public ThemeController(
            IThemeRegistry themeRegistry,
            IThemeVariablesService themeVarService,
            IThemeContext themeContext,
            IStoreContext storeContext)
        {
            this._themeRegistry = themeRegistry;
            this._themeVarService = themeVarService;
            this._themeContext = themeContext;
            this._storeContext = storeContext;
        }

        #endregion

        #region Methods

        [ChildActionOnly]
        public ActionResult ConfigureTheme(string theme, int storeId)
        {
            if (theme.HasValue())
            {
                _themeContext.SetRequestTheme(theme);
            }

            if (storeId > 0)
            {
                _storeContext.SetRequestStore(storeId);
            }

            // Admin's Configure puts the variables that failed validation into TempData as IDictionary<string, string>.
            var model = TempData["OverriddenThemeVars"] is IDictionary<string, string> overridden
                ? overridden.ToDictionary(x => x.Key, x => (object)x.Value)
                : (IDictionary<string, object>)_themeVarService.GetThemeVariables(theme, storeId);

            return View(model);
        }

        #endregion
    }
}
