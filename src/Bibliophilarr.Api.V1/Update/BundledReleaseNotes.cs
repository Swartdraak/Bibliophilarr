#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Bibliophilarr.Api.V1.Update
{
    public sealed record ReleaseNoteSection
    {
        public string? Title { get; init; }
        required public IReadOnlyList<string> Entries { get; init; }
    }

    public sealed record BundledReleaseNotes
    {
        required public string Version { get; init; }
        public DateOnly? PublishedOn { get; init; }
        required public IReadOnlyList<ReleaseNoteSection> Sections { get; init; }
        public bool Installed { get; init; }
        public DateTime? InstalledOn { get; init; }
    }

    internal static class BundledReleaseArchive
    {
        private static readonly Lazy<IReadOnlyList<BundledReleaseNotes>> Notes = new (Load);

        public static IReadOnlyList<BundledReleaseNotes> Versions => Notes.Value;

        public static string VersionKey(Version version)
        {
            return version.Build < 0 ? version.ToString() : version.ToString(3);
        }

        private static IReadOnlyList<BundledReleaseNotes> Load()
        {
            using var stream = typeof(BundledReleaseArchive).Assembly.GetManifestResourceStream("Bibliophilarr.ReleaseChangelog.md")
                ?? throw new InvalidOperationException("This build does not include the bundled release changelog.");
            using var reader = new StreamReader(stream);
            var releases = Regex.Split(reader.ReadToEnd(), @"(?m)^## \[([^\]\r\n]+)\][^\r\n]*\r?$");
            var notes = new List<(Version Version, BundledReleaseNotes Release)>();
            for (var index = 1; index + 1 < releases.Length; index += 2)
            {
                if (!Version.TryParse(releases[index], out var version) || version.Build < 0 || version.Revision >= 0)
                {
                    continue;
                }

                var content = releases[index + 1];
                var publication = Regex.Match(content, @"(?m)^<!-- Published: (\d{4}-\d{2}-\d{2}) -->\r?$");
                var publishedOn = DateOnly.TryParseExact(publication.Groups[1].Value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                    ? date
                    : (DateOnly?)null;
                if (publication.Success)
                {
                    content = content.Remove(publication.Index, publication.Length);
                }

                var sections = Regex.Split(content, @"(?m)^### ([^\r\n]+)\r?$");
                var release = new List<ReleaseNoteSection>();
                AddSection(release, null, sections[0]);
                for (var section = 1; section + 1 < sections.Length; section += 2)
                {
                    AddSection(release, sections[section], sections[section + 1]);
                }

                notes.Add((version, new BundledReleaseNotes
                {
                    Version = VersionKey(version),
                    PublishedOn = publishedOn,
                    Sections = release
                }));
            }

            return notes.OrderByDescending(note => note.Version).Select(note => note.Release).ToArray();
        }

        private static void AddSection(List<ReleaseNoteSection> sections, string? title, string content)
        {
            var entries = Regex.Split(content.Trim(), @"(?:\r?\n){2,}|\r?\n(?=[*-] )")
                .Select(entry => entry.Trim().TrimStart('-', '*', ' '))
                .Where(entry => entry.Length > 0)
                .ToArray();
            if (entries.Length > 0)
            {
                sections.Add(new ReleaseNoteSection { Title = title, Entries = entries });
            }
        }
    }
}
