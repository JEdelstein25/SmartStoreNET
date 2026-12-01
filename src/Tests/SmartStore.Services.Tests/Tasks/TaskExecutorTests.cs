using System;
using System.Linq;
using Autofac;
using Moq;
using NUnit.Framework;
using SmartStore.Core;
using SmartStore.Core.Async;
using SmartStore.Core.Domain.Tasks;
using SmartStore.Services.Tasks;

namespace SmartStore.Services.Tests.Tasks
{
    /// <summary>
    /// Old shops keep schedule task rows of plugins that are gone (risk #188).
    /// </summary>
    [TestFixture]
    public class TaskExecutorTests
    {
        public class RealTestTask : ITask
        {
            public static int Executions;

            public void Execute(TaskExecutionContext ctx)
            {
                Executions++;
            }
        }

        private Mock<IScheduleTaskService> _taskService;
        private TaskExecutor _executor;

        [SetUp]
        public void SetUp()
        {
            RealTestTask.Executions = 0;

            _taskService = new Mock<IScheduleTaskService>();
            // EF sets the history entry's task when the task is saved; Execute clones the entry with its task.
            _taskService.Setup(x => x.UpdateTask(It.IsAny<ScheduleTask>()))
                .Callback((ScheduleTask t) => t.ScheduleTaskHistory.Each(h => h.ScheduleTask = t));

            var env = new Mock<IApplicationEnvironment>();
            env.Setup(x => x.MachineName).Returns("test");

            _executor = new TaskExecutor(
                _taskService.Object,
                new Mock<IComponentContext>().Object,
                new Mock<IAsyncState>().Object,
                type => (ITask)Activator.CreateInstance(type),
                env.Object);
        }

        private static ScheduleTask CreateTask(int id, string type)
        {
            return new ScheduleTask { Id = id, Name = "Task " + id, Type = type, Enabled = true, CronExpression = "* * * * *" };
        }

        [TestCase("SmartStore.AmazonPay.DataPollingTask, SmartStore.AmazonPay")]
        [TestCase("SmartStore.Services.Tasks.NoSuchTask, SmartStore.Services")]
        [TestCase("SmartStore.NoSuchTask")]
        public void Missing_task_type_is_skipped_and_other_tasks_still_run(string missingType)
        {
            var missing = CreateTask(1, missingType);
            var real = CreateTask(2, typeof(RealTestTask).AssemblyQualifiedName);

            foreach (var task in new[] { missing, real })
            {
                Assert.DoesNotThrowAsync(() => _executor.ExecuteAsync(task));
            }

            Assert.That(RealTestTask.Executions, Is.EqualTo(1));
            Assert.That(real.ScheduleTaskHistory, Has.Count.EqualTo(1));
            var history = real.ScheduleTaskHistory.Single();
            Assert.That(history.Error, Is.Null);
            Assert.That(history.SucceededOnUtc, Is.Not.Null);
            _taskService.Verify(x => x.UpdateHistoryEntry(history), Times.Once);

            Assert.That(missing.ScheduleTaskHistory, Is.Empty);
            Assert.That(missing.Enabled, Is.True);
            _taskService.Verify(x => x.UpdateTask(missing), Times.Never);
            _taskService.Verify(x => x.UpdateHistoryEntry(It.Is<ScheduleTaskHistory>(h => h.ScheduleTaskId == missing.Id)), Times.Never);

            Assert.That(missing.IsVisible(), Is.False);
            Assert.That(real.IsVisible(), Is.True);
        }
    }
}
