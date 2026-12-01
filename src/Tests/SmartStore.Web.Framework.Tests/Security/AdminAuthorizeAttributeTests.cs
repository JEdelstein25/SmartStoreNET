using System.Collections.Generic;
using System.Reflection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Core.Security;
using SmartStore.Web.Framework.Security;

namespace SmartStore.Web.Framework.Tests.Security
{
    [TestFixture]
    public class AdminAuthorizeAttributeTests
    {
        private class TestAdminAuthorizeAttribute : AdminAuthorizeAttribute
        {
            private readonly bool _hasAccess;

            public TestAdminAuthorizeAttribute(bool hasAccess)
            {
                _hasAccess = hasAccess;
            }

            public override bool HasAdminAccess(AuthorizationFilterContext filterContext) => _hasAccess;
        }

        private static AuthorizationFilterContext GetAuthorizationContext<TController>(HttpContext httpContext = null)
        {
            var descriptor = new ControllerActionDescriptor
            {
                ControllerTypeInfo = typeof(TController).GetTypeInfo(),
                MethodInfo = typeof(TController).GetMethod("Index"),
                ControllerName = typeof(TController).Name,
                ActionName = "Index"
            };

            var actionContext = new ActionContext(httpContext ?? new DefaultHttpContext(), new RouteData(), descriptor);
            return new AuthorizationFilterContext(actionContext, new List<IFilterMetadata>());
        }

        private static void TestActionThatShouldRequirePermission<TController>()
        {
            var authorizationContext = GetAuthorizationContext<TController>();
            new TestAdminAuthorizeAttribute(false).OnAuthorization(authorizationContext);
            Assert.That(authorizationContext.Result, Is.InstanceOf<ChallengeResult>());

            var authorizationContext2 = GetAuthorizationContext<TController>();
            new TestAdminAuthorizeAttribute(true).OnAuthorization(authorizationContext2);
            Assert.That(authorizationContext2.Result, Is.Null);
        }

        [Test]
        public void Normal_request_should_not_be_affected()
        {
            var authorizationContext = GetAuthorizationContext<NormalController>();

            new TestAdminAuthorizeAttribute(false).OnAuthorization(authorizationContext);

            Assert.That(authorizationContext.Result, Is.Null);
        }

        [Test]
        public void Normal_with_attribute_request_should_require_permission()
        {
            TestActionThatShouldRequirePermission<NormalWithAttribController>();
        }

        [Test]
        public void Normal_with_action_attribute_request_should_require_permission()
        {
            TestActionThatShouldRequirePermission<NormalWithActionAttribController>();
        }

        [Test]
        public void Inherited_attribute_request_should_require_permission()
        {
            TestActionThatShouldRequirePermission<InheritedAttribController>();
        }

        [TestCase(false, false, true)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        public void AdminAuthorize_asks_the_permission_service_for_backend_access(bool authorize, bool authorizeByAlias, bool challenged)
        {
            var permissionService = new Mock<IPermissionService>();
            permissionService.Setup(x => x.Authorize(Permissions.System.AccessBackend)).Returns(authorize);
            permissionService.Setup(x => x.AuthorizeByAlias(Permissions.System.AccessBackend)).Returns(authorizeByAlias);

            var httpContext = new DefaultHttpContext
            {
                RequestServices = new ServiceCollection().AddSingleton(permissionService.Object).BuildServiceProvider()
            };
            var authorizationContext = GetAuthorizationContext<NormalWithAttribController>(httpContext);

            new AdminAuthorizeAttribute().OnAuthorization(authorizationContext);

            Assert.That(authorizationContext.Result, challenged ? Is.InstanceOf<ChallengeResult>() : Is.Null);
        }
    }

    public class NormalController : Controller
    {
        public IActionResult Index() => Content("");
    }

    [AdminAuthorize]
    public class NormalWithAttribController : Controller
    {
        public IActionResult Index() => Content("");
    }

    public class NormalWithActionAttribController : Controller
    {
        [AdminAuthorize]
        public IActionResult Index() => Content("");
    }

    [AdminAuthorize]
    public class BaseWithAttribController : Controller
    {
        public IActionResult Something() => Content("");
    }

    public class InheritedAttribController : BaseWithAttribController
    {
        public IActionResult Index() => Content("");
    }
}
