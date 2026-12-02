using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SmartStore.Web.Framework.Modelling;

namespace SmartStore.DevTools.Filters
{
    public class SampleResultFilter : IResultFilter
    {
        public void OnResultExecuting(ResultExecutingContext filterContext)
        {
            Debug.WriteLine("OnResultExecuting");

            var result = filterContext.Result as ViewResult;
            if (result != null)
            {
                var model = result.Model as ModelBase;
                if (model != null)
                {
                    // Do something with model here!
                    // If you want to use view models from SmartStore.Web
                    // make sure you have added the project reference first.
                }
            }
        }

        public void OnResultExecuted(ResultExecutedContext filterContext)
        {
            Debug.WriteLine("OnResultExecuted");
        }
    }
}
