using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Logging;
using SmartStore.Services;
using SmartStore.Services.Common;
using SmartStore.Services.Customers;
using SmartStore.Web.Framework.Controllers;
using SmartStore.Web.Framework.Filters;
using SmartStore.Web.Framework.Localization;
using SmartStore.Web.Framework.Security;
using SmartStore.Web.Framework.Seo;
using SmartStore.Web.Framework.UI;

namespace SmartStore.Web.Framework.Tests.Filters
{
    public class GuardTestAdminController : AdminControllerBase
    {
    }

    /// <summary>
    /// Every filter method that skipped child actions in MVC 5 (<c>git grep IsChildAction 81a7e040a^ -- src/Presentation/SmartStore.Web.Framework</c>)
    /// acts on a main action and does nothing on a child action. A filter "acts" when it asks the request services for anything
    /// (they throw <see cref="ServiceRequested"/>), sets a result, or does what the case checks.
    /// </summary>
    [TestFixture]
    public class ChildActionFilterGuardTests
    {
        [OneTimeSetUp]
        public void SetUp()
        {
            // Most filters do nothing without an installed database.
            DataSettings.Reload();
            DataSettings.Current.DataProvider = "sqlserver";
            DataSettings.Current.DataConnectionString = "Data Source=unreachable.invalid;Initial Catalog=smartstore;Connect Timeout=1";
        }

        [OneTimeTearDown]
        public void TearDown()
        {
            DataSettings.Reload();
        }

        public class Case
        {
            public string Name;
            public Func<bool, bool> Acts;
            public override string ToString() => Name;
        }

        private static Case C(string name, Func<bool, bool> acts) => new Case { Name = name, Acts = acts };

        public static IEnumerable<Case> Cases()
        {
            yield return C("NonAdminAttribute.OnActionExecuted", child =>
                Requests(() => new NonAdminAttribute().OnActionExecuted(Executed(child, null))));

            yield return C("AdminControllerBase.OnActionExecuting", child =>
            {
                var services = new Mock<ICommonServices>();
                services.SetupGet(x => x.WorkContext).Throws(new ServiceRequested(typeof(IWorkContext)));
                var controller = new GuardTestAdminController { Services = services.Object };
                return Requests(() => controller.OnActionExecuting(Executing(child)));
            });

            yield return C("CheckAffiliateAttribute.OnActionExecuting", child =>
                Requests(() => new CheckAffiliateAttribute().OnActionExecuting(Executing(child, http => http.Request.QueryString = new QueryString("?AffiliateId=5")))));

            yield return C("CookieConsentFilter.OnActionExecuting/OnResultExecuting", child =>
            {
                var filter = new CookieConsentFilter(
                    new Mock<IUserAgent>().Object,
                    new Mock<ICommonServices>().Object,
                    new PrivacySettings { EnableCookieConsent = true },
                    new Mock<ICookieManager>().Object);
                var context = Executing(child);

                return Requests(() =>
                {
                    filter.OnActionExecuting(context);
                    filter.OnResultExecuting(new ResultExecutingContext(context, new List<IFilterMetadata>(), new ViewResult(), null));
                });
            });

            yield return C("CustomerLastActivityAttribute.OnActionExecuting", child =>
                Requests(() => new CustomerLastActivityAttribute().OnActionExecuting(Executing(child))));

            yield return C("GdprConsentAttribute.OnResultExecuting", child =>
            {
                var zones = new List<string>();
                var widgetProvider = new Mock<IWidgetProvider>();
                widgetProvider
                    .Setup(x => x.RegisterAction(It.IsAny<string[]>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<RouteValueDictionary>(), It.IsAny<int>()))
                    .Callback<string[], string, string, RouteValueDictionary, int>((z, a, c, r, o) => zones.AddRange(z));
                var services = new StrictServices()
                    .Add(new PrivacySettings { DisplayGdprConsentOnForms = true })
                    .Add(widgetProvider.Object);

                new GdprConsentAttribute().OnResultExecuting(new ResultExecutingContext(Context(child, services), new List<IFilterMetadata>(), new ViewResult(), null));

                // Only the large consent box is skipped; the small one registers for child actions too, as in MVC 5.
                Assert.That(zones, Does.Contain("gdpr_consent_small"));
                return zones.Contains("gdpr_consent");
            });

            yield return C("HandleExceptionFilter.OnActionExecuted", child =>
            {
                var context = Executed(child, null);
                context.Result = new NotFoundResult();
                return Requests(() => ExceptionFilter().OnActionExecuted(context)) || !(context.Result is NotFoundResult);
            });

            yield return C("HandleExceptionFilter.OnException", child =>
            {
                var context = new ExceptionContext(Context(child), new List<IFilterMetadata>()) { Exception = new InvalidOperationException("boom") };
                return Requests(() => ExceptionFilter().OnException(context)) || context.ExceptionHandled;
            });

            yield return C("JsonNetAttribute.OnActionExecuted", child =>
            {
                var context = Executed(child, null);
                context.Result = new JsonResult(new { a = 1 });
                return Requests(() => new JsonNetAttribute().OnActionExecuted(context));
            });

            yield return C("MaxMediaFileSizeAttribute.OnActionExecuting", child =>
                Requests(() => new MaxMediaFileSizeAttribute().OnActionExecuting(Executing(child, http =>
                {
                    http.Request.ContentType = "multipart/form-data; boundary=x";
                    http.Request.Form = new FormCollection(null, new FormFileCollection { new FormFile(Stream.Null, 0, 10, "file", "file.txt") });
                }))));

            yield return C("NotifyAttribute.OnResultExecuting (AJAX)", child =>
            {
                var notifier = new Notifier();
                notifier.Error("failed");
                var context = Context(child, new StrictServices().Add<INotifier>(notifier), http => http.Request.Headers.XRequestedWith = "XMLHttpRequest");

                new NotifyAttribute().OnResultExecuting(new ResultExecutingContext(context, new List<IFilterMetadata>(), new ViewResult(), null));

                return context.HttpContext.Response.Headers.ContainsKey("X-Message");
            });

            yield return C("PublicStoreAllowNavigationAttribute.OnAuthorization", child =>
                Requests(() => new PublicStoreAllowNavigationAttribute().OnAuthorization(Authorization(child))));

            yield return C("StoreClosedAttribute.OnAuthorization", child =>
                Requests(() => new StoreClosedAttribute().OnAuthorization(Authorization(child))));

            yield return C("StoreIpAddressAttribute.OnActionExecuting", child =>
                Requests(() => new StoreIpAddressAttribute().OnActionExecuting(Executing(child))));

            yield return C("StoreLastVisitedPageAttribute.OnActionExecuting", child =>
                Requests(() => new StoreLastVisitedPageAttribute().OnActionExecuting(Executing(child))));

            yield return C("LanguageSeoCodeAttribute.OnAuthorization", child =>
                Requests(() => new LanguageSeoCodeAttribute().OnAuthorization(Authorization(child, http => http.Items[LocalizedRoute.IsLocalizedRequestKey] = true))));

            yield return C("SetWorkingCultureAttribute.OnAuthorization", child =>
                Requests(() => new SetWorkingCultureAttribute().OnAuthorization(Authorization(child))));

            yield return C("SetWorkingCultureAttribute.OnActionExecuted", child =>
            {
                var previous = CultureInfo.CurrentUICulture;
                try
                {
                    // The filter adds its script for cultures other than en-US.
                    CultureInfo.CurrentUICulture = new CultureInfo("de-DE");
                    var context = Executed(child, null);
                    context.Result = new ViewResult();
                    return Requests(() => new SetWorkingCultureAttribute().OnActionExecuted(context));
                }
                finally
                {
                    CultureInfo.CurrentUICulture = previous;
                }
            });

            yield return C("AdminValidateIpAddressAttribute.OnAuthorization", child =>
                Requests(() => new AdminValidateIpAddressAttribute().OnAuthorization(Authorization(child))));

            yield return C("RewriteUrlAttribute.OnAuthorization", child =>
                Requests(() => new RewriteUrlAttribute(SslRequirement.Yes).OnAuthorization(Authorization(child))));

            yield return C("MenuActionFilter.OnActionExecuted", child =>
            {
                var filter = new MenuActionFilter(Lazy<SmartStore.Services.Cms.IMenuStorage>(), Lazy<IMenuService>(), Lazy<SmartStore.Web.Framework.Theming.WebViewPageHelper>(), Lazy<IPageAssetsBuilder>());
                var context = Executed(child, null);
                context.Result = new ViewResult();
                return Requests(() => filter.OnActionExecuted(context));
            });

            yield return C("MenuResultFilter.OnResultExecuting", child =>
            {
                var filter = new MenuResultFilter(new Mock<IWidgetProvider>().Object, Lazy<SmartStore.Services.Cms.IMenuStorage>());
                return Requests(() => filter.OnResultExecuting(new ResultExecutingContext(Context(child), new List<IFilterMetadata>(), new ViewResult(), null)));
            });
        }

        [TestCaseSource(nameof(Cases))]
        public void Filter_acts_on_main_action_and_skips_child_action(Case c)
        {
            Assert.That(c.Acts(false), Is.True, "acts on a main action");
            Assert.That(c.Acts(true), Is.False, "skips a child action");
        }

        private static HandleExceptionFilter ExceptionFilter()
        {
            var env = new Mock<IWebHostEnvironment>();
            env.SetupGet(x => x.EnvironmentName).Returns("Production");
            return new HandleExceptionFilter(new Mock<ILoggerFactory>().Object, new Lazy<IWorkContext>(() => throw new ServiceRequested(typeof(IWorkContext))), env.Object);
        }

        private static Lazy<T> Lazy<T>() => new Lazy<T>(() => throw new ServiceRequested(typeof(T)));

        private static bool Requests(Action action)
        {
            try
            {
                action();
                return false;
            }
            catch (ServiceRequested)
            {
                return true;
            }
        }

        private static ActionContext Context(bool child, IServiceProvider services = null, Action<HttpContext> configure = null)
        {
            var http = new DefaultHttpContext { RequestServices = services ?? new StrictServices() };
            http.Request.Method = "GET";
            http.Request.Scheme = "http";
            http.Request.Host = new HostString("shop.example.com");
            http.Request.Path = "/Some/Page";
            configure?.Invoke(http);

            var routeData = new RouteData();
            if (child)
            {
                routeData.DataTokens[ChildActionExtensions.ParentViewContextKey] = new ViewContext();
            }

            var descriptor = new ControllerActionDescriptor
            {
                ActionName = "Index",
                ControllerName = "GuardTestAdmin",
                ControllerTypeInfo = typeof(GuardTestAdminController).GetTypeInfo(),
                RouteValues = new Dictionary<string, string>()
            };

            return new ActionContext(http, routeData, descriptor);
        }

        private static ActionExecutingContext Executing(bool child, Action<HttpContext> configure = null)
            => new ActionExecutingContext(Context(child, null, configure), new List<IFilterMetadata>(), new Dictionary<string, object>(), null);

        private static ActionExecutedContext Executed(bool child, Action<HttpContext> configure)
            => new ActionExecutedContext(Context(child, null, configure), new List<IFilterMetadata>(), null);

        private static AuthorizationFilterContext Authorization(bool child, Action<HttpContext> configure = null)
            => new AuthorizationFilterContext(Context(child, null, configure), new List<IFilterMetadata>());

        private class StrictServices : IServiceProvider
        {
            private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

            public StrictServices Add<T>(T instance)
            {
                _services[typeof(T)] = instance;
                return this;
            }

            public object GetService(Type serviceType)
                => _services.TryGetValue(serviceType, out var instance) ? instance : throw new ServiceRequested(serviceType);
        }

        private class ServiceRequested : Exception
        {
            public ServiceRequested(Type type) : base(type.Name)
            {
            }
        }
    }
}
