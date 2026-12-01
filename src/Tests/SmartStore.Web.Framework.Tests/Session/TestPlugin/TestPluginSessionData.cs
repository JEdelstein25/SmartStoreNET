using System;

namespace SessionTestPlugin
{
    /// <summary>
    /// Shaped like PayPalSessionData: a private setter that the constructor fills.
    /// </summary>
    public class TestPluginSessionData
    {
        public TestPluginSessionData()
        {
            OrderGuid = Guid.NewGuid();
        }

        public string Token { get; set; }
        public decimal Amount { get; set; }
        public Guid OrderGuid { get; private set; }
    }
}
