using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Abstractions;
using System.Linq;
using NLog;
using NzbDrone.Common;
using NzbDrone.Core.Books;
using NzbDrone.Core.Books.Events;
using NzbDrone.Core.Datastore.Events;
using NzbDrone.Core.DecisionEngine;
using NzbDrone.Core.MediaFiles.BookImport;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.RootFolders;

namespace NzbDrone.Core.MediaFiles
{
    public interface IMediaFileService
    {
        BookFile Add(BookFile bookFile);
        void AddMany(List<BookFile> bookFiles);
        void Update(BookFile bookFile);
        void Update(List<BookFile> bookFiles);
        void UpdateScannedFileInfo(List<BookFile> bookFiles);
        void Delete(BookFile bookFile, DeleteMediaFileReason reason);
        void DeleteMany(List<BookFile> bookFiles, DeleteMediaFileReason reason);
        List<BookFile> GetFilesByAuthor(int authorId);
        List<BookFile> GetFilesByAuthorMetadataId(int authorMetadataId);
        List<BookFile> GetFilesByBook(int bookId);
        List<BookFile> GetFilesByEdition(int editionId);
        List<BookFile> GetUnmappedFiles();
        List<IFileInfo> FilterUnchangedFiles(List<IFileInfo> files, FilterFilesType filter);
        BookFile Get(int id);
        List<BookFile> Get(IEnumerable<int> ids);
        List<BookFile> GetFilesWithBasePath(string path);
        List<BookFile> GetFileWithPath(List<string> path);
        BookFile GetFileWithPath(string path);
        bool TryLinkUnmappedFile(BookFile file, Edition edition);
        bool TryLinkUnmappedAudiobookPart(BookFile file, Edition edition);
        void SetUnmappedReasons(List<BookFile> files);
        bool TryRepairUnsupportedEditionLink(BookFile file, Edition edition);
        void UpdateMediaInfo(List<BookFile> bookFiles);
    }

    public class MediaFileService : IMediaFileService,
        IHandle<AuthorMovedEvent>,
        IHandleAsync<BookDeletedEvent>,
        IHandleAsync<ModelEvent<RootFolder>>
    {
        private readonly IEventAggregator _eventAggregator;
        private readonly IMediaFileRepository _mediaFileRepository;
        private readonly Logger _logger;

        public MediaFileService(IMediaFileRepository mediaFileRepository, IEventAggregator eventAggregator, Logger logger)
        {
            _mediaFileRepository = mediaFileRepository;
            _eventAggregator = eventAggregator;
            _logger = logger;
        }

        public BookFile Add(BookFile bookFile)
        {
            var addedFile = _mediaFileRepository.Insert(bookFile);
            _eventAggregator.PublishEvent(new BookFileAddedEvent(addedFile));
            return addedFile;
        }

        public void AddMany(List<BookFile> bookFiles)
        {
            if (bookFiles == null || bookFiles.Count == 0)
            {
                return;
            }

            // Idempotency guard: skip any file whose Path is already present in the DB.
            // A re-scan (RescanFolders) of a folder that already has imported files would
            // otherwise attempt to re-insert the same Path and abort the whole scan with
            // "UNIQUE constraint failed: BookFiles.Path" (issue #206).
            var existingFiles = _mediaFileRepository.GetFileWithPath(bookFiles.Select(x => x.Path).ToList()) ?? new List<BookFile>();
            var existingPaths = existingFiles
                .Select(x => x.Path)
                .ToHashSet(PathEqualityComparer.Instance);

            var newFiles = bookFiles.Where(x => !existingPaths.Contains(x.Path)).ToList();

            // De-duplicate the input list by Path so that duplicate entries in the
            // caller's list do not cause a UNIQUE constraint violation on insert.
            newFiles = newFiles
                .GroupBy(x => x.Path, PathEqualityComparer.Instance)
                .Select(g => g.First())
                .ToList();

            if (newFiles.Count < bookFiles.Count)
            {
                _logger.Debug("Skipping {0} book file(s) already present in the database during AddMany", bookFiles.Count - newFiles.Count);
            }

            if (newFiles.Count == 0)
            {
                return;
            }

            _mediaFileRepository.InsertMany(newFiles);
            foreach (var addedFile in newFiles)
            {
                _eventAggregator.PublishEvent(new BookFileAddedEvent(addedFile));
            }
        }

        public void Update(BookFile bookFile)
        {
            _mediaFileRepository.Update(bookFile);
        }

        public bool TryLinkUnmappedFile(BookFile file, Edition edition)
        {
            return CompleteUnmappedLink(file, edition, _mediaFileRepository.TryLinkUnmappedFile(file, edition));
        }

        public bool TryLinkUnmappedAudiobookPart(BookFile file, Edition edition)
        {
            return CompleteUnmappedLink(file, edition, _mediaFileRepository.TryLinkUnmappedAudiobookPart(file, edition));
        }

        public void SetUnmappedReasons(List<BookFile> files)
        {
            _mediaFileRepository.SetUnmappedReasons(files);
        }

        public bool TryRepairUnsupportedEditionLink(BookFile file, Edition edition)
        {
            var previous = file.Edition?.Value;
            var format = ImportFormat.ForPath(file.Path);
            if (previous == null || previous.Id <= 0 || previous.Id == edition.Id ||
                previous.BookId == 0 || previous.BookId != edition.BookId ||
                !ImportFormat.NeedsDigitalEdition(previous) || !format.HasValue || ImportFormat.ForEdition(edition) != format ||
                !_mediaFileRepository.TryRepairUnsupportedEditionLink(file, previous, edition))
            {
                return false;
            }

            file.EditionId = edition.Id;
            file.Edition = edition;
            return true;
        }

        public void Update(List<BookFile> bookFiles)
        {
            _mediaFileRepository.UpdateMany(bookFiles);
        }

        public void UpdateScannedFileInfo(List<BookFile> bookFiles)
        {
            _mediaFileRepository.SetFields(bookFiles, file => file.Size, file => file.Modified, file => file.MediaInfo, file => file.Quality);
        }

        public void Delete(BookFile bookFile, DeleteMediaFileReason reason)
        {
            _mediaFileRepository.Delete(bookFile);

            // If the trackfile wasn't mapped to a track, don't publish an event
            if (bookFile.EditionId > 0)
            {
                _eventAggregator.PublishEvent(new BookFileDeletedEvent(bookFile, reason));
            }
        }

        public void DeleteMany(List<BookFile> bookFiles, DeleteMediaFileReason reason)
        {
            _mediaFileRepository.DeleteMany(bookFiles);

            // publish events where trackfile was mapped to a track
            foreach (var bookFile in bookFiles.Where(x => x.EditionId > 0))
            {
                _eventAggregator.PublishEvent(new BookFileDeletedEvent(bookFile, reason));
            }
        }

        public List<IFileInfo> FilterUnchangedFiles(List<IFileInfo> files, FilterFilesType filter)
        {
            if (filter == FilterFilesType.None)
            {
                return files;
            }

            _logger.Debug($"Filtering {files.Count} files for unchanged files");

            var knownFiles = GetFileWithPath(files.Select(x => x.FullName).ToList());
            _logger.Trace($"Got {knownFiles.Count} existing files");

            if (!knownFiles.Any())
            {
                return files;
            }

            var combined = files
                .Join(knownFiles,
                      f => f.FullName,
                      af => af.Path,
                      (f, af) => new { DiskFile = f, DbFile = af },
                      PathEqualityComparer.Instance)
                .ToList();
            _logger.Trace($"Matched paths for {combined.Count} files");

            List<IFileInfo> unwanted = null;
            if (filter == FilterFilesType.Known)
            {
                unwanted = combined
                    .Where(x => HasUnchangedFileInfo(x.DiskFile, x.DbFile))
                    .Select(x => x.DiskFile)
                    .ToList();
                _logger.Trace($"{unwanted.Count} unchanged existing files");
            }
            else if (filter == FilterFilesType.Matched)
            {
                unwanted = combined
                    .Where(x => HasUnchangedFileInfo(x.DiskFile, x.DbFile) &&
                           (x.DbFile.Edition == null || (x.DbFile.Edition.IsLoaded && x.DbFile.Edition.Value != null)))
                    .Select(x => x.DiskFile)
                    .ToList();
                _logger.Trace($"{unwanted.Count} unchanged and matched files");
            }
            else
            {
                throw new ArgumentException("Unrecognised value of FilterFilesType filter");
            }

            return files.Except(unwanted).ToList();
        }

        private static bool CompleteUnmappedLink(BookFile file, Edition edition, bool linked)
        {
            if (!linked)
            {
                return false;
            }

            file.EditionId = edition.Id;
            file.Edition = edition;
            file.UnmappedReason = null;
            return true;
        }

        private static bool HasUnchangedFileInfo(IFileInfo diskFile, BookFile knownFile)
        {
            if (knownFile.UnmappedReason == LibraryImportHoldReason.ReadError)
            {
                return false;
            }

            try
            {
                return diskFile.Length == knownFile.Size &&
                       Math.Abs((diskFile.LastWriteTimeUtc - knownFile.Modified.ToUniversalTime()).TotalSeconds) <= 1;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        public BookFile Get(int id)
        {
            return _mediaFileRepository.Get(id);
        }

        public List<BookFile> Get(IEnumerable<int> ids)
        {
            return _mediaFileRepository.Get(ids).ToList();
        }

        public List<BookFile> GetFilesWithBasePath(string path)
        {
            return _mediaFileRepository.GetFilesWithBasePath(path);
        }

        public List<BookFile> GetFileWithPath(List<string> path)
        {
            return _mediaFileRepository.GetFileWithPath(path);
        }

        public BookFile GetFileWithPath(string path)
        {
            return _mediaFileRepository.GetFileWithPath(path);
        }

        public List<BookFile> GetFilesByAuthor(int authorId)
        {
            return _mediaFileRepository.GetFilesByAuthor(authorId);
        }

        public List<BookFile> GetFilesByAuthorMetadataId(int authorMetadataId)
        {
            return _mediaFileRepository.GetFilesByAuthorMetadataId(authorMetadataId);
        }

        public List<BookFile> GetFilesByBook(int bookId)
        {
            return _mediaFileRepository.GetFilesByBook(bookId);
        }

        public List<BookFile> GetFilesByEdition(int editionId)
        {
            return _mediaFileRepository.GetFilesByEdition(editionId);
        }

        public List<BookFile> GetUnmappedFiles()
        {
            return _mediaFileRepository.GetUnmappedFiles();
        }

        public void UpdateMediaInfo(List<BookFile> bookFiles)
        {
            _mediaFileRepository.SetFields(bookFiles, t => t.MediaInfo);
        }

        public void Handle(AuthorMovedEvent message)
        {
            var files = _mediaFileRepository.GetFilesWithBasePath(message.SourcePath);

            foreach (var file in files)
            {
                var newPath = message.DestinationPath + file.Path.Substring(message.SourcePath.Length);
                file.Path = newPath;
            }

            Update(files);
        }

        public void HandleAsync(BookDeletedEvent message)
        {
            if (message.MediaAlreadyRemoved)
            {
                return;
            }

            if (message.DeleteFiles)
            {
                _mediaFileRepository.DeleteFilesByBook(message.Book.Id);
            }
            else
            {
                _mediaFileRepository.UnlinkFilesByBook(message.Book.Id);
            }
        }

        public void HandleAsync(ModelEvent<RootFolder> message)
        {
            if (message.Action == ModelAction.Deleted)
            {
                var files = GetFilesWithBasePath(message.Model.Path);
                DeleteMany(files, DeleteMediaFileReason.RootFolderRemoved);
            }
        }
    }
}
