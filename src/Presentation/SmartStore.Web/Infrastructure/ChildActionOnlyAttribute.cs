using System;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartStore.Web.Framework.Controllers;

namespace SmartStore.Web.Infrastructure
{
    /// <summary>
    /// MVC 5's <c>[ChildActionOnly]</c>: the action runs only as a child action of a view (<c>Html.Action</c>, <c>Html.RenderAction</c>).
    /// A request that routes to it directly gets 404.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
    public sealed class ChildActionOnlyAttribute : Attribute, IAuthorizationFilter
    {
        public void OnAuthorization(AuthorizationFilterContext context)
        {
            if (!context.IsChildAction())
            {
                context.Result = new NotFoundResult();
            }
        }
    }
}
