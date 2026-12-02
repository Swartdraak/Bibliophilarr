using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;
using NzbDrone.Common.Extensions;
using NzbDrone.Common.Http;
using NzbDrone.Common.Serializer;
using NzbDrone.Core.Books;
using NzbDrone.Core.Configuration;
using NzbDrone.Core.Exceptions;
using NzbDrone.Core.MediaCover;

namespace NzbDrone.Core.MetadataSource.Hardcover
{
    /// <summary>
    /// Metadata provider backed by the Hardcover GraphQL API (https://hardcover.app).
    /// Supports author/book search, author detail retrieval, book info lookup, and
    /// ISBN/ASIN resolution. Requires a Hardcover API token configured via the UI
    /// or the BIBLIOPHILARR_HARDCOVER_API_TOKEN environment variable.
    ///
    /// GraphQL responses are mapped to the internal Book/Author/AuthorMetadata models
    /// through MapAuthorSearchResult, MapBook, and MapEdition helper methods.
    /// </summary>
    public class HardcoverFallbackSearchProvider :
        IBookSearchFallbackProvider,
        IMetadataProvider,
        IProvideBookInfo,
        IProvideAuthorInfo,
        IProvideAuthorProfileMetadata,
        IProvideSeriesBooks,
        IVerifyAuthorWork,
        IProvideLibraryAudiobookByAsin,
        ISearchForNewBook,
        ISearchForNewAuthor,
        ISearchForNewSeries,
        ISearchForNewEntity
    {
        internal const string ProviderEditionIdPrefix = "hardcover:source-edition:";

        private const string HardcoverProviderName = "Hardcover";
        private const string SeriesIdPrefix = "hardcover:series:";
        private const string EbookFormat = "Ebook";
        private const string AudiobookFormat = "Audiobook";

        private const string Endpoint = "https://api.hardcover.app/v1/graphql";
        private const string HardcoverApiTokenEnvironmentVariable = "BIBLIOPHILARR_HARDCOVER_API_TOKEN";

        // Hardcover API default page sizes — aligned with their typical result limits.
        private const int SearchPageSize = 20;
        private const int SeriesBooksPageSize = 50;
        private const int SeriesBooksMaximumPages = 20;
        private const int SeriesBooksMaximumMemberships = SeriesBooksPageSize * SeriesBooksMaximumPages;
        private const int AuthorPageSize = 40;
        private const int AuthorContributionsPageSize = 100;
        private const int AuthorSeriesMembershipLimit = 500;
        private const int OriginalBookMappingLimit = 21;

        // After this many consecutive deterministic errors (e.g. 400 Bad Request from
        // malformed queries), suppress further searches for the cooldown period to avoid
        // hammering the API with known-bad requests.
        private const int DeterministicErrorThreshold = 3;
        private static readonly TimeSpan DeterministicErrorCooldown = TimeSpan.FromMinutes(15);

        private readonly IConfigService _configService;
        private readonly IHttpClient _httpClient;
        private readonly Logger _logger;

        private int _consecutiveDeterministicSearchErrors;
        private DateTime? _deterministicSearchCooldownUntilUtc;

        public HardcoverFallbackSearchProvider(IConfigService configService, IHttpClient httpClient, Logger logger)
        {
            _configService = configService;
            _httpClient = httpClient;
            _logger = logger;
        }

        public string ProviderName => HardcoverProviderName;

        public int Priority => 1;

        public bool IsEnabled => _configService.EnableHardcoverFallback && HasConfiguredToken();

        public bool IsFallbackEnabled => IsEnabled;

        public bool SupportsAuthorSearch => true;

        public bool SupportsBookSearch => true;

        public bool SupportsIsbnLookup => true;

        public bool SupportsSeriesInfo => true;

        public bool SupportsCoverImages => true;

        public ProviderRateLimitInfo RateLimitInfo => new ProviderRateLimitInfo
        {
            MaxRequests = 60,
            TimeWindow = TimeSpan.FromMinutes(1),
            SupportsAuthentication = true
        };

        public List<Book> Search(string title, string author)
        {
            if (!IsEnabled)
            {
                _logger.Trace("HardcoverProvider.Search skipped because provider is disabled.");
                return new List<Book>();
            }

            var queryText = BuildSearchQuery(title, author);
            if (queryText.IsNullOrWhiteSpace())
            {
                _logger.Trace("HardcoverProvider.Search skipped because query was empty.");
                return new List<Book>();
            }

            _logger.Trace("HardcoverProvider.Search: title='{0}', author='{1}'", title, author);
            return SearchBooks(queryText, 10);
        }

        public List<Book> SearchForNewBook(string title, string author, bool getAllEditions = true)
        {
            var queryText = BuildSearchQuery(title, author);
            if (queryText.IsNullOrWhiteSpace())
            {
                _logger.Trace("HardcoverProvider.SearchForNewBook skipped because query was empty.");
                return new List<Book>();
            }

            _logger.Trace("HardcoverProvider.SearchForNewBook: title='{0}', author='{1}', getAllEditions={2}", title, author, getAllEditions);
            return SearchBooks(queryText, SearchPageSize);
        }

        public string GetVerifiedAuthorWorkTitle(string authorId, string workId, string isbn)
        {
            var work = CatalogueIdentityRepository.NormalizeSource(CatalogueEntityKind.Work, "Hardcover", workId, null);
            var canonicalIsbn = Isbn.AsIsbn13(isbn);
            if (!TryParseNumericHardcoverAuthorId(authorId, out var authority) ||
                !int.TryParse(work?.ProviderId, out var workNumber) ||
                canonicalIsbn == null || !_configService.EnableHardcoverFallback || !TryResolveToken(out var token, out _))
            {
                return null;
            }

            var configuredTimeout = _configService.HardcoverRequestTimeoutSeconds;
            var request = new HttpRequest(Endpoint, HttpAccept.Json)
            {
                Method = HttpMethod.Post,
                RateLimit = TimeSpan.FromMilliseconds(1250),
                RateLimitKey = ProviderName,
                RequestTimeout = TimeSpan.FromSeconds(configuredTimeout > 0 ? configuredTimeout : Math.Max(5, _configService.MetadataProviderTimeoutSeconds))
            };
            request.Headers.ContentType = "application/json; charset=utf-8";
            request.Headers["authorization"] = $"Bearer {token}";
            request.SetContent(new
            {
                query = @"query AuthorWorkIdentity($work: Int!, $isbn: String!) {
                    books(where: {id: {_eq: $work}}) {
                        id title
                        editions(where: {isbn_13: {_eq: $isbn}}, limit: 2) { id isbn_13 }
                        contributions(where: {contributable_type: {_eq: ""Book""}}, limit: 16, order_by: {id: asc}) {
                            author_id contribution contributor_role { name }
                        }
                    }
                }",
                variables = new { work = workNumber, isbn = canonicalIsbn }
            }.ToJson());

            var data = _httpClient.Post<JObject>(request)?.Resource;
            var books = data?.SelectToken("data.books") as JArray;
            var book = books?.Count == 1 ? books[0] : null;
            var editions = book?["editions"] as JArray;
            var credits = book?["contributions"] as JArray;
            if (data?["errors"]?.HasValues == true || book?.Value<int?>("id") != workNumber ||
                editions?.Count != 1 || editions[0]?.Value<int?>("id") is not > 0 ||
                !Isbn.AreEquivalent(editions[0].Value<string>("isbn_13"), canonicalIsbn) ||
                credits == null || credits.Count == 0 || credits.Count >= 16)
            {
                return null;
            }

            // Contributor lists can include translators, narrators, and cover artists. Do
            // not use the requested author or the first cached credit as proof of authorship.
            var roles = credits.Select(credit => (Author: credit.Value<int?>("author_id"), Role: ReadContributionRole(credit))).ToList();
            if (roles.Any(role => role.Author is not > 0 || role.Role.IsNullOrWhiteSpace()))
            {
                return null;
            }

            var authors = roles.Where(role => string.Equals(role.Role.Trim(), "Author", StringComparison.OrdinalIgnoreCase))
                .Select(role => role.Author).Distinct().ToList();
            return authors.Count == 1 && authors[0] == authority ? book.Value<string>("title") : null;
        }

        private static string ReadContributionRole(JToken credit)
        {
            return (credit.SelectToken("contributor_role.name")?.Value<string>() ?? credit.Value<string>("contribution"))?.Trim();
        }

        public List<Book> SearchByIsbn(string isbn)
        {
            if (isbn.IsNullOrWhiteSpace())
            {
                _logger.Trace("HardcoverProvider.SearchByIsbn skipped because ISBN was empty.");
                return new List<Book>();
            }

            _logger.Trace("Hardcover ISBN lookup.");
            return SearchBooks(isbn.Trim(), SearchPageSize);
        }

        public List<Book> SearchByAsin(string asin)
        {
            if (asin.IsNullOrWhiteSpace())
            {
                _logger.Trace("HardcoverProvider.SearchByAsin skipped because ASIN was empty.");
                return new List<Book>();
            }

            _logger.Trace("HardcoverProvider.SearchByAsin: {0}", asin);
            return SearchBooks(asin.Trim(), SearchPageSize);
        }

        public Book FindLibraryAudiobookByAsin(string asin)
        {
            asin = asin?.Trim().ToUpperInvariant();
            if (asin?.Length != 10 || !asin.StartsWith("B0", StringComparison.Ordinal) ||
                !asin.All(char.IsAsciiLetterOrDigit) || !_configService.EnableHardcoverFallback ||
                !TryResolveToken(out var token, out _) || IsDeterministicErrorCooldownActive(out _))
            {
                return null;
            }

            var request = CreateSearchRequest(token, new
            {
                query = """
                    query FindLibraryAudiobookByAsin($asin: String!) {
                        editions(where: {asin: {_eq: $asin}, reading_format_id: {_eq: 2}}, limit: 2, order_by: {id: asc}) {
                            id
                            book_id
                            asin
                            reading_format_id
                            edition_format
                            physical_format
                            isbn_13
                            cached_image
                            book {
                                id
                                title
                                book_status_id
                                description
                                cached_image
                                contributions(where: {contributable_type: {_eq: "Book"}}, limit: 16, order_by: {id: asc}) {
                                    contributable_id
                                    contributable_type
                                    author_id
                                    contribution
                                    contributor_role { name }
                                    author { id name }
                                }
                            }
                        }
                    }
                    """,
                variables = new { asin }
            }.ToJson());

            var data = _httpClient.Post<JObject>(request)?.Resource;
            var errors = data?["errors"];
            if ((errors != null && errors is not JArray { Count: 0 }) ||
                data?.SelectToken("data.editions") is not JArray { Count: 1 } results ||
                results[0] is not JObject edition ||
                ReadPositiveId(edition["id"]) == null ||
                ReadPositiveId(edition["book_id"]) is not int bookId ||
                edition["asin"] is not JValue { Type: JTokenType.String } ||
                !string.Equals(edition.Value<string>("asin"), asin, StringComparison.OrdinalIgnoreCase) ||
                ReadPositiveId(edition["reading_format_id"]) != 2 ||
                !IsOptionalString(edition["edition_format"]) || !IsOptionalString(edition["physical_format"]) ||
                !IsOptionalString(edition["isbn_13"]) || ResolveEditionFormat(edition) != AudiobookFormat ||
                edition["book"] is not JObject parent || ReadPositiveId(parent["id"]) != bookId ||
                ReadPositiveId(parent["book_status_id"]) != 1 ||
                parent["title"] is not JValue { Type: JTokenType.String } ||
                parent.Value<string>("title").IsNullOrWhiteSpace() ||
                ReadVerifiedBookAuthor(parent["contributions"], bookId) is not { } author)
            {
                return null;
            }

            return MapDirectBookResult(parent, edition, author);
        }

        private static (int Id, string Name)? ReadVerifiedBookAuthor(JToken contributions, int bookId)
        {
            if (contributions is not JArray { Count: > 0 and < 16 } rows)
            {
                return null;
            }

            (int Id, string Name)? author = null;
            foreach (var row in rows)
            {
                if (row is not JObject credit || ReadPositiveId(credit["contributable_id"]) != bookId ||
                    credit["contributable_type"] is not JValue { Type: JTokenType.String } ||
                    credit.Value<string>("contributable_type") != "Book" ||
                    ReadPositiveId(credit["author_id"]) is not int authorId)
                {
                    return null;
                }

                var roleEntry = credit["contributor_role"];
                if (roleEntry?.Type is not null and not JTokenType.Null and not JTokenType.Object ||
                    !IsOptionalString((roleEntry as JObject)?["name"]) || !IsOptionalString(credit["contribution"]))
                {
                    return null;
                }

                var role = ReadContributionRole(credit);
                if (role.IsNullOrWhiteSpace())
                {
                    return null;
                }

                if (!string.Equals(role, "Author", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (author.HasValue ||
                    credit["author"] is not JObject entry || ReadPositiveId(entry["id"]) != authorId ||
                    entry["name"] is not JValue { Type: JTokenType.String } ||
                    entry.Value<string>("name").IsNullOrWhiteSpace())
                {
                    return null;
                }

                author = (authorId, entry.Value<string>("name").Trim());
            }

            return author;
        }

        private static bool IsOptionalString(JToken token)
        {
            return token == null || token.Type is JTokenType.Null or JTokenType.String;
        }

        private static int? ReadPositiveId(JToken token)
        {
            return token?.Type == JTokenType.Integer &&
                   int.TryParse(token.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value > 0
                ? value
                : null;
        }

        public List<Book> SearchByExternalId(string idType, string id)
        {
            if (idType.IsNullOrWhiteSpace() || id.IsNullOrWhiteSpace())
            {
                _logger.Trace("HardcoverProvider.SearchByExternalId skipped because idType or id was empty.");
                return new List<Book>();
            }

            var normalized = idType.Trim().ToLowerInvariant();
            _logger.Trace("HardcoverProvider.SearchByExternalId: idType='{0}', id='{1}'", normalized, id);
            if (normalized == "isbn")
            {
                return SearchByIsbn(id);
            }

            if (normalized == "asin")
            {
                return SearchByAsin(id);
            }

            if (normalized == "hardcover" || normalized == "work")
            {
                var lookup = SearchBooks(BuildScopedQueryFromBookId(id), SearchPageSize);
                var requestedId = NormalizeHardcoverBookToken(id);

                return lookup
                    .Where(x => string.Equals(ExtractBookToken(x.ForeignBookId), requestedId, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            return new List<Book>();
        }

        public Tuple<string, Book, List<AuthorMetadata>> GetBookInfo(string foreignBookId)
        {
            _logger.Debug("HardcoverProvider.GetBookInfo: {0}", foreignBookId);

            var requestedId = NormalizeHardcoverBookToken(foreignBookId);
            if (requestedId.IsNullOrWhiteSpace())
            {
                throw new BookNotFoundException(foreignBookId);
            }

            // Try direct work ID lookup first (numeric IDs only)
            if (int.TryParse(requestedId, out var numericId))
            {
                var directResult = FetchBookByWorkId(numericId);
                if (directResult != null)
                {
                    var metadata = directResult.AuthorMetadata?.Value;
                    var metadataList = metadata != null ? new List<AuthorMetadata> { metadata } : new List<AuthorMetadata>();
                    return Tuple.Create(metadata?.ForeignAuthorId ?? "hardcover:author:unknown", directResult, metadataList);
                }
            }

            // Fallback to text search
            var books = SearchBooks(BuildScopedQueryFromBookId(requestedId), SearchPageSize, requestedId);
            var book = books.FirstOrDefault(x => string.Equals(ExtractBookToken(x.ForeignBookId), requestedId, StringComparison.OrdinalIgnoreCase));

            if (book == null)
            {
                throw new BookNotFoundException(foreignBookId);
            }

            var meta = book.AuthorMetadata?.Value;
            var metaList = meta != null ? new List<AuthorMetadata> { meta } : new List<AuthorMetadata>();

            return Tuple.Create(meta?.ForeignAuthorId ?? "hardcover:author:unknown", book, metaList);
        }

        public AuthorMetadata GetAuthorProfileMetadata(string authorId)
        {
            if (!TryParseNumericHardcoverAuthorId(authorId, out var number) || authorId != BuildHardcoverAuthorId(number) ||
                !TryResolveToken(out var token, out _))
            {
                return null;
            }

            var content = new
            {
                query = @"query GetAuthorProfile($id: Int!) {
                    authors(where: {id: {_eq: $id}}, limit: 2) {
                        id
                        bio
                        image { url }
                    }
                }",
                variables = new { id = number }
            }.ToJson();
            var data = _httpClient.Post<JObject>(CreateSearchRequest(token, content))?.Resource;
            var authors = data?.SelectToken("data.authors") as JArray;
            if (data?["errors"]?.HasValues == true || authors?.Count != 1 || authors[0] is not JObject author ||
                author["id"]?.Type != JTokenType.Integer || author["id"].ToString(Formatting.None) != number.ToString(CultureInfo.InvariantCulture))
            {
                return null;
            }

            var metadata = new AuthorMetadata
            {
                ForeignAuthorId = authorId,
                Overview = author["bio"]?.Type == JTokenType.String ? author.Value<string>("bio")?.Trim() : null,
                Images = new List<MediaCover.MediaCover>()
            };
            var imageUrl = author.SelectToken("image.url");
            if (imageUrl?.Type == JTokenType.String && Uri.TryCreate(imageUrl.Value<string>(), UriKind.Absolute, out var portrait) &&
                (portrait.Scheme == Uri.UriSchemeHttps || portrait.Scheme == Uri.UriSchemeHttp) && string.IsNullOrEmpty(portrait.UserInfo))
            {
                metadata.Images.Add(new MediaCover.MediaCover(MediaCoverTypes.Poster, portrait.AbsoluteUri)
                {
                    RemoteUrl = portrait.AbsoluteUri,
                    SourceProvider = ProviderName,
                    SourceId = authorId
                });
            }

            return metadata;
        }

        public Author GetAuthorInfo(string foreignAuthorId, bool useCache = true)
        {
            _logger.Debug("HardcoverProvider.GetAuthorInfo: {0}", foreignAuthorId);

            List<Book> books;
            string authorImageUrl;
            int hardcoverAuthorId;
            string authorSlug;
            string authorName;
            string authorBiography;

            // If the ForeignAuthorId already contains a numeric Hardcover ID,
            // fetch directly by ID (skip the name search step).
            if (TryParseNumericHardcoverAuthorId(foreignAuthorId, out var parsedNumericId))
            {
                books = FetchAuthorBooksById(parsedNumericId, out authorImageUrl, out authorSlug, out authorName, out authorBiography);
                hardcoverAuthorId = parsedNumericId;

                if (authorName.IsNullOrWhiteSpace())
                {
                    authorName = foreignAuthorId;
                }
            }
            else
            {
                authorName = DecodeAuthorToken(foreignAuthorId);
                if (authorName.IsNullOrWhiteSpace())
                {
                    throw new AuthorNotFoundException(foreignAuthorId);
                }

                // Prefer author-specific search first (gets more books + author image)
                books = FetchAuthorBooks(authorName, out authorImageUrl, out hardcoverAuthorId, out authorSlug, out authorBiography);
            }

            // A bounded name search cannot replace the bibliography for a known numeric owner.
            if (hardcoverAuthorId <= 0 && books.Count == 0 && authorName.IsNotNullOrWhiteSpace() && !int.TryParse(authorName, out _))
            {
                _logger.Debug("Author-specific search found no results for '{0}', trying book search.", authorName);
                books = SearchBooks(authorName.Trim(), AuthorPageSize)
                    .Where(x => IsMatchingAuthor(x.AuthorMetadata?.Value?.Name, authorName))
                    .DistinctBy(x => x.ForeignBookId)
                    .ToList();
            }

            if (!books.Any())
            {
                throw new AuthorNotFoundException(foreignAuthorId);
            }

            var metadata = new AuthorMetadata { Overview = authorBiography };

            // Use numeric Hardcover author ID when available for stable identification
            metadata.ForeignAuthorId = hardcoverAuthorId > 0
                ? BuildHardcoverAuthorId(hardcoverAuthorId)
                : BuildHardcoverAuthorId(authorName);
            metadata.TitleSlug = metadata.ForeignAuthorId.ToUrlSlug();
            metadata.Name = authorName;
            metadata.SortName = authorName.ToLowerInvariant();
            metadata.NameLastFirst = authorName.ToLastFirst();
            metadata.SortNameLastFirst = metadata.NameLastFirst.ToLowerInvariant();

            // Set author links
            var authorLinks = new List<Links>();
            if (authorSlug.IsNotNullOrWhiteSpace())
            {
                authorLinks.Add(new Links { Name = "Hardcover", Url = $"https://hardcover.app/authors/{authorSlug}" });
            }

            metadata.Links = authorLinks;

            // Set author image if available
            if (authorImageUrl.IsNotNullOrWhiteSpace() && (metadata.Images == null || !metadata.Images.Any()))
            {
                metadata.Images = new List<MediaCover.MediaCover>
                {
                    new MediaCover.MediaCover(MediaCoverTypes.Poster, authorImageUrl)
                    {
                        RemoteUrl = authorImageUrl,
                        SourceProvider = ProviderName,
                        SourceId = hardcoverAuthorId > 0 ? metadata.ForeignAuthorId : null
                    }
                };
            }

            foreach (var book in books)
            {
                book.AuthorMetadata = metadata;
                if (book.Author?.Value != null)
                {
                    book.Author.Value.Metadata = metadata;
                    book.Author.Value.AuthorMetadataId = metadata.Id;
                }
            }

            var authorSeries = hardcoverAuthorId > 0 ? FetchAuthorSeries(hardcoverAuthorId, books) : null;
            var seriesComplete = authorSeries != null;
            if (seriesComplete)
            {
                FillMissingSeriesDescriptions(authorSeries, books);
            }

            authorSeries ??= BuildAuthorSeries(books);

            _logger.Debug("GetAuthorInfo: {0} books, {1} series for '{2}'", books.Count, authorSeries.Count, authorName);

            return new Author
            {
                Metadata = metadata,
                CleanName = Parser.Parser.CleanAuthorName(authorName),
                Books = books,
                Series = authorSeries,
                RemoteSeriesComplete = seriesComplete
            };
        }

        public HashSet<string> GetChangedAuthors(DateTime startTime)
        {
            return null;
        }

        public List<Author> SearchForNewAuthor(string title)
        {
            if (title.IsNullOrWhiteSpace())
            {
                _logger.Trace("HardcoverProvider.SearchForNewAuthor skipped because title was empty.");
                return new List<Author>();
            }

            _logger.Trace("HardcoverProvider.SearchForNewAuthor: {0}", title);

            // Search for authors directly using Hardcover's author search
            var results = SearchAuthors(title.Trim(), SearchPageSize);
            if (results.Any())
            {
                return results;
            }

            // Fallback: Search for books and extract authors
            _logger.Debug("Author search returned no results for '{0}', falling back to book search.", title);
            var bookResults = SearchBooks(title.Trim(), SearchPageSize);

            // Extract unique authors from book results - they have proper AuthorMetadata
            return bookResults
                .Where(x => x?.AuthorMetadata?.Value != null && x.AuthorMetadata.Value.ForeignAuthorId.IsNotNullOrWhiteSpace())
                .GroupBy(x => x.AuthorMetadata.Value.ForeignAuthorId, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Select(book => new Author
                {
                    Metadata = book.AuthorMetadata.Value,
                    CleanName = Parser.Parser.CleanAuthorName(book.AuthorMetadata.Value.Name),
                    Books = new List<Book>(),
                    Series = new List<Series>()
                })
                .ToList();
        }

        private List<Author> SearchAuthors(string queryText, int perPage)
        {
            if (!_configService.EnableHardcoverFallback)
            {
                _logger.Debug("Hardcover author search skipped for query '{0}' because the provider is disabled.", queryText);
                return new List<Author>();
            }

            if (!TryResolveToken(out var token, out var tokenSource))
            {
                _logger.Debug("Hardcover author search skipped for query '{0}' because no API token is configured.", queryText);
                return new List<Author>();
            }

            if (IsDeterministicErrorCooldownActive(out var cooldownUntilUtc))
            {
                _logger.Debug("Hardcover author search skipped for query '{0}' because the provider is cooling down until {1:u}.", queryText, cooldownUntilUtc.Value);
                return new List<Author>();
            }

            _logger.Trace("Hardcover author search request: query='{0}', perPage={1}, tokenSource={2}", queryText, perPage, tokenSource);

            var request = new HttpRequest(Endpoint, HttpAccept.Json)
            {
                Method = HttpMethod.Post,
                RateLimit = TimeSpan.FromSeconds(1),
                RateLimitKey = ProviderName
            };

            var configuredTimeout = _configService.HardcoverRequestTimeoutSeconds;
            var fallbackTimeout = Math.Max(5, _configService.MetadataProviderTimeoutSeconds);
            request.RequestTimeout = TimeSpan.FromSeconds(configuredTimeout > 0 ? configuredTimeout : fallbackTimeout);

            request.Headers.ContentType = "application/json; charset=utf-8";
            request.Headers["authorization"] = $"Bearer {token}";
            request.SetContent(new
            {
                query = @"query SearchAuthors($query: String!, $perPage: Int!) {
                    search(query: $query, query_type: ""Author"", per_page: $perPage, page: 1) {
                        error
                        ids
                    }
                }",
                variables = new { query = queryText, perPage }
            }.ToJson());

            try
            {
                var response = _httpClient.Post<JObject>(request);
                var searchData = response.Resource?.SelectToken("data.search");
                var errorMsg = searchData?.Value<string>("error");

                if (errorMsg.IsNotNullOrWhiteSpace())
                {
                    _logger.Debug("Hardcover author search error for '{0}': {1}", queryText, errorMsg);
                    if (IsDeterministicSearchError(errorMsg))
                    {
                        RegisterDeterministicSearchError(errorMsg);
                    }

                    return new List<Author>();
                }

                ResetDeterministicSearchErrorState();

                var idsArray = searchData?.SelectToken("ids") as JArray;

                if (idsArray == null || !idsArray.Any())
                {
                    _logger.Debug("Hardcover author search returned no results for '{0}'.", queryText);
                    return new List<Author>();
                }

                var authorIds = idsArray.Select(x => x.Value<int>()).Take(perPage).ToList();
                _logger.Debug("Hardcover author search found {0} author(s) for '{1}'.", authorIds.Count, queryText);

                // Fetch details for each author
                return FetchAuthorDetailsBatch(authorIds, token, configuredTimeout, fallbackTimeout);
            }
            catch (Exception ex) when (ex is not TooManyRequestsException { HardcoverCooldownUntilUtc: not null })
            {
                _logger.Warn(ex, "Hardcover author search failed for '{0}'.", queryText);
                return new List<Author>();
            }
        }

        private List<Author> FetchAuthorDetailsBatch(List<int> authorIds, string token, int configuredTimeout, int fallbackTimeout)
        {
            if (!authorIds.Any())
            {
                return new List<Author>();
            }

            var request = new HttpRequest(Endpoint, HttpAccept.Json)
            {
                Method = HttpMethod.Post,
                RateLimit = TimeSpan.FromSeconds(1),
                RateLimitKey = ProviderName
            };

            request.RequestTimeout = TimeSpan.FromSeconds(configuredTimeout > 0 ? configuredTimeout : fallbackTimeout);
            request.Headers.ContentType = "application/json; charset=utf-8";
            request.Headers["authorization"] = $"Bearer {token}";
            request.SetContent(new
            {
                query = @"query GetAuthors($ids: [Int!]!) {
                    authors(where: {id: {_in: $ids}}) {
                        id
                        name
                        slug
                        bio
                        image { url }
                        books_count
                        users_count
                        contributions(limit: 10, order_by: {book: {ratings_count: desc_nulls_last}}) {
                            book { rating ratings_count }
                        }
                    }
                }",
                variables = new { ids = authorIds }
            }.ToJson());

            try
            {
                var response = _httpClient.Post<JObject>(request);
                var authorsArray = response.Resource?.SelectToken("data.authors") as JArray;

                if (authorsArray == null || !authorsArray.Any())
                {
                    // Log diagnostic info to help debug empty responses
                    var errors = response.Resource?.SelectToken("errors");
                    if (errors != null)
                    {
                        _logger.Debug("Hardcover author details fetch returned GraphQL errors: {0}", errors.ToString(Newtonsoft.Json.Formatting.None));
                    }
                    else
                    {
                        var topKeys = response.Resource?.Properties().Select(p => p.Name) ?? Enumerable.Empty<string>();
                        _logger.Debug("Hardcover author details fetch returned no authors for {0} ID(s) [{1}]. Response keys: [{2}]",
                            authorIds.Count,
                            string.Join(", ", authorIds),
                            string.Join(", ", topKeys));
                    }

                    // Batch query failed — try individual author queries as fallback
                    return FetchAuthorDetailsIndividual(authorIds.Take(5).ToList(), token, configuredTimeout, fallbackTimeout);
                }

                var authors = new List<Author>();

                foreach (var authorData in authorsArray)
                {
                    try
                    {
                        var author = MapAuthorSearchResult(authorData);
                        if (author != null)
                        {
                            authors.Add(author);
                        }
                    }
                    catch (Exception mapEx)
                    {
                        var authorId = authorData?.Value<int?>("id");
                        _logger.Debug(mapEx, "Hardcover: Failed to map author ID {0}, skipping.", authorId);
                    }
                }

                _logger.Debug("Hardcover returned {0} author detail(s).", authors.Count);
                return authors;
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Hardcover author details fetch failed.");
                return new List<Author>();
            }
        }

        private List<Author> FetchAuthorDetailsIndividual(List<int> authorIds, string token, int configuredTimeout, int fallbackTimeout)
        {
            _logger.Debug("Falling back to individual author queries for {0} author(s).", authorIds.Count);

            var authors = new List<Author>();

            foreach (var authorId in authorIds)
            {
                try
                {
                    var request = new HttpRequest(Endpoint, HttpAccept.Json)
                    {
                        Method = HttpMethod.Post,
                        RateLimit = TimeSpan.FromSeconds(1),
                        RateLimitKey = ProviderName
                    };

                    request.RequestTimeout = TimeSpan.FromSeconds(configuredTimeout > 0 ? configuredTimeout : fallbackTimeout);
                    request.Headers.ContentType = "application/json; charset=utf-8";
                    request.Headers["authorization"] = $"Bearer {token}";
                    request.SetContent(new
                    {
                        query = @"query GetAuthor($id: Int!) {
                            authors(where: {id: {_eq: $id}}) {
                                id
                                name
                                slug
                                bio
                                image { url }
                                books_count
                                users_count
                                contributions(limit: 10, order_by: {book: {ratings_count: desc_nulls_last}}) {
                                    book { rating ratings_count }
                                }
                            }
                        }",
                        variables = new { id = authorId }
                    }.ToJson());

                    var response = _httpClient.Post<JObject>(request);
                    var authorsArray = response.Resource?.SelectToken("data.authors") as JArray;

                    if (authorsArray?.Any() == true)
                    {
                        var author = MapAuthorSearchResult(authorsArray.First);
                        if (author != null)
                        {
                            authors.Add(author);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.Debug(ex, "Hardcover individual author fetch failed for ID {0}.", authorId);
                }
            }

            _logger.Debug("Hardcover individual fallback returned {0} author(s).", authors.Count);
            return authors;
        }

        private Author MapAuthorSearchResult(JToken authorData)
        {
            if (authorData == null)
            {
                return null;
            }

            var authorId = authorData.Value<int>("id");
            var name = authorData.Value<string>("name")?.Trim();
            var slug = authorData.Value<string>("slug");
            var bio = authorData.Value<string>("bio");
            var imageUrl = authorData.SelectToken("image.url")?.Value<string>();
            var booksCount = authorData.Value<int?>("books_count") ?? 0;

            // Calculate average rating from author's top books (via contributions)
            var contributionsArray = authorData.SelectToken("contributions") as JArray;
            var usersCount = authorData.Value<int?>("users_count") ?? 0;
            var avgRating = 0m;
            var totalVotes = 0;

            if (contributionsArray != null && contributionsArray.Any())
            {
                var validBooks = contributionsArray
                    .Select(c => c.SelectToken("book"))
                    .Where(b => b != null && b.Type == JTokenType.Object)
                    .Where(b => b.Value<double?>("rating") > 0 && b.Value<int?>("ratings_count") > 0)
                    .ToList();

                if (validBooks.Any())
                {
                    // Weighted average by ratings_count
                    var totalWeightedRating = 0.0;
                    var totalCount = 0;

                    foreach (var book in validBooks)
                    {
                        var rating = book.Value<double>("rating");
                        var count = book.Value<int>("ratings_count");
                        totalWeightedRating += rating * count;
                        totalCount += count;
                    }

                    if (totalCount > 0)
                    {
                        avgRating = (decimal)(totalWeightedRating / totalCount);
                        totalVotes = totalCount;
                    }
                }
            }

            if (name.IsNullOrWhiteSpace())
            {
                return null;
            }

            var links = new List<Links>();
            if (slug.IsNotNullOrWhiteSpace())
            {
                links.Add(new Links { Name = "Hardcover", Url = $"https://hardcover.app/authors/{slug}" });
            }

            var images = new List<MediaCover.MediaCover>();
            if (imageUrl.IsNotNullOrWhiteSpace())
            {
                images.Add(new MediaCover.MediaCover(MediaCoverTypes.Poster, imageUrl)
                {
                    RemoteUrl = imageUrl,
                    SourceProvider = ProviderName,
                    SourceId = authorId > 0 ? BuildHardcoverAuthorId(authorId) : null
                });
            }

            var metadata = new AuthorMetadata
            {
                ForeignAuthorId = BuildHardcoverAuthorId(authorId),
                TitleSlug = BuildHardcoverAuthorId(authorId).ToUrlSlug(),
                Name = name,
                SortName = name.ToLowerInvariant(),
                NameLastFirst = name.ToLastFirst(),
                SortNameLastFirst = name.ToLastFirst().ToLowerInvariant(),
                Overview = bio,
                Links = links,
                Images = images,
                Ratings = new Ratings { Votes = totalVotes > 0 ? totalVotes : (usersCount > 0 ? usersCount : booksCount), Value = avgRating }
            };

            return new Author
            {
                Metadata = metadata,
                CleanName = Parser.Parser.CleanAuthorName(name),
                Books = new List<Book>(),
                Series = new List<Series>()
            };
        }

        public List<object> SearchForNewEntity(string title)
        {
            _logger.Trace("HardcoverProvider.SearchForNewEntity: {0}", title);

            var output = new List<object>();
            var seenAuthorIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenAuthorNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenBookIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Search for authors first using direct author search
            var authors = SearchAuthors(title, 10);
            foreach (var author in authors)
            {
                if (author?.Metadata?.Value == null)
                {
                    continue;
                }

                var authorId = author.ForeignAuthorId;
                var authorName = author.Metadata.Value.Name?.Trim();

                if (authorId.IsNotNullOrWhiteSpace() && seenAuthorIds.Add(authorId))
                {
                    if (authorName.IsNotNullOrWhiteSpace())
                    {
                        seenAuthorNames.Add(authorName);
                    }

                    output.Add(author);
                }
            }

            var books = SearchForNewBook(title, null, false);
            foreach (var book in books)
            {
                var metadata = book?.Author?.Value?.Metadata?.Value;
                if (TryParseNumericHardcoverAuthorId(metadata?.ForeignAuthorId, out _) && metadata.Name.IsNotNullOrWhiteSpace())
                {
                    seenAuthorNames.Add(metadata.Name.Trim());
                }
            }

            foreach (var book in books)
            {
                if (book?.Author?.Value?.Metadata?.Value != null)
                {
                    var bookAuthor = book.Author.Value;
                    var authorId = bookAuthor.ForeignAuthorId;
                    var authorName = bookAuthor.Metadata.Value.Name?.Trim();

                    // A name-only hit is ambiguous whenever an identified author has that name.
                    var identified = TryParseNumericHardcoverAuthorId(authorId, out _);
                    if (authorId.IsNotNullOrWhiteSpace() &&
                        !seenAuthorIds.Contains(authorId) &&
                        (identified || (authorName.IsNotNullOrWhiteSpace() && seenAuthorNames.Add(authorName))))
                    {
                        seenAuthorIds.Add(authorId);
                        output.Add(bookAuthor);
                    }
                }

                // Add book if not already present
                if (book?.ForeignBookId.IsNotNullOrWhiteSpace() == true &&
                    seenBookIds.Add(book.ForeignBookId))
                {
                    output.Add(book);
                }
            }

            _logger.Debug("HardcoverProvider.SearchForNewEntity returned {0} result(s) for '{1}'.", output.Count, title);
            return output;
        }

        public List<SeriesSearchSummary> SearchForNewSeries(string title)
        {
            if (title.IsNullOrWhiteSpace() || !_configService.EnableHardcoverFallback ||
                !TryResolveToken(out var token, out _) || IsDeterministicErrorCooldownActive(out _))
            {
                return null;
            }

            var queryText = title.Trim();
            var request = CreateSearchRequest(token, new
            {
                query = """
                    query SearchSeries($query: String!, $perPage: Int!) {
                        search(query: $query, query_type: "series", per_page: $perPage, page: 1) {
                            error
                            results
                        }
                    }
                    """,
                variables = new { query = queryText, perPage = SearchPageSize }
            }.ToJson());

            var response = _httpClient.Post<HardcoverGraphQlResponse>(request);
            if (!ValidateGraphQlResponse(response?.Resource, "series search"))
            {
                return null;
            }

            var payload = response.Resource.Data.Search;
            if (payload?.Error.IsNotNullOrWhiteSpace() == true)
            {
                var deterministic = IsDeterministicSearchError(payload.Error);
                _logger.Debug("Hardcover series search returned a provider error (deterministic: {0}).", deterministic);
                if (deterministic)
                {
                    RegisterDeterministicSearchError("series search query rejected");
                }

                return null;
            }

            if (GetSearchResultsToken(payload) is not JObject results || results["hits"] is not JArray hits)
            {
                return null;
            }

            ResetDeterministicSearchErrorState();

            return hits.Take(SearchPageSize)
                .OfType<JObject>()
                .Select(hit => hit["document"])
                .OfType<JObject>()
                .Select(MapSeriesSearchSummary)
                .Where(series => series != null)
                .DistinctBy(series => series.ForeignSeriesId)
                .ToList();
        }

        public List<Book> GetSeriesBooks(string foreignSeriesId)
        {
            if (foreignSeriesId?.StartsWith(SeriesIdPrefix, StringComparison.Ordinal) != true ||
                !int.TryParse(foreignSeriesId.AsSpan(SeriesIdPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var seriesId) ||
                seriesId <= 0 ||
                !TryResolveToken(out var token, out _) ||
                IsDeterministicErrorCooldownActive(out _))
            {
                return null;
            }

            var memberships = new HashSet<long>();
            var workIds = new HashSet<int>();
            var books = new List<Book>();
            int? expectedMemberships = null;
            var offset = 0;
            try
            {
                for (var page = 0; page < SeriesBooksMaximumPages; page++)
                {
                    var request = CreateSearchRequest(token, new
                    {
                        query = """
                            query GetSeriesBooks($seriesId: Int!, $limit: Int!, $offset: Int!) {
                                book_series(
                                    where: { series_id: { _eq: $seriesId }, book: { book_status_id: { _eq: 1 } } }
                                    order_by: [{ position: asc_nulls_last }, { book: { users_count: desc } }, { id: asc }]
                                    limit: $limit
                                    offset: $offset
                                ) {
                                    id
                                    series_id
                                    book_id
                                    book {
                                        id
                                        title
                                        slug
                                        release_year
                                        pages
                                        rating
                                        ratings_count
                                        cached_image
                                        cached_contributors
                                        book_status_id
                                    }
                                }
                                book_series_aggregate(
                                    where: { series_id: { _eq: $seriesId }, book: { book_status_id: { _eq: 1 } } }
                                ) {
                                    aggregate { count }
                                }
                            }
                            """,
                        variables = new { seriesId, limit = SeriesBooksPageSize, offset }
                    }.ToJson());

                    var response = _httpClient.Post<JObject>(request);
                    var data = response?.Resource;
                    var errors = data?["errors"];
                    var count = data?.SelectToken("data.book_series_aggregate.aggregate.count");
                    if (response?.StatusCode != HttpStatusCode.OK ||
                        (errors != null && (errors is not JArray errorList || errorList.Count > 0)) ||
                        data?.SelectToken("data.book_series") is not JArray entries ||
                        count?.Type != JTokenType.Integer ||
                        !int.TryParse(count.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var total) ||
                        total > SeriesBooksMaximumMemberships ||
                        (expectedMemberships.HasValue && expectedMemberships.Value != total) ||
                        entries.Count > Math.Min(SeriesBooksPageSize, total - offset) ||
                        (entries.Count == 0 && offset < total))
                    {
                        _logger.Debug("Hardcover series books page or membership count was unavailable for series ID {0}.", seriesId);
                        return null;
                    }

                    expectedMemberships ??= total;
                    foreach (var entry in entries)
                    {
                        if (!TryReadSeriesMembership(entry, seriesId, out var edgeId, out var workId, out var book) ||
                            !memberships.Add(edgeId))
                        {
                            _logger.Debug("Hardcover series membership page contained an invalid or repeated edge for series ID {0}.", seriesId);
                            return null;
                        }

                        if (workIds.Add(workId))
                        {
                            books.Add(MapDirectBookResult(book));
                        }
                    }

                    // A short page alone can reflect a provider cap. Advance past
                    // raw memberships and return only after the matching count.
                    offset += entries.Count;
                    if (offset == expectedMemberships.Value)
                    {
                        return books;
                    }
                }

                _logger.Debug("Hardcover series books scan budget was exhausted for series ID {0}.", seriesId);
                return null;
            }
            catch (Exception ex) when (ex is not TooManyRequestsException)
            {
                _logger.Debug("Hardcover series books lookup failed for series ID {0} ({1}).", seriesId, ex.GetType().Name);
                return null;
            }
        }

        private static bool TryReadSeriesMembership(JToken entry, int seriesId, out long edgeId, out int workId, out JObject book)
        {
            edgeId = 0;
            workId = 0;
            book = null;
            if (entry is not JObject membership || !JToken.DeepEquals(membership["series_id"], new JValue(seriesId)) ||
                membership["book"] is not JObject parent || !JToken.DeepEquals(parent["book_status_id"], new JValue(1)) ||
                ReadWorkTitle(parent["title"]) == null)
            {
                return false;
            }

            var edge = membership["id"];
            var work = parent["id"];
            if (edge?.Type is not JTokenType.Integer and not JTokenType.String ||
                !long.TryParse(edge.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out edgeId) || edgeId <= 0 ||
                work?.Type != JTokenType.Integer ||
                !int.TryParse(work.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out workId) || workId <= 0 ||
                !JToken.DeepEquals(membership["book_id"], work))
            {
                return false;
            }

            book = parent;
            return true;
        }

        private static SeriesSearchSummary MapSeriesSearchSummary(JObject document)
        {
            var idToken = document["id"];
            var name = document["name"]?.Type == JTokenType.String ? document.Value<string>("name")?.Trim() : null;
            if (name.IsNullOrWhiteSpace() ||
                idToken?.Type is not JTokenType.Integer and not JTokenType.String ||
                !int.TryParse(idToken.ToString(), NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
            {
                return null;
            }

            var slug = document["slug"]?.Type == JTokenType.String ? document.Value<string>("slug")?.Trim() : null;
            if (slug.IsNotNullOrWhiteSpace() &&
                (!char.IsAsciiLetterOrDigit(slug[0]) || !slug.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_')))
            {
                slug = null;
            }

            return new SeriesSearchSummary
            {
                ForeignSeriesId = $"{SeriesIdPrefix}{id.ToString(CultureInfo.InvariantCulture)}",
                Title = name,
                Slug = slug.IsNotNullOrWhiteSpace() ? slug : null
            };
        }

        private HttpRequest CreateSearchRequest(string token, string content)
        {
            var request = new HttpRequest(Endpoint, HttpAccept.Json)
            {
                Method = HttpMethod.Post,
                RateLimit = TimeSpan.FromSeconds(1),
                RateLimitKey = ProviderName
            };

            var configuredTimeout = _configService.HardcoverRequestTimeoutSeconds;
            var fallbackTimeout = Math.Max(5, _configService.MetadataProviderTimeoutSeconds);
            request.RequestTimeout = TimeSpan.FromSeconds(configuredTimeout > 0 ? configuredTimeout : fallbackTimeout);

            request.Headers.ContentType = "application/json; charset=utf-8";
            request.Headers["authorization"] = $"Bearer {token}";
            request.SetContent(content);
            return request;
        }

        private List<Book> SearchBooks(string queryText, int perPage, string exactWorkId = null)
        {
            if (!_configService.EnableHardcoverFallback)
            {
                _logger.Debug("Hardcover book search skipped because the provider is disabled.");
                return new List<Book>();
            }

            if (!TryResolveToken(out var token, out var tokenSource))
            {
                _logger.Debug("Hardcover book search skipped because no API token is configured.");
                return new List<Book>();
            }

            if (IsDeterministicErrorCooldownActive(out var cooldownUntilUtc))
            {
                _logger.Debug("Hardcover book search skipped because the provider is cooling down until {0:u} after repeated deterministic errors.", cooldownUntilUtc.Value);
                return new List<Book>();
            }

            _logger.Trace("Hardcover book search request: perPage={0}, tokenSource={1}", perPage, tokenSource);

            var request = CreateSearchRequest(token, new
            {
                query = "query SearchBooks($query: String!, $perPage: Int!, $page: Int!) { search(query: $query, query_type: \"Book\", per_page: $perPage, page: $page) { error ids results } }",
                variables = new
                {
                    query = queryText,
                    perPage = perPage,
                    page = 1
                }
            }.ToJson());

            var response = _httpClient.Post<HardcoverGraphQlResponse>(request);

            if (!ValidateGraphQlResponse(response.Resource, "book search"))
            {
                return new List<Book>();
            }

            var payload = response.Resource?.Data?.Search;

            if (payload == null)
            {
                _logger.Warn("Hardcover book search returned no payload.");
                return new List<Book>();
            }

            if (payload.Error.IsNotNullOrWhiteSpace())
            {
                var deterministic = IsDeterministicSearchError(payload.Error);
                _logger.Debug("Hardcover book search returned a provider error (deterministic: {0}).", deterministic);

                if (deterministic)
                {
                    RegisterDeterministicSearchError("book search query rejected");
                    return new List<Book>();
                }
            }
            else
            {
                ResetDeterministicSearchErrorState();
            }

            var results = ParseSearchResults(payload);

            if (!results.Any())
            {
                _logger.Debug("Hardcover book search returned no matches.");
                return new List<Book>();
            }

            ValidateSearchResults(results);

            var mapped = results.Select(MapBook)
                .Where(x => x != null)
                .DistinctBy(x => x.ForeignBookId)
                .ToList();

            ResetDeterministicSearchErrorState();

            if (exactWorkId != null &&
                !mapped.Any(book => string.Equals(ExtractBookToken(book.ForeignBookId), exactWorkId, StringComparison.OrdinalIgnoreCase)) &&
                results.Any(result => string.Equals(ExtractBookToken(result.Id), exactWorkId, StringComparison.OrdinalIgnoreCase) && ReadWorkTitle(result.Title) == null))
            {
                throw IncompleteWorkTitle(exactWorkId);
            }

            _logger.Debug("Hardcover book search returned {0} unique mapped result(s).", mapped.Count);

            return mapped;
        }

        private Book FetchBookByWorkId(int workId)
        {
            if (!_configService.EnableHardcoverFallback)
            {
                return null;
            }

            if (!TryResolveToken(out var token, out var tokenSource))
            {
                return null;
            }

            _logger.Trace("Hardcover direct work lookup: id={0}, tokenSource={1}", workId, tokenSource);

            var request = new HttpRequest(Endpoint, HttpAccept.Json)
            {
                Method = HttpMethod.Post,
                RateLimit = TimeSpan.FromSeconds(1),
                RateLimitKey = ProviderName
            };

            var configuredTimeout = _configService.HardcoverRequestTimeoutSeconds;
            var fallbackTimeout = Math.Max(5, _configService.MetadataProviderTimeoutSeconds);
            request.RequestTimeout = TimeSpan.FromSeconds(configuredTimeout > 0 ? configuredTimeout : fallbackTimeout);

            request.Headers.ContentType = "application/json; charset=utf-8";
            request.Headers["authorization"] = $"Bearer {token}";
            request.SetContent(new
            {
                query = @"query GetBook($id: Int!) {
                    books(where: {id: {_eq: $id}}, limit: 1) {
                        id
                        title
                        slug
                        description
                        release_date
                        release_year
                        pages
                        cached_image
                        cached_contributors
                        rating
                        ratings_count
                        book_series {
                            position
                            series {
                                id
                                name
                                description
                                books_count
                                primary_books_count
                            }
                        }
                        editions(limit: 5) {
                            id
                            isbn_13
                            asin
                            reading_format_id
                            edition_format
                            physical_format
                            language { language }
                            publisher { name }
                            release_date
                            release_year
                            cached_image
                            pages
                        }
                        ebooks: editions(where: {reading_format_id: {_eq: 4}}, order_by: {id: asc}, limit: 5) {
                            id
                            isbn_13
                            asin
                            reading_format_id
                            edition_format
                            physical_format
                            language { language }
                            publisher { name }
                            release_date
                            release_year
                            cached_image
                            pages
                        }
                        audiobooks: editions(where: {reading_format_id: {_eq: 2}}, order_by: {id: asc}, limit: 5) {
                            id
                            isbn_13
                            asin
                            reading_format_id
                            edition_format
                            physical_format
                            language { language }
                            publisher { name }
                            release_date
                            release_year
                            cached_image
                            pages
                        }
                    }
                }",
                variables = new { id = workId }
            }.ToJson());

            try
            {
                var response = _httpClient.Post<JObject>(request);
                var booksArray = response.Resource?.SelectToken("data.books") as JArray;

                if (response.Resource?["errors"] is JArray { Count: > 0 })
                {
                    throw IncompleteDirectWork(workId, "Hardcover returned GraphQL errors for the requested work.");
                }

                if (booksArray == null || !booksArray.Any())
                {
                    _logger.Debug("Hardcover direct lookup returned no result for work ID {0}.", workId);
                    return null;
                }

                if (booksArray.Count != 1 || booksArray[0] is not JObject work || ReadPositiveId(work["id"]) != workId)
                {
                    throw IncompleteDirectWork(workId, "Hardcover did not return exactly the requested work.");
                }

                if (ReadWorkTitle(work["title"]) == null)
                {
                    throw IncompleteWorkTitle(workId.ToString(CultureInfo.InvariantCulture));
                }

                var result = MapDirectBookResult(work);
                if (result != null)
                {
                    _logger.Debug("Hardcover direct lookup succeeded for work ID {0}: '{1}'.", workId, result.Title);
                }

                return result;
            }
            catch (Exception ex) when (ex is not TooManyRequestsException { HardcoverCooldownUntilUtc: not null } and not MetadataProviderUnavailableException)
            {
                _logger.Debug(ex, "Hardcover direct work lookup failed for ID {0}.", workId);
                return null;
            }
        }

        private List<Book> FetchAuthorBooks(string authorName, out string authorImageUrl, out int authorIdResult, out string authorSlug, out string authorBiography)
        {
            authorImageUrl = null;
            authorIdResult = 0;
            authorSlug = null;
            authorBiography = null;

            if (!_configService.EnableHardcoverFallback)
            {
                return new List<Book>();
            }

            if (!TryResolveToken(out var token, out var tokenSource))
            {
                return new List<Book>();
            }

            // Step 1: Search for the author to get their Hardcover ID
            _logger.Trace("Hardcover author search: name='{0}', tokenSource={1}", authorName, tokenSource);

            var searchRequest = new HttpRequest(Endpoint, HttpAccept.Json)
            {
                Method = HttpMethod.Post,
                RateLimit = TimeSpan.FromSeconds(1),
                RateLimitKey = ProviderName
            };

            var configuredTimeout = _configService.HardcoverRequestTimeoutSeconds;
            var fallbackTimeout = Math.Max(5, _configService.MetadataProviderTimeoutSeconds);
            searchRequest.RequestTimeout = TimeSpan.FromSeconds(configuredTimeout > 0 ? configuredTimeout : fallbackTimeout);

            searchRequest.Headers.ContentType = "application/json; charset=utf-8";
            searchRequest.Headers["authorization"] = $"Bearer {token}";
            searchRequest.SetContent(new
            {
                query = @"query SearchAuthors($query: String!, $perPage: Int!) {
                    search(query: $query, query_type: ""Author"", per_page: $perPage, page: 1) {
                        error
                        ids
                    }
                }",
                variables = new { query = authorName, perPage = 5 }
            }.ToJson());

            try
            {
                var searchResponse = _httpClient.Post<JObject>(searchRequest);
                var searchData = searchResponse.Resource?.SelectToken("data.search");
                var idsArray = searchData?.SelectToken("ids") as JArray;

                if (idsArray == null || !idsArray.Any())
                {
                    _logger.Debug("Hardcover author search returned no results for '{0}'.", authorName);
                    return new List<Book>();
                }

                authorIdResult = idsArray.First.Value<int>();
                _logger.Debug("Hardcover author search found ID {0} for '{1}'.", authorIdResult, authorName);
            }
            catch (Exception ex) when (ex is not TooManyRequestsException { HardcoverCooldownUntilUtc: not null } &&
                                       !MetadataProviderOrchestrator.IsTransportError(ex))
            {
                _logger.Debug(ex, "Hardcover author search failed for '{0}'.", authorName);
                return new List<Book>();
            }

            // Keep a failed bibliography request out of the bounded text-search fallback.
            return FetchAuthorBooksById(authorIdResult, out authorImageUrl, out authorSlug, out _, out authorBiography);
        }

        private List<Book> FetchAuthorBooksById(int authorId, out string authorImageUrl, out string authorSlug, out string authorName, out string authorBiography)
        {
            authorImageUrl = null;
            authorSlug = null;
            authorName = null;
            authorBiography = null;

            if (!_configService.EnableHardcoverFallback || !TryResolveToken(out var token, out var tokenSource))
            {
                return new List<Book>();
            }

            _logger.Trace("Hardcover direct author fetch: id={0}, tokenSource={1}", authorId, tokenSource);

            var configuredTimeout = _configService.HardcoverRequestTimeoutSeconds;
            var fallbackTimeout = Math.Max(5, _configService.MetadataProviderTimeoutSeconds);
            var timeout = TimeSpan.FromSeconds(configuredTimeout > 0 ? configuredTimeout : fallbackTimeout);
            var books = new List<Book>();
            var booksById = new Dictionary<int, Book>();
            var conflictingAuthorIds = new HashSet<int>();
            var mappingClaims = new List<(int OriginalId, int OwnerId, bool ContradictsOwner, bool Verified)>();
            long lastContributionId = 0;
            var offset = 0;

            try
            {
                while (true)
                {
                    var request = new HttpRequest(Endpoint, HttpAccept.Json)
                    {
                        Method = HttpMethod.Post,
                        RateLimit = TimeSpan.FromMilliseconds(1250),
                        RateLimitKey = ProviderName,
                        RequestTimeout = timeout
                    };

                    request.Headers.ContentType = "application/json; charset=utf-8";
                    request.Headers["authorization"] = $"Bearer {token}";
                    request.SetContent(new
                    {
                        query = @"query GetAuthorBooks($id: Int!, $limit: Int!, $offset: Int!, $mappingLimit: Int!) {
                            authors(where: {id: {_eq: $id}}) {
                                id
                                name
                                slug
                                bio
                                image { url }
                                contributions(limit: $limit, offset: $offset, order_by: {id: asc}, where: {contributable_type: {_eq: ""Book""}}) {
                                    id
                                    author_id
                                    contribution
                                    contributor_role { name }
                                    book {
                                        id
                                        title
                                        slug
                                        description
                                        release_date
                                        release_year
                                        pages
                                        cached_image
                                        cached_contributors
                                        rating
                                        ratings_count
                                        book_mappings(where: {original_book_id: {_is_null: false}}, order_by: {id: asc}, limit: $mappingLimit) {
                                            original_book_id
                                            book_id
                                            edition_id
                                            edition { id book_id }
                                            state
                                            verified
                                        }
                                        book_series {
                                            position
                                            series {
                                                id
                                                name
                                                description
                                                books_count
                                                primary_books_count
                                            }
                                        }
                                        editions(limit: 5) {
                                            id
                                            isbn_13
                                            asin
                                            reading_format_id
                                            edition_format
                                            physical_format
                                            language { language }
                                            publisher { name }
                                            release_date
                                            release_year
                                            cached_image
                                            pages
                                        }
                                        ebooks: editions(where: {reading_format_id: {_eq: 4}}, order_by: {id: asc}, limit: 5) {
                                            id
                                            isbn_13
                                            asin
                                            reading_format_id
                                            edition_format
                                            physical_format
                                            language { language }
                                            publisher { name }
                                            release_date
                                            release_year
                                            cached_image
                                            pages
                                        }
                                        audiobooks: editions(where: {reading_format_id: {_eq: 2}}, order_by: {id: asc}, limit: 5) {
                                            id
                                            isbn_13
                                            asin
                                            reading_format_id
                                            edition_format
                                            physical_format
                                            language { language }
                                            publisher { name }
                                            release_date
                                            release_year
                                            cached_image
                                            pages
                                        }
                                    }
                                }
                            }
                        }",
                        variables = new { id = authorId, limit = AuthorContributionsPageSize, offset, mappingLimit = OriginalBookMappingLimit }
                    }.ToJson());

                    var data = _httpClient.Post<JObject>(request)?.Resource;
                    if (data?["errors"]?.HasValues == true || data?.SelectToken("data.authors") is not JArray authors)
                    {
                        throw new InvalidOperationException("Hardcover did not return a complete author page.");
                    }

                    if (authors.Count == 0 && offset == 0)
                    {
                        return books;
                    }

                    var author = authors.Count == 1 ? authors[0] : null;
                    if (author?.Value<int?>("id") != authorId || author["contributions"] is not JArray contributions)
                    {
                        throw new InvalidOperationException("Hardcover did not return contributions for the requested author.");
                    }

                    if (offset == 0)
                    {
                        authorImageUrl = author.SelectToken("image.url")?.Value<string>();
                        authorSlug = author.Value<string>("slug");
                        authorName = author.Value<string>("name")?.Trim();
                        authorBiography = author.Value<string>("bio")?.Trim();
                    }

                    if (contributions.Count == 0)
                    {
                        break;
                    }

                    foreach (var contribution in contributions)
                    {
                        var contributionId = contribution.Value<long?>("id");
                        if (contributionId == null || contributionId <= lastContributionId)
                        {
                            throw new InvalidOperationException("Hardcover author pagination did not advance in contribution order.");
                        }

                        lastContributionId = contributionId.Value;
                        var bookData = contribution["book"];
                        if (bookData == null || bookData.Type == JTokenType.Null)
                        {
                            continue;
                        }

                        if (bookData.Value<int?>("id") is not int bookId || bookId <= 0)
                        {
                            continue;
                        }

                        if (ReadWorkTitle(bookData["title"]) == null)
                        {
                            throw new MetadataProviderUnavailableException(
                                MetadataProviderOrchestrator.AuthorInfoOperation,
                                BuildHardcoverAuthorId(authorId),
                                new InvalidOperationException("Hardcover returned an identified bibliography work without a usable title."),
                                authoritativeBibliographyEndedEarly: false,
                                authoritativeBibliographyMissingWorkTitle: true);
                        }

                        var book = MapDirectBookResult(bookData);
                        if (booksById.TryAdd(bookId, book))
                        {
                            OverrideBookAuthor(book, authorId, authorName);
                            books.Add(book);
                        }

                        if (contribution.Value<int?>("author_id") == authorId &&
                            string.Equals(ReadContributionRole(contribution), "Author", StringComparison.OrdinalIgnoreCase))
                        {
                            booksById[bookId].CreditedHardcoverAuthorId = authorId;
                        }

                        if (bookData["cached_contributors"] is JArray contributors)
                        {
                            var contributorIds = contributors.OfType<JObject>().Select(contributor => contributor.SelectToken("author.id")?.Value<int?>())
                                .Where(id => id > 0)
                                .ToList();
                            if (contributorIds.Count > 0 && !contributorIds.Contains(authorId))
                            {
                                conflictingAuthorIds.Add(bookId);
                            }
                        }

                        mappingClaims.AddRange(ReadOriginalBookMappings(bookData, bookId));
                    }

                    // Use the rows actually received in case the provider applies its own cap.
                    offset += contributions.Count;
                }

                if (books.Count == 0)
                {
                    throw new InvalidOperationException("Hardcover returned the author but no usable bibliography works.");
                }
            }
            catch (Exception ex) when (ex is not MetadataProviderUnavailableException { AuthoritativeBibliographyMissingWorkTitle: true })
            {
                if (ex is not TooManyRequestsException { IsLocallySuppressed: true })
                {
                    _logger.Debug(ex, "Hardcover direct author fetch failed for ID {0} at offset {1}.", authorId, offset);
                }

                throw new MetadataProviderUnavailableException("get-author-info", BuildHardcoverAuthorId(authorId), ex);
            }

            StageOriginalBookMappings(booksById, conflictingAuthorIds, mappingClaims);
            _logger.Debug("Hardcover returned {0} distinct work IDs for author ID {1}.", books.Count, authorId);
            return books;
        }

        private static IEnumerable<(int OriginalId, int OwnerId, bool ContradictsOwner, bool Verified)> ReadOriginalBookMappings(JToken book, int bookId)
        {
            if (book["book_mappings"] is not JArray mappings)
            {
                yield break;
            }

            foreach (var mapping in mappings.OfType<JObject>())
            {
                var originalId = mapping.Value<int?>("original_book_id");
                var ownerId = mapping.Value<int?>("book_id");
                if (originalId is not > 0 || ownerId is not > 0 || originalId == ownerId)
                {
                    continue;
                }

                var editionId = mapping.Value<int?>("edition_id");
                var edition = mapping["edition"] as JObject;
                var contradictoryEdition = editionId.HasValue &&
                    (editionId <= 0 || edition?.Value<int?>("id") != editionId || edition?.Value<int?>("book_id") != ownerId);
                var verified = mapping.Value<bool?>("verified") == true || mapping.Value<string>("state") == "normalized";

                yield return (originalId.Value, ownerId.Value, ownerId != bookId || contradictoryEdition || mappings.Count >= OriginalBookMappingLimit, verified);
            }
        }

        private void StageOriginalBookMappings(
            IReadOnlyDictionary<int, Book> books,
            HashSet<int> conflictingAuthorIds,
            List<(int OriginalId, int OwnerId, bool ContradictsOwner, bool Verified)> mappingClaims)
        {
            foreach (var claims in mappingClaims.GroupBy(claim => claim.OriginalId))
            {
                var ownerIds = claims.Select(claim => claim.OwnerId).Distinct().Take(2).ToList();
                if (ownerIds.Count != 1 || claims.Any(claim => claim.ContradictsOwner) || !claims.Any(claim => claim.Verified) ||
                    conflictingAuthorIds.Contains(claims.Key) || conflictingAuthorIds.Contains(ownerIds[0]) ||
                    !books.TryGetValue(ownerIds[0], out var owner) ||
                    (books.TryGetValue(claims.Key, out var original) && !string.Equals(original.Title?.Trim(), owner.Title?.Trim(), StringComparison.OrdinalIgnoreCase)))
                {
                    _logger.Debug("Held Hardcover original book {0} for review because it has no unambiguous supported mapping.", claims.Key);
                    continue;
                }

                owner.PendingSourceAssociations.Add(new CatalogueSourceAssociation
                {
                    Provider = ProviderName,
                    ProviderId = claims.Key.ToString(CultureInfo.InvariantCulture),
                    Evidence = CatalogueIdentityRepository.HardcoverWorkMappingEvidence
                });
            }
        }

        private List<Series> FetchAuthorSeries(int authorId, List<Book> books)
        {
            if (!TryResolveToken(out var token, out var tokenSource))
            {
                return null;
            }

            _logger.Trace("Hardcover series fetch for author ID {0}, tokenSource={1}", authorId, tokenSource);

            var request = new HttpRequest(Endpoint, HttpAccept.Json)
            {
                Method = HttpMethod.Post,
                RateLimit = TimeSpan.FromSeconds(1),
                RateLimitKey = ProviderName
            };

            var configuredTimeout = _configService.HardcoverRequestTimeoutSeconds;
            var fallbackTimeout = Math.Max(5, _configService.MetadataProviderTimeoutSeconds);
            request.RequestTimeout = TimeSpan.FromSeconds(configuredTimeout > 0 ? configuredTimeout : fallbackTimeout);

            request.Headers.ContentType = "application/json; charset=utf-8";
            request.Headers["authorization"] = $"Bearer {token}";
            request.SetContent(new
            {
                query = @"query GetAuthorSeries($authorId: Int!, $limit: Int!) {
                    book_series(where: {book: {contributions: {author_id: {_eq: $authorId}, contributable_type: {_eq: ""Book""}}}}, order_by: {id: asc}, limit: $limit) {
                        book_id
                        series_id
                        position
                        series {
                            id
                            name
                            description
                            books_count
                            primary_books_count
                        }
                    }
                    book_series_aggregate(where: {book: {contributions: {author_id: {_eq: $authorId}, contributable_type: {_eq: ""Book""}}}}) {
                        aggregate { count }
                    }
                }",
                variables = new { authorId, limit = AuthorSeriesMembershipLimit }
            }.ToJson());

            try
            {
                var response = _httpClient.Post<JObject>(request)?.Resource;
                if (response?["errors"]?.HasValues == true ||
                    response?.SelectToken("data.book_series") is not JArray seriesArray ||
                    response.SelectToken("data.book_series_aggregate.aggregate.count")?.Value<int?>() != seriesArray.Count ||
                    seriesArray.Count > AuthorSeriesMembershipLimit)
                {
                    _logger.Debug("Hardcover series membership was incomplete for author ID {0}.", authorId);
                    return null;
                }

                // Both the aggregate and the individual source rows must support the snapshot.
                var membership = new HashSet<(string SeriesId, string BookId)>();
                foreach (var entry in seriesArray)
                {
                    var seriesId = entry.SelectToken("series.id")?.Value<int?>();
                    var bookId = entry.Value<int?>("book_id");
                    var name = entry.SelectToken("series.name");
                    if (seriesId is not > 0 || entry.Value<int?>("series_id") != seriesId || bookId is not > 0 ||
                        name?.Type != JTokenType.String || name.Value<string>().IsNullOrWhiteSpace() ||
                        !membership.Add(($"hardcover:series:{seriesId}", $"hardcover:work:{bookId}")))
                    {
                        _logger.Debug("Hardcover series membership included an invalid or duplicate row for author ID {0}.", authorId);
                        return null;
                    }
                }

                if (books.Any(book => book.SeriesLinks?.Value?.Any(link =>
                    !membership.Contains((link.Series.Value.ForeignSeriesId, book.ForeignBookId))) == true))
                {
                    _logger.Debug("Hardcover series membership omitted a verified book link for author ID {0}.", authorId);
                    return null;
                }

                var grouped = seriesArray.GroupBy(entry => entry.SelectToken("series.id").Value<int>());

                var result = new List<Series>();

                foreach (var group in grouped)
                {
                    var firstEntry = group.First();
                    var seriesName = firstEntry.SelectToken("series.name")?.Value<string>();
                    var series = new Series
                    {
                        ForeignSeriesId = $"hardcover:series:{group.Key}",
                        Title = seriesName,
                        Description = firstEntry.SelectToken("series.description")?.Value<string>(),
                        WorkCount = firstEntry.SelectToken("series.books_count")?.Value<int>() ?? 0,
                        PrimaryWorkCount = firstEntry.SelectToken("series.primary_books_count")?.Value<int>() ?? 0,
                        Numbered = true
                    };

                    var links = new List<SeriesBookLink>();

                    foreach (var entry in group)
                    {
                        var bookId = entry.Value<int?>("book_id");
                        var position = entry.Value<decimal?>("position");

                        var stubBook = new Book
                        {
                            ForeignBookId = $"hardcover:work:{bookId}"
                        };

                        var link = new SeriesBookLink
                        {
                            IsPrimary = true,
                            Position = position?.ToString(CultureInfo.InvariantCulture),
                            SeriesPosition = (int)(position ?? 0),
                            Book = stubBook,
                            Series = series
                        };

                        links.Add(link);
                    }

                    series.LinkItems = links;
                    result.Add(series);
                }

                _logger.Debug(
                    "Hardcover series fetch for author ID {0} returned {1} series with {2} total book links.",
                    authorId,
                    result.Count,
                    result.Sum(s => s.LinkItems.Value.Count));

                return result.OrderBy(x => x.Title).ToList();
            }
            catch (Exception ex)
            {
                _logger.Debug(ex, "Hardcover series fetch failed for author ID {0}.", authorId);
                return null;
            }
        }

        /// <summary>
        /// Overrides the author metadata on a book to match the queried author rather
        /// than whichever contributor happened to be first in cached_contributors.
        /// This is critical for co-authored books where the searched author may not
        /// be the first contributor in Hardcover's data.
        /// </summary>
        private static void OverrideBookAuthor(Book book, int? authorId, string authorName)
        {
            if (authorName.IsNullOrWhiteSpace())
            {
                return;
            }

            var foreignAuthorId = authorId.HasValue
                ? BuildHardcoverAuthorId(authorId.Value)
                : BuildHardcoverAuthorId(authorName);

            var metadata = book.AuthorMetadata?.Value;
            if (metadata != null && !string.Equals(metadata.ForeignAuthorId, foreignAuthorId, StringComparison.OrdinalIgnoreCase))
            {
                metadata.ForeignAuthorId = foreignAuthorId;
                metadata.TitleSlug = foreignAuthorId.ToUrlSlug();
                metadata.Name = authorName;
                metadata.SortName = authorName.ToLowerInvariant();
                metadata.NameLastFirst = authorName.ToLastFirst();
                metadata.SortNameLastFirst = authorName.ToLastFirst().ToLowerInvariant();
            }

            if (book.Author?.Value?.Metadata != null)
            {
                book.Author.Value.Metadata = metadata;
                book.Author.Value.AuthorMetadataId = metadata?.Id ?? 0;
            }

            book.AuthorMetadata = metadata;
        }

        private static MetadataProviderUnavailableException IncompleteDirectWork(int workId, string reason)
        {
            return new MetadataProviderUnavailableException(
                "get-book-info", FormattableString.Invariant($"hardcover:work:{workId}"), new InvalidOperationException(reason));
        }

        private static MetadataProviderUnavailableException IncompleteWorkTitle(string workId)
        {
            return new MetadataProviderUnavailableException(
                "get-book-info",
                $"hardcover:work:{workId}",
                new InvalidOperationException("Hardcover returned the requested work without a usable title."));
        }

        private static string ReadWorkTitle(JToken token)
        {
            var title = token?.Type == JTokenType.String ? token.Value<string>()?.Trim() : null;
            return title.IsNullOrWhiteSpace() ? null : title;
        }

        private static Book MapDirectBookResult(JToken bookData, JObject exactEdition = null, (int Id, string Name)? verifiedAuthor = null)
        {
            if (bookData == null)
            {
                return null;
            }

            var id = bookData.Value<int?>("id")?.ToString();
            var title = ReadWorkTitle(bookData["title"]);
            if (id.IsNullOrWhiteSpace() || title == null)
            {
                return null;
            }

            var slug = bookData.Value<string>("slug");
            var description = bookData.Value<string>("description");
            var releaseDate = bookData.Value<string>("release_date");
            var releaseYear = bookData.Value<int?>("release_year");
            var pages = bookData.Value<int?>("pages");
            var rating = bookData.Value<double?>("rating");
            var ratingsCount = bookData.Value<int?>("ratings_count");

            var coverUrl = bookData.SelectToken("cached_image.url")?.Value<string>();
            var authorName = verifiedAuthor?.Name ?? bookData.SelectToken("cached_contributors[0].author.name")?.Value<string>()
                             ?? "Unknown Author";
            var authorId = verifiedAuthor?.Id ?? bookData.SelectToken("cached_contributors[0].author.id")?.Value<int?>();
            var authorSlug = bookData.SelectToken("cached_contributors[0].author.slug")?.Value<string>();

            // Keep the legacy synthetic edition and its metadata selection stable on refresh.
            var bestEdition = SelectBestEdition(bookData["editions"] as JArray);

            var publishedDate = ParseDate(releaseDate, releaseYear);

            // Prefer numeric author ID if available, fall back to name-based ID
            var foreignAuthorId = authorId.HasValue
                ? BuildHardcoverAuthorId(authorId.Value)
                : BuildHardcoverAuthorId(authorName);

            var authorMetadata = new AuthorMetadata
            {
                ForeignAuthorId = foreignAuthorId,
                TitleSlug = foreignAuthorId.ToUrlSlug(),
                Name = authorName,
                SortName = authorName.ToLowerInvariant(),
                NameLastFirst = authorName.ToLastFirst(),
                SortNameLastFirst = authorName.ToLastFirst().ToLowerInvariant()
            };

            var author = new Author
            {
                Metadata = authorMetadata,
                AuthorMetadataId = authorMetadata.Id
            };

            var book = new Book
            {
                ForeignBookId = $"hardcover:work:{id}",
                TitleSlug = $"hardcover:work:{id}".ToUrlSlug(),
                Title = title,
                CleanTitle = title,
                AuthorMetadata = authorMetadata,
                AuthorMetadataId = authorMetadata.Id,
                Author = author,
                ReleaseDate = publishedDate,
                Ratings = new Ratings
                {
                    Votes = ratingsCount ?? 0,
                    Value = (decimal)(rating ?? 0)
                },
                Genres = new List<string>()
            };

            var bookSeriesArray = bookData.SelectToken("book_series") as JArray;
            var firstSeries = bookSeriesArray?.FirstOrDefault();
            if (firstSeries != null && firstSeries.Type != JTokenType.Null)
            {
                var seriesName = firstSeries.SelectToken("series.name")?.Value<string>();
                if (seriesName.IsNotNullOrWhiteSpace())
                {
                    var series = new Series
                    {
                        ForeignSeriesId = $"hardcover:series:{firstSeries.SelectToken("series.id")?.Value<int>()}",
                        Title = seriesName,
                        Description = firstSeries.SelectToken("series.description") is JValue { Type: JTokenType.String } seriesDescription
                            ? seriesDescription.Value<string>()
                            : null,
                        WorkCount = firstSeries.SelectToken("series.books_count")?.Value<int>() ?? 0,
                        PrimaryWorkCount = firstSeries.SelectToken("series.primary_books_count")?.Value<int>() ?? 0,
                        Numbered = true
                    };

                    var position = firstSeries.Value<decimal?>("position");
                    var seriesLink = new SeriesBookLink
                    {
                        IsPrimary = true,
                        Position = position?.ToString(CultureInfo.InvariantCulture),
                        SeriesPosition = (int)(position ?? 0),
                        Book = book,
                        Series = series
                    };

                    series.LinkItems = new List<SeriesBookLink> { seriesLink };
                    book.SeriesLinks = new List<SeriesBookLink> { seriesLink };
                }
            }

            var bookSlug = slug.IsNotNullOrWhiteSpace() ? slug : id;
            var hardcoverBookUrl = $"https://hardcover.app/books/{bookSlug}";
            book.Links = new List<Links> { new Links { Name = "Hardcover", Url = hardcoverBookUrl } };

            Edition CreateEdition(JToken source, string foreignEditionId, int? pageCount)
            {
                var format = ResolveEditionFormat(source);
                var edition = new Edition
                {
                    ForeignEditionId = foreignEditionId,
                    TitleSlug = foreignEditionId.ToUrlSlug(),
                    Title = title,
                    ReleaseDate = ParseDate(source?.Value<string>("release_date"), source?.Value<int?>("release_year")) ?? publishedDate,
                    Language = source?.SelectToken("language.language")?.Value<string>(),
                    Publisher = source?.SelectToken("publisher.name")?.Value<string>(),
                    Isbn13 = source?.Value<string>("isbn_13"),
                    Asin = source?.Value<string>("asin"),
                    Format = format,
                    IsEbook = format == EbookFormat,
                    Book = book,
                    PageCount = pageCount ?? 0,
                    Overview = description,
                    Ratings = new Ratings
                    {
                        Votes = ratingsCount ?? 0,
                        Value = (decimal)(rating ?? 0)
                    },
                    Links = new List<Links> { new Links { Name = "Hardcover", Url = hardcoverBookUrl } }
                };

                var editionCoverUrl = source?.SelectToken("cached_image.url")?.Value<string>();
                if (editionCoverUrl.IsNotNullOrWhiteSpace())
                {
                    var sourceId = source.Value<long?>("id");
                    edition.Images.Add(new MediaCover.MediaCover(MediaCoverTypes.Cover, editionCoverUrl)
                    {
                        SourceProvider = HardcoverProviderName,
                        SourceId = sourceId > 0 ? $"{ProviderEditionIdPrefix}{sourceId}" : null
                    });
                }
                else if (coverUrl.IsNotNullOrWhiteSpace())
                {
                    edition.Images.Add(new MediaCover.MediaCover(MediaCoverTypes.Cover, coverUrl)
                    {
                        SourceProvider = HardcoverProviderName,
                        SourceId = book.ForeignBookId
                    });
                }

                return edition;
            }

            if (exactEdition != null)
            {
                book.Editions = new List<Edition>
                {
                    CreateEdition(exactEdition, ProviderEditionIdPrefix + exactEdition.Value<int>("id").ToString(CultureInfo.InvariantCulture), pages)
                };

                return book;
            }

            var editions = new List<Edition>
            {
                CreateEdition(bestEdition, $"hardcover:edition:{id}", pages ?? bestEdition?.Value<int?>("pages"))
            };

            var legacySourceId = bestEdition?.Value<long?>("id");
            var ebookEdition = SelectBestSourceEdition(bookData["ebooks"] as JArray, EbookFormat);
            var audiobookEdition = SelectBestSourceEdition(bookData["audiobooks"] as JArray, AudiobookFormat);

            foreach (var source in new[] { ebookEdition, audiobookEdition }.Where(candidate => candidate != null))
            {
                var sourceId = source.Value<long>("id");
                if (sourceId != legacySourceId)
                {
                    editions.Add(CreateEdition(source, $"{ProviderEditionIdPrefix}{sourceId}", source.Value<int?>("pages") ?? pages));
                }
            }

            book.Editions = editions;

            return book;
        }

        private static JToken SelectBestSourceEdition(JArray editions, string format)
        {
            return SelectBestEdition(editions?.Where(edition => edition.Type == JTokenType.Object)
                .Where(edition => edition.Value<long?>("id") > 0 && ResolveEditionFormat(edition) == format)
                .ToList());
        }

        private static string ResolveEditionFormat(JToken edition)
        {
            var editionFormat = ClassifyEditionLabel(edition?.Value<string>("edition_format"));
            var physicalFormat = ClassifyEditionLabel(edition?.Value<string>("physical_format"));
            if (editionFormat != null && physicalFormat != null && editionFormat != physicalFormat)
            {
                return Edition.UnclassifiedFormat;
            }

            // Hardcover reading_formats: 1 = Read, 2 = Listened, 3 = Both, 4 = Ebook.
            // Read and Both need edition-level evidence to establish a format.
            var readingFormat = edition?.Value<int?>("reading_format_id") switch
            {
                2 => AudiobookFormat,
                4 => EbookFormat,
                _ => null
            };

            var labelFormat = editionFormat ?? physicalFormat;
            if (readingFormat != null && labelFormat != null && readingFormat != labelFormat)
            {
                return Edition.UnclassifiedFormat;
            }

            return readingFormat ?? labelFormat ?? Edition.UnclassifiedFormat;
        }

        private static string ClassifyEditionLabel(string label)
        {
            return label?.Trim().ToLowerInvariant() switch
            {
                "ebook" or "e-book" or "kindle" or "kindle edition" or "epub" or "mobi" or "azw3" or "pdf" => EbookFormat,
                "audiobook" or "audio book" or "audio cd" or "audio cassette" or "audible audio" or "mp3 cd" or "m4b" => AudiobookFormat,
                "paperback" or "hardcover" or "hardback" or "mass market paperback" or "trade paperback" or "board book" or "library binding" or "print" => Edition.PrintFormat,
                _ => null
            };
        }

        /// <summary>
        /// Selects the best edition from a JSON array of Hardcover editions.
        /// Prefers English (or null-language) editions with the most identifiers
        /// and page data to avoid importing non-English metadata when an English
        /// edition is available.
        /// </summary>
        private static JToken SelectBestEdition(IList<JToken> editions)
        {
            if (editions == null || !editions.Any())
            {
                return null;
            }

            if (editions.Count == 1)
            {
                return editions[0];
            }

            // Score each edition: prefer English language, then null language,
            // then presence of ISBN/ASIN/pages.
            JToken best = null;
            var bestScore = -1;

            foreach (var ed in editions)
            {
                var lang = ed.SelectToken("language.language")?.Value<string>();
                var score = 0;

                // Strong preference for English
                if (lang != null && lang.Equals("English", StringComparison.OrdinalIgnoreCase))
                {
                    score += 100;
                }
                else if (lang == null || string.IsNullOrWhiteSpace(lang))
                {
                    // Null/unknown language is neutral — might be English
                    score += 50;
                }

                // Penalise known non-English
                // (score stays 0 for non-English, which is less than null/English)

                // Bonus for identifiers and page data
                if (ed.Value<string>("isbn_13").IsNotNullOrWhiteSpace())
                {
                    score += 10;
                }

                if (ed.Value<string>("asin").IsNotNullOrWhiteSpace())
                {
                    score += 10;
                }

                if ((ed.Value<int?>("pages") ?? 0) > 0)
                {
                    score += 5;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = ed;
                }
            }

            return best ?? editions[0];
        }

        private bool IsDeterministicErrorCooldownActive(out DateTime? cooldownUntilUtc)
        {
            cooldownUntilUtc = _deterministicSearchCooldownUntilUtc;
            return cooldownUntilUtc.HasValue && cooldownUntilUtc.Value > DateTime.UtcNow;
        }

        private static bool IsDeterministicSearchError(string error)
        {
            if (error.IsNullOrWhiteSpace())
            {
                return false;
            }

            return error.IndexOf("query_by_weights", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   error.IndexOf("query_by fields", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   error.IndexOf("number of weights", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void RegisterDeterministicSearchError(string error)
        {
            var failureCount = Interlocked.Increment(ref _consecutiveDeterministicSearchErrors);

            if (failureCount < DeterministicErrorThreshold)
            {
                return;
            }

            var cooldownUntilUtc = DateTime.UtcNow.Add(DeterministicErrorCooldown);
            _deterministicSearchCooldownUntilUtc = cooldownUntilUtc;
            _logger.Warn("Hardcover search entering cooldown until {0:u} after {1} consecutive deterministic provider errors: {2}", cooldownUntilUtc, failureCount, error);
        }

        private void ResetDeterministicSearchErrorState()
        {
            if (_consecutiveDeterministicSearchErrors == 0 && !_deterministicSearchCooldownUntilUtc.HasValue)
            {
                return;
            }

            Interlocked.Exchange(ref _consecutiveDeterministicSearchErrors, 0);
            _deterministicSearchCooldownUntilUtc = null;
        }

        private bool HasConfiguredToken()
        {
            return Environment.GetEnvironmentVariable(HardcoverApiTokenEnvironmentVariable).IsNotNullOrWhiteSpace() ||
                   _configService.HardcoverApiToken.IsNotNullOrWhiteSpace();
        }

        private bool TryResolveToken(out string token, out string tokenSource)
        {
            token = string.Empty;
            tokenSource = "missing";

            if (!_configService.EnableHardcoverFallback)
            {
                tokenSource = "disabled";
                return false;
            }

            var rawToken = Environment.GetEnvironmentVariable(HardcoverApiTokenEnvironmentVariable);

            if (rawToken.IsNotNullOrWhiteSpace())
            {
                token = NormalizeBearerToken(rawToken.Trim());
                tokenSource = "environment";
                return token.IsNotNullOrWhiteSpace();
            }

            rawToken = _configService.HardcoverApiToken;

            if (rawToken.IsNullOrWhiteSpace())
            {
                return false;
            }

            token = NormalizeBearerToken(rawToken.Trim());
            tokenSource = "config";
            return token.IsNotNullOrWhiteSpace();
        }

        private List<HardcoverSearchResult> ParseSearchResults(HardcoverSearchPayload payload)
        {
            var parsed = GetSearchResultsToken(payload)?.ToObject<HardcoverSearchResults>();
            var hits = parsed?.Hits ?? new List<HardcoverSearchHit>();

            return hits
                .Select(x => x?.Document)
                .Where(x => x != null)
                .ToList();
        }

        private JToken GetSearchResultsToken(HardcoverSearchPayload payload)
        {
            var results = payload?.Results;
            if (results?.Type != JTokenType.String)
            {
                return results;
            }

            var raw = results.ToObject<string>();
            if (raw.IsNullOrWhiteSpace())
            {
                return null;
            }

            try
            {
                return (JToken)Json.Deserialize(raw, typeof(JToken));
            }
            catch (Exception ex)
            {
                _logger.Warn(ex, "Hardcover returned an unparsable search result payload.");
                return null;
            }
        }

        private bool ValidateGraphQlResponse(HardcoverGraphQlResponse response, string operation)
        {
            if (response == null)
            {
                _logger.Warn("Hardcover returned null response for {0}.", operation);
                return false;
            }

            if (response.Errors != null && response.Errors.Any())
            {
                _logger.Warn("Hardcover GraphQL returned {0} error(s) for {1}.", response.Errors.Count, operation);

                if (response.Data == null)
                {
                    return false;
                }
            }

            if (response.Data == null)
            {
                _logger.Warn("Hardcover GraphQL response missing 'data' envelope for {0}.", operation);
                return false;
            }

            return true;
        }

        private void ValidateSearchResults(List<HardcoverSearchResult> results)
        {
            var missingIds = results.Count(r => r.Id.IsNullOrWhiteSpace());
            var missingTitles = results.Count(r => ReadWorkTitle(r.Title) == null);
            var missingAuthors = results.Count(r =>
                (r.Contributions == null || !r.Contributions.Any()) &&
                (r.AuthorNames == null || !r.AuthorNames.Any()));

            if (missingIds > 0)
            {
                _logger.Warn("Hardcover returned {0}/{1} result(s) with missing IDs for book search — these will be skipped", missingIds, results.Count);
            }

            if (missingTitles > 0)
            {
                _logger.Debug("Hardcover returned {0}/{1} book search results without usable titles. These results will be skipped.", missingTitles, results.Count);
            }

            if (missingAuthors > 0)
            {
                _logger.Debug("Hardcover returned {0}/{1} result(s) with no author information for book search — 'Unknown Author' will be used", missingAuthors, results.Count);
            }
        }

        private static string BuildSearchQuery(string title, string author)
        {
            var parts = new List<string>();

            if (title.IsNotNullOrWhiteSpace())
            {
                parts.Add(title.Trim());
            }

            if (author.IsNotNullOrWhiteSpace())
            {
                parts.Add(author.Trim());
            }

            return string.Join(" ", parts).Trim();
        }

        private static string NormalizeBearerToken(string token)
        {
            if (token.IsNullOrWhiteSpace())
            {
                return string.Empty;
            }

            if (token.StartsWith("Bearer ", StringComparison.InvariantCultureIgnoreCase))
            {
                return token.Substring("Bearer ".Length).Trim();
            }

            return token.Trim();
        }

        private static Book MapBook(HardcoverSearchResult result)
        {
            var title = ReadWorkTitle(result?.Title);
            if (title == null || result.Id.IsNullOrWhiteSpace())
            {
                return null;
            }

            var contributor = result.Contributions?.FirstOrDefault(x => x?.Author?.Name.IsNotNullOrWhiteSpace() == true);
            var authorName = contributor?.Author?.Name?.Trim()
                             ?? result.AuthorNames?.FirstOrDefault(x => x.IsNotNullOrWhiteSpace())?.Trim()
                             ?? "Unknown Author";
            var authorId = contributor?.Author?.Id;

            var publishedDate = ParseDate(result.ReleaseDate, result.ReleaseYear);
            var isbn13 = result.Isbns?.FirstOrDefault(x => IsIsbn13(x));
            var coverUrl = result.Image?.Url;

            // Prefer numeric author ID if available, fall back to name-based ID
            var foreignAuthorId = authorId.HasValue && authorId.Value > 0
                ? BuildHardcoverAuthorId(authorId.Value)
                : BuildHardcoverAuthorId(authorName);

            var authorMetadata = new AuthorMetadata
            {
                ForeignAuthorId = foreignAuthorId,
                TitleSlug = foreignAuthorId.ToUrlSlug(),
                Name = authorName,
                SortName = authorName.ToLowerInvariant(),
                NameLastFirst = authorName.ToLastFirst(),
                SortNameLastFirst = authorName.ToLastFirst().ToLowerInvariant()
            };

            var author = new Author
            {
                Metadata = authorMetadata,
                AuthorMetadataId = authorMetadata.Id
            };

            var book = new Book
            {
                ForeignBookId = $"hardcover:work:{result.Id}",
                TitleSlug = $"hardcover:work:{result.Id}".ToUrlSlug(),
                Title = title,
                CleanTitle = title,
                AuthorMetadata = authorMetadata,
                AuthorMetadataId = authorMetadata.Id,
                Author = author,
                ReleaseDate = publishedDate,
                Ratings = new Ratings
                {
                    Votes = result.RatingsCount ?? 0,
                    Value = (decimal)(result.Rating ?? 0)
                },
                Genres = new List<string>()
            };

            if (result.FeaturedSeries?.Series != null && result.FeaturedSeries.Series.Name.IsNotNullOrWhiteSpace())
            {
                var series = new Series
                {
                    ForeignSeriesId = $"hardcover:series:{result.FeaturedSeries.Series.Id}",
                    Title = result.FeaturedSeries.Series.Name,
                    WorkCount = result.FeaturedSeries.Series.BooksCount,
                    PrimaryWorkCount = result.FeaturedSeries.Series.PrimaryBooksCount,
                    Numbered = true
                };

                var seriesLink = new SeriesBookLink
                {
                    IsPrimary = true,
                    Position = result.FeaturedSeries.Position?.ToString(CultureInfo.InvariantCulture),
                    SeriesPosition = (int)(result.FeaturedSeries.Position ?? 0),
                    Book = book,
                    Series = series
                };

                series.LinkItems = new List<SeriesBookLink> { seriesLink };
                book.SeriesLinks = new List<SeriesBookLink> { seriesLink };
            }

            var edition = new Edition
            {
                ForeignEditionId = $"hardcover:edition:{result.Id}",
                TitleSlug = $"hardcover:edition:{result.Id}".ToUrlSlug(),
                Title = title,
                ReleaseDate = publishedDate,
                Language = result.Language,
                Isbn13 = isbn13,
                Format = DetermineFormat(result),
                IsEbook = result.HasEbook,
                Book = book,
                PageCount = result.Pages ?? 0,
                Overview = result.Description,
                Ratings = new Ratings
                {
                    Votes = result.RatingsCount ?? 0,
                    Value = (decimal)(result.Rating ?? 0)
                }
            };

            if (coverUrl.IsNotNullOrWhiteSpace())
            {
                edition.Images.Add(new MediaCover.MediaCover(MediaCoverTypes.Cover, coverUrl)
                {
                    SourceProvider = HardcoverProviderName,
                    SourceId = book.ForeignBookId
                });
            }

            book.Editions = new List<Edition> { edition };

            // Populate Links for author, book, and edition
            var bookSlug = result.Slug.IsNotNullOrWhiteSpace() ? result.Slug : result.Id;
            var hardcoverBookUrl = $"https://hardcover.app/books/{bookSlug}";
            book.Links = new List<Links> { new Links { Name = "Hardcover", Url = hardcoverBookUrl } };
            edition.Links = new List<Links> { new Links { Name = "Hardcover", Url = hardcoverBookUrl } };

            return book;
        }

        private static DateTime? ParseDate(string rawDate, int? releaseYear)
        {
            if (rawDate.IsNotNullOrWhiteSpace())
            {
                if (DateTime.TryParse(rawDate.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
                {
                    return parsed;
                }
            }

            if (releaseYear is > 0 and <= 9999)
            {
                return new DateTime(releaseYear.Value, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            }

            return null;
        }

        private static string NormalizeId(string value)
        {
            var normalized = value.ToLowerInvariant().Trim();
            normalized = string.Join("-", normalized.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries));

            return new string(normalized.Where(c => char.IsLetterOrDigit(c) || c == '-').ToArray());
        }

        private static bool IsMatchingAuthor(string candidate, string expected)
        {
            if (candidate.IsNullOrWhiteSpace() || expected.IsNullOrWhiteSpace())
            {
                return false;
            }

            var normalizedCandidate = candidate.Trim();
            var normalizedExpected = expected.Trim();

            return string.Equals(normalizedCandidate, normalizedExpected, StringComparison.InvariantCultureIgnoreCase) ||
                   normalizedCandidate.IndexOf(normalizedExpected, StringComparison.InvariantCultureIgnoreCase) >= 0 ||
                   normalizedExpected.IndexOf(normalizedCandidate, StringComparison.InvariantCultureIgnoreCase) >= 0;
        }

        private static Author BuildAuthorFromName(string name)
        {
            if (name.IsNullOrWhiteSpace())
            {
                return null;
            }

            var trimmed = name.Trim();
            var metadata = new AuthorMetadata
            {
                ForeignAuthorId = BuildHardcoverAuthorId(trimmed),
                TitleSlug = BuildHardcoverAuthorId(trimmed).ToUrlSlug(),
                Name = trimmed,
                SortName = trimmed.ToLowerInvariant(),
                NameLastFirst = trimmed.ToLastFirst(),
                SortNameLastFirst = trimmed.ToLastFirst().ToLowerInvariant(),
                Ratings = new Ratings { Votes = 0, Value = 0 }
            };

            return new Author
            {
                Metadata = metadata,
                CleanName = Parser.Parser.CleanAuthorName(trimmed),
                Books = new List<Book>(),
                Series = new List<Series>()
            };
        }

        private static void FillMissingSeriesDescriptions(List<Series> authorSeries, List<Book> books)
        {
            var missingDescriptions = authorSeries.Where(series => series.Description.IsNullOrWhiteSpace()).ToList();
            if (missingDescriptions.Count == 0)
            {
                return;
            }

            // The complete membership snapshot stays authoritative. Book metadata can
            // fill a missing description for the same provider series identity.
            var descriptions = books.SelectMany(book => book.SeriesLinks?.Value ?? Enumerable.Empty<SeriesBookLink>())
                .Select(link => link?.Series?.Value)
                .Where(series => series != null && series.ForeignSeriesId.IsNotNullOrWhiteSpace() && series.Description.IsNotNullOrWhiteSpace())
                .ToLookup(series => series.ForeignSeriesId, series => series.Description.Trim(), StringComparer.Ordinal);

            foreach (var series in missingDescriptions)
            {
                var candidates = descriptions[series.ForeignSeriesId].Distinct(StringComparer.Ordinal).Take(2).ToList();
                if (candidates.Count == 1)
                {
                    series.Description = candidates[0];
                }
            }
        }

        private static List<Series> BuildAuthorSeries(IEnumerable<Book> books)
        {
            var links = books?
                .Where(book => book?.SeriesLinks?.Value?.Any() == true)
                .SelectMany(book => book.SeriesLinks.Value)
                .Where(link => link?.Series?.Value != null &&
                               link.Series.Value.ForeignSeriesId.IsNotNullOrWhiteSpace() &&
                               link.Book?.Value != null &&
                               link.Book.Value.ForeignBookId.IsNotNullOrWhiteSpace())
                .ToList() ?? new List<SeriesBookLink>();

            if (!links.Any())
            {
                return new List<Series>();
            }

            var grouped = links
                .GroupBy(link => link.Series.Value.ForeignSeriesId, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var series = new List<Series>();

            foreach (var group in grouped)
            {
                var template = group.First().Series.Value;
                var description = group.Select(link => link.Series.Value.Description)
                    .Where(value => value.IsNotNullOrWhiteSpace())
                    .Select(value => value.Trim())
                    .Distinct(StringComparer.Ordinal)
                    .ExclusiveOrDefault();
                var dedupedLinks = group
                    .GroupBy(link => link.Book.Value.ForeignBookId, StringComparer.OrdinalIgnoreCase)
                    .Select(linkGroup => linkGroup
                        .OrderByDescending(link => link.IsPrimary)
                        .ThenBy(link => link.SeriesPosition)
                        .First())
                    .ToList();

                var hydrated = new Series
                {
                    ForeignSeriesId = template.ForeignSeriesId,
                    Title = template.Title,
                    Description = description,
                    Numbered = dedupedLinks.Any(link => link.Position.IsNotNullOrWhiteSpace()),
                    WorkCount = dedupedLinks.Count,
                    PrimaryWorkCount = dedupedLinks.Count(link => link.IsPrimary),
                    LinkItems = dedupedLinks
                };

                foreach (var link in dedupedLinks)
                {
                    link.Series = hydrated;
                }

                series.Add(hydrated);
            }

            return series.OrderBy(x => x.Title).ToList();
        }

        private static string DetermineFormat(HardcoverSearchResult result)
        {
            if (result == null)
            {
                return "Book";
            }

            if (result.HasAudiobook && !result.HasEbook)
            {
                return "Audiobook";
            }

            if (result.HasEbook)
            {
                return "Ebook";
            }

            return "Book";
        }

        private static bool IsIsbn13(string value)
        {
            if (value.IsNullOrWhiteSpace())
            {
                return false;
            }

            var normalized = new string(value.Where(char.IsDigit).ToArray());
            return normalized.Length == 13;
        }

        private static string BuildHardcoverAuthorId(string authorName)
        {
            var value = authorName.IsNotNullOrWhiteSpace() ? authorName.Trim() : "unknown";
            return $"hardcover:author:{Uri.EscapeDataString(value)}";
        }

        private static string BuildHardcoverAuthorId(int numericId)
        {
            return $"hardcover:author:{numericId}";
        }

        /// <summary>
        /// Attempts to parse a numeric Hardcover author ID from a ForeignAuthorId string.
        /// Returns true if the token after "hardcover:author:" is a positive integer.
        /// </summary>
        private static bool TryParseNumericHardcoverAuthorId(string foreignAuthorId, out int numericId)
        {
            numericId = 0;

            if (foreignAuthorId.IsNullOrWhiteSpace())
            {
                return false;
            }

            const string prefix = "hardcover:author:";
            var raw = foreignAuthorId.Trim();

            if (!raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            var token = raw.Substring(prefix.Length);
            return int.TryParse(token, out numericId) && numericId > 0;
        }

        private static string DecodeAuthorToken(string foreignAuthorId)
        {
            if (foreignAuthorId.IsNullOrWhiteSpace())
            {
                return null;
            }

            const string prefix = "hardcover:author:";
            var raw = foreignAuthorId.Trim();
            if (raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                raw = raw.Substring(prefix.Length);
            }

            return Uri.UnescapeDataString(raw).Replace('+', ' ').Trim();
        }

        private static string NormalizeHardcoverBookToken(string foreignBookId)
        {
            if (foreignBookId.IsNullOrWhiteSpace())
            {
                return null;
            }

            const string prefix = "hardcover:work:";
            var raw = foreignBookId.Trim();
            if (raw.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                raw = raw.Substring(prefix.Length);
            }

            return Uri.UnescapeDataString(raw).Trim();
        }

        private static string ExtractBookToken(string foreignBookId)
        {
            return NormalizeHardcoverBookToken(foreignBookId);
        }

        private static string BuildScopedQueryFromBookId(string id)
        {
            return id.IsNotNullOrWhiteSpace() ? id.Trim() : string.Empty;
        }
    }

    public class HardcoverGraphQlResponse
    {
        public HardcoverGraphQlData Data { get; set; }

        [JsonProperty("errors")]
        public List<HardcoverGraphQlError> Errors { get; set; }
    }

    public class HardcoverGraphQlError
    {
        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("extensions")]
        public JToken Extensions { get; set; }
    }

    public class HardcoverGraphQlData
    {
        public HardcoverSearchPayload Search { get; set; }
    }

    public class HardcoverSearchPayload
    {
        [JsonProperty("error")]
        public string Error { get; set; }

        [JsonProperty("ids")]
        public List<int> Ids { get; set; }

        [JsonProperty("results")]
        public JToken Results { get; set; }
    }

    public class HardcoverSearchResults
    {
        [JsonProperty("found")]
        public int Found { get; set; }

        [JsonProperty("hits")]
        public List<HardcoverSearchHit> Hits { get; set; }
    }

    public class HardcoverSearchHit
    {
        [JsonProperty("document")]
        public HardcoverSearchResult Document { get; set; }
    }

    public class HardcoverSearchResult
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("title")]
        public JToken Title { get; set; }

        [JsonProperty("description")]
        public string Description { get; set; }

        [JsonProperty("author_names")]
        public List<string> AuthorNames { get; set; }

        [JsonProperty("contributions")]
        public List<HardcoverContributorResult> Contributions { get; set; }

        [JsonProperty("series_names")]
        public List<string> SeriesNames { get; set; }

        [JsonProperty("featured_series")]
        public HardcoverFeaturedSeriesResult FeaturedSeries { get; set; }

        [JsonProperty("isbns")]
        public List<string> Isbns { get; set; }

        [JsonProperty("image")]
        public HardcoverImageResult Image { get; set; }

        [JsonProperty("rating")]
        public double? Rating { get; set; }

        [JsonProperty("ratings_count")]
        public int? RatingsCount { get; set; }

        [JsonProperty("pages")]
        public int? Pages { get; set; }

        [JsonProperty("language")]
        public string Language { get; set; }

        [JsonProperty("has_audiobook")]
        public bool HasAudiobook { get; set; }

        [JsonProperty("has_ebook")]
        public bool HasEbook { get; set; }

        [JsonProperty("release_year")]
        public int? ReleaseYear { get; set; }

        [JsonProperty("release_date")]
        public string ReleaseDate { get; set; }

        [JsonProperty("slug")]
        public string Slug { get; set; }
    }

    public class HardcoverContributorResult
    {
        [JsonProperty("author")]
        public HardcoverAuthorResult Author { get; set; }
    }

    public class HardcoverAuthorResult
    {
        [JsonProperty("id")]
        public int? Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }
    }

    public class HardcoverImageResult
    {
        [JsonProperty("url")]
        public string Url { get; set; }
    }

    public class HardcoverFeaturedSeriesResult
    {
        [JsonProperty("position")]
        public decimal? Position { get; set; }

        [JsonProperty("series")]
        public HardcoverSeriesResult Series { get; set; }
    }

    public class HardcoverSeriesResult
    {
        [JsonProperty("id")]
        public int Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("books_count")]
        public int BooksCount { get; set; }

        [JsonProperty("primary_books_count")]
        public int PrimaryBooksCount { get; set; }
    }
}
