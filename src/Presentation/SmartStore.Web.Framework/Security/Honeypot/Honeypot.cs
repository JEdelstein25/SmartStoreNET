using System;
using System.Text;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json;
using SmartStore.Utilities;

namespace SmartStore.Web.Framework.Security
{
    public class HoneypotField
    {
        public string Name { get; set; }
        public DateTime CreatedOnUtc { get; set; }
    }

    internal static class Honeypot
    {
        internal const string TokenFieldName = "__hpToken";

        // Data Protection replaces MachineKey.Protect.
        private const string ProtectorPurpose = "SmartStore.Web.Framework.Security.Honeypot";

        private static readonly string[] _fieldNames = new[] { "Phone", "Fax", "Email", "Age", "Name", "FirstName", "LastName", "Type", "Custom", "Reason", "Pet", "Question", "Region" };
        private static readonly string _fieldSuffix = CommonHelper.GenerateRandomDigitCode(5);

        public static HoneypotField CreateToken()
        {
            var r = new Random();

            // Create a rondom field name with pattern "[random1]-[random2][suffix]"
            var len = _fieldNames.Length;
            var fieldName = string.Concat(_fieldNames[r.Next(0, len)], "-", _fieldNames[r.Next(0, len)], _fieldSuffix);

            return new HoneypotField
            {
                Name = fieldName,
                CreatedOnUtc = DateTime.UtcNow
            };
        }

        private static IDataProtector GetProtector(HttpContext httpContext)
        {
            return httpContext.RequestServices.GetRequiredService<IDataProtectionProvider>().CreateProtector(ProtectorPurpose);
        }

        public static string SerializeToken(HoneypotField token, HttpContext httpContext)
        {
            Guard.NotNull(token, nameof(token));

            var json = JsonConvert.SerializeObject(token);
            var encoded = GetProtector(httpContext).Protect(Encoding.UTF8.GetBytes(json));

            var result = Convert.ToBase64String(encoded);
            return result;
        }

        public static HoneypotField DeserializeToken(string token, HttpContext httpContext)
        {
            Guard.NotEmpty(token, nameof(token));

            var encoded = Convert.FromBase64String(token);
            var decoded = GetProtector(httpContext).Unprotect(encoded);
            var json = Encoding.UTF8.GetString(decoded);

            var result = JsonConvert.DeserializeObject<HoneypotField>(json);
            return result;
        }

        public static bool IsBot(HttpContext httpContext)
        {
            var form = httpContext.Request.HasFormContentType ? httpContext.Request.Form : null;
            string tokenString = form?[TokenFieldName];
            if (tokenString.IsEmpty())
            {
                throw new InvalidOperationException("The required honeypot form field is missing. Please render the field with 'Html.HoneypotField()'.");
            }

            var token = DeserializeToken(tokenString, httpContext);
            var hasTrap = form.TryGetValue(token.Name, out var trap);
            var isBot = !hasTrap || trap.ToString().Length > 0 || (DateTime.UtcNow - token.CreatedOnUtc).TotalMilliseconds < 2000;

            return isBot;
        }
    }
}
