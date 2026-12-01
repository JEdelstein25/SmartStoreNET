using System.Net;
using Microsoft.AspNetCore.Http;

namespace SmartStore.Services.Common
{
    internal static class HttpRequestExtensions
    {
        /// <summary>
        /// Same check as the classic ASP.NET <c>HttpRequest.IsLocal</c>: the client is on loopback or on the server's own address.
        /// </summary>
        public static bool IsLocal(this HttpRequest request)
        {
            var connection = request.HttpContext.Connection;
            var remote = connection.RemoteIpAddress;

            if (remote == null)
            {
                return false;
            }

            return IPAddress.IsLoopback(remote) || remote.Equals(connection.LocalIpAddress);
        }
    }
}
