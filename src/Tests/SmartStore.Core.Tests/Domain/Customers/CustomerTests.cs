using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SmartStore.Core.Domain.Common;
using SmartStore.Core.Domain.Customers;
using SmartStore.Tests;

namespace SmartStore.Core.Tests.Domain.Customers
{
    [TestFixture]
    public class CustomerTests
    {
        [Test]
        public void New_customer_has_clear_password_type()
        {
            var customer = new Customer();
            customer.PasswordFormat.ShouldEqual(PasswordFormat.Clear);
        }

        [Test]
        public void Can_add_address()
        {
            var customer = new Customer();
            var address = new Address { Id = 1 };

            customer.Addresses.Add(address);

            customer.Addresses.Count.ShouldEqual(1);
            customer.Addresses.First().Id.ShouldEqual(1);
        }

        [Test]
        public void Can_remove_address_assigned_as_billing_address()
        {
            var customer = new Customer();
            var address = new Address { Id = 1 };

            customer.Addresses.Add(address);
            customer.BillingAddress = address;

            customer.BillingAddress.ShouldBeTheSameAs(customer.Addresses.First());

            customer.RemoveAddress(address);
            customer.Addresses.Count.ShouldEqual(0);
            customer.BillingAddress.ShouldBeNull();
        }

        /// <summary>
        /// A customer whose address collection compares references, like the one EF Core fills when it loads a customer.
        /// </summary>
        private class LoadedCustomer : Customer
        {
            public LoadedCustomer(params Address[] addresses)
            {
                Addresses = new HashSet<Address>(addresses, System.Collections.Generic.ReferenceEqualityComparer.Instance);
            }
        }

        [Test]
        public void Can_remove_billing_address_passed_as_separate_instance()
        {
            var billing = new Address { Id = 1 };
            var shipping = new Address { Id = 2 };
            var customer = new LoadedCustomer(billing, shipping) { BillingAddress = billing, ShippingAddress = shipping };

            customer.RemoveAddress(new Address { Id = 1 });

            customer.Addresses.ShouldSequenceEqual(new[] { shipping });
            customer.BillingAddress.ShouldBeNull();
            customer.ShippingAddress.ShouldBeTheSameAs(shipping);
        }

        [Test]
        public void Can_remove_shipping_address_passed_as_separate_instance()
        {
            var billing = new Address { Id = 1 };
            var shipping = new Address { Id = 2 };
            var customer = new LoadedCustomer(billing, shipping) { BillingAddress = billing, ShippingAddress = shipping };

            customer.RemoveAddress(new Address { Id = 2 });

            customer.Addresses.ShouldSequenceEqual(new[] { billing });
            customer.BillingAddress.ShouldBeTheSameAs(billing);
            customer.ShippingAddress.ShouldBeNull();
        }

        [Test]
        public void Remove_transient_address_matches_by_reference_only()
        {
            var first = new Address();
            var second = new Address();
            var customer = new LoadedCustomer(first, second) { BillingAddress = first };

            customer.RemoveAddress(new Address());
            customer.Addresses.Count.ShouldEqual(2);
            customer.BillingAddress.ShouldBeTheSameAs(first);

            customer.RemoveAddress(first);
            customer.Addresses.ShouldSequenceEqual(new[] { second });
            customer.BillingAddress.ShouldBeNull();
        }

        [Test]
        public void Remove_address_not_in_collection_removes_nothing()
        {
            var billing = new Address { Id = 1 };
            var customer = new LoadedCustomer(billing) { BillingAddress = billing, ShippingAddress = billing };

            customer.RemoveAddress(new Address { Id = 99 });

            customer.Addresses.Count.ShouldEqual(1);
            customer.BillingAddress.ShouldBeTheSameAs(billing);
            customer.ShippingAddress.ShouldBeTheSameAs(billing);
        }

        [Test]
        public void Can_add_rewardPointsHistoryEntry()
        {
            var customer = new Customer();
            customer.AddRewardPointsHistoryEntry(1, "Points for registration");

            customer.RewardPointsHistory.Count.ShouldEqual(1);
            customer.RewardPointsHistory.First().Points.ShouldEqual(1);
        }

        [Test]
        public void Can_get_rewardPointsHistoryBalance()
        {
            var customer = new Customer();
            customer.AddRewardPointsHistoryEntry(1, "Points for registration");
            //customer.AddRewardPointsHistoryEntry(3, "Points for registration");

            customer.GetRewardPointsBalance().ShouldEqual(1);
        }

        //[Test]
        //public void Can_get_add_remove_giftCardCouponCodes()
        //{
        //	var customer = new Customer();
        //	customer.ApplyGiftCardCouponCode("code1");
        //	customer.ApplyGiftCardCouponCode("code2");
        //	customer.RemoveGiftCardCouponCode("code2");
        //	customer.ApplyGiftCardCouponCode("code3");

        //	var codes = customer.ParseAppliedGiftCardCouponCodes();
        //	codes.Length.ShouldEqual(2);
        //	codes[0].ShouldEqual("code1");
        //	codes[1].ShouldEqual("code3");
        //}
        //[Test]
        //public void Can_not_add_duplicate_giftCardCouponCodes()
        //{
        //	var customer = new Customer();
        //	customer.ApplyGiftCardCouponCode("code1");
        //	customer.ApplyGiftCardCouponCode("code2");
        //	customer.ApplyGiftCardCouponCode("code1");

        //	var codes = customer.ParseAppliedGiftCardCouponCodes();
        //	codes.Length.ShouldEqual(2);
        //	codes[0].ShouldEqual("code1");
        //	codes[1].ShouldEqual("code2");
        //}
    }
}
