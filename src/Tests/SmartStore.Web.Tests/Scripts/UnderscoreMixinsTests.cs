using System.IO;
using Jint;
using NUnit.Framework;

namespace SmartStore.Web.Tests.Scripts
{
    /// <summary>
    /// Runs underscore.js with SmartStore's Scripts/underscore.mixins.js, as the pages load them, and checks that
    /// underscore templates encode their escape blocks: _.template compiles &lt;%- %&gt; (and the grid's &lt;#: #&gt;)
    /// to _.escape.
    /// </summary>
    [TestFixture]
    public class UnderscoreMixinsTests
    {
        private Engine _engine;

        [OneTimeSetUp]
        public void SetUp()
        {
            var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
            while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src", "Presentation", "SmartStore.Web")))
            {
                dir = dir.Parent;
            }

            Assert.That(dir, Is.Not.Null, "the repository root above the test directory");
            var web = Path.Combine(dir.FullName, "src", "Presentation", "SmartStore.Web");

            _engine = new Engine();
            _engine.Execute("var window = this, jQuery = {};");
            _engine.Execute(File.ReadAllText(Path.Combine(web, "Content", "vendors", "underscore", "underscore.js")));
            _engine.Execute(File.ReadAllText(Path.Combine(web, "Scripts", "underscore.mixins.js")));
        }

        private string Eval(string script) => _engine.Evaluate(script).ToString();

        [Test]
        public void Escape_encodes_html_and_accepts_any_value()
        {
            Assert.That(Eval("_.escape('<b>\"x\\'&')"), Is.EqualTo("&lt;b&gt;&quot;x&#x27;&amp;"));
            Assert.That(Eval("_.escape(null)"), Is.EqualTo(""));
            Assert.That(Eval("_.escape(undefined)"), Is.EqualTo(""));
            Assert.That(Eval("_.escape(5)"), Is.EqualTo("5"));
        }

        [Test]
        public void Template_escape_blocks_encode_values()
        {
            Assert.That(
                Eval("_.template(\"<a title='<%- v %>'><%- v %></a>\")({ v: \"<img src=x onerror='alert(1)'>\" })"),
                Is.EqualTo("<a title='&lt;img src=x onerror=&#x27;alert(1)&#x27;&gt;'>&lt;img src=x onerror=&#x27;alert(1)&#x27;&gt;</a>"));

            Assert.That(
                Eval("_.template('<span><#: Name #></span>', { escape: /<#:([\\s\\S]+?)#>/g })({ Name: 'O\\'Brien & <Co>' })"),
                Is.EqualTo("<span>O&#x27;Brien &amp; &lt;Co&gt;</span>"));
        }
    }
}
