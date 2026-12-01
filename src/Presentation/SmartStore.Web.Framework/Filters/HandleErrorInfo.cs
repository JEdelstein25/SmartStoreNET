using System;

namespace SmartStore.Web.Framework.Filters
{
    /// <summary>
    /// The model of the Error and NotFound views, as MVC 5's System.Web.Mvc.HandleErrorInfo.
    /// </summary>
    public class HandleErrorInfo
    {
        public HandleErrorInfo(Exception exception, string controllerName, string actionName)
        {
            Guard.NotNull(exception, nameof(exception));

            Exception = exception;
            ControllerName = controllerName;
            ActionName = actionName;
        }

        public Exception Exception { get; }
        public string ControllerName { get; }
        public string ActionName { get; }
    }
}
