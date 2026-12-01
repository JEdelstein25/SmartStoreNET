using Microsoft.AspNetCore.Mvc.Filters;

namespace SmartStore.Web.Framework.Filters
{
    /// <summary>
    /// If form name exists, then specified "actionParameterName" will be set to "true"
    /// </summary>
    public class ParameterBasedOnFormNameAttribute : ActionFilterAttribute
    {
        private readonly string _name;
        private readonly string _actionParameterName;

        public ParameterBasedOnFormNameAttribute(string name, string actionParameterName)
        {
            this._name = name;
            this._actionParameterName = actionParameterName;
        }

        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            var request = filterContext.HttpContext.Request;
            string formValue = request.HasFormContentType ? (string)request.Form[_name] : null;
            filterContext.ActionArguments[_actionParameterName] = !string.IsNullOrEmpty(formValue);
        }
    }
}
