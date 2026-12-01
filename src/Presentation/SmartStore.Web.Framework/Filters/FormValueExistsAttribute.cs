using Microsoft.AspNetCore.Mvc.Filters;

namespace SmartStore.Web.Framework.Filters
{
    public class FormValueExistsAttribute : ActionFilterAttribute
    {
        private readonly string _name;
        private readonly string _value;
        private readonly string _actionParameterName;

        public FormValueExistsAttribute(string name, string value, string actionParameterName)
        {
            _name = name;
            _value = value;
            _actionParameterName = actionParameterName;
        }

        public override void OnActionExecuting(ActionExecutingContext filterContext)
        {
            var request = filterContext.HttpContext.Request;
            string formValue = request.HasFormContentType ? (string)request.Form[_name] : null;
            filterContext.ActionArguments[_actionParameterName] = !string.IsNullOrEmpty(formValue) &&
                                                                   formValue.ToLower().Equals(_value.ToLower());
        }
    }
}
