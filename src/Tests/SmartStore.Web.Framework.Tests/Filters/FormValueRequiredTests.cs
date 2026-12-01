using System;
using System.Collections.Generic;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using NUnit.Framework;
using SmartStore.Web.Framework.Filters;

namespace SmartStore.Web.Framework.Tests.Filters
{
    [TestFixture]
    public class FormValueRequiredTests
    {
        private IFormCollection _form;

        [SetUp]
        public void SetUp()
        {
            // Case-insensitive keys, as the request form has.
            _form = new FormCollection(new Dictionary<string, StringValues>(StringComparer.OrdinalIgnoreCase)
            {
                ["Submit.First"] = "val",
                ["Submit.Second"] = "val",
                ["Submit.Third"] = "val",
                ["Cancel.First"] = "val",
                ["Cancel.Second"] = "val",
                ["Cancel.Third"] = "val",
                ["val1"] = "val",
                ["VAL2"] = "val",
                ["vAl3"] = "val"
            });
        }

        [Test]
        public void Can_Match_Required_Equals_Any()
        {
            var values = new string[] { "NOTAVAIL", "VAL1" };
            var attr = new FormValueRequiredAttribute(FormValueRequirement.Equal, FormValueRequirementRule.MatchAny, values);
            Assert.That(attr.IsValidForRequest(_form), Is.True);

            values = new string[] { "NOTAVAIL", "NOTAVAIL2" };
            attr = new FormValueRequiredAttribute(FormValueRequirement.Equal, FormValueRequirementRule.MatchAny, values);
            Assert.That(attr.IsValidForRequest(_form), Is.False);
        }

        [Test]
        public void Can_Match_Required_Equals_All()
        {
            var values = new string[] { "val2", "VAL1", "Cancel.First" };
            var attr = new FormValueRequiredAttribute(FormValueRequirement.Equal, FormValueRequirementRule.MatchAll, values);
            Assert.That(attr.IsValidForRequest(_form), Is.True);

            values = new string[] { "val2", "VAL1", "NOTAVAIL", "Cancel.First" };
            attr = new FormValueRequiredAttribute(FormValueRequirement.Equal, FormValueRequirementRule.MatchAll, values);
            Assert.That(attr.IsValidForRequest(_form), Is.False);
        }

        [Test]
        public void Can_Match_Required_StartsWith_Any()
        {
            var values = new string[] { "NOTAVAIL", "VAL1", "SuBmit." };
            var attr = new FormValueRequiredAttribute(FormValueRequirement.StartsWith, FormValueRequirementRule.MatchAny, values);
            Assert.That(attr.IsValidForRequest(_form), Is.True);

            values = new string[] { "NOTAVAIL", "NOTAVAIL2" };
            attr = new FormValueRequiredAttribute(FormValueRequirement.StartsWith, FormValueRequirementRule.MatchAny, values);
            Assert.That(attr.IsValidForRequest(_form), Is.False);
        }

        [Test]
        public void Can_Match_Required_StartsWith_All()
        {
            var values = new string[] { "SUBMIT", "Cancel.", "VAL" };
            var attr = new FormValueRequiredAttribute(FormValueRequirement.StartsWith, FormValueRequirementRule.MatchAll, values);
            Assert.That(attr.IsValidForRequest(_form), Is.True);

            values = new string[] { "SUBMIT", "Cancel.", "VAL", "notavail" };
            attr = new FormValueRequiredAttribute(FormValueRequirement.StartsWith, FormValueRequirementRule.MatchAll, values);
            Assert.That(attr.IsValidForRequest(_form), Is.False);
        }

        [Test]
        public void Can_Match_Absent()
        {
            var values = new string[] { "NOTAVAIL", "VAL1" };
            var attr = new FormValueAbsentAttribute(FormValueRequirement.Equal, FormValueRequirementRule.MatchAny, values);
            Assert.That(attr.IsValidForRequest(_form), Is.True);

            attr = new FormValueAbsentAttribute(FormValueRequirement.Equal, FormValueRequirementRule.MatchAll, values);
            Assert.That(attr.IsValidForRequest(_form), Is.False);
        }

    }
}
