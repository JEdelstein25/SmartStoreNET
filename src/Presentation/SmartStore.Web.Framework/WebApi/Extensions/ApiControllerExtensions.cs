using System;
using System.Globalization;
using System.Net;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;

namespace SmartStore.Web.Framework.WebApi
{
    /// <summary>
    /// The exceptions these methods throw need <see cref="HttpResponseExceptionFilter"/>.
    /// </summary>
    public static class ApiControllerExtensions
    {
        public static HttpResponseException InvalidModelStateException(this ControllerBase apiController)
        {
            return WebApiRequestExtensions.ErrorException(HttpStatusCode.BadRequest, "The request is invalid.", new SerializableError(apiController.ModelState));
        }

        /// <summary>
        /// Further entity processing typically used by OData actions. 
        /// Is mainly used to capture errors of the service project and in that case generate a 422 status code instead of a 500.
        /// </summary>
        /// <param name="process">Action for entity processing.</param>
        public static void ProcessEntity(this ControllerBase apiController, Action process)
        {
            if (!apiController.ModelState.IsValid)
            {
                throw apiController.InvalidModelStateException();
            }

            try
            {
                process();
            }
            catch (HttpResponseException)
            {
                // Do not catch exceptions thrown within process action.
                throw;
            }
            catch (Exception ex)
            {
                // Capture exception because a 422 is more suitable.
                throw apiController.Request.UnprocessableEntityException(ex.Message);
            }
        }

        public static async Task ProcessEntityAsync(this ControllerBase apiController, Func<Task> process)
        {
            if (!apiController.ModelState.IsValid)
            {
                throw apiController.InvalidModelStateException();
            }

            try
            {
                await process();
            }
            catch (HttpResponseException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw apiController.Request.UnprocessableEntityException(ex.Message);
            }
        }

        /// <summary>
        /// Gets a query string value from API request URL.
        /// </summary>
        /// <remarks>
        /// Query string values are not part of the EDM and therefore do not appear in any auto generated documentation etc.
        /// </remarks>
        /// <typeparam name="T">Value type.</typeparam>
        /// <param name="apiController">API controller.</param>
        /// <param name="name">Name of the query string value.</param>
        /// <param name="defaultValue">Default value.</param>
        /// <returns>Query string value.</returns>
        public static T GetQueryStringValue<T>(this ControllerBase apiController, string name, T defaultValue = default)
        {
            Guard.NotEmpty(name, nameof(name));

            var query = apiController?.Request?.Query;

            if (query != null && query.TryGetValue(name, out var value))
            {
                return value.ToString().Convert(defaultValue, CultureInfo.InvariantCulture);
            }

            return defaultValue;
        }
    }
}
