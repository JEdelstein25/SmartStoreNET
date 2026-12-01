using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using SmartStore.Web.Framework.WebApi.Security;

namespace SmartStore.Web.Framework.Tests.WebApi
{
    [TestFixture]
    public class WebApiTests
    {
        private HmacAuthentication _hmacAuth;

        [SetUp]
        public void SetUp()
        {
            _hmacAuth = new HmacAuthentication();
        }

        [TestCase("2013-11-09T11:37:21.1918793Z")]
        [TestCase("2013-11-09T11:37:21.191879Z")]
        [TestCase("2013-11-09T11:37:21.19187Z")]
        [TestCase("2013-11-09T11:37:21.1918Z")]
        [TestCase("2013-11-09T11:37:21.191Z")]
        [TestCase("2013-11-09T11:37:21.19Z")]
        [TestCase("2013-11-09T11:37:21.1Z")]
        [TestCase("2013-11-09T11:37:21Z")]
        public void Api_can_parse_timestamp(string timestamp)
        {
            DateTime dt;

            Assert.That(_hmacAuth.ParseTimestamp(timestamp, out dt), Is.True);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(15)]
        [TestCase(81920)] // One read buffer exactly
        [TestCase(81921)]
        [TestCase(5 * 1024 * 1024 + 7)]
        public async Task Stream_md5_hash_equals_byte_array_hash(int length)
        {
            var content = new byte[length];
            new Random(length).NextBytes(content);

            var expected = length == 0 ? "" : Convert.ToBase64String(System.Security.Cryptography.MD5.HashData(content));
            Assert.That(_hmacAuth.CreateContentMd5Hash(content), Is.EqualTo(expected));

            using var stream = new MemoryStream(content);
            Assert.That(await _hmacAuth.CreateContentMd5HashAsync(stream), Is.EqualTo(expected));
        }
    }
}
