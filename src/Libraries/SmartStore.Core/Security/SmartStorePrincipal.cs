using System.Security.Claims;
using System.Security.Principal;
using SmartStore.Core.Domain.Customers;

namespace SmartStore.Core
{
    public class SmartStoreIdentity : ClaimsIdentity
    {
        public SmartStoreIdentity(int customerId, string name, string type)
            : base(new GenericIdentity(name, type))
        {
            CustomerId = customerId;
        }

        public int CustomerId { get; private set; }

        public override bool IsAuthenticated => CustomerId != 0;
    }


    /// <summary>
    /// A principal for the given customer, usable as <c>HttpContext.User</c>.
    /// </summary>
    /// <remarks>
    /// The former implementation asked the ASP.NET role provider (<c>Roles.IsUserInRole</c>), which SmartStore never enabled.
    /// <see cref="ClaimsPrincipal.IsInRole(string)"/> checks the identity's role claims instead, and this principal has none.
    /// </remarks>
    public class SmartStorePrincipal : ClaimsPrincipal
    {
        public SmartStorePrincipal(Customer customer, string type)
            : base(new SmartStoreIdentity(customer.Id, customer.Username.NullEmpty() ?? customer.Email, type))
        {
        }
    }
}
