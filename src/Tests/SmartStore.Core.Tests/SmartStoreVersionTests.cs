using System;
using NUnit.Framework;

namespace SmartStore.Core.Tests
{
    [TestFixture]
    public class SmartStoreVersionTests
    {
        [Test]
        public void Version_is_read_from_the_built_assembly()
        {
            // SDK builds stamp an informational version such as "4.2.0+<sha>",
            // which the static constructor must parse without throwing.
            Assert.That(SmartStoreVersion.Version, Is.EqualTo(new Version(4, 2, 0)));
        }
    }
}
