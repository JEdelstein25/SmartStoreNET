using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using NUnit.Framework;
using SmartStore.Admin.Controllers;
using SmartStore.Admin.Infrastructure;
using SmartStore.Core;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Security;
using SmartStore.Core.Domain.Seo;
using SmartStore.Core.Domain.Stores;
using SmartStore.Core.Security;

namespace SmartStore.Admin.Tests.Controllers
{
    [TestFixture]
    public class CustomerControllerTests
    {
        [Test]
        public async Task List_redirects_to_AccessDenied_when_the_user_lacks_the_customer_read_permission()
        {
            var customer = new Customer { Id = 1 };
            var workContext = new Mock<IWorkContext>();
            workContext.SetupGet(x => x.CurrentCustomer).Returns(customer);

            // Backend access and every other permission are granted; only Customer.Read is denied.
            var permissions = new Mock<IPermissionService>();
            permissions.Setup(x => x.Authorize(It.IsAny<string>())).Returns(true);
            permissions.Setup(x => x.Authorize(It.IsAny<string>(), It.IsAny<Customer>())).Returns(true);
            permissions.Setup(x => x.Authorize(Permissions.Customer.Read, It.IsAny<Customer>())).Returns(false);

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseTestServer();
            builder.Services.AddSingleton(workContext.Object);
            builder.Services.AddSingleton(permissions.Object);
            builder.Services.AddSingleton(new SecuritySettings());
            // RewriteUrlAttribute runs before the permission filter once a database is configured (as on a dev machine).
            builder.Services.AddSingleton(Mock.Of<IStoreContext>(x => x.CurrentStore == new Store { Url = "http://localhost/" }));
            builder.Services.AddSingleton(Mock.Of<IWebHelper>());
            builder.Services.AddSingleton(new SeoSettings());
            builder.Services
                .AddControllersWithViews(o => o.Conventions.Add(new AdminAreaConvention()))
                .AddApplicationPart(typeof(CustomerController).Assembly);

            await using var app = builder.Build();
            app.UseRouting();
            new RouteProvider().RegisterRoutes(app);
            await app.StartAsync();

            using var client = app.GetTestClient();
            var response = await client.GetAsync("/admin/customer/list");

            // The permission filter runs before CustomerController is created, so its services are not needed.
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location.OriginalString, Does.StartWith("/Admin/Security/AccessDenied").IgnoreCase);
            Assert.That(WebUtility.UrlDecode(response.Headers.Location.OriginalString), Does.EndWith("?pageUrl=/admin/customer/list"));
            permissions.Verify(x => x.Authorize(Permissions.Customer.Read, customer), Times.Once);
        }

        [TestCase("en-US", "1,234.57")]
        [TestCase("de-DE", "1.234,57")]
        public void Report_totals_format_with_two_decimals(string culture, string expected)
        {
            // Plain "N" gives three decimals on .NET with ICU ("1,234.570"), risk #190.
            Assert.That(1234.57m.ToString(CustomerController.ReportNumberFormat, new CultureInfo(culture)), Is.EqualTo(expected));
        }
    }
}
