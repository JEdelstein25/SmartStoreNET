using SmartStore.Core.Data;
using SmartStore.Core.Domain.Customers;

namespace SmartStore.Services.Customers
{
    /// <summary>
    /// The part of CustomerService that CustomerService.Guests.cs needs, standing in for CustomerService.cs.
    /// </summary>
    public partial class CustomerService
    {
        private readonly IRepository<Customer> _customerRepository;

        public CustomerService(IRepository<Customer> customerRepository)
        {
            _customerRepository = customerRepository;
        }
    }
}
