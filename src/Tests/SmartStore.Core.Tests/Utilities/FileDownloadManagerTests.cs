using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Domain.Stores;
using SmartStore.Utilities;

namespace SmartStore.Core.Tests.Utilities
{
    [TestFixture]
    public class FileDownloadManagerTests
    {
        [Test]
        public async Task Downloads_a_relative_path_from_the_store_url_without_a_request()
        {
            // Order emails are queued from background tasks and payment callbacks, where there is no HttpContext.
            var port = FreePort();
            using var listener = new HttpListener();
            listener.Prefixes.Add($"http://localhost:{port}/");
            listener.Start();

            var store = new Store { Url = $"http://localhost:{port}/shop/" };
            var storeContext = new Mock<IStoreContext>();
            storeContext.SetupGet(x => x.CurrentStore).Returns(store);
            var manager = new FileDownloadManager(new HttpContextAccessor(), new Lazy<IStoreContext>(() => storeContext.Object));

            var download = Task.Run(() => manager.DownloadFile("/Order/Print/7?pdf=true", true, 5000));

            var context = await listener.GetContextAsync();
            var requested = context.Request.Url.PathAndQuery;
            context.Response.ContentType = "application/pdf";
            context.Response.OutputStream.Write(new byte[] { 1, 2, 3 });
            context.Response.Close();

            var response = await download;

            Assert.That(requested, Is.EqualTo("/shop/Order/Print/7?pdf=true"));
            Assert.That(response.Data, Is.EqualTo(new byte[] { 1, 2, 3 }));
            Assert.That(response.ContentType, Is.EqualTo("application/pdf"));
            Assert.That(response.FileName, Is.EqualTo("7"));
        }

        private static int FreePort()
        {
            var socket = new TcpListener(IPAddress.Loopback, 0);
            socket.Start();
            var port = ((IPEndPoint)socket.LocalEndpoint).Port;
            socket.Stop();
            return port;
        }
    }
}
