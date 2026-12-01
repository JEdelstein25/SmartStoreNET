using System;
using System.Linq;
using Microsoft.AspNetCore.Mvc;
using SmartStore.Core.Plugins;
using SmartStore.Core.Security;
using SmartStore.Services.Payments;
using SmartStore.Web.Framework.WebApi;
using SmartStore.Web.Framework.WebApi.Security;
using SmartStore.WebApi.Infrastructure;

namespace SmartStore.WebApi.Controllers.Api
{
    public class PaymentsController : ControllerBase
    {
        private readonly Lazy<IProviderManager> _providerManager;

        public PaymentsController(Lazy<IProviderManager> providerManager)
        {
            _providerManager = providerManager;
        }

        [WebApiQueryable]
        [WebApiAuthenticate(Permission = Permissions.Configuration.PaymentMethod.Read)]
        public IQueryable<ProviderMetadata> GetMethods()
        {
            if (!ModelState.IsValid)
                throw this.InvalidModelStateException();

            var query = _providerManager.Value
                .GetAllProviders<IPaymentMethod>()
                .Select(x => x.Metadata)
                .AsQueryable();

            return query;
        }
    }
}
