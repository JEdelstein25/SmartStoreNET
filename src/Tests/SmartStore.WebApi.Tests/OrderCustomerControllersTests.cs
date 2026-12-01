using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.Core.Domain.Catalog;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Core.Domain.Discounts;
using SmartStore.Core.Domain.Orders;
using SmartStore.Core.Domain.Payments;
using SmartStore.Core.Domain.Shipping;
using SmartStore.Core.Events;
using SmartStore.Core.Plugins;
using SmartStore.Services.Common;
using SmartStore.Services.Discounts;
using SmartStore.Services.Orders;
using SmartStore.Services.Payments;
using SmartStore.Services.Shipping;

namespace SmartStore.WebApi.Tests
{
    /// <summary>
    /// The order, customer and payment controllers (#132) on the test host, over in-memory data.
    /// </summary>
    public partial class WebApiHostingTests
    {
        private List<Order> _orders;
        private List<CustomerRole> _customerRoles;
        private Mock<IOrderService> _orderService;
        private Mock<IOrderProcessingService> _orderProcessingService;

        private void AddOrderCustomerServices(IServiceCollection services)
        {
            var shippable = new Product { Id = 60, Name = "Box", IsShipEnabled = true };
            var customer = new Customer { Id = 7, Username = "buyer", Email = "buyer@example.com" };
            var address = new Address { Id = 30, FirstName = "Ann", City = "Berlin" };
            customer.Addresses.Add(address);

            var paid = new Order { Id = 1, OrderGuid = Guid.NewGuid(), CustomerId = 7, Customer = customer, BillingAddressId = 30, BillingAddress = address, OrderTotal = 12.5m };
            var open = new Order { Id = 2, OrderGuid = Guid.NewGuid(), CustomerId = 7, Customer = customer, BillingAddressId = 30, BillingAddress = address, OrderTotal = 20m };
            var deleted = new Order { Id = 3, OrderGuid = Guid.NewGuid(), CustomerId = 7, Deleted = true };
            var item = new OrderItem { Id = 50, OrderId = 2, Order = open, ProductId = 60, Product = shippable, Quantity = 3 };
            var deletedItem = new OrderItem { Id = 51, OrderId = 3, Order = deleted, ProductId = 60, Product = shippable, Quantity = 1 };
            open.OrderItems.Add(item);
            deleted.OrderItems.Add(deletedItem);
            var note = new OrderNote { Id = 70, OrderId = 2, Order = open, Note = "Called", CreatedOnUtc = new DateTime(2026, 11, 1) };
            open.OrderNotes.Add(note);
            var shipment = new Shipment { Id = 80, OrderId = 1, Order = paid, TrackingNumber = "T-1" };
            var shipmentItem = new ShipmentItem { Id = 81, ShipmentId = 80, Shipment = shipment, OrderItemId = 50, Quantity = 1 };
            shipment.ShipmentItems.Add(shipmentItem);
            _orders = new List<Order> { paid, open, deleted };

            _customerRoles = new List<CustomerRole>
            {
                new CustomerRole { Id = 1, Name = "Administrators", SystemName = "Administrators", IsSystemRole = true, Active = true },
                new CustomerRole { Id = 2, Name = "Wholesale", Active = true }
            };

            services.AddSingleton(Repository(_orders));
            services.AddSingleton(Repository(new List<OrderItem> { item, deletedItem }));
            services.AddSingleton(Repository(new List<OrderNote> { note }));
            services.AddSingleton(Repository(new List<Shipment> { shipment }));
            services.AddSingleton(Repository(new List<ShipmentItem> { shipmentItem }));
            services.AddSingleton(Repository(new List<ReturnRequest> { new ReturnRequest { Id = 90, OrderItemId = 50, CustomerId = 7, Customer = customer, Quantity = 1 } }));
            services.AddSingleton(Repository(new List<PaymentMethod> { new PaymentMethod { Id = 1, PaymentMethodSystemName = "Payments.Manual" } }));
            services.AddSingleton(Repository(new List<ShippingMethod> { new ShippingMethod { Id = 1, Name = "Ground" } }));
            services.AddSingleton(Repository(new List<Customer> { customer, new Customer { Id = 8, Username = "gone", Deleted = true } }));
            services.AddSingleton(Repository(_customerRoles));
            services.AddSingleton(Repository(new List<CustomerRoleMapping> { new CustomerRoleMapping { Id = 1, CustomerId = 7, Customer = customer, CustomerRoleId = 2, CustomerRole = _customerRoles[1] } }));
            services.AddSingleton(Repository(new List<Address> { address }));
            services.AddSingleton(Repository(new List<RewardPointsHistory> { new RewardPointsHistory { Id = 1, CustomerId = 7, Customer = customer, Points = 10 } }));
            services.AddSingleton(Repository(new List<Discount> { new Discount { Id = 1, Name = "Ten off", DiscountAmount = 10m } }));

            _orderService = new Mock<IOrderService>();
            _orderService.Setup(x => x.InsertOrder(It.IsAny<Order>())).Callback((Order x) => x.Id = 4);
            _orderProcessingService = new Mock<IOrderProcessingService>();
            _orderProcessingService
                .Setup(x => x.AddShipment(It.IsAny<Order>(), It.IsAny<string>(), It.IsAny<string>(), null))
                .Returns((Order o, string trackingNumber, string _, Dictionary<int, int> _) => new Shipment { Id = 82, OrderId = o.Id, TrackingNumber = trackingNumber });

            var providerManager = new Mock<IProviderManager>();
            providerManager
                .Setup(x => x.GetAllProviders<IPaymentMethod>(It.IsAny<int>()))
                .Returns(new[] { new Provider<IPaymentMethod>(new Lazy<IPaymentMethod, ProviderMetadata>(() => null, new ProviderMetadata { SystemName = "Payments.Manual" })) });

            services.AddSingleton(_orderService.Object);
            services.AddSingleton(_orderProcessingService.Object);
            services.AddSingleton(providerManager.Object);
            services.AddSingleton(new Mock<IShipmentService>().Object);
            services.AddSingleton(new Mock<IPaymentService>().Object);
            services.AddSingleton(new Mock<IShippingService>().Object);
            services.AddSingleton(new Mock<IAddressService>().Object);
            services.AddSingleton(new Mock<IDiscountService>().Object);
            services.AddSingleton(new Mock<IEventPublisher>().Object);
        }

        [TestCase("Orders")]
        [TestCase("OrderItems")]
        [TestCase("OrderNotes")]
        [TestCase("Shipments")]
        [TestCase("ShipmentItems")]
        [TestCase("ReturnRequests")]
        [TestCase("PaymentMethods")]
        [TestCase("ShippingMethods")]
        [TestCase("Customers")]
        [TestCase("CustomerRoles")]
        [TestCase("CustomerRoleMappings")]
        [TestCase("Addresses")]
        [TestCase("RewardPointsHistory")]
        [TestCase("Discounts")]
        public async Task Order_and_customer_entity_sets_are_routed(string entitySet)
        {
            var (status, body) = await SendSigned(HttpMethod.Get, $"/odata/v1/{entitySet}");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);

            var id = (int)((JArray)JObject.Parse(body)["value"]).First()["Id"];

            (status, body) = await SendSigned(HttpMethod.Get, $"/odata/v1/{entitySet}({id})");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((int)JObject.Parse(body)["Id"], Is.EqualTo(id));

            (status, body) = await SendSigned(HttpMethod.Get, $"/odata/v1/{entitySet}({id})/Id");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
        }

        [Test]
        public async Task Deleted_orders_customers_and_their_items_are_left_out()
        {
            var (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Orders");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (int)x["Id"]), Is.EqualTo(new[] { 1, 2 }));

            (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/OrderItems");
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (int)x["Id"]), Is.EqualTo(new[] { 50 }));

            (status, body) = await SendSigned(HttpMethod.Get, "/odata/v1/Customers");
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (int)x["Id"]), Is.EqualTo(new[] { 7 }));

            Assert.That((await SendSigned(HttpMethod.Get, "/odata/v1/Orders(3)")).Item1, Is.EqualTo(HttpStatusCode.NotFound));
        }

        [TestCase("/odata/v1/Orders(2)/Customer", "Username", "buyer")]
        [TestCase("/odata/v1/Orders(2)/BillingAddress", "City", "Berlin")]
        [TestCase("/odata/v1/OrderItems(50)/Order", "Id", "2")]
        [TestCase("/odata/v1/ShipmentItems(81)/Shipment", "TrackingNumber", "T-1")]
        [TestCase("/odata/v1/CustomerRoleMappings(1)/CustomerRole", "Name", "Wholesale")]
        public async Task Single_navigation_properties_are_routed(string path, string property, string expected)
        {
            var (status, body) = await SendSigned(HttpMethod.Get, path);

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((string)JObject.Parse(body)[property], Is.EqualTo(expected));
        }

        [TestCase("/odata/v1/Orders(2)/OrderItems", 50)]
        [TestCase("/odata/v1/Orders(2)/OrderNotes", 70)]
        [TestCase("/odata/v1/Shipments(80)/ShipmentItems", 81)]
        [TestCase("/odata/v1/Customers(7)/Addresses", 30)]
        public async Task Collection_navigation_properties_are_routed(string path, int expectedId)
        {
            var (status, body) = await SendSigned(HttpMethod.Get, path);

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That(((JArray)JObject.Parse(body)["value"]).Select(x => (int)x["Id"]), Is.EqualTo(new[] { expectedId }));
        }

        [Test]
        public async Task Post_order_inserts_the_body()
        {
            var json = "{\"CustomerId\":7,\"BillingAddressId\":30,\"OrderTotal\":42.5,\"PaymentMethodSystemName\":\"Payments.Manual\"}";
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Orders", json: json);

            Assert.That(status, Is.EqualTo(HttpStatusCode.Created), body);
            Assert.That((int)JObject.Parse(body)["Id"], Is.EqualTo(4));
            _orderService.Verify(x => x.InsertOrder(It.Is<Order>(o =>
                o.CustomerId == 7 && o.BillingAddressId == 30 && o.OrderTotal == 42.5m && o.PaymentMethodSystemName == "Payments.Manual")), Times.Once);
        }

        [Test]
        public async Task PaymentPaid_sets_the_payment_method_and_marks_the_order_paid()
        {
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Orders(1)/PaymentPaid", json: "{\"PaymentMethodName\":\"Payments.CashOnDelivery\"}");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((int)JObject.Parse(body)["Id"], Is.EqualTo(1));
            _orderService.Verify(x => x.UpdateOrder(It.Is<Order>(o => o.Id == 1 && o.PaymentMethodSystemName == "Payments.CashOnDelivery")), Times.Once);
            _orderProcessingService.Verify(x => x.MarkOrderAsPaid(It.Is<Order>(o => o.Id == 1)), Times.Once);
        }

        [Test]
        public async Task PaymentRefund_reads_the_online_parameter()
        {
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Orders(1)/PaymentRefund", json: "{\"Online\":false}");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            _orderProcessingService.Verify(x => x.RefundOffline(It.Is<Order>(o => o.Id == 1)), Times.Once);
            _orderProcessingService.Verify(x => x.Refund(It.IsAny<Order>()), Times.Never);
        }

        [Test]
        public async Task AddShipment_reads_its_parameters_and_ships()
        {
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Orders(2)/AddShipment", json: "{\"TrackingNumber\":\"TN-9\",\"SetAsShipped\":true}");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            _orderProcessingService.Verify(x => x.AddShipment(It.Is<Order>(o => o.Id == 2), "TN-9", null, null), Times.Once);
            _orderProcessingService.Verify(x => x.Ship(It.Is<Shipment>(s => s.Id == 82), true), Times.Once);
        }

        [TestCase("PaymentPending")]
        [TestCase("Cancel")]
        [TestCase("CompleteOrder")]
        public async Task Order_actions_without_parameters_are_routed(string action)
        {
            var (status, body) = await SendSigned(HttpMethod.Post, $"/odata/v1/Orders(2)/{action}");

            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((int)JObject.Parse(body)["Id"], Is.EqualTo(2));

            if (action == "Cancel")
                _orderProcessingService.Verify(x => x.CancelOrder(It.Is<Order>(o => o.Id == 2), true), Times.AtLeastOnce);
            else if (action == "CompleteOrder")
                _orderProcessingService.Verify(x => x.CompleteOrder(It.Is<Order>(o => o.Id == 2)), Times.AtLeastOnce);
        }

        [Test]
        public async Task Infos_of_order_and_order_item()
        {
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Orders(2)/Infos");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            // Items to dispatch are items in shipments not shipped yet; order 2 has no shipment, but all 3 items can go in one.
            Assert.That((bool)JObject.Parse(body)["HasItemsToDispatch"], Is.False);
            Assert.That((bool)JObject.Parse(body)["CanAddItemsToShipment"], Is.True);

            (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/OrderItems(50)/Infos");
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK), body);
            Assert.That((int)JObject.Parse(body)["ItemsCanBeAddedToShipmentCount"], Is.EqualTo(3));
        }

        [Test]
        public async Task Pdf_action_is_routed_and_unknown_orders_are_not_found()
        {
            // Rendering needs the storefront's views and the PDF converter; the running store covers it.
            var (status, body) = await SendSigned(HttpMethod.Post, "/odata/v1/Orders(99)/Pdf");

            Assert.That(status, Is.EqualTo(HttpStatusCode.NotFound), body);
            Assert.That(body, Does.Contain("99"));
        }

        [Test]
        public async Task System_roles_cannot_be_changed()
        {
            var json = "{\"Id\":1,\"Name\":\"Admins\",\"SystemName\":\"Administrators\",\"IsSystemRole\":true,\"Active\":true}";

            Assert.That((await SendSigned(HttpMethod.Put, "/odata/v1/CustomerRoles(1)", json: json)).Item1, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await SendSigned(new HttpMethod("PATCH"), "/odata/v1/CustomerRoles(1)", json: "{\"Name\":\"x\"}")).Item1, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That((await SendSigned(HttpMethod.Delete, "/odata/v1/CustomerRoles(1)")).Item1, Is.EqualTo(HttpStatusCode.Forbidden));
        }

        [TestCase("PUT", "/odata/v1/OrderItems(50)", HttpStatusCode.NotImplemented)]
        [TestCase("PATCH", "/odata/v1/OrderNotes(70)", HttpStatusCode.NotImplemented)]
        [TestCase("POST", "/odata/v1/ReturnRequests", HttpStatusCode.NotImplemented)]
        [TestCase("DELETE", "/odata/v1/PaymentMethods(1)", HttpStatusCode.Forbidden)]
        [TestCase("DELETE", "/odata/v1/RewardPointsHistory(1)", HttpStatusCode.Forbidden)]
        public async Task Unsupported_writes_keep_their_status(string method, string path, HttpStatusCode expected)
        {
            var json = method == "DELETE" ? null : "{\"Id\":1}";
            var (status, body) = await SendSigned(new HttpMethod(method), path, json: json);

            Assert.That(status, Is.EqualTo(expected), body);
        }
    }
}
