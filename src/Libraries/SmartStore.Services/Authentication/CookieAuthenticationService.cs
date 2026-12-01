using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using SmartStore.Core;
using SmartStore.Core.Domain.Customers;
using SmartStore.Services.Customers;

namespace SmartStore.Services.Authentication
{
    /// <summary>
    /// Signs customers in and out with ASP.NET Core cookie authentication (formerly Forms authentication).
    /// </summary>
    /// <remarks>
    /// The host registers the scheme, agreed with section #16:
    /// <c>AddAuthentication(AuthenticationScheme).AddCookie(AuthenticationScheme, ...)</c> with the cookie name "SMARTSTORE.AUTH",
    /// path "/", a sliding expiration of 43200 minutes and the login path "/login". The host also sets SameSite and Secure per request.
    /// </remarks>
    public partial class CookieAuthenticationService : IAuthenticationService
    {
        /// <summary>
        /// The name of the cookie authentication scheme that signs in customers.
        /// </summary>
        public const string AuthenticationScheme = "SmartStore.Auth";

        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ICustomerService _customerService;
        private readonly CustomerSettings _customerSettings;

        private Customer _cachedCustomer;

        public CookieAuthenticationService(
            IHttpContextAccessor httpContextAccessor,
            ICustomerService customerService,
            CustomerSettings customerSettings)
        {
            _httpContextAccessor = httpContextAccessor;
            _customerService = customerService;
            _customerSettings = customerSettings;
        }

        public virtual void SignIn(Customer customer, bool createPersistentCookie)
        {
            Guard.NotNull(customer, nameof(customer));

            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null)
            {
                throw Error.InvalidOperation("Signing in requires an HTTP request.");
            }

            // The name the customer is resolved by later. The Forms ticket kept it in UserData.
            var name = _customerSettings.CustomerLoginType != CustomerLoginType.Email ? customer.Username : customer.Email;

            var identity = new ClaimsIdentity(new[] { new Claim(ClaimTypes.Name, name.EmptyNull()) }, AuthenticationScheme);
            var properties = new AuthenticationProperties { IsPersistent = createPersistentCookie };

            // Cookie authentication only writes a response header, so this completes synchronously.
            httpContext.SignInAsync(AuthenticationScheme, new ClaimsPrincipal(identity), properties).GetAwaiter().GetResult();

            _cachedCustomer = customer;
        }

        public virtual void SignOut()
        {
            _cachedCustomer = null;

            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext != null)
            {
                httpContext.SignOutAsync(AuthenticationScheme).GetAwaiter().GetResult();
            }
        }

        public virtual Customer GetAuthenticatedCustomer()
        {
            if (_cachedCustomer != null)
                return _cachedCustomer;

            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null)
                return null;

            Customer customer = null;

            if (httpContext.User?.Identity is SmartStoreIdentity ident && ident.IsAuthenticated)
            {
                // Set by Web API authentication.
                customer = _customerService.GetCustomerById(ident.CustomerId);
            }
            else
            {
                // The handler caches the result per request.
                var result = httpContext.AuthenticateAsync(AuthenticationScheme).GetAwaiter().GetResult();
                if (result.Succeeded)
                {
                    customer = GetAuthenticatedCustomerByName(result.Principal.FindFirst(ClaimTypes.Name)?.Value);
                }
            }

            if (customer != null && customer.Active && !customer.Deleted && customer.IsRegistered())
            {
                _cachedCustomer = customer;
            }

            return _cachedCustomer;
        }

        protected virtual Customer GetAuthenticatedCustomerByName(string usernameOrEmail)
        {
            if (!usernameOrEmail.HasValue())
                return null;

            List<Func<string, Customer>> customerResolvers = new List<Func<string, Customer>>(2);

            if (_customerSettings.CustomerLoginType == CustomerLoginType.Email)
            {
                customerResolvers.Add(_customerService.GetCustomerByEmail);
            }
            else if (_customerSettings.CustomerLoginType == CustomerLoginType.Username)
            {
                customerResolvers.Add(_customerService.GetCustomerByUsername);
            }
            else
            {
                customerResolvers.Add(_customerService.GetCustomerByUsername);
                var mayBeEmail = usernameOrEmail.IndexOf('@') > -1;
                if (mayBeEmail)
                {
                    customerResolvers.Insert(0, _customerService.GetCustomerByEmail);
                }
                else
                {
                    customerResolvers.Add(_customerService.GetCustomerByEmail);
                }
            }

            return customerResolvers
                .Select(x => x.Invoke(usernameOrEmail))
                .Where(x => x != null)
                .FirstOrDefault();
        }
    }
}
