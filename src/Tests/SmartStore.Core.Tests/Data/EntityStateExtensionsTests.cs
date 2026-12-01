using NUnit.Framework;
using SmartStore.Core.Data;
using EfState = Microsoft.EntityFrameworkCore.EntityState;

namespace SmartStore.Core.Tests.Data
{
    [TestFixture]
    public class EntityStateExtensionsTests
    {
        [Test]
        public void Maps_each_state_to_the_same_named_state_in_both_directions()
        {
            // The two enums have different numeric values (Core: 1, 2, 4, 8, 16; EF Core: 0 to 4),
            // so a numeric cast fails here, for example Core Detached (1) would become EF Core Unchanged.
            Assert.Multiple(() =>
            {
                Assert.That(EntityState.Detached.ToEfState(), Is.EqualTo(EfState.Detached));
                Assert.That(EntityState.Unchanged.ToEfState(), Is.EqualTo(EfState.Unchanged));
                Assert.That(EntityState.Added.ToEfState(), Is.EqualTo(EfState.Added));
                Assert.That(EntityState.Deleted.ToEfState(), Is.EqualTo(EfState.Deleted));
                Assert.That(EntityState.Modified.ToEfState(), Is.EqualTo(EfState.Modified));

                Assert.That(EfState.Detached.ToCoreState(), Is.EqualTo(EntityState.Detached));
                Assert.That(EfState.Unchanged.ToCoreState(), Is.EqualTo(EntityState.Unchanged));
                Assert.That(EfState.Added.ToCoreState(), Is.EqualTo(EntityState.Added));
                Assert.That(EfState.Deleted.ToCoreState(), Is.EqualTo(EntityState.Deleted));
                Assert.That(EfState.Modified.ToCoreState(), Is.EqualTo(EntityState.Modified));
            });
        }
    }
}
