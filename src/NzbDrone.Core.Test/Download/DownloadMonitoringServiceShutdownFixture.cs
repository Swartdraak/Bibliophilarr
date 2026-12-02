using System;
using System.Reflection;
using System.Threading;
using FluentAssertions;
using Microsoft.Extensions.Hosting;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Download;
using NzbDrone.Core.Download.TrackedDownloads;
using NzbDrone.Core.Messaging.Commands;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.Download
{
    [TestFixture]
    public class DownloadMonitoringServiceShutdownFixture : CoreTest<DownloadMonitoringService>
    {
        [TestCase(false)]
        [TestCase(true)]
        public void should_stop_an_already_signalled_debounce_callback_before_it_enqueues_a_refresh(bool disposing)
        {
            using var stopping = new CancellationTokenSource();
            Mocker.GetMock<IHostApplicationLifetime>().SetupGet(lifetime => lifetime.ApplicationStopping).Returns(stopping.Token);
            var callback = typeof(DownloadMonitoringService).GetMethod("QueueRefresh", BindingFlags.Instance | BindingFlags.NonPublic);
            callback.Should().NotBeNull();
            try
            {
                // Dispatch the timer's callback deterministically without waiting for the real timer.
                callback.Invoke(Subject, null);
                VerifyQueuedRefresh(Times.Once());
                Mocker.GetMock<IManageCommandQueue>().Invocations.Clear();

                if (disposing)
                {
                    (Subject as IDisposable)?.Dispose();
                }
                else
                {
                    stopping.Cancel();
                }

                callback.Invoke(Subject, null);
                VerifyQueuedRefresh(Times.Never());
            }
            finally
            {
                (Subject as IDisposable)?.Dispose();
            }
        }

        private void VerifyQueuedRefresh(Times times)
        {
            Mocker.GetMock<IManageCommandQueue>().Verify(
                queue => queue.Push(It.IsAny<RefreshMonitoredDownloadsCommand>(), CommandPriority.High, CommandTrigger.Unspecified),
                times);
        }
    }
}
