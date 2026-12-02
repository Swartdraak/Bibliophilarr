using Dapper;
using FluentAssertions;
using NUnit.Framework;
using NzbDrone.Core.Books;
using NzbDrone.Core.Datastore;
using NzbDrone.Core.Test.Framework;

namespace NzbDrone.Core.Test.BooksTests.Repositories
{
    [TestFixture]
    public class SeriesDescriptionRepositoryFixture : DbTest<SeriesRepository, Series>
    {
        [Test]
        public void should_find_exact_saved_series_with_members_by_title_or_canonical_id()
        {
            var (_, linked, _) = AddLinkedSeries(null);
            var shell = Subject.Insert(new Series { ForeignSeriesId = "hardcover:series:790", Title = linked.Title });

            Subject.FindExactCatalogueSearch("sToReD sErIeS", null).Should().ContainSingle().Which.Id.Should().Be(linked.Id);
            Subject.FindExactCatalogueSearch(null, linked.CanonicalId).Should().ContainSingle().Which.Id.Should().Be(linked.Id);
            Subject.FindExactCatalogueSearch(null, shell.CanonicalId).Should().BeEmpty();
            Subject.FindExactCatalogueSearch("stored", null).Should().BeEmpty();
        }

        [TestCase(null)]
        [TestCase(" \t\n ")]
        public void should_fill_only_the_blank_description_of_the_existing_linked_primary_series(string previous)
        {
            var (author, series, link) = AddLinkedSeries(previous);

            Subject.TryFillHardcoverDescription(author, series, " A verified description ").Should().BeTrue();
            Subject.TryFillHardcoverDescription(author, series, "Stale replacement").Should().BeFalse();

            var saved = Subject.Find(series.Id);
            saved.Description.Should().Be("A verified description");
            saved.Id.Should().Be(series.Id);
            saved.CanonicalId.Should().Be(series.CanonicalId);
            saved.ForeignSeriesId.Should().Be(series.ForeignSeriesId);
            saved.WorkCount.Should().Be(12);
            saved.PrimaryWorkCount.Should().Be(4);
            saved.Title.Should().Be("Stored series");
            var savedLink = saved.LinkItems.Value.Should().ContainSingle().Which;
            savedLink.Id.Should().Be(link.Id);
            savedLink.BookId.Should().Be(link.BookId);
            savedLink.SeriesId.Should().Be(link.SeriesId);
            savedLink.Position.Should().Be(link.Position);
            savedLink.SeriesPosition.Should().Be(link.SeriesPosition);
            savedLink.IsPrimary.Should().BeTrue();
            using var connection = Mocker.Resolve<IMainDatabase>().OpenConnection();
            connection.ExecuteScalar<int>("SELECT COUNT(*) FROM \"SeriesSourceAssociations\"").Should().Be(1);
            connection.ExecuteScalar<int>("SELECT COUNT(*) FROM \"SeriesRouteAliases\"").Should().Be(1);
        }

        [TestCase("series-source")]
        [TestCase("author-source")]
        [TestCase("identity")]
        [TestCase("link")]
        [TestCase("nonblank")]
        public void should_hold_on_stale_authority_link_or_description(string change)
        {
            var (author, series, _) = AddLinkedSeries(null);
            using var connection = Mocker.Resolve<IMainDatabase>().OpenConnection();
            var mutation = change switch
            {
                "series-source" => """UPDATE "SeriesSourceAssociations" SET "Evidence" = 'corroborated-series-membership'""",
                "author-source" => """UPDATE "AuthorSourceAssociations" SET "Evidence" = 'legacy-linked-id'""",
                "identity" => """UPDATE "Series" SET "CanonicalId" = '112233445566475899aabbccddeeff01'""",
                "link" => """DELETE FROM "SeriesBookLink" """,
                _ => """UPDATE "Series" SET "Description" = 'Newer verified description'"""
            };
            connection.Execute(mutation);

            Subject.TryFillHardcoverDescription(author, series, "Stale response").Should().BeFalse();
            Subject.Find(series.Id).Description.Should().Be(change == "nonblank" ? "Newer verified description" : null);
        }

        [TestCase("linked")]
        [TestCase("different work")]
        [TestCase("changed canonical id")]
        [TestCase("changed work source")]
        public void should_require_the_exact_stored_member_for_a_work_scoped_fill(string status)
        {
            var (author, series, link) = AddLinkedSeries(null);
            var witness = Db.All<Book>().Should().ContainSingle().Which;
            using var connection = Mocker.Resolve<IMainDatabase>().OpenConnection();
            if (status == "different work")
            {
                var other = Db.Insert(new Book
                {
                    AuthorMetadataId = author.AuthorMetadataId,
                    ForeignBookId = "hardcover:work:457",
                    TitleSlug = "different-work",
                    Title = "Different work",
                    CleanTitle = "differentwork"
                });
                connection.Execute("""UPDATE "SeriesBookLink" SET "BookId" = @member WHERE "Id" = @link""", new { member = other.Id, link = link.Id });
            }
            else if (status == "changed canonical id")
            {
                connection.Execute("""UPDATE "Books" SET "CanonicalId" = '112233445566475899aabbccddeeff01'""");
            }
            else if (status == "changed work source")
            {
                connection.Execute("""UPDATE "WorkSourceAssociations" SET "Evidence" = 'legacy-linked-id'""");
            }

            var before = Subject.Find(series.Id).LinkItems.Value.Should().ContainSingle().Which;
            var linked = status == "linked";
            Subject.TryFillHardcoverDescription(author, series, "Provider description", witness).Should().Be(linked);

            var saved = Subject.Find(series.Id);
            saved.Description.Should().Be(linked ? "Provider description" : null);
            var after = saved.LinkItems.Value.Should().ContainSingle().Which;
            (after.Id, after.BookId, after.Position).Should().Be((before.Id, before.BookId, before.Position));
        }

        private (Author Author, Series Series, SeriesBookLink Link) AddLinkedSeries(string description)
        {
            var metadata = Db.Insert(new AuthorMetadata
            {
                ForeignAuthorId = "hardcover:author:123",
                TitleSlug = "fixture-author",
                Name = "Fixture Author",
                SortName = "fixture author",
                NameLastFirst = "Author, Fixture",
                SortNameLastFirst = "author, fixture"
            });
            var author = Db.Insert(new Author { AuthorMetadataId = metadata.Id, Metadata = metadata, Path = "Fixture", CleanName = "fixtureauthor" });
            var work = Db.Insert(new Book
            {
                AuthorMetadataId = metadata.Id,
                ForeignBookId = "hardcover:work:456",
                TitleSlug = "fixture-work",
                Title = "Fixture Work",
                CleanTitle = "fixturework"
            });
            var series = Subject.Insert(new Series
            {
                ForeignSeriesId = "hardcover:series:789",
                Title = "Stored series",
                Description = description,
                Numbered = true,
                WorkCount = 12,
                PrimaryWorkCount = 4
            });
            var link = Db.Insert(new SeriesBookLink { BookId = work.Id, SeriesId = series.Id, IsPrimary = true, Position = "3", SeriesPosition = 3 });
            return (author, series, link);
        }
    }
}
