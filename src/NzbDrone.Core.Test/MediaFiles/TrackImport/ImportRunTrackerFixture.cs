using FluentAssertions;
using NLog;
using NLog.Config;
using NLog.Targets;
using NUnit.Framework;
using NzbDrone.Core.MediaFiles.BookImport;

namespace NzbDrone.Core.Test.MediaFiles.BookImport
{
    [TestFixture]
    public class ImportRunTrackerFixture
    {
        [Test]
        public void should_keep_identification_metrics_separate_for_overlapping_imports()
        {
            var messages = new MemoryTarget { Layout = "${message}" };
            var logging = new LoggingConfiguration();
            logging.AddRule(LogLevel.Info, LogLevel.Info, messages);
            using var logFactory = new LogFactory { Configuration = logging };
            var logger = logFactory.GetLogger(nameof(ImportRunTracker));
            var tracker = new ImportRunTracker();

            var first = tracker.CreateRun();
            first.ReleasesGrouped = 1;
            first.Approved = 1;
            tracker.RecordMatchQuality(first, 0);

            var second = tracker.CreateRun();
            second.ReleasesGrouped = 1;
            second.Rejected = 1;
            tracker.RecordMatchQuality(second, 0.3);
            tracker.IncrementRemoteSearches(second);

            tracker.LogSummary(first, logger);
            tracker.LogSummary(second, logger);

            messages.Logs.Should().HaveCount(2);
            messages.Logs[0].Should().Contain("perfect=1, good=0, poor=0, unmatched=0")
                .And.Contain("remote_searches=0, files_approved=1, files_rejected=0");
            messages.Logs[1].Should().Contain("perfect=0, good=0, poor=1, unmatched=0")
                .And.Contain("remote_searches=1, files_approved=0, files_rejected=1");
        }
    }
}
