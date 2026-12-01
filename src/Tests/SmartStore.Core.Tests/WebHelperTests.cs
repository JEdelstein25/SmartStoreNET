using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using NUnit.Framework;
using SmartStore.Tests;

namespace SmartStore.Core.Tests
{
    [TestFixture]
    public class WebHelperTests
    {
        private HttpContext _httpContext;
        private IWebHelper _webHelper;

        private static HttpContext CreateHttpContext(
            string host = null,
            string pathBase = null,
            string queryString = null,
            IDictionary<string, string> serverVariables = null)
        {
            var httpContext = new DefaultHttpContext();
            var request = httpContext.Request;
            request.Method = "GET";
            request.Scheme = "http";

            if (host != null)
                request.Host = new HostString(host);
            if (pathBase != null)
                request.PathBase = new PathString(pathBase);
            if (queryString != null)
                request.QueryString = new QueryString(queryString);
            if (serverVariables != null)
                httpContext.Features.Set<IServerVariablesFeature>(new ServerVariablesFeature(serverVariables));

            return httpContext;
        }

        private static IWebHelper CreateWebHelper(HttpContext httpContext)
        {
            return new WebHelper(new HttpContextAccessor { HttpContext = httpContext }, null);
        }

        private class ServerVariablesFeature : IServerVariablesFeature
        {
            private readonly IDictionary<string, string> _variables;

            public ServerVariablesFeature(IDictionary<string, string> variables)
            {
                _variables = new Dictionary<string, string>(variables, StringComparer.OrdinalIgnoreCase);
            }

            public string this[string variableName]
            {
                get => _variables.TryGetValue(variableName, out var value) ? value : null;
                set => _variables[variableName] = value;
            }
        }

        [Test]
        public void Can_get_serverVariables()
        {
            var serverVariables = new Dictionary<string, string>
            {
                { "Key1", "Value1" },
                { "Key2", "Value2" }
            };
            _httpContext = CreateHttpContext(serverVariables: serverVariables);
            _webHelper = CreateWebHelper(_httpContext);
            _webHelper.ServerVariables("Key1").ShouldEqual("Value1");
            _webHelper.ServerVariables("Key2").ShouldEqual("Value2");
            _webHelper.ServerVariables("Key3").ShouldEqual("");
        }

        [Test]
        public void Can_get_stable_clientIdent()
        {
            _httpContext = CreateHttpContext(serverVariables: new Dictionary<string, string> { { "REMOTE_ADDR", "203.0.113.7" } });
            _httpContext.Request.Headers.UserAgent = "Mozilla/5.0 (X11; Linux x86_64) SmartStoreTest/1.0";
            _webHelper = CreateWebHelper(_httpContext);

            // Guests are looked up by this value after restarts and on other instances, so it is a literal
            // (32-bit FNV-1a over UTF-8, fed through HashCodeCombiner) and must not depend on the process.
            _webHelper.GetClientIdent().ShouldEqual("1659441131");
        }

        [Test]
        public void ClientIdent_is_null_without_userAgent_or_ipAddress()
        {
            _httpContext = CreateHttpContext(serverVariables: new Dictionary<string, string> { { "REMOTE_ADDR", "203.0.113.7" } });
            CreateWebHelper(_httpContext).GetClientIdent().ShouldBeNull();

            _httpContext = CreateHttpContext();
            _httpContext.Request.Headers.UserAgent = "Mozilla/5.0 (X11; Linux x86_64) SmartStoreTest/1.0";
            CreateWebHelper(_httpContext).GetClientIdent().ShouldBeNull();
        }

        //[Test]
        //public void Can_get_storeHost_without_ssl()
        //{
        //    var serverVariables = new NameValueCollection();
        //    serverVariables.Add("HTTP_HOST", "www.example.com");
        //    _httpContext = new FakeHttpContext("~/", "GET", null, null, null, null, null, serverVariables);
        //    _webHelper = new WebHelper(_httpContext);
        //    _webHelper.GetStoreHost(false).ShouldEqual("http://www.example.com/");
        //}

        //[Test]
        //public void Can_get_storeHost_with_ssl()
        //{
        //    var serverVariables = new NameValueCollection();
        //    serverVariables.Add("HTTP_HOST", "www.example.com");
        //    _httpContext = new FakeHttpContext("~/", "GET", null, null, null, null, null, serverVariables);
        //    _webHelper = new WebHelper(_httpContext);
        //    _webHelper.GetStoreHost(true).ShouldEqual("https://www.example.com/");
        //}

        [Test]
        public void Can_get_storeLocation_without_ssl()
        {
            _httpContext = CreateHttpContext(host: "www.example.com");
            _webHelper = CreateWebHelper(_httpContext);
            _webHelper.GetStoreLocation(false).ShouldEqual("http://www.example.com/");
        }

        //[Test]
        //public void Can_get_storeLocation_with_ssl()
        //{
        //	var serverVariables = new NameValueCollection();
        //	serverVariables.Add("HTTP_HOST", "www.example.com");
        //	_httpContext = new FakeHttpContext("~/", "GET", null, null, null, null, null, serverVariables);
        //	_webHelper = new WebHelper(_httpContext);
        //	_webHelper.GetStoreLocation(true).ShouldEqual("https://www.example.com/");
        //}

        [Test]
        public void Can_get_storeLocation_in_virtual_directory()
        {
            _httpContext = CreateHttpContext(host: "www.example.com", pathBase: "/SmartStoreNETpath");
            _webHelper = CreateWebHelper(_httpContext);
            _webHelper.GetStoreLocation(false).ShouldEqual("http://www.example.com/SmartStoreNETpath/");
        }

        //[Test]
        //public void Get_storeLocation_should_return_lowerCased_result()
        //{
        //	var serverVariables = new NameValueCollection();
        //	serverVariables.Add("HTTP_HOST", "www.Example.com");
        //	_httpContext = new FakeHttpContext("~/", "GET", null, null, null, null, null, serverVariables);
        //	_webHelper = new WebHelper(_httpContext);
        //	_webHelper.GetStoreLocation(false).ShouldEqual("http://www.Example.com/");
        //}

        [Test]
        public void Can_get_queryString()
        {
            _httpContext = CreateHttpContext(queryString: "?Key1=Value1&Key2=Value2");
            _webHelper = CreateWebHelper(_httpContext);
            _webHelper.QueryString<string>("Key1").ShouldEqual("Value1");
            _webHelper.QueryString<string>("Key2").ShouldEqual("Value2");
            _webHelper.QueryString<string>("Key3").ShouldEqual(null);
        }

        [Test]
        public void Can_remove_queryString()
        {
            _httpContext = CreateHttpContext();
            _webHelper = CreateWebHelper(_httpContext);
            //first param (?)
            _webHelper.RemoveQueryString("http://www.example.com/?param1=value1&param2=value2", "param1")
                .ShouldEqual("http://www.example.com/?param2=value2");
            //second param (&)
            _webHelper.RemoveQueryString("http://www.example.com/?param1=value1&param2=value2", "param2")
                .ShouldEqual("http://www.example.com/?param1=value1");
            //non-existing param
            _webHelper.RemoveQueryString("http://www.example.com/?param1=value1&param2=value2", "param3")
                .ShouldEqual("http://www.example.com/?param1=value1&param2=value2");
        }

        //[Test]
        //public void Can_remove_queryString_should_return_lowerCased_result()
        //{
        //	_httpContext = new FakeHttpContext("~/", "GET", null, null, null, null, null, null);
        //	_webHelper = new WebHelper(_httpContext);
        //	_webHelper.RemoveQueryString("htTp://www.eXAmple.com/?param1=value1&parAm2=value2", "paRAm1")
        //					.ShouldEqual("http://www.example.com/?param2=value2");
        //}

        [Test]
        public void Can_remove_queryString_should_ignore_input_parameter_case()
        {
            _httpContext = CreateHttpContext();
            _webHelper = CreateWebHelper(_httpContext);
            _webHelper.RemoveQueryString("http://www.example.com/?param1=value1&parAm2=value2", "paRAm1")
                            .ShouldEqual("http://www.example.com/?parAm2=value2");
        }

        [Test]
        public void Can_modify_queryString()
        {
            _httpContext = CreateHttpContext();
            _webHelper = CreateWebHelper(_httpContext);
            //first param (?)
            _webHelper.ModifyQueryString("http://www.example.com/?param1=value1&param2=value2", "param1=value3", null)
                            .ShouldEqual("http://www.example.com/?param1=value3&param2=value2");
            //second param (&)
            _webHelper.ModifyQueryString("http://www.example.com/?param1=value1&param2=value2", "param2=value3", null)
                            .ShouldEqual("http://www.example.com/?param1=value1&param2=value3");
            //non-existing param
            _webHelper.ModifyQueryString("http://www.example.com/?param1=value1&param2=value2", "param3=value3", null)
                            .ShouldEqual("http://www.example.com/?param1=value1&param2=value2&param3=value3");
        }

        [Test]
        public void Can_modify_queryString_with_anchor()
        {
            _httpContext = CreateHttpContext();
            _webHelper = CreateWebHelper(_httpContext);
            _webHelper.ModifyQueryString("http://www.example.com/?param1=value1&param2=value2", "param1=value3", "Test")
                .ShouldEqual("http://www.example.com/?param1=value3&param2=value2#Test");
        }

        [Test]
        public void Can_modify_queryString_new_anchor_should_remove_previous_one()
        {
            _httpContext = CreateHttpContext();
            _webHelper = CreateWebHelper(_httpContext);
            _webHelper.ModifyQueryString("http://www.example.com/?param1=value1&param2=value2#test1", "param1=value3", "Test2")
                            .ShouldEqual("http://www.example.com/?param1=value3&param2=value2#Test2");
        }
    }
}
