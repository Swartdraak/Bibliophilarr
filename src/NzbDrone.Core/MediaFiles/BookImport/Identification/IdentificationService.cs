using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Abstractions;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Instrumentation;
using NzbDrone.Common.Instrumentation.Extensions;
using NzbDrone.Core.Books;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.MediaFiles.BookImport.Aggregation;
using NzbDrone.Core.Parser;
using NzbDrone.Core.Parser.Model;
using NzbDrone.Core.Qualities;

namespace NzbDrone.Core.MediaFiles.BookImport.Identification
{
    public interface IIdentificationService
    {
        List<LocalEdition> Identify(List<LocalBook> localTracks, IdentificationOverrides idOverrides, ImportDecisionMakerConfig config, ImportRunSummary runSummary = null);
    }

    public class IdentificationService : IIdentificationService
    {
        // Maximum distance allowed when auto-adding a new author during import.
        // Lower distance = better match. 0.25 allows reasonably confident matches
        // while preventing false positives from badly tagged files.
        private const double AutoAddAuthorDistanceThreshold = 0.25;
        private const string MissingNumberedVolumeDetail = "The catalogue match omits the numbered volume in the file title. Select the intended work manually.";
        internal const string MissingAuthoredAudioPartDetail = "The catalogue match omits the numbered part in the corroborated audiobook title. Select the intended work manually.";

        private static readonly Regex GuideSuffix = new Regex(@"^(?:\s*[:(,–—]\s*|\s+-\s+|\s+)(?:TEACHER(?:['’]S)?|TEACHERS['’]|TEACHING|STUDY|READING) GUIDE\b", RegexOptions.CultureInvariant);
        private static readonly Regex ExplicitSeriesVolume = new Regex(@"^(.+?)[\s:,(–—-]+(?:BOOK|VOL(?:UME)?\.?)[\s#]+([0-9]+)\)?$", RegexOptions.CultureInvariant);
        private static readonly Regex BareSeriesVolume = new Regex(@"^(.+\p{L})\s+([0-9]{1,3})$", RegexOptions.CultureInvariant);
        private static readonly Regex TrackTitleSuffix = new Regex(@"(?:^|[\s:,(–—-]+)(?:CHAPTERS?|DISCS?|PARTS?|TRACKS?)\s*[-#]?\s*[0-9]+(?:\s*[/–-]\s*[0-9]+)?\)?$", RegexOptions.CultureInvariant);
        private static readonly Regex MultipartTrackTitle = new Regex(@"^(?:CHAPTERS?|DIS[CK]S?|PARTS?|TRACKS?)\b", RegexOptions.CultureInvariant);
        private static readonly Regex OmnibusBookRange = new Regex(@"(\bOMNIBUS\s+BOOKS?\s+[0-9]+)\s*[-–—]\s*([0-9]+)\b", RegexOptions.CultureInvariant);
        private static readonly Regex AuthoredAudioPart = new Regex(@"^(?<work>.+): PART [1-9][0-9]{0,2} (?!OF\b|CHAPTERS?\b|DIS[CK]S?\b|TRACKS?\b)\p{L}", RegexOptions.CultureInvariant);
        private static readonly Regex SubtitleDelimiter = new Regex(@"\s*:\s*|\s+[-–—]\s+", RegexOptions.CultureInvariant);
        private static readonly Regex GenreLine = new Regex(@"(?:: | \()A LITRPG ADVENTURE\)?$", RegexOptions.CultureInvariant);
        private static readonly Regex FileCopySuffix = new Regex(@"\s+\([1-9][0-9]*\)$", RegexOptions.CultureInvariant);
        private static readonly Regex NumberedSeriesWork = new Regex(@"^[^:]+\s+(?:(?:BOOK|VOLUME|VOL\.?)\s+[0-9]+|0[0-9]{1,2}): (.+)$", RegexOptions.CultureInvariant);
        private static readonly Regex DistinctWorkScope = new Regex(@"^(?:(?:THE )?(?:LITTLE )?BOOK OF QUOTES|OMNIBUS|BOX(?:ED)? SET|BOOKS? [0-9]+(?:\s*[:–-]\s*| TO )[0-9]+|(?:BOOK|VOL(?:UME)?\.?)[\s#]+[0-9]+(?=\s*\)?$))\b", RegexOptions.CultureInvariant);

        private readonly ITrackGroupingService _trackGroupingService;
        private readonly IMetadataTagService _metadataTagService;
        private readonly IAugmentingService _augmentingService;
        private readonly ICandidateService _candidateService;
        private readonly IAuthorService _authorService;
        private readonly IMediaFileService _mediaFileService;
        private readonly IConfigService _configService;
        private readonly IImportRunTracker _importRunTracker;
        private readonly Logger _logger;

        public IdentificationService(ITrackGroupingService trackGroupingService,
                                     IMetadataTagService metadataTagService,
                                     IAugmentingService augmentingService,
                                     ICandidateService candidateService,
                                     IAuthorService authorService,
                                     IMediaFileService mediaFileService,
                                     IConfigService configService,
                                     IImportRunTracker importRunTracker,
                                     Logger logger)
        {
            _trackGroupingService = trackGroupingService;
            _metadataTagService = metadataTagService;
            _augmentingService = augmentingService;
            _candidateService = candidateService;
            _authorService = authorService;
            _mediaFileService = mediaFileService;
            _configService = configService;
            _importRunTracker = importRunTracker;
            _logger = logger;
        }

        public List<LocalEdition> GetLocalBookReleases(List<LocalBook> localTracks, bool singleRelease)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            List<LocalEdition> releases;
            if (singleRelease)
            {
                releases = localTracks.GroupBy(x => ImportFormat.ForPath(x.Path))
                    .Select(group => new LocalEdition(group.ToList()))
                    .ToList();
            }
            else
            {
                releases = _trackGroupingService.GroupTracks(localTracks);
            }

            _logger.Debug($"Sorted {localTracks.Count} tracks into {releases.Count} releases in {watch.ElapsedMilliseconds}ms");

            foreach (var localRelease in releases)
            {
                try
                {
                    _augmentingService.Augment(localRelease);
                }
                catch (AugmentingFailedException)
                {
                    _logger.Warn($"Augmentation failed for {localRelease}");
                }
            }

            return releases;
        }

        public List<LocalEdition> Identify(List<LocalBook> localTracks, IdentificationOverrides idOverrides, ImportDecisionMakerConfig config, ImportRunSummary runSummary = null)
        {
            // 1 group localTracks so that we think they represent a single release
            // 2 get candidates given specified author, book and release.  Candidates can include extra files already on disk.
            // 3 find best candidate
            var watch = System.Diagnostics.Stopwatch.StartNew();

            _logger.Debug("Starting book identification");

            // Preserve the independent tag author before release augmentation can fill it from the filename.
            var libraryAuthors = !config.NewDownload && idOverrides.Edition == null
                ? localTracks.Distinct().ToDictionary(track => track, ReadCorroboratedFilenameAuthor)
                : null;
            var releases = GetLocalBookReleases(localTracks, config.SingleRelease);

            if (runSummary != null)
            {
                runSummary.GroupingMs = watch.ElapsedMilliseconds;
                runSummary.ReleasesGrouped = releases.Count;
            }

            var maxWorkers = GetSafeWorkerCount(_configService.IdentificationWorkerCount, releases.Count);

            _logger.Debug($"Using up to {maxWorkers} identification worker(s) for {releases.Count} release(s)");

            const int progressInterval = 25;
            var checkedReleases = 0;
            var reportedReleases = 0;
            var progressLock = new object();
            if (releases.Count > 0)
            {
                _logger.ProgressInfo("Checking catalogue matches ({0} total).", releases.Count);
            }

            var options = new ParallelOptions { MaxDegreeOfParallelism = maxWorkers };

            Parallel.ForEach(releases, options, localRelease =>
            {
                _logger.Debug($"Identifying book files:\n{localRelease.LocalBooks.Select(x => x.Path).ConcatToString("\n")}");

                try
                {
                    IdentifyRelease(localRelease, idOverrides, config, runSummary, libraryAuthors);
                }
                catch (Exception e)
                {
                    _logger.Error(e, "Error identifying release");
                    if (runSummary != null)
                    {
                        Interlocked.Increment(ref runSummary.ErrorsRef);
                    }
                }
                finally
                {
                    var completed = Interlocked.Increment(ref checkedReleases);
                    if (completed % progressInterval == 0 || completed == releases.Count)
                    {
                        lock (progressLock)
                        {
                            // A later milestone may acquire the lock first. Emit any earlier milestones in order.
                            while (reportedReleases < completed)
                            {
                                reportedReleases += Math.Min(progressInterval, releases.Count - reportedReleases);
                                _logger.ProgressInfo("Checked catalogue matches for {0} of {1} releases.", reportedReleases, releases.Count);
                            }
                        }
                    }
                }
            });

            watch.Stop();

            if (runSummary != null)
            {
                runSummary.IdentificationMs = watch.ElapsedMilliseconds;
            }

            _logger.Debug($"Track identification for {localTracks.Count} tracks took {watch.ElapsedMilliseconds}ms");

            return releases;
        }

        private static int GetSafeWorkerCount(int configuredWorkers, int itemCount)
        {
            if (itemCount <= 0)
            {
                return 1;
            }

            return Math.Max(1, Math.Min(configuredWorkers, itemCount));
        }

        private List<LocalBook> ToLocalTrack(IEnumerable<BookFile> trackfiles, LocalEdition localRelease)
        {
            var scanned = trackfiles.Join(localRelease.LocalBooks, t => t.Path, l => l.Path, (track, localTrack) => localTrack);
            var toScan = trackfiles.ExceptBy(t => t.Path, scanned, s => s.Path, StringComparer.InvariantCulture);
            var localTracks = scanned.Concat(toScan.Select(x => new LocalBook
            {
                Path = x.Path,
                Size = x.Size,
                Modified = x.Modified,
                FileTrackInfo = _metadataTagService.ReadTags((FileInfoBase)new FileInfo(x.Path)),
                ExistingFile = true,
                AdditionalFile = true,
                Quality = x.Quality
            }))
            .ToList();

            localTracks.ForEach(x => _augmentingService.Augment(x, true));

            return localTracks;
        }

        private void IdentifyRelease(LocalEdition localBookRelease, IdentificationOverrides idOverrides, ImportDecisionMakerConfig config, ImportRunSummary runSummary, IReadOnlyDictionary<LocalBook, string> libraryAuthors)
        {
            if (HasConflictingWorkOrdinal(localBookRelease, idOverrides, config))
            {
                _logger.Debug("Holding {0} because the filename and embedded title give different numbers for the same series", localBookRelease);
                return;
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            var usedRemote = false;
            var taggedBookTitle = GetReliableTaggedBookTitle(localBookRelease);
            var corroboratedAuthors = libraryAuthors == null || taggedBookTitle == null
                ? null
                : localBookRelease.LocalBooks.Select(track => libraryAuthors.GetValueOrDefault(track)).Where(author => author != null).ToHashSet();

            string FindIdentityConflict(Edition edition)
            {
                if (!AllowsGuideMatch(taggedBookTitle, edition, idOverrides.Edition))
                {
                    return "Provider candidates identify a guide for the embedded title. Select the intended work manually.";
                }

                return corroboratedAuthors == null
                    ? null
                    : FindLibraryScanIdentityConflict(localBookRelease, taggedBookTitle, corroboratedAuthors, edition);
            }

            string providerIdentityConflict = null;
            var providerAuthorUnavailable = false;

            bool AllowsLocalEdition(Edition edition)
            {
                var conflict = FindIdentityConflict(edition);
                if ((conflict is MissingNumberedVolumeDetail or MissingAuthoredAudioPartDetail) && idOverrides.Author == null && idOverrides.Book == null)
                {
                    // Keep the explanation without blocking any later exact identifier lookup.
                    localBookRelease.ProviderIdentityConflictDetail = conflict;
                }

                return conflict == null;
            }

            bool AllowsRemoteEdition(Edition edition)
            {
                if (FindIdentityConflict(edition) is { } conflict)
                {
                    if (providerIdentityConflict == null)
                    {
                        providerIdentityConflict = conflict;
                    }
                    else if (providerIdentityConflict != conflict)
                    {
                        providerIdentityConflict = "Provider candidates conflict with this file in multiple ways. Select the intended work manually.";
                    }

                    return false;
                }

                if (!config.AddNewAuthors && !AuthorExistsLocally(edition, config.NewDownload))
                {
                    providerAuthorUnavailable = true;
                    return false;
                }

                return true;
            }

            var localCandidates = _candidateService.GetDbCandidatesFromTags(localBookRelease, idOverrides, config.IncludeExisting)
                .Where(candidate => localBookRelease.LocalBooks.All(track => ImportFormat.IsCompatible(track.Path, candidate.Edition)))
                .Where(candidate => AllowsLocalEdition(candidate.Edition))
                .ToList();

            IEnumerable<CandidateEdition> candidateReleases = localCandidates;

            // Read companion tracks only for eligible editions.
            var allLocalTracks = ToLocalTrack(candidateReleases
                .SelectMany(candidate => GetExistingFiles(candidate, localBookRelease))
                .DistinctBy(x => x.Path), localBookRelease);

            _logger.Debug($"Retrieved {allLocalTracks.Count} possible tracks in {watch.ElapsedMilliseconds}ms");

            var preferredFormat = _configService.EnableDualFormatTracking
                ? GetDominantFormatType(localBookRelease.LocalBooks)
                : (FormatType?)null;

            if (!candidateReleases.Any())
            {
                _logger.Debug("No local candidates found, trying remote");
                candidateReleases = _candidateService.GetRemoteCandidates(localBookRelease, idOverrides, AllowsRemoteEdition, forLibraryScan: !config.NewDownload);

                usedRemote = true;
                _importRunTracker.IncrementRemoteSearches(runSummary);
            }

            GetBestRelease(localBookRelease, candidateReleases, allLocalTracks, out var seenCandidate, preferredFormat);

            if (!seenCandidate)
            {
                if (localBookRelease.IdentificationHoldReason != LibraryImportHoldReason.ConflictingIdentity &&
                    providerIdentityConflict != null && !providerAuthorUnavailable && !config.NewDownload &&
                    idOverrides.Author == null && idOverrides.Book == null && idOverrides.Edition == null)
                {
                    localBookRelease.IdentificationHoldReason = LibraryImportHoldReason.ProviderIdentityConflict;
                    localBookRelease.ProviderIdentityConflictDetail = providerIdentityConflict;
                    localBookRelease.RejectedProviderCandidates = true;

                    if (_logger.IsDebugEnabled)
                    {
                        foreach (var file in localBookRelease.LocalBooks)
                        {
                            _logger.Debug("Import hold ProviderIdentityConflict file={0} detail={1}", LogSanitizer.Sanitize(file.Path), providerIdentityConflict);
                        }
                    }
                }

                // can't find any candidates even after using remote search
                // populate the overrides and return
                foreach (var localTrack in localBookRelease.LocalBooks)
                {
                    localTrack.Edition = ImportFormat.IsCompatible(localTrack.Path, idOverrides.Edition) ? idOverrides.Edition : null;
                    localTrack.Book = idOverrides.Book;
                    localTrack.Author = idOverrides.Author;
                }

                return;
            }

            // If the result isn't great and we haven't tried remote candidates, try looking for remote candidates
            // OpenLibrary may have a better edition of a local book
            if (localBookRelease.Distance.NormalizedDistance() > 0.15 && !usedRemote)
            {
                _logger.Debug("Match not good enough, trying remote candidates");
                candidateReleases = _candidateService.GetRemoteCandidates(localBookRelease, idOverrides, AllowsRemoteEdition, forLibraryScan: !config.NewDownload);

                _importRunTracker.IncrementRemoteSearches(runSummary);
                GetBestRelease(localBookRelease, candidateReleases, allLocalTracks, out _, preferredFormat);
            }

            if (localBookRelease.IdentificationHoldReason == LibraryImportHoldReason.ConflictingIdentity)
            {
                // A conclusive contradiction from a fallback must not restore a weaker earlier match.
                localBookRelease.Edition = null;
                localBookRelease.ExistingTracks = new List<LocalBook>();
                return;
            }

            if (!config.NewDownload && config.IncludeExisting && idOverrides.Edition == null)
            {
                RefineLocalEbookEdition(localBookRelease, localCandidates, allLocalTracks, idOverrides.Author == null && idOverrides.Book == null);

                if (config.Filter == FilterFilesType.None && preferredFormat == FormatType.Audiobook &&
                    idOverrides.Author == null && idOverrides.Book == null)
                {
                    RefineLocalAudiobookEdition(localBookRelease, localCandidates, allLocalTracks);
                }
            }

            _logger.Debug($"Best release found in {watch.ElapsedMilliseconds}ms");

            // If auto-adding authors is enabled and this match would add a new author,
            // verify the match quality meets the threshold before proceeding.
            // This prevents adding authors based on poorly-tagged or misidentified files.
            if (config.AddNewAuthors &&
                localBookRelease.Edition != null &&
                !AuthorExistsLocally(localBookRelease.Edition, config.NewDownload) &&
                localBookRelease.Distance.NormalizedDistance() > AutoAddAuthorDistanceThreshold)
            {
                var edition = localBookRelease.Edition;
                var book = edition.Book?.Value;
                var authorName = book?.AuthorMetadata?.Value?.Name ?? "Unknown";
                var distance = localBookRelease.Distance.NormalizedDistance();
                _logger.Info("Rejecting match: would add author '{0}' but distance {1:F3} exceeds auto-add threshold {2:F2}. " +
                             "Add the author manually if this is correct.",
                             LogSanitizer.Sanitize(authorName),
                             distance,
                             AutoAddAuthorDistanceThreshold);

                if (_logger.IsDebugEnabled)
                {
                    var workId = LogSanitizer.Sanitize(book?.ForeignBookId);
                    var editionId = LogSanitizer.Sanitize(edition.ForeignEditionId);
                    var format = ImportFormat.ForEdition(edition);
                    var releaseIdentifierAgreement = HasNonconflictingEditionIdentifier(localBookRelease.LocalBooks, edition);
                    foreach (var file in localBookRelease.LocalBooks)
                    {
                        _logger.Debug("Import hold LowConfidence file={0} work={1} edition={2} distance={3:F3} threshold={4:F2} candidateFormat={5} releaseIdentifierAgreement={6}",
                            LogSanitizer.Sanitize(file.Path),
                            workId,
                            editionId,
                            distance,
                            AutoAddAuthorDistanceThreshold,
                            format,
                            releaseIdentifierAgreement);
                    }
                }

                // Clear the match to prevent auto-adding a low-confidence author
                localBookRelease.IdentificationHoldReason = LibraryImportHoldReason.LowConfidence;
                localBookRelease.Edition = null;
                localBookRelease.Distance = new Distance();
                localBookRelease.ExistingTracks = new List<LocalBook>();
            }

            if (runSummary != null && localBookRelease.Edition != null)
            {
                _importRunTracker.RecordMatchQuality(runSummary, localBookRelease.Distance.NormalizedDistance());
            }

            localBookRelease.PopulateMatch(config.KeepAllEditions);

            _logger.Debug($"IdentifyRelease done in {watch.ElapsedMilliseconds}ms");
        }

        internal static string CaptureReliableTaggedBookTitle(ParsedTrackInfo tags)
        {
            var bookTitle = tags.BookTitleConfidence >= 0.9 ? ImportDecisionMaker.NormalizeLibraryIdentity(tags.BookTitle) : null;

            // Audio can identify a guide in its track title even when the album names the original work.
            // Require the full base and a guide suffix so ordinary chapter labels do not override the album.
            return bookTitle != null && HasGuideSuffix(tags.Title, bookTitle)
                ? ImportDecisionMaker.NormalizeLibraryIdentity(tags.Title)
                : bookTitle;
        }

        internal static string GetReliableTaggedBookTitle(LocalEdition release)
        {
            var titles = release.LocalBooks.Select(file => file.ReliableTaggedBookTitle)
                .Where(title => title != null)
                .Distinct()
                .Take(2)
                .ToList();
            return titles.Count == 1 ? titles[0] : null;
        }

        internal static (string Author, string Album, string TrackTitle)? CaptureCorroboratedAudioTitle(LocalBook file)
        {
            var tags = file.FileTrackInfo;
            if (!string.Equals(Path.GetExtension(file.Path), ".m4b", StringComparison.OrdinalIgnoreCase) ||
                tags is not { AuthorConfidence: >= 0.9, BookTitleConfidence: >= 0.9, AudioTrackCount: <= 1, DiscNumber: <= 1, DiscCount: <= 1 } ||
                tags.TrackNumbers is not { Length: 1 } || tags.TrackNumbers[0] != 1)
            {
                return null;
            }

            var (author, filenameTitle) = ReadFilenameIdentity(file);
            var album = NormalizeSubtitleNotation(ImportDecisionMaker.NormalizeLibraryIdentity(tags.BookTitle));
            var trackTitle = NormalizeSubtitleNotation(ImportDecisionMaker.NormalizeLibraryIdentity(tags.Title));
            if (author == null || album == null || trackTitle == null ||
                MultipartTrackTitle.IsMatch(trackTitle) || TrackTitleSuffix.IsMatch(trackTitle) ||
                trackTitle != NormalizeSubtitleNotation(ImportDecisionMaker.NormalizeLibraryIdentity(filenameTitle)) ||
                TitlesAgree(trackTitle, album))
            {
                return null;
            }

            return (author, album, trackTitle);
        }

        internal static LocalBook FindCorroboratedAudioTitleConflict(LocalEdition release)
        {
            var edition = release.Edition;
            if (edition?.Book?.Value is not { Id: > 0, AuthorMetadataId: > 0 } book ||
                ImportFormat.ForEdition(edition) != FormatType.Audiobook)
            {
                return null;
            }

            // A catalogue companion is not part of the newly scanned release.
            var file = release.LocalBooks.Where(track => !track.AdditionalFile).ExclusiveOrDefault();
            if (file?.CorroboratedAudioTitle is not { } evidence ||
                !AuthorNameMatches(book.AuthorMetadata?.Value?.Name ?? book.Author?.Value?.Name, evidence.Author))
            {
                return null;
            }

            var bookTitle = ImportDecisionMaker.NormalizeLibraryIdentity(book.Title);
            var editionTitle = ImportDecisionMaker.NormalizeLibraryIdentity(edition.Title);
            return (TitlesAgree(evidence.Album, bookTitle) || TitlesAgree(evidence.Album, editionTitle)) &&
                !TitlesAgree(evidence.TrackTitle, bookTitle) && !TitlesAgree(evidence.TrackTitle, editionTitle) &&
                !HasNonconflictingEditionIdentifier([file], edition)
                ? file
                : null;
        }

        internal static bool HasConflictingWorkOrdinal(LocalEdition release, IdentificationOverrides overrides, ImportDecisionMakerConfig config)
        {
            return !config.NewDownload && overrides.Edition == null && release.LocalBooks.Any(HasConflictingWorkOrdinal);
        }

        private static bool HasConflictingWorkOrdinal(LocalBook track)
        {
            if (track.ReliableTaggedBookTitle == null)
            {
                return false;
            }

            var (_, filename) = ReadFilenameIdentity(track);
            var (tagSeries, tagPosition, _) = ReadWorkOrdinal(track.ReliableTaggedBookTitle);
            var title = ImportDecisionMaker.NormalizeLibraryIdentity(filename);
            var (fileSeries, filePosition, _) = ReadWorkOrdinal(title == null ? null : FileCopySuffix.Replace(title, string.Empty));
            return tagPosition > 0 && filePosition > 0 && tagPosition != filePosition && tagSeries == fileSeries;
        }

        private static (string Series, int Position, bool IsExplicit) ReadWorkOrdinal(string title, string explicitSeries = null)
        {
            if (title == null)
            {
                return default;
            }

            var work = NormalizeSubtitleNotation(TrackTitleSuffix.Replace(title, string.Empty));

            // The other title already names this series and explicitly labels an installment.
            // Only then can text after the installment be treated as a subtitle.
            if (explicitSeries != null && work.Length > explicitSeries.Length && work.StartsWith(explicitSeries, StringComparison.Ordinal))
            {
                var subtitleStart = work.IndexOf(": ", explicitSeries.Length + 1, StringComparison.Ordinal);
                if (subtitleStart >= 0)
                {
                    work = work[..subtitleStart];
                }
            }

            var explicitlyNumbered = ExplicitSeriesVolume.Match(work);
            if (explicitlyNumbered.Success && int.TryParse(explicitlyNumbered.Groups[2].Value, out var explicitPosition))
            {
                return (explicitlyNumbered.Groups[1].Value, explicitPosition, true);
            }

            // Require a complete common stem. Four-digit bare suffixes can be publication years.
            var bare = BareSeriesVolume.Match(work);
            return bare.Success && int.TryParse(bare.Groups[2].Value, out var position)
                ? (bare.Groups[1].Value, position, false)
                : default;
        }

        internal static bool ConflictsWithGuideTitle(string taggedBookTitle, Edition edition, Book book = null)
        {
            return taggedBookTitle != null &&
                (HasGuideSuffix(edition?.Title, taggedBookTitle) ||
                 HasGuideSuffix((book ?? edition?.Book?.Value)?.Title, taggedBookTitle));
        }

        private static bool HasGuideSuffix(string title, string taggedBookTitle)
        {
            var normalized = ImportDecisionMaker.NormalizeLibraryIdentity(title);
            return normalized != null && normalized.StartsWith(taggedBookTitle, StringComparison.Ordinal) &&
                GuideSuffix.IsMatch(normalized.AsSpan(taggedBookTitle.Length));
        }

        private bool AllowsGuideMatch(string taggedBookTitle, Edition candidate, Edition selected)
        {
            if (selected != null &&
                (selected == candidate || (selected.Id > 0 && selected.Id == candidate?.Id) ||
                 (selected.ForeignEditionId.IsNotNullOrWhiteSpace() && selected.ForeignEditionId == candidate?.ForeignEditionId)))
            {
                return true;
            }

            if (ConflictsWithGuideTitle(taggedBookTitle, candidate))
            {
                _logger.Debug("Skipping guide candidate {0} because the embedded title identifies its base work", candidate);
                return false;
            }

            return true;
        }

        private static string ReadCorroboratedFilenameAuthor(LocalBook track)
        {
            var tags = track.FileTrackInfo;
            if (track.ReliableTaggedBookTitle == null || tags == null || tags.AuthorConfidence < 0.9 || track.CalibreId != 0)
            {
                return null;
            }

            var (author, title) = ReadFilenameIdentity(track);
            if (author == null)
            {
                return null;
            }

            var embeddedTitle = NormalizeSubtitleNotation(track.ReliableTaggedBookTitle);
            var filenameTitle = NormalizeSubtitleNotation(ImportDecisionMaker.NormalizeLibraryIdentity(title));
            if (filenameTitle == null ||
                (!IsFullWorkTitle(embeddedTitle, filenameTitle) &&
                 !IsFullWorkTitle(embeddedTitle, FileCopySuffix.Replace(filenameTitle, string.Empty))))
            {
                return null;
            }

            return author;
        }

        private static (string Author, string Title) ReadFilenameIdentity(LocalBook track)
        {
            var filename = Path.GetFileNameWithoutExtension(track.Path);
            var split = filename?.IndexOf(" - ", StringComparison.Ordinal) ?? -1;
            if (split <= 0)
            {
                return (null, filename);
            }

            var author = filename[..split].CleanAuthorName();
            return author.Length > 0 && track.FileTrackInfo?.Authors?.Any(name => AuthorNameMatches(name, author)) == true
                ? (author, filename.Substring(split + 3))
                : (null, filename);
        }

        internal static bool HasConflictingInventaireFilename(LocalBook file, string normalizedTitle)
        {
            var (author, filenameTitle) = ReadFilenameIdentity(file);
            if (author == null)
            {
                return false;
            }

            var taggedTitle = NormalizeSubtitleNotation(normalizedTitle);
            var filenameIdentity = ImportDecisionMaker.NormalizeLibraryIdentity(filenameTitle);

            // Compare complete titles before the fallback strips numbered track suffixes.
            return taggedTitle != NormalizeSubtitleNotation(filenameIdentity) &&
                !TitlesAgree(normalizedTitle, filenameIdentity);
        }

        private static bool AuthorNameMatches(string name, string normalizedAuthor)
        {
            if (name.CleanAuthorName() == normalizedAuthor)
            {
                return true;
            }

            var components = name?.Split(',');
            return components is { Length: 2 } && components.All(component => component.IsNotNullOrWhiteSpace()) &&
                $"{components[1]} {components[0]}".CleanAuthorName() == normalizedAuthor;
        }

        private static string NormalizeSubtitleNotation(string title)
        {
            if (title == null)
            {
                return null;
            }

            // This generic genre label does not identify the work. Preserve every numeral
            // in the remaining title so similarly named installments cannot corroborate one another.
            // A range separator inside an explicit omnibus identifies scope, not a subtitle.
            var withBookRange = OmnibusBookRange.Replace(title, "$1-$2");
            return GenreLine.Replace(SubtitleDelimiter.Replace(withBookRange, ": "), string.Empty);
        }

        private static bool IsFullWorkTitle(string title, string workTitle)
        {
            if (title == workTitle)
            {
                return true;
            }

            var series = NumberedSeriesWork.Match(title);
            return series.Success && series.Groups[1].Value == workTitle;
        }

        private string FindLibraryScanIdentityConflict(LocalEdition release, string taggedTitle, IReadOnlySet<string> corroboratedAuthors, Edition edition)
        {
            var book = edition?.Book?.Value;
            var workTitle = ImportDecisionMaker.NormalizeLibraryIdentity(book?.Title);
            var editionTitle = ImportDecisionMaker.NormalizeLibraryIdentity(edition?.Title);
            if (HasConflictingCandidateOrdinal(taggedTitle, workTitle, editionTitle))
            {
                _logger.Debug("Skipping library scan candidate {0} because it names a different volume of the same series", edition);
                return "Provider candidates name a different volume of the same series. Select the intended work manually.";
            }

            var author = book?.AuthorMetadata?.Value?.Name ?? book?.Author?.Value?.Name;
            var confirmed = NormalizeSubtitleNotation(TrackTitleSuffix.Replace(taggedTitle, string.Empty));
            if (OmitsCorroboratedM4bWorkPart(release, confirmed, workTitle, editionTitle) &&
                corroboratedAuthors.Any(knownAuthor => AuthorNameMatches(author, knownAuthor)) &&
                !HasNonconflictingEditionIdentifier(release.LocalBooks, edition))
            {
                return MissingAuthoredAudioPartDetail;
            }

            if (confirmed.Length > 0 && corroboratedAuthors.Any(knownAuthor => AuthorNameMatches(author, knownAuthor)) &&
                !TitlesAgree(confirmed, workTitle) && !TitlesAgree(confirmed, editionTitle) &&
                !HasNonconflictingEditionIdentifier(release.LocalBooks, edition))
            {
                _logger.Debug("Skipping library scan candidate {0} because its title contradicts the embedded title and filename", edition);

                var volume = ExplicitSeriesVolume.Match(confirmed);
                if (volume.Success &&
                    (volume.Groups[1].Value == NormalizeSubtitleNotation(workTitle) ||
                     volume.Groups[1].Value == NormalizeSubtitleNotation(editionTitle)))
                {
                    return MissingNumberedVolumeDetail;
                }

                return "Provider candidates disagree with the embedded title and filename. Select the intended work manually.";
            }

            return null;
        }

        private static bool OmitsCorroboratedM4bWorkPart(LocalEdition release, string confirmed, string workTitle, string editionTitle)
        {
            if (release.LocalBooks is not { Count: 1 } || workTitle == null || editionTitle == null)
            {
                return false;
            }

            var file = release.LocalBooks[0];
            var tags = file.FileTrackInfo;
            if (file.AdditionalFile || file.Part > 1 ||
                !string.Equals(Path.GetExtension(file.Path), ".m4b", StringComparison.OrdinalIgnoreCase) ||
                tags is not { AudioTrackCount: <= 1, DiscNumber: <= 1, DiscCount: <= 1 } ||
                tags.TrackNumbers is not { Length: 1 } || tags.TrackNumbers[0] != 1)
            {
                return false;
            }

            // The complete part and its subtitle must be present in both embedded titles.
            // An ordinary track label is not independent evidence of a distinct work.
            var part = AuthoredAudioPart.Match(confirmed);
            return part.Success &&
                NormalizeSubtitleNotation(ImportDecisionMaker.NormalizeLibraryIdentity(tags.BookTitle)) == confirmed &&
                NormalizeSubtitleNotation(ImportDecisionMaker.NormalizeLibraryIdentity(tags.Title)) == confirmed &&
                NormalizeSubtitleNotation(workTitle) == part.Groups["work"].Value &&
                NormalizeSubtitleNotation(editionTitle) == part.Groups["work"].Value;
        }

        internal static bool HasConflictingCandidateOrdinal(string taggedTitle, string normalizedWorkTitle, string normalizedEditionTitle)
        {
            if (taggedTitle == null)
            {
                return false;
            }

            var ordinal = ReadWorkOrdinal(taggedTitle);
            return HasDifferentVolume(normalizedWorkTitle, taggedTitle, ordinal) ||
                HasDifferentVolume(normalizedEditionTitle, taggedTitle, ordinal);
        }

        private static bool HasDifferentVolume(string title, string taggedTitle, (string Series, int Position, bool IsExplicit) ordinal)
        {
            var other = ReadWorkOrdinal(title, ordinal.IsExplicit ? ordinal.Series : null);
            if (other.IsExplicit && !ordinal.IsExplicit)
            {
                ordinal = ReadWorkOrdinal(taggedTitle, other.Series);
            }

            return (ordinal.IsExplicit || other.IsExplicit) && ordinal.Position > 0 && other.Position > 0 &&
                other.Position != ordinal.Position && other.Series == ordinal.Series;
        }

        private static bool TitlesAgree(string taggedTitle, string candidateTitle)
        {
            if (candidateTitle == null)
            {
                return false;
            }

            candidateTitle = NormalizeSubtitleNotation(TrackTitleSuffix.Replace(candidateTitle, string.Empty));
            return candidateTitle.Length > 0 &&
                (IsFullWorkTitle(taggedTitle, candidateTitle) || IsFullWorkTitle(candidateTitle, taggedTitle) ||
                 HasSubtitle(taggedTitle, candidateTitle) || HasSubtitle(candidateTitle, taggedTitle));
        }

        private static bool HasSubtitle(string title, string longerTitle)
        {
            if (!longerTitle.StartsWith(title, StringComparison.Ordinal))
            {
                return false;
            }

            var suffix = longerTitle.AsSpan(title.Length).TrimStart();
            return suffix.Length > 1 && suffix[0] is '(' or ':' &&
                !GuideSuffix.IsMatch(suffix) && !DistinctWorkScope.IsMatch(suffix[1..].TrimStart());
        }

        private static bool HasNonconflictingEditionIdentifier(IEnumerable<LocalBook> files, Edition edition)
        {
            var editionIsbn = Isbn.AsIsbn13(edition?.Isbn13);
            var editionAsin = NormalizeAsin(edition?.Asin);
            var match = false;
            foreach (var track in files)
            {
                var tags = track.FileTrackInfo;
                var isbn = tags?.IsbnConfidence >= 0.9 ? Isbn.AsIsbn13(tags.Isbn) : null;
                var asin = tags?.AsinConfidence >= 0.9 ? NormalizeAsin(tags.Asin) : null;
                if ((isbn != null && editionIsbn != null && isbn != editionIsbn) ||
                    (asin != null && editionAsin != null && asin != editionAsin))
                {
                    return false;
                }

                match |= (isbn != null && isbn == editionIsbn) || (asin != null && asin == editionAsin);
            }

            return match;
        }

        private static string NormalizeAsin(string value)
        {
            return value?.Length == 10 && value.All(char.IsAsciiLetterOrDigit) ? value.ToUpperInvariant() : null;
        }

        private void RefineLocalAudiobookEdition(LocalEdition release, List<CandidateEdition> localCandidates, List<LocalBook> diskTracks)
        {
            if (release.LocalBooks.Count != 1 || release.Edition is not { Id: > 0, BookId: > 0, IsEbook: false } selected ||
                ImportFormat.ForEdition(selected) != null || release.Distance.NormalizedDistance() != 0 ||
                selected.Book?.Value is not { Id: > 0, AuthorMetadataId: > 0 } work ||
                work.Id != selected.BookId || work.CanonicalId.IsNullOrWhiteSpace() ||
                !localCandidates.Any(candidate => ReferenceEquals(candidate.Edition, selected)))
            {
                return;
            }

            var track = release.LocalBooks[0];
            var tags = track.FileTrackInfo;
            if (ImportFormat.ForPath(track.Path) != FormatType.Audiobook ||
                (tags.IsbnConfidence >= 0.9 && Isbn.AsIsbn13(tags.Isbn) != null) ||
                (tags.AsinConfidence >= 0.9 && NormalizeAsin(tags.Asin) != null))
            {
                return;
            }

            var matches = localCandidates.Where(candidate =>
                    candidate.Edition.Id > 0 && candidate.Edition.Id != selected.Id && !candidate.Edition.IsEbook &&
                    candidate.Edition.BookId == work.Id && candidate.Edition.Book?.Value is { } siblingWork &&
                    siblingWork.Id == work.Id && siblingWork.CanonicalId == work.CanonicalId && siblingWork.AuthorMetadataId == work.AuthorMetadataId &&
                    ImportFormat.ForEdition(candidate.Edition, requireExplicitFormat: true) == FormatType.Audiobook)
                .DistinctBy(candidate => candidate.Edition.Id)
                .Select(candidate => GetLocalEditionMatch(release, candidate, diskTracks))
                .Where(match => match.Distance.NormalizedDistance() == 0 &&
                    (match.ExtraTracks.Count == 0 || DistanceCalculator.BookDistance(release.LocalBooks, match.Edition).NormalizedDistance() == 0))
                .Take(2)
                .ToList();

            if (matches.Count != 1 ||
                (release.ExistingTracks.Count > 0 && DistanceCalculator.BookDistance(release.LocalBooks, selected).NormalizedDistance() != 0) ||
                _mediaFileService.GetFileWithPath([track.Path]).Any(file => file.EditionId > 0))
            {
                return;
            }

            var best = matches[0];
            release.Edition = best.Edition;
            release.Distance = best.Distance;
            release.ExistingTracks = best.ExtraTracks;
            _logger.Debug("Reusing audiobook edition {0} instead of untyped edition {1} for work {2}", best.Edition.Id, selected.Id, work.Id);
        }

        private void RefineLocalEbookEdition(LocalEdition release, List<CandidateEdition> localCandidates, List<LocalBook> diskTracks, bool allowEpubAsin)
        {
            if (release.LocalBooks.Count != 1 || release.Edition is not { Id: > 0, BookId: > 0 } selected ||
                !localCandidates.Any(candidate => candidate.Edition.Id == selected.Id))
            {
                return;
            }

            var track = release.LocalBooks[0];
            var tags = track.FileTrackInfo;
            var canonicalWork = selected.Book?.Value?.CanonicalId;
            var fileQuality = tags?.Quality?.Quality ?? Quality.Unknown;
            if (canonicalWork.IsNullOrWhiteSpace() ||
                tags?.Quality?.QualityDetectionSource != QualityDetectionSource.TagLib || fileQuality == Quality.Unknown ||
                fileQuality != MediaFileExtensions.GetQualityForExtension(Path.GetExtension(track.Path) ?? string.Empty))
            {
                return;
            }

            if (allowEpubAsin && fileQuality == Quality.EPUB && TryRefineLocalEpubAsin(release, localCandidates, diskTracks))
            {
                return;
            }

            if (GetExplicitEbookQuality(selected) == Quality.Unknown || tags.IsbnConfidence < 0.9 ||
                !Isbn.AreEquivalent(tags.Isbn, selected.Isbn13) || !HasNonconflictingEditionIdentifier(release.LocalBooks, selected))
            {
                return;
            }

            var selectedAsin = NormalizeAsin(selected.Asin);
            var exactMatches = localCandidates.Where(candidate =>
                    candidate.Edition.Id > 0 && candidate.Edition.BookId == selected.BookId &&
                    candidate.Edition.Book?.Value?.CanonicalId == canonicalWork &&
                    GetExplicitEbookQuality(candidate.Edition) == fileQuality &&
                    Isbn.AreEquivalent(tags.Isbn, candidate.Edition.Isbn13) &&
                    (selectedAsin == null || NormalizeAsin(candidate.Edition.Asin) is not { } asin || asin == selectedAsin) &&
                    HasNonconflictingEditionIdentifier(release.LocalBooks, candidate.Edition))
                .DistinctBy(candidate => candidate.Edition.Id)
                .Select(candidate => GetLocalEditionMatch(release, candidate, diskTracks))
                .Where(match => match.Distance.NormalizedDistance() <= release.Distance.NormalizedDistance())
                .OrderBy(match => match.Distance.NormalizedDistance())
                .Take(2)
                .ToList();

            if (exactMatches.Count == 0 || (exactMatches.Count == 1 && exactMatches[0].Edition.Id == selected.Id) ||
                _mediaFileService.GetFileWithPath(new List<string> { track.Path }).Any(file => file.EditionId > 0))
            {
                return;
            }

            if (exactMatches.Count == 2 && exactMatches[0].Distance.NormalizedDistance() == exactMatches[1].Distance.NormalizedDistance())
            {
                release.Edition = null;
                release.IdentificationHoldReason = LibraryImportHoldReason.CompetingEditions;
                return;
            }

            var best = exactMatches[0];
            release.Edition = best.Edition;
            release.Distance = best.Distance;
            release.ExistingTracks = best.ExtraTracks;
        }

        private bool TryRefineLocalEpubAsin(LocalEdition release, List<CandidateEdition> localCandidates, List<LocalBook> diskTracks)
        {
            var track = release.LocalBooks[0];
            var tags = track.FileTrackInfo;
            var selected = release.Edition;
            var canonicalWork = selected.Book.Value.CanonicalId;
            if (tags.AsinConfidence < 0.9 || NormalizeAsin(tags.Asin) is not { } asin ||
                Isbn.AsIsbn13(tags.Isbn) != null || selected.Asin.IsNotNullOrWhiteSpace() ||
                ImportFormat.ForEdition(selected) != FormatType.Ebook)
            {
                return false;
            }

            var matches = localCandidates.Where(candidate =>
                    candidate.Edition.Id > 0 && candidate.Edition.IsEbook &&
                    NormalizeAsin(candidate.Edition.Asin) == asin &&
                    (GetExplicitEbookQuality(candidate.Edition) == Quality.EPUB ||
                     string.Equals(candidate.Edition.Format?.Trim(), "Ebook", StringComparison.OrdinalIgnoreCase)))
                .DistinctBy(candidate => candidate.Edition.Id)
                .Take(2)
                .ToList();
            if (matches.Count != 1 ||
                matches[0].Edition.BookId != selected.BookId ||
                matches[0].Edition.Book?.Value?.CanonicalId != canonicalWork ||
                _mediaFileService.GetFileWithPath(new List<string> { track.Path }).Any(file => file.EditionId > 0))
            {
                return false;
            }

            var match = GetLocalEditionMatch(release, matches[0], diskTracks);
            release.Edition = match.Edition;
            release.Distance = match.Distance;
            release.ExistingTracks = match.ExtraTracks;
            return true;
        }

        private static (Edition Edition, List<LocalBook> ExtraTracks, Distance Distance) GetLocalEditionMatch(
            LocalEdition release, CandidateEdition candidate, List<LocalBook> diskTracks)
        {
            var extraPaths = GetExistingFiles(candidate, release).Select(file => file.Path).ToHashSet();
            var extraTracks = diskTracks.Where(file => extraPaths.Contains(file.Path)).ToList();
            var allTracks = release.LocalBooks.Concat(extraTracks).DistinctBy(file => file.Path).ToList();
            return (candidate.Edition, extraTracks, DistanceCalculator.BookDistance(allTracks, candidate.Edition));
        }

        private static Quality GetExplicitEbookQuality(Edition edition)
        {
            var label = edition.Format?.Trim().TrimStart('.');
            if (!edition.IsEbook || label.IsNullOrWhiteSpace() || ImportFormat.ForEdition(edition) != FormatType.Ebook)
            {
                return Quality.Unknown;
            }

            return MediaFileExtensions.GetQualityForExtension("." + label);
        }

        private void GetBestRelease(LocalEdition localBookRelease, IEnumerable<CandidateEdition> candidateReleases, List<LocalBook> extraTracksOnDisk, out bool seenCandidate, FormatType? preferredFormat = null)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();

            _logger.Debug("Matching {0} track files against candidates", localBookRelease.TrackCount);
            _logger.Trace("Processing files:\n{0}", string.Join("\n", localBookRelease.LocalBooks.Select(x => x.Path)));

            var bestEffectiveDistance = localBookRelease.Edition != null ? localBookRelease.Distance.NormalizedDistance() : 1.0;

            // Apply initial format bias to existing best distance if applicable
            if (preferredFormat.HasValue && localBookRelease.Edition != null)
            {
                var existingFormat = InventaireLibraryWorkSummary.IsTransient(localBookRelease.Edition)
                    ? null
                    : (FormatType?)(localBookRelease.Edition.IsEbook ? FormatType.Ebook : FormatType.Audiobook);
                if (existingFormat == preferredFormat.Value)
                {
                    bestEffectiveDistance -= 0.02;
                }
            }

            seenCandidate = false;

            foreach (var candidateRelease in candidateReleases)
            {
                var release = candidateRelease.Edition;
                if (localBookRelease.LocalBooks.Any(track => !ImportFormat.IsCompatible(track.Path, release)))
                {
                    continue;
                }

                seenCandidate = true;

                _logger.Debug($"Trying Release {release}");
                var rwatch = System.Diagnostics.Stopwatch.StartNew();

                var extraTrackPaths = GetExistingFiles(candidateRelease, localBookRelease).Select(x => x.Path).ToHashSet();
                var extraTracks = extraTracksOnDisk.Where(x => extraTrackPaths.Contains(x.Path)).ToList();
                var allLocalTracks = localBookRelease.LocalBooks.Concat(extraTracks).DistinctBy(x => x.Path).ToList();

                var distance = DistanceCalculator.BookDistance(allLocalTracks, release);
                var currDistance = distance.NormalizedDistance();

                rwatch.Stop();
                _logger.Debug("Release {0} has distance {1} vs best distance {2} [{3}ms]",
                              release,
                              currDistance,
                              bestEffectiveDistance,
                              rwatch.ElapsedMilliseconds);

                // Format preference: small bonus (0.02) for editions matching the
                // file's format type, acting as a tie-breaker when distances are close.
                var effectiveDistance = currDistance;
                if (preferredFormat.HasValue)
                {
                    var editionFormat = InventaireLibraryWorkSummary.IsTransient(release)
                        ? null
                        : (FormatType?)(release.IsEbook ? FormatType.Ebook : FormatType.Audiobook);
                    if (editionFormat == preferredFormat.Value)
                    {
                        effectiveDistance -= 0.02;
                    }
                }

                if (effectiveDistance < bestEffectiveDistance)
                {
                    bestEffectiveDistance = effectiveDistance;
                    localBookRelease.Distance = distance;
                    localBookRelease.Edition = release;
                    localBookRelease.ExistingTracks = extraTracks;
                    if (currDistance == 0.0)
                    {
                        break;
                    }
                }
            }

            watch.Stop();
            _logger.Debug($"Best release: {localBookRelease.Edition} Distance {localBookRelease.Distance.NormalizedDistance()} found in {watch.ElapsedMilliseconds}ms");
        }

        private static IEnumerable<BookFile> GetExistingFiles(CandidateEdition candidate, LocalEdition localRelease)
        {
            var incomingFormat = ImportFormat.ForPath(localRelease.LocalBooks.First().Path);

            return candidate.ExistingFiles.Where(file =>
            {
                var existingFormat = ImportFormat.ForPath(file.Path);
                return file.EditionId == candidate.Edition.Id &&
                    ImportFormat.IsCompatible(file.Path, candidate.Edition) &&
                    (!incomingFormat.HasValue || !existingFormat.HasValue || incomingFormat == existingFormat);
            });
        }

        private bool AuthorExistsLocally(Edition edition, bool newDownload)
        {
            var book = edition?.Book?.Value;

            // Allow candidates already under a persisted work or author.
            if (book?.Id > 0 || (!newDownload && book?.Author?.Value?.Id > 0))
            {
                return true;
            }

            // Allow candidates whose author already exists in the local library,
            // even if this specific book hasn't been added to the bibliography yet.
            var foreignAuthorId = newDownload ? book?.Author?.Value?.ForeignAuthorId : ImportDecisionMaker.GetLibraryAuthorId(book);
            if (!newDownload)
            {
                return CatalogueIdentityRepository.ParseLegacySource(CatalogueEntityKind.Author, foreignAuthorId, null) != null &&
                       _authorService.FindById(foreignAuthorId) is { Id: > 0 };
            }

            if (foreignAuthorId.IsNotNullOrWhiteSpace())
            {
                var localAuthor = _authorService.FindById(foreignAuthorId);
                if (localAuthor != null)
                {
                    return true;
                }
            }

            // Also try matching by author name for providers that may not set ForeignAuthorId
            var authorName = book?.Author?.Value?.Name;
            if (authorName.IsNotNullOrWhiteSpace())
            {
                var localAuthor = _authorService.FindByName(authorName);
                if (localAuthor != null)
                {
                    return true;
                }
            }

            return false;
        }

        private static FormatType? GetDominantFormatType(List<LocalBook> localBooks)
        {
            if (localBooks == null || !localBooks.Any())
            {
                return null;
            }

            var formatTypes = localBooks
                .Where(b => b.Quality?.Quality != null)
                .Select(b => Quality.GetFormatType(b.Quality.Quality))
                .ToList();

            if (!formatTypes.Any())
            {
                return null;
            }

            // If all files share the same format, return that format
            if (formatTypes.All(f => f == formatTypes[0]))
            {
                return formatTypes[0];
            }

            // Mixed format files — no preference
            return null;
        }
    }
}
