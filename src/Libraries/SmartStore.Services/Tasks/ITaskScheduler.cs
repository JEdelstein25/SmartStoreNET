using System.Collections.Generic;
using System.Linq;
using Microsoft.AspNetCore.Http;
using SmartStore.Core;
using SmartStore.Services.Common;
using SmartStore.Services.Stores;

namespace SmartStore.Services.Tasks
{
    /// <summary>
    /// Task scheduler interface
    /// </summary>
	public interface ITaskScheduler
    {
        /// <summary>
        /// The interval in which the scheduler triggers the sweep url 
		/// (which determines pending tasks and executes them in the scope of a regular HTTP request).
        /// </summary>
		int SweepIntervalMinutes { get; set; }

        /// <summary>
        /// The fully qualified base url
        /// </summary>
        string BaseUrl { get; set; }

        /// <summary>
        ///  Gets a value indicating whether the scheduler is active and periodically sweeps all tasks.
        /// </summary>
        bool IsActive { get; }

        /// <summary>
        /// Gets the unique key by which a <see cref="CancellationTokenSource"/> instance
        /// can be retrieved from an <see cref="IAsyncState"/> instance
        /// </summary>
        /// <param name="scheduleTaskId">The schedule task id</param>
        /// <returns>A unique string key</returns>
        string GetAsyncStateKey(int scheduleTaskId);

        /// <summary>
        /// Starts/initializes the scheduler
        /// </summary>
        void Start();

        /// <summary>
        /// Stops the scheduler
        /// </summary>
        void Stop();

        /// <summary>
        /// Executes a single task immediately
        /// </summary>
        /// <param name="scheduleTaskId"></param>
        /// <param name="taskParameters">Optional task parameters</param>
        void RunSingleTask(int scheduleTaskId, IDictionary<string, string> taskParameters = null);

        /// <summary>
        /// Verifies the authentication token which is generated right before the HTTP endpoint gets called.
        /// </summary>
        /// <param name="authToken">The authentication token to verify</param>
        /// <returns><c>true</c> if the validation succeeds, <c>false</c> otherwise</returns>
        /// <remarks>
        /// The task scheduler sends the token as a HTTP request header item.
        /// The called endpoint (e.g. a controller action) is reponsible for invoking
        /// this method and quitting the tasks's execution - preferrably with HTTP 403 -
        /// if the verification fails.
        /// </remarks>
        bool VerifyAuthToken(string authToken);
    }

    public static class ITaskSchedulerExtensions
    {
        /// <param name="httpContext">The current request, or <c>null</c> outside of a request. Then the default store's url is used.</param>
        internal static void SetBaseUrl(this ITaskScheduler scheduler, IStoreService storeService, HttpContext httpContext)
        {
            string url = "";
            var request = httpContext?.Request;

            if (request == null || !request.IsLocal())
            {
                var defaultStore = storeService.GetAllStores().FirstOrDefault(x => storeService.IsStoreDataValid(x));
                if (defaultStore != null)
                {
                    url = defaultStore.Url.EnsureEndsWith("/") + "TaskScheduler";
                }
            }

            if (url.IsEmpty() && request != null)
            {
                url = WebHelper.GetAbsoluteUrl("~/TaskScheduler", request);
            }

            if (url.HasValue())
            {
                scheduler.BaseUrl = url;
            }
        }
    }
}
