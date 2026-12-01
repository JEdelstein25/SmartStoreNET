using System;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SmartStore.Core;
using SmartStore.Core.Infrastructure;
using SmartStore.Services.Localization;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.Web.Framework
{
    public class SmartResourceDisplayName : System.ComponentModel.DisplayNameAttribute, IModelAttribute
    {
        private static readonly IHttpContextAccessor _httpContextAccessor = new HttpContextAccessor();
        private readonly string _callerPropertyName;

        public SmartResourceDisplayName(string resourceKey, [CallerMemberName] string propertyName = null)
            : base(resourceKey)
        {
            ResourceKey = resourceKey;
            _callerPropertyName = propertyName;
        }

        public string ResourceKey { get; set; }

        /// <summary>
        /// The resource in the working language, read with the current request's services
        /// (or the engine's outside of a request).
        /// </summary>
        public override string DisplayName
        {
            get
            {
                var services = _httpContextAccessor.HttpContext?.RequestServices;

                var workContext = services != null ? services.GetRequiredService<IWorkContext>() : EngineContext.Current.Resolve<IWorkContext>();
                var localization = services != null ? services.GetRequiredService<ILocalizationService>() : EngineContext.Current.Resolve<ILocalizationService>();

                var value = localization.GetResource(ResourceKey, workContext.WorkingLanguage.Id, true, "" /* ResourceKey */, true);

                if (value.IsEmpty() && _callerPropertyName.HasValue())
                {
                    value = _callerPropertyName.SplitPascalCase();
                }

                return value;
            }
        }

        public string Name => "SmartResourceDisplayName";
    }
}
