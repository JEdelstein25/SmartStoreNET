using System;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using SmartStore.Core.IO;
using SmartStore.Utilities;

namespace SmartStore.Core.Tests.Utilities
{
    [TestFixture]
    public class HashCodeCombinerTests
    {
        // Computed outside the code under test (32-bit FNV-1a over the UTF-8 bytes, combined from
        // the seed 0x1505), so it only holds when string hashing doesn't depend on the process.
        private const int SmartStoreHash = 224872105;

        [Test]
        public void String_hash_is_the_same_in_every_process()
        {
            Assert.That(HashCodeCombiner.Start().Add("SmartStore").CombinedHash, Is.EqualTo(SmartStoreHash));
        }

        [Test]
        public void String_passed_as_object_hashes_like_a_string()
        {
            object value = "SmartStore";
            Assert.That(HashCodeCombiner.Start().Add(value).CombinedHash, Is.EqualTo(SmartStoreHash));
        }

        [Test]
        public void DirectoryHasher_reports_change_until_hash_is_persisted()
        {
            var root = CommonHelper.MapPath("~/App_Data/_temp/HashCodeCombinerTests_" + Guid.NewGuid().ToString("n"));
            var folder = Directory.CreateDirectory(Path.Combine(root, "content"));
            var storage = Directory.CreateDirectory(Path.Combine(root, "storage"));

            try
            {
                File.WriteAllText(Path.Combine(folder.FullName, "a.txt"), "a");
                File.WriteAllText(Path.Combine(folder.FullName, "b.txt"), "bb");

                // First start after a fresh deployment: no .hash file yet.
                var hasher = new DirectoryHasher(folder.FullName, "*", false, storage.FullName);
                Assert.That(hasher.LastHash, Is.Null);
                Assert.That(hasher.HasChanged, Is.True);

                // First start after the upgrade: the .hash file holds a value from another algorithm.
                var hashFile = Path.Combine(storage.FullName, hasher.LookupKey + ".hash");
                File.WriteAllText(hashFile, (hasher.CurrentHash ^ 1).ToString(CultureInfo.InvariantCulture));
                hasher = new DirectoryHasher(folder.FullName, "*", false, storage.FullName);
                Assert.That(hasher.HasChanged, Is.True);

                hasher.Persist();

                // Next start: a new hasher over the unchanged folder sees no change.
                var next = new DirectoryHasher(folder.FullName, "*", false, storage.FullName);
                Assert.That(next.HasChanged, Is.False);
                Assert.That(next.LastHash, Is.EqualTo(hasher.CurrentHash));
            }
            finally
            {
                Directory.Delete(root, true);
            }
        }
    }
}
