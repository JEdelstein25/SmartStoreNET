using System;
using NUnit.Framework;
using NUnit.Framework.Legacy;
using SmartStore.Utilities;

namespace SmartStore.Core.Tests
{
    [TestFixture]
    public class WildcardTests
    {
        [Test]
        public void Can_match_number_range()
        {
            var w1 = new Wildcard("999-2450", true);
            Console.WriteLine(w1.Pattern);
            ClassicAssert.IsTrue(w1.IsMatch("999"));
            ClassicAssert.IsTrue(w1.IsMatch("1500"));
            ClassicAssert.IsTrue(w1.IsMatch("2450"));
            ClassicAssert.IsFalse(w1.IsMatch("500"));
            ClassicAssert.IsFalse(w1.IsMatch("2800"));

            w1 = new Wildcard("50000-59999", true);
            Console.WriteLine(w1.Pattern);
            ClassicAssert.IsTrue(w1.IsMatch("59192"));
            ClassicAssert.IsTrue(w1.IsMatch("55000"));
            ClassicAssert.IsFalse(w1.IsMatch("500"));
            ClassicAssert.IsFalse(w1.IsMatch("80000"));

            w1 = new Wildcard("3266-3267", true);
            Console.WriteLine(w1.Pattern);
            ClassicAssert.IsTrue(w1.IsMatch("3266"));
            ClassicAssert.IsTrue(w1.IsMatch("3267"));
            ClassicAssert.IsFalse(w1.IsMatch("500"));
            ClassicAssert.IsFalse(w1.IsMatch("4000"));

            w1 = new Wildcard("0001000-0005000", true);
            Console.WriteLine(w1.Pattern);
            ClassicAssert.IsTrue(w1.IsMatch("0001000"));
            ClassicAssert.IsTrue(w1.IsMatch("0002008"));
            ClassicAssert.IsFalse(w1.IsMatch("1000"));
            ClassicAssert.IsFalse(w1.IsMatch("5000"));
        }

        [Test]
        public void Can_match_wildcard()
        {
            var w1 = new Wildcard("H*o ?orld", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            Console.WriteLine(w1.Pattern);
            ClassicAssert.IsTrue(w1.IsMatch("Hello World"));
            ClassicAssert.IsTrue(w1.IsMatch("hello WORLD"));
            ClassicAssert.IsFalse(w1.IsMatch("world"));
            ClassicAssert.IsFalse(w1.IsMatch("Hell word"));
        }

        [Test]
        public void Can_match_glob()
        {
            var w1 = new Wildcard("h[ae]llo", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            Console.WriteLine(w1.Pattern);
            ClassicAssert.IsTrue(w1.IsMatch("hello"));
            ClassicAssert.IsTrue(w1.IsMatch("hallo"));
            ClassicAssert.IsTrue(!w1.IsMatch("hillo"));

            w1 = new Wildcard("h[^e]llo", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            Console.WriteLine(w1.Pattern);
            ClassicAssert.IsTrue(w1.IsMatch("hallo"));
            ClassicAssert.IsTrue(w1.IsMatch("hbllo"));
            ClassicAssert.IsTrue(!w1.IsMatch("hello"));

            w1 = new Wildcard("h[a-d]llo", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            Console.WriteLine(w1.Pattern);
            ClassicAssert.IsTrue(w1.IsMatch("hallo"));
            ClassicAssert.IsTrue(w1.IsMatch("hcllo"));
            ClassicAssert.IsTrue(w1.IsMatch("hdllo"));
            ClassicAssert.IsTrue(!w1.IsMatch("hgllo"));

            w1 = new Wildcard("entry-[^0]*", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            Console.WriteLine(w1.Pattern);
            ClassicAssert.IsTrue(w1.IsMatch("entry-22"));
            ClassicAssert.IsTrue(w1.IsMatch("entry-9"));
            ClassicAssert.IsTrue(!w1.IsMatch("entry-0"));
        }
    }
}
