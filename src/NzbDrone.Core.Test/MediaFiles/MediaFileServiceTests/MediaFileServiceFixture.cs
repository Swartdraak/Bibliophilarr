using System.Collections.Generic;
using System.Linq;
using FizzWare.NBuilder;
using Moq;
using NUnit.Framework;
using NzbDrone.Core.Books;
using NzbDrone.Core.Datastore.Events;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Messaging.Events;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.MediaFiles.TrackFileMovingServiceTests
{
    [TestFixture]
    public class MediaFileServiceFixture : CoreTest<MediaFileService>
    {
        private Book _book;
        private List<BookFile> _trackFiles;

        [SetUp]
        public void Setup()
        {
            _book = Builder<Book>.CreateNew()
                         .Build();

            _trackFiles = Builder<BookFile>.CreateListOfSize(3)
                                               .TheFirst(2)
                                               .With(f => f.EditionId = _book.Id)
                                               .TheNext(1)
                                               .With(f => f.EditionId = 0)
                                               .Build()
                                               .Select((f, i) =>
                                               {
                                                   f.Path = $"/C/Test/Music/Author/file{i}.m4b";
                                                   return f;
                                               })
                                               .ToList();
        }

        [Test]
        public void should_throw_trackFileDeletedEvent_for_each_mapped_track_on_deletemany()
        {
            Subject.DeleteMany(_trackFiles, DeleteMediaFileReason.Manual);

            VerifyEventPublished<BookFileDeletedEvent>(Times.Exactly(2));
        }

        [Test]
        public void should_throw_trackFileDeletedEvent_for_mapped_track_on_delete()
        {
            Subject.Delete(_trackFiles[0], DeleteMediaFileReason.Manual);

            VerifyEventPublished<BookFileDeletedEvent>(Times.Once());
        }

        [Test]
        public void should_distinguish_root_removal_from_a_media_delete()
        {
            var root = new RootFolder { Id = 1, Path = "/C/Test/Music" };
            Mocker.GetMock<IMediaFileRepository>()
                .Setup(repository => repository.GetFilesWithBasePath(root.Path))
                .Returns(_trackFiles);

            Subject.HandleAsync(new ModelEvent<RootFolder>(root, ModelAction.Deleted));

            Mocker.GetMock<IMediaFileRepository>().Verify(repository => repository.DeleteMany(_trackFiles), Times.Once());
            Mocker.GetMock<IEventAggregator>().Verify(aggregator => aggregator.PublishEvent(
                It.Is<BookFileDeletedEvent>(message => message.Reason == DeleteMediaFileReason.RootFolderRemoved)), Times.Exactly(2));
        }

        [Test]
        public void should_throw_trackFileAddedEvent_for_each_track_added_on_addmany()
        {
            Subject.AddMany(_trackFiles);

            VerifyEventPublished<BookFileAddedEvent>(Times.Exactly(3));
        }

        [Test]
        public void should_throw_trackFileAddedEvent_for_track_added()
        {
            Subject.Add(_trackFiles[0]);

            VerifyEventPublished<BookFileAddedEvent>(Times.Once());
        }

        [Test]
        public void should_skip_files_already_present_in_db_on_addmany()
        {
            var existingFile = _trackFiles[0];

            Mocker.GetMock<IMediaFileRepository>()
                .Setup(r => r.GetFileWithPath(It.IsAny<List<string>>()))
                .Returns(new List<BookFile> { existingFile });

            Subject.AddMany(_trackFiles);

            // Only the 2 files whose Path is NOT in the DB should be added.
            VerifyEventPublished<BookFileAddedEvent>(Times.Exactly(2));
        }

        [Test]
        public void should_not_insert_any_file_when_all_paths_already_exist_on_addmany()
        {
            Mocker.GetMock<IMediaFileRepository>()
                .Setup(r => r.GetFileWithPath(It.IsAny<List<string>>()))
                .Returns(_trackFiles);

            Subject.AddMany(_trackFiles);

            VerifyEventPublished<BookFileAddedEvent>(Times.Never());
        }

        [Test]
        public void should_insert_all_files_when_no_paths_exist_on_addmany()
        {
            Mocker.GetMock<IMediaFileRepository>()
                .Setup(r => r.GetFileWithPath(It.IsAny<List<string>>()))
                .Returns(new List<BookFile>());

            Subject.AddMany(_trackFiles);

            VerifyEventPublished<BookFileAddedEvent>(Times.Exactly(3));
        }
    }
}
