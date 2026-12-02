using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bibliophilarr.Http;
using Bibliophilarr.Http.Authentication;
using Microsoft.AspNetCore.Mvc;
using NzbDrone.Common.EnvironmentInfo;
using NzbDrone.Core.Update;
using NzbDrone.Core.Update.History;

namespace Bibliophilarr.Api.V1.Update
{
    [V1ApiController]
    [ValidateApiWriteAntiforgery]
    public class UpdateController : Controller
    {
        private readonly IRecentUpdateProvider _recentUpdateProvider;
        private readonly IUpdateHistoryService _updateHistoryService;
        private readonly IPublicReleaseDiscovery _publicReleaseDiscovery;

        public UpdateController(IRecentUpdateProvider recentUpdateProvider, IUpdateHistoryService updateHistoryService, IPublicReleaseDiscovery publicReleaseDiscovery)
        {
            _recentUpdateProvider = recentUpdateProvider;
            _updateHistoryService = updateHistoryService;
            _publicReleaseDiscovery = publicReleaseDiscovery;
        }

        [HttpPost("check")]
        public Task<PublicReleaseCheck> CheckPublicRelease(CancellationToken cancellationToken)
        {
            return _publicReleaseDiscovery.Check(BuildInfo.Version, cancellationToken);
        }

        [HttpGet("bundled")]
        public List<BundledReleaseNotes> GetBundledReleaseHistory()
        {
            var installedVersion = BundledReleaseArchive.VersionKey(BuildInfo.Version);
            var installs = _updateHistoryService.InstalledSince(DateTime.UnixEpoch)
                .GroupBy(update => BundledReleaseArchive.VersionKey(update.Version))
                .ToDictionary(group => group.Key, group => group.Max(update => update.Date));

            return BundledReleaseArchive.Versions.Select(release => release with
            {
                Installed = release.Version == installedVersion,
                InstalledOn = installs.TryGetValue(release.Version, out var date) ? date : null
            }).ToList();
        }

        [HttpGet]
        public List<UpdateResource> GetRecentUpdates()
        {
            var resources = _recentUpdateProvider.GetRecentUpdatePackages()
                                                 .OrderByDescending(u => u.Version)
                                                 .ToResource();

            if (resources.Any())
            {
                var first = resources.First();
                first.Latest = true;

                if (first.Version > BuildInfo.Version)
                {
                    first.Installable = true;
                }

                var installed = resources.SingleOrDefault(r => r.Version == BuildInfo.Version);

                if (installed != null)
                {
                    installed.Installed = true;
                }

                var installDates = _updateHistoryService.InstalledSince(resources.Last().ReleaseDate)
                                                        .DistinctBy(v => v.Version)
                                                        .ToDictionary(v => v.Version);

                foreach (var resource in resources)
                {
                    if (installDates.TryGetValue(resource.Version, out var installDate))
                    {
                        resource.InstalledOn = installDate.Date;
                    }
                }
            }

            return resources;
        }
    }
}
