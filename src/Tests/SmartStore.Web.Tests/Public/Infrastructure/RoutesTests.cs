using System;
using NUnit.Framework;
using SmartStore.Web.Controllers;

namespace SmartStore.Web.Tests.Public.Infrastructure
{
    [TestFixture]
    public class RoutesTests : RoutesTestsBase
    {
        [Test]
        public void Default_route()
        {
            Route("~/").ShouldMapTo<HomeController>(c => c.Index());
        }

        [Test]
        public void Blog_routes()
        {
            Route("~/blog/").ShouldMapTo<BlogController>(c => c.List(null));
            Route("~/blog/rss/").ShouldMapTo<BlogController>(c => c.ListRss());
        }

        [Test]
        public void Boards_routes()
        {
            Route("~/boards/").ShouldMapTo<BoardsController>(c => c.Index());
            Route("~/boards/activediscussions/").ShouldMapTo<BoardsController>(c => c.ActiveDiscussions(0));
            Route("~/boards/activediscussionsrss/").ShouldMapTo<BoardsController>(c => c.ActiveDiscussionsRss(0));
            Route("~/boards/postedit/1").ShouldMapTo<BoardsController>(c => c.PostEdit(1));
            Route("~/boards/postdelete/2").ShouldMapTo<BoardsController>(c => c.PostDelete(2));
            Route("~/boards/postcreate/3").ShouldMapTo<BoardsController>(c => c.PostCreate(3, null));
            Route("~/boards/postcreate/4/5").ShouldMapTo<BoardsController>(c => c.PostCreate(4, 5));
            Route("~/boards/topicedit/6").ShouldMapTo<BoardsController>(c => c.TopicEdit(6));
            Route("~/boards/topicdelete/7").ShouldMapTo<BoardsController>(c => c.TopicDelete(7));
            Route("~/boards/topiccreate/8").ShouldMapTo<BoardsController>(c => c.TopicCreate(8));
            Route("~/boards/topicmove/9").ShouldMapTo<BoardsController>(c => c.TopicMove(9));
            Route("~/boards/topicwatch/10", "POST").ShouldMapTo<BoardsController>(c => c.TopicWatch(10));

            Route("~/boards/topic/11/").ShouldMapTo<BoardsController>(c => c.Topic(11, 1));
            Route("~/boards/topic/11/test-topic-slug").ShouldMapTo<BoardsController>(c => c.Topic(11, 1));
            Route("~/boards/topic/11/test-topic-slug/page/2").ShouldMapTo<BoardsController>(c => c.Topic(11, 2));
            Route("~/boards/forumwatch/12", "POST").ShouldMapTo<BoardsController>(c => c.ForumWatch(12));
            Route("~/boards/forumrss/13").ShouldMapTo<BoardsController>(c => c.ForumRss(13));
            Route("~/boards/forum/14/").ShouldMapTo<BoardsController>(c => c.Forum(14, 1));
            Route("~/boards/forum/14/test-forum-slug").ShouldMapTo<BoardsController>(c => c.Forum(14, 1));
            Route("~/boards/forum/14/test-forum-slug/page/2").ShouldMapTo<BoardsController>(c => c.Forum(14, 2));
            Route("~/boards/forumgroup/15/").ShouldMapTo<BoardsController>(c => c.ForumGroup(15));
            Route("~/boards/forumgroup/15/test-forumgroup-slug/").ShouldMapTo<BoardsController>(c => c.ForumGroup(15));
            Route("~/boards/search/").ShouldMapTo<BoardsController>(c => c.Search(null));
        }

        [Test]
        public void Catalog_routes()
        {
            Route("~/recentlyviewedproducts/").ShouldMapTo<CatalogController>(c => c.RecentlyViewedProducts(null));
            Route("~/newproducts/").ShouldMapTo<CatalogController>(c => c.RecentlyAddedProducts(null));
            Route("~/newproducts/rss/").ShouldMapTo<CatalogController>(c => c.RecentlyAddedProductsRss(null));
            Route("~/catalog/addproducttocompare/2").ShouldMapTo<CatalogController>(c => c.AddProductToCompareList(2));
            Route("~/compareproducts/").ShouldMapTo<CatalogController>(c => c.CompareProducts());
            Route("~/catalog/RemoveProductFromCompare/3").ShouldMapTo<CatalogController>(c => c.RemoveProductFromCompareList(3));
            Route("~/catalog/clearcomparelist/").ShouldMapTo<CatalogController>(c => c.ClearCompareList());
            Route("~/product/emailafriend/4").ShouldMapTo<ProductController>(c => c.EmailAFriend(4));

            Route("~/manufacturer/all/").ShouldMapTo<CatalogController>(c => c.ManufacturerAll());

            Route("~/product/reviews/7/").ShouldMapTo<ProductController>(c => c.Reviews(7));
            Route("~/product/backinstocksubscribe/8/").ShouldMapTo<ProductController>(c => c.BackInStockSubscribePopup(8));

            Route("~/producttag/9/").ShouldMapTo<CatalogController>(c => c.ProductsByTag(9, null));
            Route("~/producttag/9/se-name/").ShouldMapTo<CatalogController>(c => c.ProductsByTag(9, null));
            Route("~/producttag/all/").ShouldMapTo<CatalogController>(c => c.ProductTagsAll());

            Route("~/search/").ShouldMapTo<SearchController>(c => c.Search(null));
        }

        [Test]
        public void Customer_routes()
        {
            Route("~/customer/DeleteBackInStockSubscription/1/").ShouldMapTo<CustomerController>(c => c.DeleteBackInStockSubscription(1));
            Route("~/login/").ShouldMapTo<CustomerController>(c => c.Login((bool?)null));
            Route("~/register/").ShouldMapTo<CustomerController>(c => c.Register());
            Route("~/logout/").ShouldMapTo<CustomerController>(c => c.Logout());
            Route("~/registerresult/2").ShouldMapTo<CustomerController>(c => c.RegisterResult(2));
            Route("~/customer/passwordrecovery/").ShouldMapTo<CustomerController>(c => c.PasswordRecovery());
            Route("~/customer/passwordrecoveryconfirm").ShouldMapTo<CustomerController>(c => c.PasswordRecoveryConfirm(null, null));

            Route("~/customer/info/").ShouldMapTo<CustomerController>(c => c.Info());
            Route("~/customer/addresses/").ShouldMapTo<CustomerController>(c => c.Addresses());
            Route("~/customer/orders/").ShouldMapTo<CustomerController>(c => c.Orders(null, null));
            Route("~/customer/returnrequests/").ShouldMapTo<CustomerController>(c => c.ReturnRequests());
            Route("~/customer/downloadableproducts/").ShouldMapTo<CustomerController>(c => c.DownloadableProducts());
            Route("~/customer/backinstocksubscriptions/").ShouldMapTo<CustomerController>(c => c.BackInStockSubscriptions(null));
            Route("~/customer/backinstocksubscriptions/?page=3").ShouldMapTo<CustomerController>(c => c.BackInStockSubscriptions(3));

            Route("~/customer/rewardpoints/").ShouldMapTo<CustomerController>(c => c.RewardPoints());
            Route("~/customer/changepassword/").ShouldMapTo<CustomerController>(c => c.ChangePassword());
            Route("~/customer/avatar/").ShouldMapTo<CustomerController>(c => c.Avatar());
            Route("~/customer/activation/?token=cc74c80f-1edd-43f7-85df-a3cccc1b47b9&email=test@test.com").ShouldMapTo<CustomerController>(c => c.AccountActivation("cc74c80f-1edd-43f7-85df-a3cccc1b47b9", "test@test.com"));
            Route("~/customer/forumsubscriptions").ShouldMapTo<CustomerController>(c => c.ForumSubscriptions(null));
            Route("~/customer/forumsubscriptions/?page=4").ShouldMapTo<CustomerController>(c => c.ForumSubscriptions(4));
            Route("~/customer/deleteforumsubscription/5").ShouldMapTo<CustomerController>(c => c.DeleteForumSubscription(5));
            Route("~/customer/addressdelete/6").ShouldMapTo<CustomerController>(c => c.AddressDelete(6));
            Route("~/customer/addressedit/7").ShouldMapTo<CustomerController>(c => c.AddressEdit(7));
            Route("~/customer/addressadd").ShouldMapTo<CustomerController>(c => c.AddressAdd());
        }

        [Test]
        public void Profile_routes()
        {
            Route("~/profile/1").ShouldMapTo<ProfileController>(c => c.Index(1, null));
            Route("~/profile/1/?page=2").ShouldMapTo<ProfileController>(c => c.Index(1, 2));
        }

        [Test]
        public void Cart_routes()
        {
            Route("~/cart/").ShouldMapTo<ShoppingCartController>(c => c.Cart(null));
            Route("~/wishlist").ShouldMapTo<ShoppingCartController>(c => c.Wishlist(null));
            Route("~/wishlist/aa74c80f-1edd-43f7-85df-a3cccc1b47b9").ShouldMapTo<ShoppingCartController>(c => c.Wishlist(new Guid("aa74c80f-1edd-43f7-85df-a3cccc1b47b9")));
            Route("~/shoppingcart/emailwishlist").ShouldMapTo<ShoppingCartController>(c => c.EmailWishlist());
        }

        [Test]
        public void Checkout_routes()
        {
            Route("~/checkout").ShouldMapTo<CheckoutController>(c => c.Index());
            Route("~/checkout/shippingaddress").ShouldMapTo<CheckoutController>(c => c.ShippingAddress());
            Route("~/checkout/billingaddress").ShouldMapTo<CheckoutController>(c => c.BillingAddress());
            Route("~/checkout/shippingmethod").ShouldMapTo<CheckoutController>(c => c.ShippingMethod());
            Route("~/checkout/paymentmethod").ShouldMapTo<CheckoutController>(c => c.PaymentMethod());
            Route("~/checkout/confirm").ShouldMapTo<CheckoutController>(c => c.Confirm());
            Route("~/checkout/completed").ShouldMapTo<CheckoutController>(c => c.Completed());
        }

        [Test]
        public void Order_routes()
        {
            Route("~/order/details/1").ShouldMapTo<OrderController>(c => c.Details(1));
            Route("~/order/reorder/3").ShouldMapTo<OrderController>(c => c.ReOrder(3));
            Route("~/order/print/5").ShouldMapTo<OrderController>(c => c.Print(5, false));
        }

        [Test]
        public void ReturnRequest_routes()
        {
            Route("~/returnrequest/returnrequest/2").ShouldMapTo<ReturnRequestController>(c => c.ReturnRequest(2));
        }

        [Test]
        public void Common_routes()
        {
            Route("~/contactus").ShouldMapTo<HomeController>(c => c.ContactUs());
            Route("~/storeclosed").ShouldMapTo<HomeController>(c => c.StoreClosed());
        }

        [Test]
        public void Newsletter_routes()
        {
            Route("~/newsletter/subscriptionactivation/bb74c80f-1edd-43f7-85df-a3cccc1b47b9/true").ShouldMapTo<NewsletterController>(c => c.SubscriptionActivation(new Guid("bb74c80f-1edd-43f7-85df-a3cccc1b47b9"), true));
        }

        [Test]
        public void PrivateMessages_routes()
        {
            Route("~/privatemessages/").ShouldMapTo<PrivateMessagesController>(c => c.Index(null, null));
            Route("~/privatemessages/sent").ShouldMapTo<PrivateMessagesController>(c => c.Index(null, "sent"));
            Route("~/privatemessages/inbox").ShouldMapTo<PrivateMessagesController>(c => c.Index(null, "inbox"));
            Route("~/privatemessages/sent/?page=2").ShouldMapTo<PrivateMessagesController>(c => c.Index(2, "sent"));
            Route("~/privatemessages/send/3").ShouldMapTo<PrivateMessagesController>(c => c.Send(3, null));
            Route("~/privatemessages/send/4/?replyToMessageId=5").ShouldMapTo<PrivateMessagesController>(c => c.Send(4, 5));
            Route("~/privatemessages/view/6").ShouldMapTo<PrivateMessagesController>(c => c.View(6));
            Route("~/privatemessages/delete/7").ShouldMapTo<PrivateMessagesController>(c => c.Delete(7));
        }

        [Test]
        public void News_routes()
        {
            Route("~/news").ShouldMapTo<NewsController>(c => c.List(null));
            Route("~/news/rss/").ShouldMapTo<NewsController>(c => c.ListRss());
        }
    }
}
