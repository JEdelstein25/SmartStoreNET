using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using Autofac;
using Moq;
using SmartStore.Core;
using SmartStore.Core.Caching;
using SmartStore.Core.Data;
using SmartStore.Core.Events;
using SmartStore.Core.Logging;
using SmartStore.Core.Security;
using SmartStore.Services;
using SmartStore.Services.Configuration;
using SmartStore.Services.Helpers;
using SmartStore.Services.Localization;
using SmartStore.Services.Media;
using SmartStore.Services.Messages;
using SmartStore.Services.Stores;

namespace SmartStore.Tests
{
    public class MockCommonServices : ICommonServices
    {
        private IDbContext _dbContext;

        public MockCommonServices() : this(Mock.Of<IComponentContext>())
        {
        }

        public MockCommonServices(IComponentContext container)
        {
            Container = container;
            EventPublisher = Mock.Of<IEventPublisher>();
        }

        public IComponentContext Container { get; }
        public IApplicationEnvironment ApplicationEnvironment => Mock.Of<IApplicationEnvironment>();
        public ICacheManager Cache => NullCache.Instance;
        public IRequestCache RequestCache => NullRequestCache.Instance;
        public IStoreContext StoreContext => Mock.Of<IStoreContext>();
        public IWebHelper WebHelper => Mock.Of<IWebHelper>();
        public IWorkContext WorkContext => Mock.Of<IWorkContext>();
        public IEventPublisher EventPublisher { get; set; }
        public ILocalizationService Localization => Mock.Of<ILocalizationService>();
        public ICustomerActivityService CustomerActivity => Mock.Of<ICustomerActivityService>();
        public IMediaService MediaService => Mock.Of<IMediaService>();
        public INotifier Notifier => Mock.Of<INotifier>();
        public IPermissionService Permissions => Mock.Of<IPermissionService>();
        public ISettingService Settings => Mock.Of<ISettingService>();
        public IStoreService StoreService => Mock.Of<IStoreService>();
        public IDateTimeHelper DateTimeHelper => Mock.Of<IDateTimeHelper>();
        public IDisplayControl DisplayControl => Mock.Of<IDisplayControl>();
        public IChronometer Chronometer => NullChronometer.Instance;
        public IMessageFactory MessageFactory => Mock.Of<IMessageFactory>();

        public IDbContext DbContext
        {
            get
            {
                if (_dbContext == null)
                {
                    var ctx = new Mock<IDbContext>();
                    ctx.Setup(x => x.SaveChangesAsync()).ReturnsAsync(0);
                    ctx.Setup(x => x.GetModifiedProperties(It.IsAny<BaseEntity>())).Returns(new Dictionary<string, object>());
                    ctx.Setup(x => x.BeginTransaction(It.IsAny<IsolationLevel>())).Returns(Mock.Of<ITransaction>());

                    _dbContext = ctx.Object;
                }

                return _dbContext;
            }
        }
    }
}
