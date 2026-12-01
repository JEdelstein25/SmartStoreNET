using NUnit.Framework;
using SmartStore.Data.Tests;

namespace SmartStore.GoogleMerchantCenter.Tests
{
    [SetUpFixture]
    public class GlobalSetup
    {
        [OneTimeSetUp]
        public void SetUp()
        {
            // Skipped tests list no reason at dotnet test's default verbosity; CI looks for this line.
            if (string.IsNullOrEmpty(TestDatabase.ProviderName))
            {
                TestContext.Error.WriteLine("Skipping the database tests: " + TestDatabase.SkipReason);
            }
        }
    }
}
