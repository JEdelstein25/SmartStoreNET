using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using SmartStore.WebApi.Services.Swagger;

namespace SmartStore.WebApi.Tests
{
    /// <summary>
    /// The Swagger documentation (#135), wired by the plugin's DependencyRegistrar and startup filter as in the store.
    /// </summary>
    public partial class WebApiHostingTests
    {
        [Test]
        public void Swagger_scripts_are_embedded_under_the_expected_manifest_names()
        {
            // Manifest names come from the root namespace and the folder names, and are case-sensitive.
            var names = typeof(WebApiSwagger).Assembly.GetManifestResourceNames().Where(x => x.EndsWith(".js")).ToList();

            Assert.That(names, Is.EquivalentTo(new[]
            {
                "SmartStore.WebApi.Scripts.CryptoJs.components.core-min.js",
                "SmartStore.WebApi.Scripts.CryptoJs.components.enc-base64-min.js",
                "SmartStore.WebApi.Scripts.CryptoJs.components.enc-utf16-min.js",
                "SmartStore.WebApi.Scripts.CryptoJs.rollups.hmac-md5.js",
                "SmartStore.WebApi.Scripts.CryptoJs.rollups.hmac-sha256.js",
                "SmartStore.WebApi.Scripts.smwapi-consumer.js",
                "SmartStore.WebApi.Scripts.swagger-auth.js"
            }));
        }

        [Test]
        public async Task Swagger_ui_injects_the_hmac_scripts_and_serves_them()
        {
            var html = await _client.GetStringAsync("/swagger/index.html");
            var config = await _client.GetStringAsync("/swagger/index.js");

            foreach (var script in WebApiSwagger.Scripts)
            {
                var path = WebApiSwagger.ScriptsPath + "/" + script;
                Assert.That(html, Does.Contain(path));

                var response = await _client.GetAsync(path);
                Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), path);
                Assert.That((await response.Content.ReadAsStringAsync()).Length, Is.GreaterThan(100), path);
            }

            // index.js rebuilds the interceptor from the text between its outer braces; without them the UI would send unsigned requests.
            var interceptor = (string)Newtonsoft.Json.Linq.JObject.Parse(Regex.Match(config, @"var interceptors = (\{.*?\});").Groups[1].Value)["RequestInterceptorFunction"];
            var body = interceptor.Substring(interceptor.IndexOf('{') + 1, interceptor.LastIndexOf('}') - interceptor.IndexOf('{') - 1);
            Assert.That(body.Trim(), Does.StartWith("return ").And.Contain("smNetSwaggerAuth.sign(request)"));
        }

        [TestCase("/swagger/ui/index")]
        [TestCase("/Swagger/UI/Index")]
        public async Task Former_swagger_ui_url_redirects_to_the_new_ui(string url)
        {
            var response = await _client.GetAsync(url);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.MovedPermanently));
            Assert.That(response.Headers.Location.OriginalString, Is.EqualTo("/swagger/index.html"));
        }

        [Test]
        public async Task Swagger_document_lists_the_web_api_with_odata_query_options()
        {
            var response = await _client.GetAsync("/swagger/v1/swagger.json");
            var body = await response.Content.ReadAsStringAsync();
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);

            var doc = JObject.Parse(body);
            var paths = ((JObject)doc["paths"]).Properties().Select(x => x.Name).ToList();

            Assert.That((string)doc["info"]["title"], Is.EqualTo("Smartstore Web-API"));
            Assert.That(paths, Does.Contain("/odata/v1/Products").And.Contain("/odata/v1/Categories").And.Contain("/api/{version}/Payments/{id}"));

            // One template per action: the key in parentheses, operations without the namespace.
            Assert.That(paths, Does.Contain("/odata/v1/Products({key})").And.Contain("/odata/v1/Products/Search"));
            Assert.That(paths, Does.Not.Contain("/odata/v1/Products/{key}").And.Not.Contain("/odata/v1/Products/Default.Search"));

            // Not OData's own $metadata, nor the storefront.
            Assert.That(paths.Where(x => x.Contains("$metadata") || !(x.StartsWith("/odata/") || x.StartsWith("/api/"))), Is.Empty);

            var getProducts = doc["paths"]["/odata/v1/Products"]["get"];
            var parameters = getProducts["parameters"].Select(x => (string)x["name"]).ToList();
            Assert.That(parameters, Is.SupersetOf(new[] { "$filter", "$select", "$expand", "$orderby", "$top", "$skip", "$count" }));

            // POST takes no query options.
            var postProducts = doc["paths"]["/odata/v1/Products"]["post"];
            Assert.That(postProducts?["parameters"]?.Select(x => (string)x["name"]) ?? Enumerable.Empty<string>(), Does.Not.Contain("$filter"));

            // The api/v1 version defaults to v1.
            var version = doc["paths"]["/api/{version}/Payments/{id}"]["get"]["parameters"].Single(x => (string)x["name"] == "version");
            Assert.That((string)version["schema"]["default"], Is.EqualTo("v1"));

            Assert.That(((JObject)doc["components"]["securitySchemes"]).Properties().Select(x => x.Name), Is.EquivalentTo(new[] { "PublicKey", "SecretKey" }));
        }
    }
}
