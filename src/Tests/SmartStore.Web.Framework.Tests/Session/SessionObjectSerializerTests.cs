using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;
using NUnit.Framework;
using SessionTestPlugin;
using SmartStore.Services.Orders;
using SmartStore.Services.Payments;
using SmartStore.Web.Framework.Session;

namespace SmartStore.Web.Framework.Tests.Session
{
    [TestFixture]
    public class SessionObjectSerializerTests
    {
        private static readonly SessionObjectSerializer _serializer = new SessionObjectSerializer(() => new[] { typeof(TestPluginSessionData).Assembly });

        private static T RoundTrip<T>(SessionObjectSerializer serializer, T value)
        {
            return (T)serializer.Deserialize(serializer.Serialize(value, typeof(T)), typeof(T));
        }

        private static CheckoutState CreateCheckoutState(out TestPluginSessionData pluginData)
        {
            pluginData = new TestPluginSessionData { Token = "EC-123", Amount = 10.10m };

            var state = new CheckoutState { PaymentSummary = "Invoice", IsPaymentSelectionSkipped = true };
            state.CustomProperties["SmartStore.PayPalExpress"] = pluginData;
            state.CustomProperties["HasOnlyOneActivePaymentMethod"] = true;
            state.PaymentData["CardholderName"] = "Jane Doe";
            state.PaymentData["CardCode"] = "0042";

            return state;
        }

        [Test]
        public void CheckoutState_keeps_plugin_types_bools_and_strings()
        {
            var result = RoundTrip(_serializer, CreateCheckoutState(out var pluginData));

            var restored = result.CustomProperties["SmartStore.PayPalExpress"] as TestPluginSessionData;
            Assert.That(restored, Is.Not.Null, "plugin type must come back as itself, not as a JObject");
            Assert.That(restored.Token, Is.EqualTo("EC-123"));
            Assert.That(restored.Amount, Is.EqualTo(10.10m));
            // The constructor assigns a new Guid; only the private setter restores the stored one.
            Assert.That(restored.OrderGuid, Is.EqualTo(pluginData.OrderGuid));

            Assert.That(result.CustomProperties["HasOnlyOneActivePaymentMethod"], Is.TypeOf<bool>().And.EqualTo(true));
            Assert.That(result.PaymentData["CardholderName"], Is.EqualTo("Jane Doe"));
            Assert.That(result.PaymentData["CardCode"], Is.TypeOf<string>().And.EqualTo("0042"));
            Assert.That(result.PaymentSummary, Is.EqualTo("Invoice"));
            Assert.That(result.IsPaymentSelectionSkipped, Is.True);
        }

        [Test]
        public void Plugin_types_are_rejected_when_their_assembly_is_not_a_plugin_assembly()
        {
            var data = _serializer.Serialize(CreateCheckoutState(out _), typeof(CheckoutState));
            var withoutPlugins = new SessionObjectSerializer(() => Array.Empty<System.Reflection.Assembly>());

            Assert.Throws<JsonSerializationException>(() => withoutPlugins.Deserialize(data, typeof(CheckoutState)));
        }

        [Test]
        public void ProcessPaymentRequest_round_trips()
        {
            var request = new ProcessPaymentRequest
            {
                StoreId = 2,
                OrderGuid = Guid.NewGuid(),
                OrderTotal = 1234.5678m,
                PaymentMethodSystemName = "Payments.Invoice",
                RecurringCyclePeriod = SmartStore.Core.Domain.Catalog.RecurringProductCyclePeriod.Months,
                ShoppingCartItemIds = new List<int> { 7, 3 }
            };
            request.CustomProperties["PayPalData"] = new CustomPaymentRequestValue
            {
                Value = new TestPluginSessionData { Token = "PAY-1" },
                AutoCreateGenericAttribute = true
            };
            request.CustomProperties["Fee"] = new CustomPaymentRequestValue { Value = 19.99m };
            request.CustomProperties["Note"] = new CustomPaymentRequestValue { Value = "Leave at door" };

            var result = RoundTrip(_serializer, request);

            Assert.That(result.StoreId, Is.EqualTo(2));
            Assert.That(result.OrderGuid, Is.EqualTo(request.OrderGuid));
            Assert.That(result.OrderTotal, Is.EqualTo(1234.5678m));
            Assert.That(result.PaymentMethodSystemName, Is.EqualTo("Payments.Invoice"));
            Assert.That(result.RecurringCyclePeriod, Is.EqualTo(SmartStore.Core.Domain.Catalog.RecurringProductCyclePeriod.Months));
            Assert.That(result.ShoppingCartItemIds, Is.EqualTo(new[] { 7, 3 }));

            var payPal = result.CustomProperties["PayPalData"];
            Assert.That(payPal.AutoCreateGenericAttribute, Is.True);
            Assert.That(((TestPluginSessionData)payPal.Value).Token, Is.EqualTo("PAY-1"));
            Assert.That(result.CustomProperties["Fee"].Value, Is.TypeOf<decimal>().And.EqualTo(19.99m));
            Assert.That(result.CustomProperties["Note"].Value, Is.EqualTo("Leave at door"));
        }

        [TestCase("System.Diagnostics.Process, System.Diagnostics.Process")]
        [TestCase("System.Collections.Generic.List`1[[System.Diagnostics.Process, System.Diagnostics.Process]], System.Private.CoreLib")]
        [TestCase("System.IO.FileInfo, System.Private.CoreLib")]
        [TestCase("Not.A.Type, Not.An.Assembly")]
        public void Types_outside_the_allow_list_throw(string typeName)
        {
            // Load the assembly first, so the test fails on the allow-list and not on a missing assembly.
            _ = typeof(System.Diagnostics.Process);

            var json = "{\"CustomProperties\":{\"x\":{\"$type\":\"" + typeName + "\"}}}";

            Assert.Throws<JsonSerializationException>(() => _serializer.Deserialize(Encoding.UTF8.GetBytes(json), typeof(CheckoutState)));
        }
    }
}
