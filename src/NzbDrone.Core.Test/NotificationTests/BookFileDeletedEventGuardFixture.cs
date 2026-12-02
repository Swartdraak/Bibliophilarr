using System.IO;
using System.IO.Abstractions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.Disk;
using NzbDrone.Core.Books;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.MediaFiles;
using NzbDrone.Core.MediaFiles.Events;
using NzbDrone.Core.Notifications;
using NzbDrone.Core.RootFolders;
using NzbDrone.Core.Test.Framework;
using NzbDrone.Test.Common;

namespace NzbDrone.Core.Test.NotificationTests
{
    [TestFixture]
    public class NotificationServiceBookFileDeletedEventGuardFixture : CoreTest<NotificationService>
    {
        [Test]
        public void should_ignore_missing_book_file_payload_without_throwing()
        {
            Assert.DoesNotThrow(() => Subject.Handle(new BookFileDeletedEvent(null, DeleteMediaFileReason.Manual)));
        }

        [Test]
        public void should_skip_deletion_notification_when_the_author_has_already_been_removed()
        {
            var file = new BookFile
            {
                Author = new LazyLoaded<Author>(null),
                Edition = new Edition { Book = new Book { Id = 8 } }
            };

            Assert.DoesNotThrow(() => Subject.Handle(new BookFileDeletedEvent(file, DeleteMediaFileReason.MissingFromDisk)));
            Mocker.GetMock<INotificationFactory>().Verify(factory => factory.OnBookFileDeleteEnabled(), Times.Never());
        }
    }

    [TestFixture]
    public class MediaFileDeletionServiceBookFileDeletedEventGuardFixture : CoreTest<Core.MediaFiles.MediaFileDeletionService>
    {
        [Test]
        public void should_ignore_missing_book_file_payload_without_throwing()
        {
            Assert.DoesNotThrow(() => Subject.Handle(new BookFileDeletedEvent(null, DeleteMediaFileReason.Manual)));
        }

        [TestCase(DeleteMediaFileReason.RootFolderRemoved, true, false, false)]
        [TestCase(DeleteMediaFileReason.Manual, false, false, false)]
        [TestCase(DeleteMediaFileReason.Manual, true, true, false)]
        [TestCase(DeleteMediaFileReason.Manual, true, true, true)]
        public void should_only_remove_an_existing_empty_file_parent_for_media_deletion(
            DeleteMediaFileReason reason, bool exists, bool shouldDelete, bool becameNonEmpty)
        {
            var root = Path.GetFullPath("ebooks");
            var folder = Path.Combine(root, "Author");
            var file = new BookFile
            {
                Path = Path.Combine(folder, "Title.epub"),
                Author = new Author { Path = Path.GetFullPath(Path.Combine("audio", "Author")) }
            };
            var directory = new Mock<IDirectoryInfo>();
            directory.SetupGet(info => info.Exists).Returns(exists);
            if (becameNonEmpty)
            {
                directory.Setup(info => info.Delete(false)).Throws(new IOException("Directory is not empty."));
            }

            Mocker.GetMock<IConfigService>().SetupGet(config => config.DeleteEmptyFolders).Returns(true);
            Mocker.GetMock<IRootFolderService>()
                .Setup(roots => roots.GetBestRootFolder(file.Path))
                .Returns(new RootFolder { Path = root });
            var disk = Mocker.GetMock<IDiskProvider>();
            disk.Setup(d => d.FolderExists(root)).Returns(true);
            disk.Setup(d => d.GetDirectoryInfo(folder)).Returns(directory.Object);
            disk.Setup(d => d.FolderEmpty(folder)).Returns(true);

            Subject.Handle(new BookFileDeletedEvent(file, reason));

            directory.Verify(info => info.Delete(false), shouldDelete ? Times.Once() : Times.Never());
            disk.Verify(d => d.DeleteFolder(It.IsAny<string>(), It.IsAny<bool>()), Times.Never());
            if (becameNonEmpty)
            {
                ExceptionVerification.ExpectedWarns(1);
            }
        }
    }
}
