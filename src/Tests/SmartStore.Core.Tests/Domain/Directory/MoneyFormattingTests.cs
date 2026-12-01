using NUnit.Framework;
using SmartStore.Core.Domain.Directory;

namespace SmartStore.Core.Tests.Domain.Directory
{
    [TestFixture]
    public class MoneyFormattingTests
    {
        [TestCase("N", "en-US", "1,234.57")]
        [TestCase("N", "de-DE", "1.234,57")]
        [TestCase("n", "en-US", "1,234.57")]
        [TestCase("n", "de-DE", "1.234,57")]
        [TestCase(" N ", "en-US", "1,234.57")]
        [TestCase("N3", "en-US", "1,234.570")]
        [TestCase("N3", "de-DE", "1.234,570")]
        public void Money_custom_formatting_maps_only_bare_N_to_two_decimals(string customFormatting, string locale, string expected)
        {
            var currency = new Currency
            {
                CurrencyCode = locale == "de-DE" ? "EUR" : "USD",
                DisplayLocale = locale,
                CustomFormatting = customFormatting
            };

            var money = new Money(1234.57m, currency);

            Assert.That(money.ToString(), Is.EqualTo(expected));
        }
    }
}
