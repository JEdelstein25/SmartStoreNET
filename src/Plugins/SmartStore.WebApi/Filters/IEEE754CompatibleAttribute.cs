using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Net.Http.Headers;

namespace SmartStore.WebApi
{
    /// <summary>
    /// Adds IEEE754Compatible=true to the response's content type when the client accepts it, so that it reads
    /// Int64 and Decimal values from strings.
    /// https://github.com/smartstore/Smartstore/issues/429.
    /// https://stackoverflow.com/a/58844768.
    /// </summary>
    public class IEEE754CompatibleAttribute : ResultFilterAttribute
    {
        private const string ParameterName = "IEEE754Compatible";

        public override void OnResultExecuting(ResultExecutingContext context)
        {
            var request = context.HttpContext.Request;
            var accepted = MediaTypeHeaderValue.TryParseList(request.Headers.Accept, out var acceptList) && acceptList.Any(h => h.Parameters.Any(p =>
                p.Name.Equals(ParameterName, StringComparison.OrdinalIgnoreCase) &&
                p.Value.Equals(bool.TrueString, StringComparison.OrdinalIgnoreCase)));

            if (accepted)
            {
                var response = context.HttpContext.Response;
                response.OnStarting(() =>
                {
                    if (MediaTypeHeaderValue.TryParse(response.ContentType, out var contentType) &&
                        !contentType.Parameters.Any(p => p.Name.Equals(ParameterName, StringComparison.OrdinalIgnoreCase)))
                    {
                        contentType.Parameters.Add(new NameValueHeaderValue(ParameterName, "true"));
                        response.ContentType = contentType.ToString();
                    }

                    return Task.CompletedTask;
                });
            }

            base.OnResultExecuting(context);
        }
    }
}
