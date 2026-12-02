using System;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace SmartStore.WebApi.Client
{
    /// <summary>
    /// Non-interactive check against a running store: reads products and creates an order with one item through the OData API.
    /// </summary>
    public static class SmokeTest
    {
        public static string Usage => "Usage: SmartStoreWebApiClient --smoke <storeUrl> <publicKey> <secretKey>";

        /// <returns>0 when the store answered every request as expected, otherwise 1.</returns>
        public static int Run(string storeUrl, string publicKey, string secretKey, TextWriter log)
        {
            var odata = storeUrl.TrimEnd('/') + "/odata/v1/";

            try
            {
                var products = (JArray)Send(odata + "Products?$top=5&$orderby=Id&$select=Id,Name,Price", "GET", null, publicKey, secretKey)["value"];
                if (products.Count == 0)
                {
                    throw new InvalidOperationException("The store returned no products.");
                }

                log.WriteLine("Read {0} product(s): {1}", products.Count, string.Join(", ", products.Select(x => $"{x["Id"]} {x["Name"]}")));

                var product = products[0];
                var price = (decimal)product["Price"];
                var storeId = (int)First(odata + "Stores?$top=1&$select=Id", publicKey, secretKey)["Id"];
                var customerId = (int)First(odata + "Customers?$top=1&$orderby=Id&$filter=Email ne null&$select=Id", publicKey, secretKey)["Id"];
                var addressId = (int)First(odata + "Addresses?$top=1&$orderby=Id&$select=Id", publicKey, secretKey)["Id"];
                var currencyCode = (string)First(odata + "Currencies?$top=1&$orderby=Id&$select=CurrencyCode", publicKey, secretKey)["CurrencyCode"];
                var languageId = (int)First(odata + "Languages?$top=1&$orderby=Id&$select=Id", publicKey, secretKey)["Id"];
                var now = DateTime.UtcNow.ToString("o");

                // The item is deep-inserted with the order: POST OrderItems is not implemented by the store (501).
                var order = Send(odata + "Orders", "POST", new JObject
                {
                    ["OrderGuid"] = Guid.NewGuid(),
                    ["StoreId"] = storeId,
                    ["CustomerId"] = customerId,
                    ["BillingAddressId"] = addressId,
                    // An order that still needs shipping must have a shipping address, or admin's order page fails to open it.
                    ["ShippingAddressId"] = addressId,
                    ["OrderStatusId"] = 10,      // Pending
                    ["ShippingStatusId"] = 20,   // NotYetShipped
                    ["PaymentStatusId"] = 10,    // Pending
                    ["PaymentMethodSystemName"] = "Payments.Invoice",
                    ["CustomerCurrencyCode"] = currencyCode,
                    ["CurrencyRate"] = 1m,
                    ["CustomerLanguageId"] = languageId,
                    ["OrderSubtotalInclTax"] = price,
                    ["OrderSubtotalExclTax"] = price,
                    ["OrderTotal"] = price,
                    ["CustomerOrderComment"] = "Created by the SmartStore Web API client smoke test.",
                    ["CreatedOnUtc"] = now,
                    ["UpdatedOnUtc"] = now,
                    ["OrderItems"] = new JArray
                    {
                        new JObject
                        {
                            ["OrderItemGuid"] = Guid.NewGuid(),
                            ["ProductId"] = (int)product["Id"],
                            ["Quantity"] = 1,
                            ["UnitPriceInclTax"] = price,
                            ["UnitPriceExclTax"] = price,
                            ["PriceInclTax"] = price,
                            ["PriceExclTax"] = price
                        }
                    }
                }, publicKey, secretKey);

                var orderId = (int)order["Id"];

                var items = (JArray)Send(odata + $"Orders({orderId})/OrderItems", "GET", null, publicKey, secretKey)["value"];
                if (items.Count != 1 || (int)items[0]["ProductId"] != (int)product["Id"])
                {
                    throw new InvalidOperationException($"Order {orderId} does not contain the created item: {items}");
                }

                log.WriteLine("Created order {0} with product {1}.", orderId, product["Id"]);
                log.WriteLine("Smoke test passed.");
                return 0;
            }
            catch (Exception ex)
            {
                log.WriteLine("Smoke test failed: " + ex.Message);
                return 1;
            }
        }

        private static JToken First(string url, string publicKey, string secretKey)
        {
            return ((JArray)Send(url, "GET", null, publicKey, secretKey)["value"]).FirstOrDefault()
                ?? throw new InvalidOperationException("No entity returned by " + url);
        }

        private static JObject Send(string url, string method, JObject body, string publicKey, string secretKey)
        {
            var context = new WebApiRequestContext
            {
                PublicKey = publicKey,
                SecretKey = secretKey,
                Url = url,
                HttpMethod = method,
                HttpAcceptType = ApiConsumer.JsonAcceptType,
                AdditionalHeaders = "{\"Prefer\":\"return=representation\"}"
            };

            var consumer = new ApiConsumer();
            var response = new WebApiConsumerResponse();
            var request = consumer.StartRequest(context, body?.ToString(), null, out _);

            if (!consumer.ProcessResponse(request, response, null))
            {
                throw new InvalidOperationException($"{method} {url} returned {response.Status}: {response.Content}");
            }

            return JObject.Parse(response.Content);
        }
    }
}
