using System;
using System.Collections.Generic;
using System.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace SmartStore.Web.Framework.WebApi
{
    /// <summary>
    /// Error responses of the API controllers. The bodies keep Web API 2's HttpError shape (<c>{ "Message": ... }</c>).
    /// </summary>
    public static class WebApiRequestExtensions
    {
        /// <summary>
        /// A response whose body is serialized as <paramref name="type"/>, such as an entity type the client expects.
        /// </summary>
        public static ObjectResult CreateResponse(this HttpRequest request, HttpStatusCode status, Type type, object value)
        {
            return new ObjectResult(value) { StatusCode = (int)status, DeclaredType = type };
        }

        public static HttpResponseException BadRequestException(this HttpRequest request, string message)
        {
            return ErrorException(HttpStatusCode.BadRequest, message);
        }

        public static HttpResponseException UnprocessableEntityException(this HttpRequest request, string message)
        {
            return ErrorException((HttpStatusCode)422, message);
        }

        public static HttpResponseException NotFoundException(this HttpRequest request, string message)
        {
            return ErrorException(HttpStatusCode.NotFound, message);
        }

        /// <remarks>Like Web API 2 for remote clients, the body does not contain the exception's details.</remarks>
        public static HttpResponseException InternalServerErrorException(this HttpRequest request, Exception ex)
        {
            ex?.Dump();
            return ErrorException(HttpStatusCode.InternalServerError, "An error has occurred.");
        }

        internal static HttpResponseException ErrorException(HttpStatusCode status, string message, object modelState = null)
        {
            var error = new Dictionary<string, object> { ["Message"] = message };
            if (modelState != null)
            {
                error["ModelState"] = modelState;
            }

            return new HttpResponseException(status, error);
        }
    }
}
