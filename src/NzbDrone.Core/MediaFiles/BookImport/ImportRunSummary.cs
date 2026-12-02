using System.Threading;
using NLog;

namespace NzbDrone.Core.MediaFiles.BookImport
{
    public class ImportRunSummary
    {
        private int _remoteSearches;
        private int _perfect;
        private int _good;
        private int _poor;
        private int _unmatched;
        private int _errors;

        public int FilesScanned { get; set; }
        public int FilesFiltered { get; set; }
        public int ReleasesGrouped { get; set; }
        public int ReleasesIdentified => PerfectMatches + GoodMatches + PoorMatches;
        public int ReleasesUnmatched => Volatile.Read(ref _unmatched);
        public int RemoteSearchesRequired => Volatile.Read(ref _remoteSearches);
        public int PerfectMatches => Volatile.Read(ref _perfect);
        public int GoodMatches => Volatile.Read(ref _good);
        public int PoorMatches => Volatile.Read(ref _poor);
        public int Approved { get; set; }
        public int Rejected { get; set; }
        public int Errors
        {
            get => _errors;
            set => _errors = value;
        }

        public ref int ErrorsRef => ref _errors;
        public long TagReadMs { get; set; }
        public long GroupingMs { get; set; }
        public long IdentificationMs { get; set; }
        public long TotalMs { get; set; }

        public double ThroughputPerMinute => TotalMs > 0
            ? FilesScanned / (TotalMs / 60000.0)
            : 0;

        public double CandidateRate => ReleasesGrouped > 0
            ? (double)ReleasesIdentified / ReleasesGrouped
            : 0;

        internal void RecordMatchQuality(double normalizedDistance)
        {
            if (normalizedDistance == 0.0)
            {
                Interlocked.Increment(ref _perfect);
            }
            else if (normalizedDistance <= 0.15)
            {
                Interlocked.Increment(ref _good);
            }
            else if (normalizedDistance <= 0.5)
            {
                Interlocked.Increment(ref _poor);
            }
            else
            {
                Interlocked.Increment(ref _unmatched);
            }
        }

        internal void IncrementRemoteSearches()
        {
            Interlocked.Increment(ref _remoteSearches);
        }
    }

    public interface IImportRunTracker
    {
        ImportRunSummary CreateRun();
        void RecordMatchQuality(ImportRunSummary summary, double normalizedDistance);
        void IncrementRemoteSearches(ImportRunSummary summary);
        void LogSummary(ImportRunSummary summary, Logger logger);
    }

    public class ImportRunTracker : IImportRunTracker
    {
        public ImportRunSummary CreateRun()
        {
            return new ImportRunSummary();
        }

        public void RecordMatchQuality(ImportRunSummary summary, double normalizedDistance)
        {
            summary?.RecordMatchQuality(normalizedDistance);
        }

        public void IncrementRemoteSearches(ImportRunSummary summary)
        {
            summary?.IncrementRemoteSearches();
        }

        public void LogSummary(ImportRunSummary summary, Logger logger)
        {
            logger.Info(
                "Import run complete: " +
                "files={FilesScanned} (filtered={FilesFiltered}), " +
                "releases={ReleasesGrouped}, " +
                "identified={ReleasesIdentified} (perfect={PerfectMatches}, good={GoodMatches}, poor={PoorMatches}, unmatched={ReleasesUnmatched}), " +
                "remote_searches={RemoteSearchesRequired}, " +
                "files_approved={Approved}, files_rejected={Rejected}, identification_errors={Errors}, " +
                "timing: tag_read={TagReadMs}ms, grouping={GroupingMs}ms, identification={IdentificationMs}ms, total={TotalMs}ms, " +
                "throughput={ThroughputPerMinute:F1} files/min, " +
                "candidate_rate={CandidateRate:P1}",
                summary.FilesScanned,
                summary.FilesFiltered,
                summary.ReleasesGrouped,
                summary.ReleasesIdentified,
                summary.PerfectMatches,
                summary.GoodMatches,
                summary.PoorMatches,
                summary.ReleasesUnmatched,
                summary.RemoteSearchesRequired,
                summary.Approved,
                summary.Rejected,
                summary.Errors,
                summary.TagReadMs,
                summary.GroupingMs,
                summary.IdentificationMs,
                summary.TotalMs,
                summary.ThroughputPerMinute,
                summary.CandidateRate);
        }
    }
}
