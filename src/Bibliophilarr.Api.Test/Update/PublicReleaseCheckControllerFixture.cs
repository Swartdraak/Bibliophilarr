using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bibliophilarr.Api.V1.Update;
using FluentAssertions;
using Moq;
using NUnit.Framework;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Core.Update;
using NzbDrone.Core.Update.History;

namespace NzbDrone.Api.Test.Update
{
    [TestFixture]
    public class PublicReleaseCheckControllerFixture
    {
        [Test]
        public void listing_updates_does_not_trigger_the_public_check()
        {
            var recent = new Mock<IRecentUpdateProvider>();
            recent.Setup(service => service.GetRecentUpdatePackages()).Returns(new List<UpdatePackage>());
            var publicDiscovery = new Mock<IPublicReleaseDiscovery>(MockBehavior.Strict);
            var controller = new UpdateController(recent.Object, Mock.Of<IUpdateHistoryService>(), publicDiscovery.Object);

            controller.GetRecentUpdates().Should().BeEmpty();
            publicDiscovery.VerifyNoOtherCalls();
        }

        [Test]
        public void bundled_release_notes_are_available_without_a_remote_request()
        {
            var recent = new Mock<IRecentUpdateProvider>(MockBehavior.Strict);
            var publicDiscovery = new Mock<IPublicReleaseDiscovery>(MockBehavior.Strict);
            var history = new Mock<IUpdateHistoryService>();
            var installedOn = new DateTime(2026, 12, 2, 4, 0, 0, DateTimeKind.Utc);
            history.Setup(service => service.InstalledSince(DateTime.UnixEpoch))
                .Returns(new List<NzbDrone.Core.Update.History.UpdateHistory>
                {
                    new () { Version = new Version(2, 0, 1, 0), Date = installedOn }
                });
            var controller = new UpdateController(recent.Object, history.Object, publicDiscovery.Object);

            var releases = controller.GetBundledReleaseHistory();

            var version201 = releases.Single(release => release.Version == "2.0.1");
            version201.PublishedOn.Should().Be(new DateOnly(2026, 12, 2));
            version201.InstalledOn.Should().Be(installedOn);
            version201.Sections.Single(section => section.Title == "Fixed").Entries.Should().Contain(
                entry => entry.Contains("qBittorrent 5.2"));
            releases.Should().NotContain(release => release.Version == "Unreleased" || release.Version.Contains("-dev"));
            releases.Select(release => Version.Parse(release.Version)).Should().BeInDescendingOrder();
            recent.VerifyNoOtherCalls();
            publicDiscovery.VerifyNoOtherCalls();
        }

        [Test]
        public async Task explicit_public_check_bypasses_installable_packages()
        {
            var recent = new Mock<IRecentUpdateProvider>(MockBehavior.Strict);
            var result = new PublicReleaseCheck(PublicReleaseCheckStatus.Available, BuildInfo.Version.ToString(), "99.0.0");
            var publicDiscovery = new Mock<IPublicReleaseDiscovery>();
            publicDiscovery.Setup(service => service.Check(It.IsAny<Version>(), It.IsAny<CancellationToken>())).ReturnsAsync(result);
            var controller = new UpdateController(recent.Object, Mock.Of<IUpdateHistoryService>(), publicDiscovery.Object);

            (await controller.CheckPublicRelease(CancellationToken.None)).Should().Be(result);
            publicDiscovery.Verify(service => service.Check(BuildInfo.Version, CancellationToken.None), Times.Once);
            recent.VerifyNoOtherCalls();
        }
    }
}
