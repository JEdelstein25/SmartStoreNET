using System.Collections.Generic;
using Microsoft.AspNetCore.Http;
using SmartStore.Services.Payments;

namespace SmartStore.Web.Framework.Controllers
{
    public abstract class PaymentControllerBase : SmartController
    {
        public abstract IList<string> ValidatePaymentForm(IFormCollection form);
        public abstract ProcessPaymentRequest GetPaymentInfo(IFormCollection form);

        public virtual string GetPaymentSummary(IFormCollection form)
        {
            return null;
        }
    }
}
