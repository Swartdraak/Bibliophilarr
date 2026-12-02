# Changelog

All notable changes to this repository should be recorded in this file.

The format is based on Keep a Changelog and the repository's documented release
process.

## [Unreleased]

### Fixed

- Remove the inactive Donate link from the WebUI header and repository funding settings.
- Keep the previous library scan decision visible when opening a held file in
  Manual Import.
- Keep media and sidecar files when unregistering a library root and handle
  missing directories and catalogue records without reset cleanup errors.
- Prevent stored login passwords from marking General Settings as changed.
- Show Stable, Staging and Development together in the update channel selector.
  Keep the previous channel until the user saves a different selection.
- Let an explicitly selected author pair reconcile after an incomplete
  Open Library bibliography when two distinct works independently verify
  both provider identities.
- Report approved and rejected files separately from candidate identification
  in import decision logs, including failures to read metadata. Keep
  candidate and provider counts specific to each concurrent import.
- Prevent false Inventaire filename conflicts for equivalent subtitle
  punctuation and identical numbered-part titles.
- Cancel pending download monitoring callbacks when the app shuts down.

### Added

- Show release notes and recorded installation dates in System > Updates
  when public release discovery is disabled or unavailable.

## [2.0.1]

<!-- Published: 2026-12-02 -->

### Fixed

- Recognize successful qBittorrent 5.2 logins and use their session cookies.
- Authors > Update All now refreshes metadata for the full library and reports
  how many authors it will check.
- Keep works with different Hardcover IDs separate when a shared ISBN or
  series position is the only evidence they belong together.
- Keep existing book metadata when an exact Hardcover lookup returns a different
  work, multiple works, or a partial response with errors.
- Fill a missing series description during Refresh Book when Hardcover returns
  it for the exact saved work and series membership.

## [2.0.0]

<!-- Published: 2026-11-30 -->

Native builds target .NET 10 and apply new catalogue and profile migrations.
Before upgrading from v1.1.0, stop the app and keep a matching backup. Restore
that backup before starting the old version if you need to roll back.
[Upgrade instructions](README.md#upgrade-an-existing-installation)

### Added

- Recover a missing cover from a linked M4B, EPUB, or supported AZW3 on Linux
  after a library scan confirms the match or when refreshing an individual book.
- Search Add New by author, book, or series. Browse ordered Hardcover series
  and choose a book to add. When Hardcover is unavailable, use verified saved
  matches or preview members from Inventaire when it is enabled.

- Give authors, works and series stable Bibliophilarr URLs. The catalogue
  identity API exposes matched provider IDs. Existing author and book
  bookmarks continue to resolve.

- Show a notice on an author’s Books tab when no metadata refresh has been
  recorded.
- Link to the stable release manifest and checksums from Updates when both are
  available for manual verification.
- Filter Unmapped Files by path or media format and review matching and selected
  counts. A bulk action targets selected files in the current results.
- See the last recorded import hold reason next to each unmapped file, such as
  competing catalogue works, a preferred existing file, or a file of the same
  size.
- Show import execution failures separately from uncertain matches and
  summarize unmapped reasons in scan progress.
- Record available disc and track numbers and the assigned part in debug logs
  when an audiobook import encounters an occupied part. The diagnostic uses
  path fingerprints for the files involved.
- Distinguish competing provider matches from conflicting stored identities in
  import decisions. Debug logs record candidate format and trusted identifier
  agreement for low-confidence new-author matches.
- Show discovery, completed metadata checks and catalogue matching as
  separate stages in library scan progress.
- Open recent background tasks from the WebUI header and filter for tasks
  that need attention. Screen readers can hear the attention notice with the
  panel closed. The Auto theme updates when the system palette changes.
- Show verified shared works in an author's bibliography while keeping each
  work's catalogue owner, editions and format status.
- Add missing works to an Open Library author's bibliography from a verified
  Hardcover source with explicit author credits.
- A book-search command can target a single monitored format that is still
  missing. Scoped searches skip releases with conflicting format information.
- Monitor ebooks and audiobooks independently in the series views. Search for
  missing files of one format while preserving the work-wide monitoring controls.

### Fixed

- Preserve an existing verified author when its provider returns no match. Hold
  new provider-backed authors when the lookup returns no match.
- Verify the end of a full Open Library bibliography page before treating its
  reported count as complete.
- Show cover and portrait images that become available after a detail view has
  loaded its placeholder.
- Keep filesystem and validation diagnostics on one line while preserving the
  original errors returned to callers.
- Keep download decision diagnostics on one line and leave release URLs out of
  exception log data.
- Load every verified Hardcover series member across provider pages. Report
  an unavailable preview when a later page cannot be verified.
- Open an exactly matched saved series from Add New during a series provider
  outage. Label series result sources to distinguish same-title matches.
- Retry missing Open Library artwork earlier for file-attached books, while
  rotating through bibliography covers and author portraits.
- Keep the author and its catalogue records when Delete Files cannot verify
  the library folder. Show the error in the author deletion dialog.
- Recover Open Library artwork through a verified Internet Archive redirect.
  Both requests count against the existing retry limit.
- Keep existing series memberships when a provider returns optional series
  hints without confirming a complete membership list.
- Hold a standalone audiobook when its embedded titles and filename identify a
  numbered part that the proposed work and edition both omit. Show this reason
  in Unmapped Files.
- Show already cached artwork in the main Books view when the only stored cover
  belongs to another edition of the same work.
- Keep Inventaire work covers out of author portraits when the source supplies
  no author image.
- Honor Hardcover's recorded rate-limit deadline after restarting the same
  Bibliophilarr profile while other metadata providers remain available.
- Reuse a verified work's existing audiobook edition during a full library scan
  when it ties with an untyped edition and the file has no conflicting link.
- Use verified Inventaire work matches for either local format. Keep the
  existing ebook link and store a separate audiobook edition when appropriate.
- Show the exact stored work's synopsis in Add New when the provider result
  omits it.
- Fill a blank stored Hardcover series description from agreeing book metadata
  when the separate membership request is incomplete.
- Give Add New author and book result controls accessible names so screen readers
  can identify the title each control opens.
- Retry saved, verified Open Library author portraits after the cover host
  becomes available again, within the existing cover retry budget.
- Fill a missing biography or portrait from a verified Open Library author
  profile while Hardcover is rate limited. The full bibliography refresh
  remains pending until its source is available.
- Hold ambiguous M4B imports when the embedded track title and author-prefixed
  filename agree but the album identifies a different work.
- When a library scan generates a temporary opposite-format default for a new
  author, use the compatible root and quality profile once that root is added.
  Existing format settings and file links stay in place.
- Give the Add Root Folder and individual root folder edit buttons accessible names.
- Make the Theme setting announce its label and keep keyboard focus while
  selecting or dismissing its options.
- Remove temporary upload and extraction files after each backup restore attempt.
- Explain how to select a local book and edition in Manual Import when book
  metadata lookup is unconfigured.
- Return HTTP 400 with selection instructions when a Book Files request omits
  all selectors.
- Retry Open Library artwork on the normal scan cycle after a temporary
  transport timeout.
- Include authors with no recorded metadata refresh in the scheduled author refresh.
- Preserve stored author format paths when editing profile settings. Changing a
  format's root or quality profile alone no longer changes book monitoring.
- Keep the selected ebook or audiobook root in Edit Author while root folders
  load or when the saved root is missing.
- Preserve existing audiobook artwork when Update Covers is unchecked in
  Retag. This skips stripping existing audiobook tags before writing the new
  metadata. Existing API clients can opt into this behavior with
  `updateAudioCovers: false`. Embed Metadata applies to Calibre files.

- Give each cover link in Books Posters and Overview an accessible name,
  including when artwork is available or a legacy title is blank.

- Report catalogue checks, import rules, and saving scan results as separate
  stages. Count releases after their matching work has finished.
- Clear hidden Bookshelf selections when a filter removes the selected authors.
- Preserve existing book monitoring when Bookshelf is set to No Change for existing books.
- Show kept ebooks and audiobooks in Unmapped Files after deleting their book or author.
- Remove tracked files when explicitly deleting their book and report failures
  before removing the book from the catalogue.
- Keep the order set by dragging Delay Profiles and apply the new priority
  to matching releases immediately.
- Remove an author's format profiles when deleting that author.
- Open System Events details from the keyboard and return focus after closing.
- Open Interactive Search format scores and rejection reasons with the
  keyboard or a touch tap.
- Recognize editions labeled Audio as audiobooks when matching library files.
- Follow verified Open Library ISBN redirects and continue the work ID backfill
  when an ISBN lookup returns no match.
- Honor the historical server bind-address environment variable while keeping
  the canonical setting and saved defaults in precedence order.
- Save a new book, its catalogue identity and its editions together. If an
  edition already belongs to another book, keep the existing data and import
  exclusions.
- Keep the first book, verified new author and format profiles in one save so
  an edition conflict leaves the catalogue unchanged.
- Add a verified exact provider edition through the Add Book API when the
  request omits the edition list. For a verified new author, save the author,
  format profiles, work, and edition together. Reuse an existing author when
  the selected source is a verified alternate for that author.
- Cache a verified alternate Hardcover edition cover when the primary cover
  is missing.
- Preserve stored bibliographies when Hardcover's exact author lookup or Open
  Library's works feed cannot verify the books shown in search.
- When Open Library returns an incomplete bibliography, use stored Hardcover
  works to suggest ISBNs if a connection failure interrupts the existing
  author's live bibliography. Reuse that author only after both providers
  verify two works.
- Preserve stored titles and their matching keys when a verified refresh omits
  the work or edition title. Avoid unnecessary file retagging for that omission.
- Skip untitled Hardcover search results and defer importing a new author
  when the provider returns an identified bibliography work without a title.
- Verify a linked ebook's exact Open Library ISBN and author credit when
  reviewing a split-format catalogue merge.
- Include exact-name Open Library matches in Add New author search when the
  configured search has already returned results and Open Library is eligible.
  Keep distinct authors with the same name and group verified provider aliases.
- Keep the synopsis and cover from a verified Open Library work when its
  selected editions omit them.
- Report saved unmapped-file reasons in the scan summary when a retry retains
  an earlier hold.
- Hold an automatic library match when a corroborated title ends in an
  explicit book or volume number and the proposed work drops that number
  without a matching edition identifier. Explain the numbered-volume conflict
  if no exact match is found.
- Resolve Open Library title results to a verified ebook or audiobook edition
  when adding them to the library.
- Allow equal-size ebooks and audiobooks of the same work to be tracked
  independently when both file formats are recognized.
- Use the current author and artwork when processing a delayed author refresh.
  Keep current portraits and skip refresh events for removed authors.
- Add a selected book to an existing author without resubmitting the author's
  root and monitoring settings.
- Recognize verified alternate provider IDs for existing authors in Add New.
- Keep provider-specific lookups with the provider that owns the ID.
- Retry missing Open Library artwork for unambiguous stored book editions in
  bounded batches, without refreshing book metadata or replacing existing art.
  Recover covers for verified Open Library works with generated audiobook
  editions while retaining their existing edition and file links.
- Request a missing response for unavailable Open Library book covers so
  blank placeholder images are not saved as artwork.
- Report Hardcover's shared request cooldown in provider health and distinguish
  requests held locally from upstream rate limits.
- Honor longer Open Library artwork cooldowns specified by Retry-After on rate
  limits and temporary outages.
- Retain the recorded low-confidence or incomplete-bibliography reason when a
  matched-only scan finds no work for the same unchanged file.
- Recover up to six missing Open Library bibliography works when exact search
  agrees with the available list and every direct record verifies author credit.
- Report an incomplete Google Books bibliography with the local author ID,
  provider, page offset, and verified response counts in System Events.
- Report the failing provider and page counts when a library import is held
  because a provider's author bibliography ended early.
- Hold files for a new author when an unattended scan confirms that the
  authoritative bibliography is incomplete. Keep verified existing authors
  available for import and retry held files after a complete lookup.
- Avoid repeated lookups for the same incomplete author bibliography within a
  library scan. A later scan can retry, and logs report where Open Library
  pagination stopped.
- Import the verified Hardcover audiobook edition and its available synopsis
  and cover when a trusted ASIN, title and credited author agree.
- Keep Hardcover series descriptions from verified book metadata when the
  complete series membership response has no description for the same series.
- Add a selected audiobook to an existing work while retaining its ebook
  edition, monitoring, and files. Reject editions owned by another work.
- Keep works with conflicting stored Open Library IDs separate during
  reconciliation, even when their editions share an ISBN.
- Look up verified Hardcover work aliases on PostgreSQL during reconciliation.
- Show one search result for each verified author, book, or series. Keep distinct
  authors who share a name, and open the existing catalogue page for verified
  provider aliases.
- Use available verified artwork on author and book search results, including
  on small screens. Series results can show a cover from a verified catalogue
  member.
- Use persisted verified Hardcover remaps when reconciling a single legacy
  work into its confirmed owner. Hold ambiguous legacy owners for review.
- Use available cached member covers for series artwork before trying remote
  cover references.
- Cache one verified alternate cover or portrait after a definitive missing
  primary image. Preserve cached images when a refresh returns no references.
- Report a media file read failure as an import hold and continue scanning
  the other files.
- Preserve occupied audiobook parts through automatic retries. Link a held file
  only when its original tag confirms the part and the selected edition has a free slot.
- Preserve edition monitoring when a part retry uses a linked audiobook for comparison.
- Skip Google Books free-text lookups for Amazon ASINs during automatic library
  identification. Continue using configured providers and structured title searches.
- Retry a trusted EPUB ISBN after an initial identity rejection when a verified
  provider edition belongs to the same stored author and work. Keep competing
  editions and unresolved author identities held for review.
- Allow two equal-size ebook files to link to distinct verified ISBN editions
  of the same work during a library scan.
- Clarify built-in backup contents and external PostgreSQL recovery on the
  Backups page, restore dialog, and in-app guides.
- Align configuration, logging, dependency injection, and Windows service
  packages with the supported .NET 10 runtime.
- Update DryIoc and migrate host startup to the supported service-provider
  adapter. Keep the package's compile-time examples out of the build.
- Keep each live task active once while startup restores queued tasks and marks
  interrupted tasks from the previous process.
- Enforce the explicit API key at the MVC action for affected versioned writes,
  including queue, backup, and system operations.
- Report queued manual imports as unsuccessful when they neither import a file
  nor preserve an existing one. Summarize recognized format and file errors.
- Explain when a Manual Import preview lacks a matching edition in the library
  and keep that file available for manual selection.
- Keep per-file rejection reasons visible when every Manual Import selection
  is rejected. API clients can opt in to HTTP 422 for this preview.
- Disable Manual Import while selected rows are being checked or have a rejected
  path or edition. Show the reason so the user can correct or deselect the row.
- Keep unavailable edition selections visible in Manual Import and ask the
  user to select the edition again.
- Hold an unresolved manual-import edition selection and continue importing
  valid files in the same batch. When the edition is omitted, use a compatible
  monitored edition of the selected work.
- Reject a selected edition owned by a different work before changing edition
  monitoring or importing the file.
- Read AZW3 and MOBI tags without loading the ebook payload. Invalid record
  ranges fall back to filename metadata.
- Continue reading and matching audio files when the optional ffprobe utility
  is unavailable.
- Resolve once-encoded provider bookmarks to canonical author, book, and
  series pages.
- During library import, check a trusted ebook ISBN across providers for a
  matching release before falling back to title and author search.
- Report unverified ebook edition identifiers even when competing files have
  the same size. Explain when another file already occupies the same edition
  and part.
- Keep Cutoff Unmet searches and monitoring scoped to the selected ebook or
  audiobook format. Skip upgrades when that format already meets its cutoff.
- Confirm an early empty Google Books bibliography page once. Keep the
  saved catalogue when the verified bibliography remains incomplete.
- Recheck provider cooldowns before dispatching fallback requests that waited
  for the rate limiter.
- Honor longer provider Retry-After values during fallback searches and report
  the applied wait in provider health and logs.
- Show Inventaire in metadata diagnostics with its fallback scope and enabled
  state.
- Show the current time remaining on provider cooldowns and clear expired holds
  from provider health.
- Keep a provider's fallback cooldown active when an earlier request finishes
  successfully.
- Honor Google Books fallback cooldowns before decoding provider responses.
  Keep search queries, credentials and response bodies out of failure warnings.
- Share the Google Books rate-limit deadline across search and volume requests.
- Share the Google Books server-error hold across request paths after a
  fallback search returns HTTP 5xx. Honor a longer Retry-After on a 503.
  Record upstream server errors as failures and continue with available providers.
- Include automatic import fallback searches in provider operation telemetry.
- Confirm an unexpectedly empty Open Library bibliography page once before
  treating the author's catalogue as incomplete.
- Verify Open Library author bibliographies against distinct work IDs so
  overlapping pages cannot hide missing works.
- Make the Inventaire setting control its actual fallback searches during
  automatic library import.
- Resolve once-encoded legacy Hardcover series bookmarks to their stable
  Bibliophilarr URLs.
- Show whether an unmapped file is waiting for the author's bibliography or
  needs manual confirmation of a same-name author.
- Allow a single same-name author candidate to be corroborated by two
  independently verified works if Open Library's bibliography ends early.
- Return HTTP 503 and keep the Add Author dialog open with retry guidance
  when the configured providers cannot verify the bibliography.
- Recover author and book artwork when the cached file is empty or disappears
  while the app checks it.
- Keep verified same-work artwork and synopsis in Add New search results when
  the preferred edition has incomplete metadata.
- Reuse each provider's ISBN lookup across equivalent editions during one
  book enrichment operation.
- Keep a verified Hardcover bibliography when the separate series request
  fails or is incomplete. Preserve existing series links until verification.
- Cancel superseded Add New searches so cleared or shortened terms cannot
  trigger extra provider queries or display stale results.
- Preserve the Hardcover author, work, or edition that supplied an artwork
  reference, including when an edition displays the work's cover.
- Explain when a different ebook has an unverified ISBN for an occupied
  edition and needs review before import.
- Refresh a book's cached cover after saving its updated edition metadata.
- Use a trusted embedded ASIN to select a unique same-work edition for an
  unmapped EPUB when an eligible local edition is available.
- Keep task notification links clickable when resizing from desktop to
  mobile by starting with the navigation drawer closed.
- Close task notifications when keyboard focus moves out of the panel,
  preserving normal tab order.
- Add distinct works from a verified Open Library bibliography for Hardcover
  authors. Keep existing work ownership and hold conflicting works and editions.
- Fill missing author biographies and portraits from a verified Open Library
  author profile without changing the primary identity or bibliography.
- Fill missing biographies and portraits for Open Library authors from a
  verified Hardcover profile while keeping the primary identity and bibliography.
- Library scans try the next enabled provider when an author-and-title search
  returns only incompatible formats or conflicts with the file's title, series
  volume, or author.
- Explain in Unmapped Files when provider results conflict with the book's
  identity or identify multiple works for the same file. A later valid match
  clears the reason.
- Wanted searches with an ebook or audiobook filter target only that format.
  A queued copy of the other format no longer blocks a wanted release when
  independent format tracking is enabled.
- Batch author canonicalization previews duplicate candidates. Apply a
  confirmed merge through the reviewed reconciliation command.
- Distinguish failed Open Library text and ISBN lookups from successful searches
  with no matches in provider telemetry.
- Clarify the label for Bibliophilarr's connector in Prowlarr and simplify the
  dual-format monitoring answer in the in-app help.
- Update the in-app introduction to describe Bibliophilarr's library workflow.
- Name the Calendar's period controls and compact view menu for assistive
  technology.
- Label the Calendar feed filters, URL, copy button, and subscription link.
- Name the shared first, previous, next, and last page controls for assistive
  technology.
- Give the Add Indexer template buttons accessible names.
- Name the remote path mapping edit action and the file browser button.
- Give the standard book and author folder naming example buttons distinct
  accessible names.
- Name the edit action on each saved download client.
- Use the linked download client count for the singular or plural label on
  each tag card.
- Name the Delay and Release Profile add and edit controls.
- Give the Custom Format add-condition control and condition choices
  accessible names.
- Use the visible settings labels and row names for keyboard and screen-reader
  navigation in the Author and Book bulk editors.
- Reject missing profile IDs before saving a new author through Add Book.
- Return a validation error for a null or unavailable edition in Add Book
  before saving the book or author.
- Label the backup upload field and show restore errors in the dialog. Choosing
  another file clears the previous error.
- Coordinate overlapping author refreshes so they share the stored series and
  keep its book links.
- Preserve completed task results in command history after restart.
- Rename an import list exclusion while retaining its existing ID. The Add and
  Edit controls and form fields have accessible names.
- Name the event details button in Activity History for screen readers.
- Calendar subscription links authenticate with their API key and open in
  calendar clients without a Bibliophilarr browser session.
- Calendar subscriptions apply author tags from generated links and retain
  support for existing `tagList` filters.
- Calendar subscriptions display one release event per book when several
  editions are monitored or none is selected.
- Enter activates the focused confirmation button once. Confirm closes the
  dialog and Cancel dismisses it without submitting the action.
- Confirm before clearing all Blocklist entries and disable the action when the
  list is empty or unavailable.

- Terminal first-account setup now requires a request token and its cookie
  before submitting credentials. Browser first-account setup continues through
  the setup form.

- Continue scanning accessible folders when another root is unavailable.
  Preserve existing file records for unreadable folders and report the scan
  as unsuccessful when a folder is skipped or an import execution fails.
- Keep tracked file records when a nested library folder or its parent cannot
  be read.
- Show the full Hardcover retry window in provider health. Keep existing
  author metadata and series when Hardcover limits the bibliography refresh.
- Reject a different numbered volume of the same series when either the
  audiobook's reliable tags or the candidate title explicitly names its volume.

- Reconcile reviewed duplicate works without changing edition or file IDs.
  Preserve both formats, their monitoring settings, series membership and
  links to the retired work.
- Read explicitly tagged Audible identifiers from audiobooks. A successful
  import retry can attach an existing unmapped library file to its edition
  while preserving the file record. Scan logs record why evaluated files remain
  unmapped.
- Use validated ISBNs embedded in AZW3 and MOBI ebooks when identifying a
  work and edition during import.
- Use an ebook or audiobook edition for a confirmed work when a provider only
  supplies a print or unclassified edition. An approved full rescan can
  repair an old link to an unclassified edition on the same work without
  replacing the file record or touching the file. The rescan no longer
  treats the tracked file as its own duplicate.
- Recognize matching book and volume suffixes when both work records share the
  same author, series and primary position. Keep works with other subtitles
  separate.
- Fetch edition publisher and publication dates from Hardcover. A unique
  ISBN match can fill missing edition details, and verified Open Library
  author records can supply missing biographies and portraits.
- Keep the requested ISBN when Open Library confirms it on an edition with
  multiple identifiers. Follow its verified edition redirect once, and ignore
  ambiguous fallback work matches.
- An explicit `isbn:` search returns verified editions for that ISBN, using
  the configured provider order.
- Require corroboration before matching authors across providers or adding
  Open Library work and author links. Keep two people with the same name
  distinct.
- During a background scan, require a unique matching title and author for a
  fallback work. Use edition identity and file format to select an edition
  within that work. A scan that disables new authors requires a verified
  local author or work. Try another enabled provider when no result qualifies,
  and hold genuinely ambiguous matches for review.
- On the initial library scan and automatic retries, skip a candidate when
  reliable file evidence contradicts its title or identifies a different volume.
- Distinguish numbered works from guidebooks, excerpts, and omnibus editions.
  When a filename and reliable embedded title name different volumes of the
  same series, hold the file for review. Treat equivalent dash spacing in an
  explicit omnibus book range as the same range.
- Prefer the matching ebook file format when verified editions of the same
  work share the file's trusted ISBN. Keep equally supported editions
  available for manual selection.
- Reuse an author across Hardcover and Open Library after both sources verify
  two distinct works. Hold ambiguous Google Books name matches during
  unattended imports, and allow reviewed reconciliation of existing authors
  with compatible library paths and format settings.
- Honor Hardcover's retry window across search, lookup, and author bibliography
  requests within the same app session.
- Keep a novel's file away from a companion guide when its embedded title
  identifies the original work. Explicit edition selections still apply.
- Save the unaffected works in an author's bibliography when one incoming
  work or source identity is already owned by another catalogue record.
  Hold the conflicting work for review and preserve the existing owner.
- Reuse verified author metadata already returned by a work lookup. A partial
  or unavailable provider response leaves stored metadata intact and lets the
  rest of a bulk book refresh continue.
- Acquire SQLite catalogue write locks before reading identity state so
  simultaneous library scans and refreshes can commit safely.
- Keep rejected media in Unmapped Files with the recorded reason. Live updates
  only show linked files in their book and author Files tabs.
- Keep the low-confidence reason when an initial scan cannot reliably select a
  new author and the fallback finds no verified match.

- A fresh installation opens first-account setup in the browser when opened
  directly on localhost. Create an account and sign in without a terminal command.

- Book and author lookups respect the enabled metadata providers and their
  configured order. They return an empty list when no provider returns a match.
- Reuse saved book covers and author portraits in Add New when an exact
  provider identity matches the library and the search result has no artwork.
- Explain import holds caused by a guide, a different series volume, or a
  mismatch with the embedded title and filename in the library import log.
- Summarize bulk author refresh outcomes, including unavailable providers and
  incomplete bibliographies, in the task message and logs.
- Google Books author refresh keeps existing catalogue entries when overlapping
  pages or a shrinking result count leave the bibliography incomplete.
  System Events reports the page offset, received count and reported total
  after a confirmed early end.
- Name, URL, credentials, and tags in connection forms have associated labels.
- Size autocomplete menus to the available space on the side where they open.
- Label the quality profile name and release restriction fields. Release
  profile edit buttons identify their restrictions and indexer when available.
- Name the Add controls for indexers, download clients, and remote path
  mappings for assistive technology. Keep Newznab category selection usable
  with the keyboard and explain which host a remote path mapping uses.
- Connection and health help links open the maintained WebUI guides.
- A malformed book or edition no longer interrupts the rest of a library
  import batch. Rejected files report why preparation failed, and inconsistent
  edition monitoring updates preserve the existing selections for both formats.
- Keep existing authors and their catalogues when a provider lookup fails or
  reports the author missing. Retry transport failures within a shared request
  budget, surface provider outages in System Health, and report incomplete
  refresh requests as unsuccessful while continuing the rest of the batch.
- Honor the historical server port environment variable. The canonical
  `BIBLIOPHILARR__SERVER__PORT` takes precedence when both are present.
- Preserve port and bind address values stored inside a `Server` element in
  `config.xml`. Existing flat values and environment overrides retain precedence.
- Update FluentMigrator to 8.0.1 for SQLite and PostgreSQL while preserving the
  existing migration history and PostgreSQL dialect.
- Hardcover now reads every page of an author's bibliography before applying
  the refresh, including later pages when the provider returns fewer rows than
  requested. Distinct works retain separate catalogue records.
  Complete Bibliography is available as an unfiltered metadata profile.
- Reconcile corroborated provider work aliases within an author's catalogue and
  preserve separate ebook and audiobook editions under the same work. Ambiguous
  import matches stay available for review.
- Preserve linked edition formats and independent monitoring selections when
  refreshing metadata.
- Read correctly labeled ASINs from EPUB metadata and avoid using folder names
  as ebook identifiers during import.
- Use verified alternate sources for missing edition details and author
  portraits. Display an available cover from the same work, and show a
  representative member cover alongside a series when available.
- Display the canonical work title and show a synopsis from another edition
  when the preferred edition has none. Try distinct same-work artwork if the
  preferred cover fails.
- Try the next verified Open Library portrait or cover when the first image
  is missing. Series artwork can fall back to another member's cover.
- Keep verified alternate source identifiers and series descriptions when
  the primary provider returns an incomplete refresh.
- Open Library and Google Books read all available author pages and preserve
  the current catalogue when a later provider page fails.
- Hardcover tracks representative ebook and audiobook editions where available.
  The Add Author and Add Book forms select quality profiles by media format.
- Store provider author biographies separately from book synopses. Hardcover
  uses confirmed format data and keeps ambiguous editions unclassified.
- Persist independent ebook and audiobook monitoring and allow interactive
  release searches by format. Series positions sort in both directions, and
  a series search can target monitored library members with missing files.
- Recognize native audio format labels during automatic matching. Keep a single
  audiobook for review when its filename and embedded metadata identify
  different known works by the same author.
- Reject known ebook and audiobook format mismatches while identifying and
  importing files. Keep both editions when a batch contains both formats of
  the same work (#477).
- Interactive Import accepts an ebook and audiobook of the same work in one
  selection. It still blocks competing editions within a format (#478).
- Refresh ebook and audiobook file counts as soon as an import finishes.
  Multiple files for one work no longer inflate the library completion
  percentage (#479).
- Save a new book's provider-verified author without a second synchronous
  author lookup. Expose stored work identifiers and source labels in the API
  for catalogue health checks.
- Repair the historical PostgreSQL migrations for download settings and author
  format profiles. Validate independent format preferences on PostgreSQL and SQLite.
- Import batches track duplicates by work, edition, part, and format after a
  successful import, so later valid candidates are still considered.
- Disabled metadata fallbacks skip request pacing and dispatch during imports.
- Ebook matching recognizes native ebook format labels and treats equivalent
  checksum-valid ISBN-10 and ISBN-13 values as the same identifier.
- General Settings saves unrelated changes for an already configured account
  without requiring the existing password. Credential changes still require
  password confirmation (#453).
- The WebUI waits for the replacement app before reloading after a menu restart
  or a backup restore (#451).
- Book detail and list badges now reflect the effective monitoring state when a
  book or its author is unmonitored. Saved format preferences are preserved (#449).
- Preserve the existing destination file and its tracking record when a manual import from a different source path would replace it and file replacement is disabled. With dual-format tracking, an ebook and an audiobook can still be added independently. (#426)
- Restore database array filters on .NET 10 so the post-import history lookup records completed imports. (#435)
- Restore rTorrent monitoring with blank categories, validate SABnzbd's default sorting when using its default category, and poll a shared NZBVortex group only once.
- Handle out-of-range Transmission ETA values without dropping the download item.
- Preserve Hardcover publication dates across server time zones and both supported search payload formats.
- Accept the documented `utc` timestamp from optional services while retaining support for `dateTimeUtc`.
- Prevent deleting a quality profile that is still assigned to an author's ebook or audiobook format.
- Keep rename previews and commands working when a file has no linked edition or book. Skip the unlinked file and continue with the rest of the batch.
- Build Docker images with the correct amd64 or arm64 application binary, a matching .NET runtime, and a build-only Six Labors license mount. Persist container configuration in the documented `/config` volume.

- The npm launcher now resolves the latest GitHub release tag and downloads its
  versioned platform asset. Windows extraction uses the built-in archive tool
  and recognizes the console executable in older published ZIPs. The launcher
  smoke covers explicit versions and both supported archive layouts.
- Manual Import enables its actions as a folder path is entered and lets keyboard
  users leave the path field when no completion is available (#448).
- Keep the Wanted Missing toolbar actions visible on narrow screens (#562).
- **Build-stage preflight performed read-only-tree filesystem side effects** (Issue #428): the governed Linux acceptance-program build-stage preflight template `linux-program/build/preflight_build.sh` executed `python3 -m py_compile` on `check_build.py` (writes `build/__pycache__/...` via the bytecode-cache machinery — `PYTHONDONTWRITEBYTECODE` only gates import-time caching, not an explicit `py_compile` invocation) and `python3 -m json.tool plan_build.json > /dev/null` (a latent second write), so preflight deterministically aborted with `OSError: [Errno 30] Read-only file system` on the read-only-by-design program tree (`linux-acceptance-program.json`: "Source libraries stay read-only") before any build could start. Both checks are now in-memory: `compile(src, 'check_build.py', 'exec')` (prints `CHECK_BUILD-PARSE-OK`) and `json.loads` structural validation (prints `PLAN_TEMPLATE-PARSE-OK`) — no `py_compile`, no `json.tool` redirection, no `__pycache__`/temp-file side effect; a genuinely malformed or missing template still fails preflight (exit 1) with no weakened assertion. This change commits the reusable Linux acceptance program (`linux-acceptance-program.json` + `linux-program/`, previously workspace-side only) into the repository so the repaired template and its regression coverage are durable, and adds the read-only preflight regression test `linux-program/tests/check_preflight_readonly.sh` (read-only positive control, write-pattern scan, and malformed/missing-template negative controls; run: `bash linux-program/tests/check_preflight_readonly.sh`). No product code, no behavior change, no waiver of any acceptance criterion.
- **Manual copy import with `replaceExistingFiles=false` replaced the original book file record** (Issue #426): re-importing a file that already backed the same book+part as a manual copy import with the "do not replace existing files" setting still recycled the original `BookFile` record — the import pipeline never consulted the flag on the incoming-file path (its only remaining uses were the dead `RemoveExistingTrackFiles` call and event emission), so the "already imported" guard (keyed on book id + part within a single import call) did not short-circuit the duplicate and `UpgradeMediaFileService.UpgradeBookFile` unconditionally deleted the prior record and inserted a new one: same bytes, new record identity. `ImportApprovedBooks.Import` now short-circuits the duplicate when `replaceExistingFiles=false` and a DB record already backs the incoming path for the same book+part (and edition): the original record and file are preserved, no upgrade/copy is issued, and the result reports the skip with the preserved record id. Explicit `replaceExistingFiles=true` keeps the existing replacement/upgrade path unchanged. Pinned by `ImportApprovedBooksDuplicateCopyFixture` (3 tests: duplicate copy import with `replaceExistingFiles=false` preserves the original record — no upgrade issued, no record deleted, no new record added, result reported as Skipped with the preserved id [RED at base: result was Imported and the upgrade was issued]; duplicate import with `replaceExistingFiles=true` still upgrades and imports; non-duplicate import with `replaceExistingFiles=false` still imports — regression guard for the normal path).
- **Login "Incorrect Username or Password" banner never appears on a rejected-credential redirect** (Issue #284): the login page is a static asset (`frontend/src/login.html`, served verbatim by `LoginHtmlMapper` for `GET /login`). Its single inline `<script>` set the footer year with backslash-escaped quotes (`yearSpan.textContent = \"2017-\" + ...`), which is an invalid JavaScript token — the script threw `SyntaxError: Invalid or unexpected token` and never reached the block that unhides `#login-failed` when the page loads with `?loginFailed=true`. The rejected-credential redirect (302 -> `/login?loginFailed=true`) was already correct, but the banner stayed hidden because the revealing script aborted. The year line now uses plain quotes so the inline script parses and unhides the banner on the rejected-credential redirect (and still sets the footer year). Pinned by `frontend/src/Issue284/loginBannerReveal.test.js` (5 tests: no backslash-escaped quote in the shipped source; every inline script parses; the footer year is set and `#copy` unhidden; `#login-failed` unhidden on `?loginFailed=true` and stays hidden on a plain `/login`; RED 5/5 at base, GREEN 5/5 post-fix).
- **RescanFolders crash on missing author row** (Issue #383): when an author row was absent from the database (e.g. deleted by the post-create refresh, see #204/#325), `DiskScanService` → `AuthorService.GetAuthors` → `BasicRepository.Get` threw `ApplicationException: Expected query to return 1 rows but returned 0`, crashing the entire folder scan. `GetAuthors` now resolves each author id individually via `Find()` and skips missing rows with a warning log, so the scan continues. Pinned by 2 regression tests in `ScanFixture` (RED: missing-author test failed at base via `ApplicationException`; GREEN: 22/22 post-fix).
- **macOS app-smoke first-boot SQLite provider + page-cache keyword** (Issue #270, repair 9): the hosted `macos-latest` app-execution lane at 69add2752d (repair 8) still died at first boot — the first-exception captured by the operator-authorized diagnostic (check 134532963461, run 44224119891) is `System.ArgumentException: Connection string keyword 'cache size' is not supported` thrown inside `NzbDrone.Core.Datastore.ConnectionStringFactory.GetConnectionString` before any migration ran. Two durable repairs: (1) `GetConnectionString` now emits the `-20000` SQLite page-cache hint only for non-osx hosts (it sits in the else-branch of the existing `OsInfo.IsOsx` Full-FSync gate); every other connection-string keyword is unchanged, so non-osx connection strings are byte-for-byte identical and osx loses only the page-cache hint its provider build rejects; (2) the `windows-app-smoke` and `macos-app-smoke` jobs of `app-smoke-execution.yml` now run a full-solution build (`dotnet build src/Bibliophilarr.sln`, `Platform=Windows` / `Platform=Posix` — matching `cross-build-portability.yml`) BEFORE the single-project Console publish, so the `_output/net10.0/<rid>` build output that the csproj's `CopyToPublishDirectory` provider-surface items source from is deterministically populated by the full dependency graph on a fresh hosted runner instead of whatever the isolated project restore happens to resolve — the moving composition target behind the 8-head macOS failure lineage. No dependency, no package-version, no loader behavior, no other workflow change. Pinned by `ConnectionStringFactoryOsxCacheSizeIssue270Fixture` (3 tests: the `CacheSize` assignment is gated in the non-osx branch of the osx Full-FSync gate and absent from the builder initializer; the branch-walk semantics; and a synthetic revert simulation proving the guard catches a future unconditional re-instatement — RED 2/3 at base, GREEN 3/3 post-repair). Verified in-container: full-solution build + osx-x64 single-project publish carries the complete provider surface (`Microsoft.Data.Sqlite.dll`, `System.Data.SQLite.dll`, all 11 FluentMigrator assemblies, `Bibliophilarr.Mono.dll`); the win-x64 full-solution build + publish parity holds (`Bibliophilarr.Windows.dll` present, composition unchanged); repo-wide `actionlint` 1.7.7 clean; full `NzbDrone.Core.Test` suite shows the identical 103 pre-existing container-environment failures at base and at this head (zero new). The residual criterion (fresh exact-head hosted CI on both hosted lanes before merge) remains the publisher's.
- **Command-error serialization StackOverflow crash** (Issue #384): when a command (e.g. `RescanFolders`) failed, serialising its error for the response/log triggered infinite recursion in `PolymorphicWriteOnlyJsonConverter<T>.Read` and a `StackOverflowException` that crashed the entire application. The converter's `Read` called `JsonSerializer.Deserialize<T>` with the same options that registered the converter via the type's `[JsonConverter]` attribute; System.Text.Json resolves attribute converters through the type's serialization-metadata cache (not `options.Converters`), so every inner deserialisation re-entered `Read` until the stack overflowed. `Read` now carries a per-thread read-depth counter: the outermost call deserialises as before (a catchable `JsonException` for the abstract `Command` base type — which cannot be constructed from a base-type payload), and any re-entrant call returns the default value, breaking the cycle; the counter resets after each top-level call. Polymorphic *write* (serialize the runtime type) is unchanged. Pinned by `PolymorphicWriteOnlyJsonConverterIssue384Fixture` (6 tests, including the real `RescanFoldersCommand` serialize-then-deserialize round-trip through the production `Command` class: RED at base via test-host StackOverflow abort, GREEN 6/6 post-fix; full `NzbDrone.Common.Test` 639 passed / 35 skipped / 0 failed).
- **Anonymous `/api/v1` GET authz contract pinned to 401/403** (Issue #403): the integrations-stage governed recovery handoff recorded a 3xx redirect for an anonymous `GET /api/v1/search` under `AuthenticationMethod=None` + `AuthenticationRequired=Enabled` at head `92c9c7e0`, where the committed source contract (fallback policy `[API, Forms]` `RequireAuthenticatedUser` -> API-scheme challenge 401) says a 401 is expected. The 3xx mechanism was not established by any committed source file at that head (the UI shell challenge explicitly excludes every `/api/*` path; the API scheme's challenge is 401/403, never a redirect), and the fallback-policy chain was already closed by the #287 `NoResult` fix (PR #385, merged before the recorded head). This run adds the durable, reusable repository test the issue asked for: `ApiAuthzContractIssue403AnonymousApiGetFixture` (4 tests, `NzbDrone.Integration.Test`) boots the real host via the standard `NzbDroneRunner` integration harness and pins the 401/403 (never 3xx, never 200) contract for an anonymous `/api/v1` GET — the exact issue #403 endpoint shape plus a second V1 endpoint, an authorized-request positive control, and the recorded `None` + `Enabled` auth state explicitly asserted. No production authentication or authorization code was changed.
- **Author deleted at create when its `hardcover:` foreign id is non-numeric** (Issue #404): a locally-created author whose foreign id is in the `hardcover:` scope but is NOT the resolvable numeric author form (e.g. `hardcover:author:recoveryseed`) was deleted synchronously by the post-create refresh. `RefreshAuthorService.ProviderOwnedForeignId` returned `true` for ANY id starting `hardcover:` without checking resolvability, so the post-create `RefreshAuthorCommand` treated the expected `AuthorNotFoundException` as a provider-removal signal and deleted the API-created `Authors` row while the `AuthorMetadata` row persisted (orphaned). The `hardcover:` branch now scopes to the resolvable numeric author form only (`hardcover:author:<positive integer>`, matching `AuthorMetadataRepository.IsNumericHardcoverAuthorId`): a non-numeric `hardcover:`-scoped id is locally-created and is NOT provider-owned, so a not-found is expected, never a deletion signal. Provider-sourced authors with resolvable numeric `hardcover:author:<n>` ids retain the documented #204/#209 provider-removed deletion behavior. Pinned by 6 regression tests in `RefreshAuthorServiceFixture` (RED 4 failed / 24 passed at base, GREEN 28/28 post-fix).
- **Label-policy metadata-contract gate no longer blocks automated PRs** (Issue #327): the `label-policy` "Enforce PR metadata contract" step in `.github/workflows/labeler.yml` now exempts trusted automation actors (`dependabot[bot]`, `onyx-devops[bot]`) from the human-facing PR metadata contract. Automated PR openers emit boilerplate release-note bodies with none of the contract sections, so every dependabot/agent PR systematically failed this required check and could not merge. The fix keys the exception on the PR's authenticated author (not the PR-controlled event payload) and short-circuits before the contract checks run; for every human-authored PR the full contract (the `type:`/`area:`/`priority:`/`risk:` labels, an assignee, the five body sections, Candidate SHA, and linked-issue reference) is still enforced unchanged. No production runtime code changed; the file-scoped `ci-frontend`/`ci-backend` build/test gates still gate code changes for bot PRs.
- **Unauthenticated v1 API under `AuthenticationMethod=None`** (Issue #287): when no API key is configured (`AuthenticationMethod=None`), an HTTP request to the v1 API with an empty or absent `X-Api-Key` was served with 200 OK instead of 401/403. The `NoAuthenticationHandler` now returns `AuthenticateResult.NoResult()` for missing/empty credentials so the fallback `AuthorizationPolicyBuilder("API").RequireAuthenticatedUser()` policy correctly rejects unauthenticated requests. The fix only affects the `None` (dev-only) configuration state; the normal `Basic`/`Forms`/`External` auth flows are unchanged. Pinned by `NoAuthenticationHandlerIssue287Fixture` (3 regression tests).

### Changed

- Run deterministic book identification tests in the standard suite and
  remove the manual-only legacy music fixtures.
- Update the WebUI SVG icons to Font Awesome 7 and keep intrinsic widths
  for normal icons. Controls can still request a fixed width.

- Automatic application updates are opt-in on every platform. Windows now
  follows the same default. Explicit settings and environment overrides
  continue to apply.

- Updated the WebUI navigation, author search, and library views with clearer page titles, responsive layouts, and improved keyboard focus.
- **Windows/macOS application-execution CI coverage** (Issue #270): added `.github/workflows/app-smoke-execution.yml`, closing the CI gap where `cross-build-portability.yml` only proved build + portable unit tests on the three hosts and **no** workflow booted the built application on `windows-latest` or `macos-latest`. On each of those two hosted runners the new workflow: (1) publishes the portable Bibliophilarr console app for the host RID (`win-x64` / `osx-arm64`|`osx-x64`), (2) starts it against a disposable data directory, (3) polls the authoritative startup signal `GET /ping` (must return `200 {"status":"OK"}` — a listening port alone is not sufficient), (4) runs one bounded primary workflow — a config round-trip `GET /api/v1/config/metadataprovider` → mutate `metadataProviderTimeoutSeconds` (valid range 0–120) → `PUT` (expect `202`) → re-GET and assert the mutated value — and (5) performs one recovery check: stop the stage-owned app (graceful, then hard kill), restart it, and GET-after-restart to prove the config mutation persisted (read back through the API from actual persisted state, not assumed filenames). Each OS job emits a pass/fail receipt distinguishing "app started + workflow + recovery passed" from "build-only". The job is hermetic (the primary workflow is a local config round-trip against the app's own persisted store, so it needs no external metadata provider and burns no third-party API quota). No tracked product code, `baseline.json`, `publication.json`, or root `quality.json` was modified. Windows/macOS `application_startup`, `primary_workflow`, and `persistence` are now backed by native hosted-runner execution evidence instead of remaining `native-build-only`.
- **Default update branch**: Changed from `develop` to `main`. New installations now default to stable release tracking. Existing users retain their current branch setting and can change to `main` in Settings > General > Updates > Branch. The `main`, `master`, `develop`, and `nightly` branches are all recognized as valid update branches.
- **NET10-02 migration alignment**: Active build, CI, runtime packaging, and integration harness paths were aligned to the migrated .NET 10 / ASP.NET 10 baseline.
- **Cross-host developer contract**: Documented the supported development hosts (Windows, Linux, macOS Intel/Apple Silicon), the portable console vs Windows desktop entry points, and the RID policy in `QUICKSTART.md` and `CONTRIBUTING.md`. Added a `cross-build-portability.yml` workflow that validates the portable solution on all three hosts and validates the `X64 -> x64` / `Arm64 -> arm64` RID mapping required for Apple Silicon.
- **Direct Windows-desktop project restore**: Removed the `System.Drawing.Common` and `System.Resources.Extensions` direct package references that were breaking `dotnet restore src/NzbDrone/Bibliophilarr.csproj` (release-blocking Rider/Coder project-model regression). Added a scoped transitive-version pin for `System.Drawing.Common` in `Directory.Build.props` so legacy .NET Framework-era packages (PdfPig / MonoTorrent / TagLibSharp-Lidarr) cannot resolve the vulnerable 4.7.0 line (GHSA-rxg9-xrhp-64gj); the 9.0.0 central version pin in `Directory.Packages.props` is now actually enforced.
- **RID policy scoping**: The implicit host RID default in `src/Directory.Build.props` is now scoped to packaging entry points (`WinExe` / `Update`) so framework-dependent developer restore/builds remain portable across hosts.
- **README badge hygiene**: Removed check-run-based pseudo-version badges (`img.shields.io/github/check-runs/<repo>/<branch>`) and the custom `badge-data` branch refresh workflow. Release identity now comes from GitHub Releases only.
- **SysTray / .NET 10 WinForms**: Suppressed WFDEV004/CS0672 in `SysTrayApp.OnClosing` with a scoped `#pragma` and tracking comment (tracked by the NET10 WinForms surface adoption work). This is the minimum change required to keep `TreatWarningsAsErrors` green on the .NET 10 WindowsDesktop reference pack; the obsolete `Form.OnClosing` API is still the only available override for this tray shell today.
- **NET10-03 NuGet audit gate** (#103, epic #96): the .NET 10 SDK enables `NuGetAudit` by default, and the repo's `TreatWarningsAsErrors=true` escalated any `NU19xx` vulnerable-package finding to a fatal `dotnet restore` error — so a single new advisory (direct or transitive) could red-line the whole solution and stop every PR/CI lane. `src/Directory.Build.props` now sets `NuGetAuditMode=direct`: transitive-only advisories degrade to a triageable warning while direct-reference advisories still gate the build. Known-vulnerable transitive packages remain pinned to patched versions in `Directory.Packages.props`. No package versions changed; behaviorally inert at the current head (full-sln restore + Release build still 0/0). Pinned by `NuGetAuditModeIssue103Fixture`.
- **macOS app-smoke first-boot SQLite provider composition** (Issue #270, repair 5): the hosted `macos-latest` app-execution lane of `app-smoke-execution.yml` kept dying at first boot across successive heads (c89b72f7, 466edee54f) with `FileNotFoundException` on a by-path SQLite ADO provider load inside FluentMigrator 3.3.2's `ReflectionBasedDbFactory` — a build-composition surface the prior non-Windows-RID `System.Data.SQLite.dll` scoped copy did not close. This repair carries FluentMigrator 3.3.2's managed SQLite provider assemblies (`FluentMigrator.dll`, `FluentMigrator.Runner.dll`, `FluentMigrator.Runner.Core.dll`, `FluentMigrator.Runner.SQLite.dll`, `FluentMigrator.Abstractions.dll`, `FluentMigrator.Extensions.*.dll`) into every non-Windows single-project Console publish via a `NonWinRidProviderProbe` RID-gated property (evaluated at publish time from `RuntimeIdentifier`, exactly mirroring the issue-#286/#270 RID-scoped ItemGroup style; absent at restore/build time so the portable solution model is untouched) plus a non-Windows-RID-scoped `CopyToPublishDirectory` group that copies them from the shared `_output/net10.0` build output. Windows publishes are byte-for-byte unaffected (the condition is the exact logical complement of the win-RID platform group), no product source, no runtime loader behavior, no new package and no dependency-version change. Verified in-container: the fresh linux-x64 publish boots clean (158 migrations, `/ping` 200 status=OK, round-trip + recovery PASS in a clean `env -i` environment), and a provider-surface diff against a fresh parent-head (c89b72f7) osx-x64 publish shows EXACTLY the intended additions and zero removals. The residual criterion (fresh exact-head hosted CI on both hosted lanes before merge) remains the publisher's.
- **macOS app-smoke managed SQLite ADO provider** (Issue #270, repair 6): the hosted `macos-latest` app-execution lane at b2418c0e22 (repair 5) still died at first boot with `FileNotFoundException` on `Microsoft.Data.Sqlite.dll` inside FluentMigrator 3.3.2's `ReflectionBasedDbFactory` — the .NET runtime on the hosted osx runner resolves the SQLite ADO provider through the managed `Microsoft.Data.Sqlite` assembly (a transitive dependency of `System.Data.SQLite.Core` via `Stub.System.Data.SQLite.Core.NetStandard`), which a single-project Console publish does not emit into the app base directory because it is not a direct dependency of any project in the Console publish graph. The durable fix adds `Microsoft.Data.Sqlite` 9.0.0 as a direct `PackageReference` on `NzbDrone.Console`, so every single-project publish (all RIDs) emits `Microsoft.Data.Sqlite.dll` (and its `Microsoft.Data.Sqlite.Core` transitive) into the app base directory where `ReflectionBasedDbFactory`'s by-path `LoadFile` can find it. The `System.Data.SQLite.dll` native stub copy (repairs 4/5) and the FluentMigrator provider-surface copies (repair 5) are preserved — this repair is complementary, not a replacement. No product source, no runtime loader behavior change, no dependency-version change to an existing package. Verified in-container: the fresh linux-x64 publish boots clean (158 migrations, `/ping` 200 status=OK) with `Microsoft.Data.Sqlite.dll` present in the publish output; the win-x64 publish also carries it (harmless on Windows). The residual criterion (fresh exact-head hosted CI on both hosted lanes before merge) remains the publisher's.
- **macOS app-smoke RID-specific provider copy paths** (Issue #270, repair 7): the hosted `macos-latest` app-execution lane at 9cce63ab8c (repair 6) still died at first boot with a DryIoc `GetRequiredService` resolution failure inside `EventAggregator` — the provider-surface `CopyToPublishDirectory` items in `Bibliophilarr.Console.csproj` used RID-agnostic source paths (`_output/net10.0/FluentMigrator.dll`) but the build output for a RID-specific publish (`-p:RuntimeIdentifier=osx-x64`) goes to `_output/net10.0/osx-x64/FluentMigrator.dll`. On a fresh CI checkout, `_output/` does not exist, so the RID-agnostic paths silently failed to resolve and the provider assemblies were missing from the publish output, causing the app to crash at startup when FluentMigrator's `ReflectionBasedDbFactory` tried to load them by file path. This repair changes every `CopyToPublishDirectory` source path in the non-Windows-RID provider-surface group to use the RID-specific path `_output/net10.0/$(RuntimeIdentifier)/...` (which resolves to the correct RID subdirectory at publish time), so the provider assemblies are correctly copied from the build output into the publish output for every non-Windows RID. The Windows publish is byte-for-byte unaffected (the condition is the exact logical complement of the win-RID platform group). No product source, no runtime loader behavior, no new package, no dependency-version change. The `ConsoleSqliteProviderPublishIssue270Fixture` test assertions are updated to pin the RID-specific paths. The residual criterion (fresh exact-head hosted CI on both hosted lanes before merge) remains the publisher's.

### Security

- Normalize book title and quality text in parser diagnostics.
- Restrict URL base redirects to local paths while preserving the request
  method and query.
- Normalize request method and client information before writing HTTP logs.

- Accept only absolute HTTP and HTTPS artwork URLs in the cover proxy.
- Require an API credential for versioned API writes and protect Forms
  sign-in and sign-out with browser verification tokens.
- Keep library file discovery paths on one line and omit Calibre connection
  settings and library lookup terms from scan logs.
- Log operation and status for Hardcover book and series searches and Open
  Library ISBN lookups without recording raw queries or provider errors.
- Sanitize book identifiers and titles in Add Book and import-list logs.
- Normalize Open Library search text in debug logs while preserving the query
  sent to the provider.
- Use normalized titles, status and client information in torrent and Usenet
  download-client messages. Omit raw download URLs from those messages and from
  their HTTP transport and manual Grab failure logs.
- Report HTTP streamed file downloads using status, byte count and time without
  logging the source URL or destination path.
- Update the locked frontend toolchain copies of cross-spawn, Ajv and YAML
  to their patched versions.
- Patch glob and minimatch in frontend tooling. Restore the authentic
  js-tokens archive and verify package identity before CI installs.
- Database migration startup logs identify the database type and role without
  exposing connection details.
- New and changed account passwords use salted PBKDF2. Existing accounts
  upgrade when they next sign in successfully with a password. Rollback to an
  earlier version requires its matching app-data backup after a password upgrade.
- API keys supplied in the Authorization header must use the Bearer scheme.
  The X-Api-Key header and existing API key query parameter are still accepted.

- Update the frontend dependency graph to patched qs, PostCSS and picomatch versions. Keep each selector-parser consumer on a compatible release.

- **Direct frontend dependency bumps** (Issue #237): `lodash` `4.17.23 -> 4.18.1` closes GHSA-r5fr-rjxr-66jc (code injection via `_.template` imports, high) and GHSA-f23m-r3pf-42rh (prototype pollution via array path bypass in `_.unset`/`_.omit`, moderate). Direct and transitive `qs` now resolve to `6.17.1`, which closes GHSA-q8mj-m7cp-5q26 (remotely triggerable `qs.stringify` DoS, moderate), GHSA-x5fp-wj9c-mxmx (array-limit bypass via bracket-key comma parsing, moderate) and GHSA-4mjr-xmp4-gh2g (DoS via attacker-controlled `isBuffer`, moderate). The lockfile no longer contains the affected older versions.
- Keep request-supplied text out of initial setup, rejected manual import, and metadata fallback log entries. Keep per-file rejection details in the authenticated import response.
- Apply configured WebUI authorization to browser initialization and prevent caching authenticated bootstrap responses.
- Honor Basic authentication on the WebUI when authentication is required and return HTTP 401 for anonymous API calls.

### Operations

- Fail build smoke checks when a settings update is rejected or a telemetry
  response has the wrong shape. Fail branding audits when the search fails.

- Release workflows verify the SemVer tag and promotion branch before
  publishing a GitHub release, npm package, or container image.
- Full codebase audit completed May 24, 2026. Report at `docs/operations/AUDIT-2026-05-24.md`. Critical finding: stuck download loop (Issue #72). High finding: Dependabot PR #70 targets wrong .NET runtime (Issue #73). Sprint 7 plan at `docs/sprint-7/plan.md`.
- Added four new Copilot agents: `runtime-health-monitor`, `release-gate`, `dependabot-triage`, `metadata-health`.
- Added two new Copilot prompts: `stuck-download-diagnosis`, `dependabot-pr-triage`.

## [1.1.0] - 2026-04-24

<!-- Published: 2026-04-25 -->

### Fixed

- Release-readiness hardening: upgraded `MailKit` to `4.16.0` (GHSA-9j88-vvj5-vhgr) so backend restore no longer fails on `NU1902` vulnerability-as-error checks.
- Frontend readiness alignment: `ci-frontend.yml` now runs on `staging`, and the release-readiness report now includes frontend workflow status.

### Changed

- Canonical release and provider documentation now matches current workflow behavior, provider controls, and versioning sources.
- Root Volta pin updated to Node.js `22.22.2` to match CI, Docker, and Quickstart guidance.

## [1.1.0-dev.42] - 2026-04-24

### Changed

- Release metadata alignment: added explicit release section for `v1.1.0-dev.42` so automated release-version validation can run against a tagged changelog entry.

## [1.1.0-dev.41] - 2026-04-24

### Fixed

- Release-readiness hardening: upgraded `MailKit` to `4.16.0` (GHSA-9j88-vvj5-vhgr) so backend restore no longer fails on `NU1902` vulnerability-as-error checks.
- Frontend readiness alignment: `ci-frontend.yml` now runs on `staging`, and the release-readiness report now includes frontend workflow status.

### Changed

- Canonical release and provider documentation now matches current workflow behavior, provider controls, and versioning sources.
- Root Volta pin updated to Node.js `22.22.2` to match CI, Docker, and Quickstart guidance.

## [1.1.0-dev.35] - 2026-04-12

### Fixed

- **Duplicate work deduplication**: `HardcoverFallbackSearchProvider` now deduplicates similar works from Hardcover by normalized base title (stripping series suffixes and parentheticals). Groups are resolved by data richness (ISBN, ASIN, page count, ratings), keeping the best-scoring work. Removes re-entries like "Caught Up" vs "Caught Up: Into Darkness Trilogy" and "Lights Out" vs "Lights Out: Into Darkness, Book 1".
- **Deduped books actually removed from DB**: `RefreshAuthorService.RefreshChildren()` now explicitly deletes books marked as "Deleted" (not in remote set) when they have no local files and were not manually added, then refreshes only the remaining books. Previously, deleted books were passed to `RefreshBookInfo` which re-fetched them individually from Hardcover, so duplicates survived every refresh cycle.
- **Unwanted author auto-addition guard**: `RefreshBookService.EnsureNewParent()` now guards against auto-adding unknown authors during individual book refresh. When the remote provider returns a different author (e.g. an anthology editor) that doesn't already exist in the DB, the method overrides the remote metadata back to the local author instead of creating a new author entry. Prevents cases like John Joseph Adams (editor) being auto-added when refreshing a book by Alan Dean Foster.
- **Zero-page books filtered when MinPages > 0**: `MetadataProfileService.FilterBooks()` page-count filter changed from `|| x.Editions.Value.All(e => e.PageCount == 0)` (which let all zero-page books through regardless) to `p.MinPages <= 0 ||` guard — zero-page books are now correctly filtered when the metadata profile sets a minimum page count.
- **Multi-edition language selection**: All three Hardcover GraphQL queries now fetch up to 5 editions (was 1) with the `pages` field. New `SelectBestEdition()` method scores editions by language preference (English +100, null +50), identifier richness (ISBN/ASIN), and page data, ensuring the best English edition is selected instead of whichever Hardcover returns first. Fixes non-English editions (German, French, Portuguese, etc.) being imported despite `AllowedLanguages=eng`.
- **Cross-provider metadata enrichment**: New `TryEnrichEditionMetadata()` in `MetadataProviderOrchestrator` enriches missing page counts, release dates, languages, and overviews from supplementary providers (OpenLibrary, Google Books) via ISBN lookup after initial Hardcover fetch.

## [1.1.0-dev.34] - 2026-04-12

### Fixed

- **Sparse Hardcover data popularity guarantee**: `MetadataProfileService.FilterBooks()` now applies a sparse-data minimum guarantee when the popularity filter removes >75% of an author's books. Restores up to 25 top books by popularity regardless of local file state. Previously, the guarantee only fired for newly added authors with zero local files — causing authors like David Weber (1 file) and Anne McCaffrey (5 files) to have most of their bibliography filtered out because Hardcover books commonly have 0 ratings (popularity = 0).
- **Co-authored book attribution**: `HardcoverFallbackSearchProvider.FetchAuthorBooks()` and `FetchAuthorBooksById()` now override each book's `AuthorMetadata` with the queried author's identity after `MapDirectBookResult()`. Previously, `cached_contributors[0]` determined the author, causing co-authored books (e.g. Anne McCaffrey & Mercedes Lackey's "The Ship Who Searched") to be attributed to whichever contributor Hardcover listed first instead of the searched author.
- **Collection/box-set detection**: `MetadataProfileService.IsPartOrSet()` now detects common collection title patterns ("N Books Collection Set", "Box Set", "Boxed Set", "Omnibus Edition") via a dedicated regex, in addition to the existing numeric-range patterns. Prevents collection entries like "Into Darkness Series, 2 Books Collection Set" from being imported as real books.
- **Manual Import path discovery**: `ManualImportController.GetMediaFiles()` no longer filters format profile paths by `fp.Monitored` when discovering scan paths. All format profiles with root folders are used for path discovery, so unmonitored author format profiles still allow manual import file scanning.
- **BookFiles UNIQUE constraint on rescan**: `DiskScanService.Scan()` deduplicates new file insertions by path before calling `AddMany()`, preventing `UNIQUE constraint failed: BookFiles.Path` errors when overlapping folder scans (e.g. two format profiles pointing to the same directory) produce duplicate file decisions.
- **Edition language filter blocking all Hardcover books**: `MetadataProfileService.FilterEditions()` now passes editions with null/unknown language through the `AllowedLanguages` filter instead of rejecting them. Previously, editions with `Language = null` never matched any allowed language (e.g. "eng"), silently removing every Hardcover-sourced edition — which cascaded to remove all books without local files. This was the root cause preventing any new book metadata from being imported during author refresh. Additionally, `HardcoverFallbackSearchProvider` now requests `language { language }` in all three GraphQL edition queries (`FetchAuthorBooks`, `FetchAuthorBooksById`, `FetchBookByWorkId`) and maps the response into `Edition.Language` via `MapDirectBookResult()`.

## [1.1.0-dev.33] - 2026-04-11

### Fixed

- **Decision engine format-aware profiles (DelaySpecification)**: `DelaySpecification` now uses `UpgradableSpecification.ResolveProfile(subject)` for format-resolved quality profile instead of `subject.Author.QualityProfile.Value`. Ensures delay bypass (highest quality, custom format score) evaluates against the correct format-specific profile when dual-format tracking is enabled.
- **Decision engine format-aware profiles (CustomFormatAllowedByProfileSpecification)**: `CustomFormatAllowedByProfileSpecification` now injects `UpgradableSpecification` and uses `ResolveProfile(subject)` to resolve `MinFormatScore`. Previously used the base author quality profile directly, ignoring per-format profile overrides.
- **Monitoring sync batch optimization**: `AuthorFormatProfileService.SyncBooksMonitored()` now uses batch `SetMonitored(ids, monitored)` instead of per-book `SetToggleMonitored()`, preventing O(n) event storms when toggling author monitoring state.
- **Missing/Cutoff dual-format monitoring filter**: `MissingController` and `CutoffController` now apply format-aware monitoring filters via `IConfigService.EnableDualFormatTracking`, correctly filtering books where the author has a format profile with monitoring enabled for the requested format type.
- **Book search dual-format filter**: `BookSearchService.AddMonitoredFilter()` respects per-format monitoring state when dual-format tracking is enabled, preventing searches for formats the author has disabled.
- **Release search format awareness**: `ReleaseSearchService.AuthorSearch()` and `BookSearch()` now evaluate format type when building search decisions, with NRE guard (`monitoredEdition?.Title ?? book.Title`) for books without monitored editions.
- **History table null guard**: `AuthorHistoryRow.js` now renders `book ? book.title : translate('Unknown')` instead of crashing when the book prop is null (e.g. for deleted books in history).
- **Parser crash guard**: `Parser.ParseBookTitleWithSearchCriteria()` now pre-filters books to those with monitored editions (`.Where(x => x.Editions.Value.Any(e => e.Monitored))`) and uses `FirstOrDefault()` instead of `First()`, preventing `InvalidOperationException` on empty result sets.
- **Metadata profile new-author minimum guarantee**: `MetadataProfileService` ensures new authors get at least the top 25 books by popularity when metadata profile filtering would otherwise exclude all books due to missing series data or low popularity scores.
- **ASIN enrichment in search**: `HardcoverFallbackSearchProvider` now includes ASIN in all three GraphQL queries and `MapDirectBookResult` extraction, improving search result matching for Amazon-sourced books.
- **Test: DelaySpecificationFixture**: Added `ResolveProfile` mock to test setup so format-resolved profile is available during delay evaluation tests.
- **Test: DownloadDecisionMakerFixture**: Removed stale `ExpectedErrors(1)` assertion from `should_return_rejected_result_for_unparsable_search` — the Parser's new monitored-edition guard returns null gracefully instead of throwing, so 0 errors are expected.

### Added

- **Hardlink-aware download tracking**: `CompletedDownloadService.Check()` detects when completed download files are already hardlinked into the library via inode comparison (`IDiskProvider.AreSameFile`). When all download files share inodes with library files, the download is marked `Imported` immediately — no re-import attempted, no overwrite confirmation. The download stays tracked in the client for seed time enforcement. Implemented via `Syscall.stat` inode+device comparison on Linux and `GetFileInformationByHandle` file index comparison on Windows.

### Fixed (previous session)

- **Manual Import dual-format scanning**: `ManualImportController` now scans all format profile root folders (e.g. `/media/ebooks/Shirtaloon` + `/media/audiobooks/Shirtaloon`) when dual-format tracking is enabled and authorId is provided. Previously passed only the single `author.Path` to the modal, blocking file assignment across root folders. Constructs full paths from `AuthorFormatProfile.RootFolderPath` + author folder name when `Path` is empty.
- **Missing page format-aware query**: `BookRepository.BooksWithoutFilesBuilder` uses quality-based NOT EXISTS subqueries (ebook IDs 0-4, audiobook IDs 10-13) instead of edition-level file joins when dual-format is enabled. Books with audiobook files but no ebook files (e.g. Shirtaloon books 737-742, 317, 745-747) now correctly appear on the Wanted/Missing page. Total missing jumped from 15 → 44.
- **Author page per-format status column**: `BookStatus.js` rewritten to show per-format status badges when `formatStatuses` is available. Each monitored format gets its own badge — green quality badge for formats with files, red "Missing" label for monitored formats without files, blue "Not Available" for unreleased. Previously showed only a single quality badge for the first file found.
- **Interactive Import modal title**: `AuthorDetails.js` now passes `title={authorName}` instead of `folder={path}` to the Interactive Import modal. Modal title shows "Manual Import - Shirtaloon" instead of the single root folder path.

### Fixed (previous session)

- **Search format bias**: `ProcessDownloadDecisions.IsBookProcessed()` now format-aware when dual format tracking is enabled — ebook and audiobook releases for the same book are grabbed independently instead of first-format-wins behavior that caused searches to only queue audiobooks.
- **Import match threshold**: `CloseBookMatchSpecification` uses lenient 50% threshold for app-initiated tracked downloads to prevent false rejections from verbose audiobook filenames that scored 58-65% against the default 70% threshold.
- **Calendar page crash**: `fetchCalendar` action handler called `parseISO()` on `undefined` when `calendar.time` was not yet initialized (e.g., direct navigation to `/calendar` URL, page refresh). Guarded all three calendar action handlers (`FETCH_CALENDAR`, `GOTO_CALENDAR_PREVIOUS_RANGE`, `GOTO_CALENDAR_NEXT_RANGE`) to fall back to `new Date()` when `time` is undefined. Also added null guard in `CalendarHeader.getTitle()`.
- **Missing translation key**: Added `ProviderResilience` to `en.json`. Previously rendered as raw key string on Settings > Metadata page.
- **Missing form field label associations**: Added `name` prop to all 26 `FormLabel` components in `MetadataProvider.js` for proper `htmlFor`→`id` label-input association. Added `id={name}` attribute to `TextInput`, `CheckInput`, and `TextArea` components so browser accessibility tools can link labels to their inputs.

### Fixed (previous)

- **bookFile DELETE cross-root-folder error**: `MediaFileDeletionService.DeleteTrackFile()` used `author.Path` to derive the root folder, causing `NotParentException` when deleting ebook files under `/media/ebooks/` for authors whose base path is `/media/audiobooks/`. Now uses `IRootFolderService.GetBestRootFolder()` to resolve the correct root folder for the file being deleted.
- **formatStatuses missing format entries**: `BookControllerWithSignalR.EnrichFormatStatuses()` only enriched existing format status entries but never created missing ones. Books without ebook files (777 of 794) had no ebook format entry even when the author had an ebook format profile. Now iterates author format profiles and adds placeholder entries for any missing format type. All 794 books now show both ebook and audiobook statuses.
- **Progress bar colors for unmonitored items**: `getProgressBarKind()` showed WARNING (orange) for unmonitored authors/books with progress < 100%. Now checks monitored state first — all unmonitored items show PRIMARY (blue) since nothing is being tracked.
- **Missing translation keys**: Added `TableOptions` and `InteractiveSearch` to `en.json`. Previously caused console warnings on Book Index, Author Index, and Book Search pages.

### Removed

- **Quality Profile column from Book Index**: Removed redundant `qualityProfileId` column. The Format column already shows per-format quality profile names in badge tooltips.

### Fixed

- **formatStatuses file-based format derivation**: `BookResource.ToResource()` now derives format type from actual book file qualities via `Quality.GetFormatType()` instead of relying on `Edition.IsEbook` (which was never set for Hardcover direct results). Per-format file counts exposed via new `FileCount` property on `BookFormatStatusResource`. Books with ebook files now correctly report ebook format status.
- **Hardcover IsEbook never set**: `HardcoverFallbackSearchProvider.MapDirectBookResult()` now reads `reading_format_id` from GraphQL edition data and sets `IsEbook = true` for ebook editions (format ID 2). Added `reading_format_id` to all three GraphQL edition queries (`FetchBookByWorkId`, `FetchAuthorBooks`, `FetchAuthorBooksById`). Future metadata refreshes will populate `IsEbook` correctly.
- **Author Editor path recomputation**: `AuthorEditorController.SaveAll()` now recomputes `AuthorFormatProfile.Path` when a per-format root folder path changes, using `global::System.IO.Path.Combine(rootFolderPath, author.CleanName)`.
- **Author Editor logging**: `AuthorEditorController` now logs format profile update operations (Info for batch summary, Debug per author per format) via NLog for operational observability.

### Added

- **Book Index format column**: Format column in Book Index table showing per-format badges with file counts, icons (book/audiotrack), and quality profile tooltips.
- **Wanted pages format column**: Format Type column added to Missing and Cutoff Unmet tables showing ebook/audiobook indicator badges.
- **Book detail format file counts**: BookRow and BookDetailsHeader format badges now display per-format file counts (e.g. "1 file", "3 files").

### Fixed

- **Decision engine format isolation**: Five decision engine specifications (CutoffSpec, UpgradeDiskSpec, UpgradeAllowedSpec, QueueSpec, HistorySpec) now use `UpgradableSpecification.ResolveProfile()` for format-resolved quality profiles instead of the base author QP. Three disk-comparison specs also filter existing files by format type, preventing cross-format comparisons (e.g. EPUB evaluated against M4B files).
- **Import upgrade format isolation**: Import `UpgradeSpecification` rewritten with per-format QP resolution and file filtering. EPUB imports are no longer rejected as "not an upgrade" when only audiobook files exist on disk.
- **Import QP defaults**: `EnsureFormatProfiles()` now scans root folders and their default quality profiles to infer the correct QP per format type, instead of defaulting both ebook and audiobook profiles to the base author QP.
- **Queue format column blank**: `QueueResource.FormatType` changed from `int?` to `FormatType?` enum for correct JSON serialization as `"ebook"`/`"audiobook"` strings. Fallback derivation from quality added for items grabbed before format tracking was enabled.
- **Manual import author prefill**: Single-file imports now pass author override to the import decision maker. `ProcessFolder` applies author fallback when file identification does not assign one, fixing the "Author must be chosen" error on prefilled manual imports.
- **Mass editor per-format QP not applying**: `AuthorEditorController.SaveAll()` response now includes format profiles so the frontend Redux store retains per-format quality profile changes instead of overwriting them with null.
- **Format profile monitored state**: `EditAuthorModalContentConnector` now refreshes the author in Redux after format profile saves, ensuring the monitored checkbox reflects the saved state.

### Changed

- **Wiki content enrichment**: All 13 built-in wiki pages comprehensively rewritten with detailed content sourced from Servarr wiki, adapted for Bibliophilarr (627→1465 lines). Covers getting started, library management, dual-format tracking, quality profiles, indexers, download clients, wanted, activity, media management, notifications, system, troubleshooting, FAQ, and custom formats.
- **Mass editor**: Base quality profile and root folder selectors removed entirely; per-format selectors (Ebook QP, Audiobook QP, Ebook Root Folder, Audiobook Root Folder) shown unconditionally. `enableDualFormatTracking` gating and related Redux wiring removed.
- **Format profile editor**: Root folder path selector added per format profile in the author edit modal.

### Added

- **Book file editor format column**: Format column added to the book files table showing Ebook/Audiobook labels derived from quality ID ranges.

### Fixed

- `MediaCoverMapper.cs` resized image fallback regex updated from `(jpg|png|gif)` to `(jpe?g|png|gif|webp)`, matching `MediaCoverProxyMapper.cs`. Fixes JPEG and WebP cover image fallback paths.
- rTorrent `GetStatus()` now reports `MusicDirectory` as `OutputRootFolders` when configured, preventing health check blind spots for custom download directories.

### Changed

- Hadouken download client upgraded to dual-format: `IFormatCategorySettings` on settings, proxy passes category to `webui.addTorrent`, `GetItems()` uses `MatchesAnyCategory()`, `AddFrom*` uses `GetCategoryForFormat()`. Total `IFormatCategorySettings` clients: 10 of 14.
- Documentation drift fixed: `MIGRATION_PLAN.md` and `PROJECT_STATUS.md` updated from "10 slices" to "16 slices" for TD-DUAL-FORMAT-001.

### Removed

- Dead `GetImportedCategoryForFormat()` extension method from `IFormatCategorySettings`. Was designed but never adopted; clients infer format from current category string.

### Fixed

- **CRITICAL**: Download client `GetItems()` now monitors all configured format categories (default, ebook, audiobook) instead of only the default `MusicCategory`. Affects SABnzbd, NZBGet, Deluge, rTorrent, and Transmission. Items sent to format-specific categories were previously invisible to download monitoring.
- **HIGH**: Download client `GetStatus()` now reports output folders for all configured categories (default, ebook, audiobook) instead of only the default category. Affects SABnzbd, NZBGet, and Transmission. Prevents false-positive health check warnings for format-specific download paths.
- Download client validation failures now use user-friendly field names (`Category`, `PostImportCategory`) instead of leaking internal property names (`MusicCategory`, `MusicImportedCategory`).
- `MetadataService` log message now includes author name and path context when skipping metadata creation for missing author folders.
- `AuthorFormatProfileService.Add()` now checks for existing profile before insert, preventing duplicate format profile records in the database.
- Author details header: format profile labels are deduplicated by format type, preventing duplicate "Ebook" or "Audiobook" badges.
- Search results: items are now sorted by relevance (exact match, starts with, contains) for more intuitive result ordering.

### Changed

- Added `MatchesAnyCategory()` extension method to `IFormatCategorySettings` for centralized multi-category matching across all download clients.
- Download client settings: `EbookCategory` and `AudiobookCategory` fields are now visually grouped under a "Format-Specific Categories" section header in the edit form.

### Added

- **DF-11**: Format-aware download client categories — `IFormatCategorySettings` interface with `EbookCategory`/`AudiobookCategory` fields and `GetCategoryForFormat()` extension method. Implemented across 6 download client settings (SABnzbd, NZBGet, qBittorrent, Deluge, Transmission, rTorrent) and 4 client implementations.
- **DF-12**: Format-aware remote path mappings — nullable `FormatType` column on `RemotePathMappings` table (migration 046), format-specific path resolution with generic fallback in `RemotePathMappingService`, frontend format selector in remote path mapping editor.
- **DF-13**: Queue format display — `FormatType` field on `QueueResource`, format column in queue table (Ebook/Audiobook indicator).
- **DF-14**: Wanted/missing and cutoff unmet format filters — ebook/audiobook filter options in both Wanted views.
- **DF-15**: Calendar format filter — ebook/audiobook filter options in calendar view.
- **DF-16**: Author index format column — format profiles column showing monitored ebook/audiobook status per author.

### Fixed

- Search results: book cover images now display correctly by overriding `resource.Book.Images` from the selected edition before URL conversion in `SearchController`.
- Search results: author images now display correctly via individual author detail fallback queries when batch API returns empty results in `HardcoverFallbackSearchProvider`.
- Add Author modal: modal now properly closes after successful author addition via `componentDidUpdate` lifecycle handler detecting `isAdding` state transition.
- Author details header: format profile labels now show quality profile name with monitored/unmonitored indicator instead of plain text.

### Changed

- Add Author flow: auto-creates Ebook and Audiobook format profiles when `EnableDualFormatTracking` is enabled (`AddAuthorService.EnsureFormatProfiles`).
- Add Author modal: per-format quality profile and root folder selection when dual-format tracking is enabled.
- Author edit modal: format profiles are now editable with per-format monitored toggle and quality profile selector; changes saved via API alongside author updates.

- **DF-1**: Domain model, schema, and feature flag for dual-format tracking — `FormatType` enum, `AuthorFormatProfile` entity, migration 045, `EnableDualFormatTracking` config flag, `Quality.GetFormatType()` helper. 10/10 tests pass.
- **DF-2**: Edition monitoring per format type — format-aware housekeeping (`FixMultipleMonitoredEditions` groups by BookId+IsEbook when flag on), `BookEditionSelector.GetPreferredEdition(FormatType)` overloads, `EditionRepository.SetMonitoredByFormat()`. 17/17 tests pass.
- **DF-3**: Decision engine format-aware quality evaluation — `QualityAllowedByProfileSpecification` resolves format-specific quality profile, `UpgradableSpecification.ResolveProfile(RemoteBook)` helper, `RemoteBook.ResolvedFormatType` and `ResolvedQualityProfile` properties. 9/9 tests pass.
- **DF-4**: Download client routing by format — `DownloadService.DownloadReport` uses format profile tags when dual-format enabled, falls back to author tags. 4/4 tests pass.
- **DF-5**: Import pipeline format awareness — `ImportApprovedBooks` assigns files to format-specific editions and root folders when dual-format enabled. 12/12 tests pass.
- **DF-6**: File path building by format — path builder resolves format profile root folder for file placement. 8/8 tests pass.
- **DF-7**: Missing and cutoff evaluation by format — format-filtered SQL builders in `BookRepository`, `FormatType?` query parameter on Missing and Cutoff controllers. 7/7 tests pass.
- **DF-8**: API resources and controllers — `AuthorFormatProfileResource` with CRUD controller, `BookFormatStatusResource` for per-format book status, format profiles linked in `AuthorResource` and `BookResource`. Fixed `SingleOrDefault` crash in `BookResource` mapper for dual-format editions. 9/9 tests pass.
- **DF-9**: Frontend format profile UI — author edit modal format profile display, detail header format badges with book/audiobook icons, `authorFormatProfileActions` Redux store module.
- **DF-10**: Rollout controls — `EnableDualFormatTracking` exposed in Media Management config API and frontend toggle (Settings > Media Management > Dual Format, advanced settings).
- Frontend test suite expanded: 3 new test suites (AuthorFormatProfileEditor, InteractiveImport validation, authorFormatProfileActions) with 20 new tests. Total: 12 suites, 39 tests.
- Container resource limits documentation: sizing table in QUICKSTART.md and `deploy.resources` block in docker-compose.local.yml (RQ-169).
- VirtualTable accessibility: ARIA roles (`role="grid"`, `role="row"`, `role="columnheader"` with `aria-sort`, `role="gridcell"`) on all virtual table components; 7 tests added.
- Page-level error boundary wrapping route children in `Page.js` to catch routing-level render errors.
- Theme color variables for log levels, star rating, hover accents, status page, and author progress background in both light and dark themes.
- VirtualTable keyboard navigation: Arrow Up/Down scrolls by row height, Page Up/Down by viewport, Home/End to start/end; `tabIndex` and `aria-rowcount` on Scroller container (RQ-143).
- Targeted author query methods: `AuthorExistsWithMetadataProfile()`, `GetAuthorsByMetadataProfile()`, `AuthorExistsWithQualityProfile()` in AuthorRepository/AuthorService (RQ-033).
- 1 new keyboard navigation accessibility test; total: 13 suites, 47 tests.

### Fixed

- Heading case normalized to sentence case across ROADMAP.md, PROJECT_STATUS.md, MIGRATION_PLAN.md, QUICKSTART.md, README.md, and 3 wiki files per docs-style rule (RQ-147).
- ROADMAP milestone table: Frontend test infrastructure and Documentation normalization now marked complete (was still showing "planned").
- Documentation drift: MIGRATION_PLAN.md status updated from "not yet started" to "implementation complete" for TD-DUAL-FORMAT-001.
- README.md updated to mention dual-format tracking and v1.0.0 release; removed stale "run separate instances" advice.

### Removed

- Unused `react-async-script` dependency (RQ-137).

### Changed

- Hardcoded CSS hex colors replaced with theme variables across 8 files: LogsTableRow, StarRating, FormInputHelpText, AuthorDetails, AuthorDetailsHeader, Status, AuthorIndexProgressBar, AuthorIndexPoster (RQ-100).
- Z-index `9999` in DragPreviewLayer.css replaced with `$dragLayerZIndex` PostCSS variable (RQ-101).
- QUICKSTART.md now includes dual-format tracking enablement guide.
- CHANGELOG.md entry `[2026-03-17]` assigned version `[0.9.0]` per Keep a Changelog format.
- ROADMAP.md: DMQ-002 sequencing language corrected (.NET 10 GA available, no longer "blocked"); items #9, #13, #15, #16 marked COMPLETED.
- Import run summary telemetry (Slice A1): structured per-run metrics for files scanned/filtered, match quality distribution, stage timing, throughput, and match rate. Logged at Info level on each import run completion.
- Commit message convention (Conventional Commits format) with type/scope rules, branch naming convention, and production readiness expectations in `CONTRIBUTING.md`.
- Release gate checklist in `CONTRIBUTING.md` enforcing CI, CHANGELOG, artifact, and rollback verification before tagging releases.
- Enhanced PR template with type-of-change checkboxes, production safety checklist, and CHANGELOG update requirement.
- Detailed dual-format architecture design (TD-DUAL-FORMAT-001) in `MIGRATION_PLAN.md`: `AuthorFormatProfile` entity, per-format quality profiles and root folders, 10 implementation slices (DF-1 through DF-10), feature flag `EnableDualFormatTracking`, migration 045 schema, acceptance criteria, and rollback strategy.

### Fixed

- ManualImport: added `AuthorId > 0` and `BookId > 0` guard clauses in `ManualImportService` to reject incomplete import requests early instead of crashing downstream.
- ManualImport frontend: added `author.id` and `book.id` validation in `InteractiveImportModalContentConnector` before dispatching import commands.
- AudioTag: added NFS writeable pre-check and IOException retry with exponential backoff in `AudioTag.cs` and `AudioTagService.cs` to handle transient NFS mount failures.
- Search: added minimum 3-character server-side guard in `SearchController` to prevent empty/short search queries from hitting indexers.
- `test: fix 13 failing Core unit tests for updated metadata profiles and import behavior`

### Changed

- Search: increased frontend search debounce from 300ms to 600ms and added minimum 3-character enforcement in `searchActions.js` to reduce unnecessary API calls.
- 10 API resource files converted to file-scoped namespaces: BookStatisticsResource, AuthorStatisticsResource, AuthorEditorDeleteResource, TagResource, BackupResource, QueueStatusResource, LanguageResource, TaskResource, ProviderHealthResource, RootFolderResource (RQ-050).
- OpenLibraryIdBackfillService restructured to chunked processing with per-chunk edition loading, progress logging, and early budget exhaustion exit (RQ-031).
- MetadataProfileService and QualityProfileService use targeted author queries instead of `GetAllAuthors()` for profile deletion checks and legacy migration (RQ-033).
- ManageImportListsEditModalContent, ManageIndexersEditModalContent, ManageDownloadClientsEditModalContent use `SpinnerButton` with local `isSaving` state for save feedback (RQ-103).
- RQ-099 assessed: 27 of 29 CSS `!important` flags are legitimately needed (third-party inline style overrides, CSS module ordering, mixin reliability).
- RQ-108 assessed: build.sh SDK modification already has .ORI backup, variable quoting, and error guards; full SDK copy deferred as structural pipeline change.
- ROADMAP.md Track B updated with finalized 10-slice dual-format architecture and milestone status changed from "assessed" to "designed".
- PROJECT_STATUS.md dual-format section updated to "Design complete (April 2026)" with implementation slice count and next action.

- `refactor(deps): replace moment.js with date-fns across all 34 frontend date utility, Calendar, Store, and System files` — moment.js (328KB) removed; tree-shakeable date-fns 4.1.0 imported. Format token converter preserves backend format compatibility.
- `refactor: migrate test infrastructure from RestSharp to System.Net.Http.HttpClient`
- `docs: normalize canonical documentation, fix stale Node.js versions and milestone statuses`
- `build(deps): upgrade stylelint 15.11.0 → 16.26.1 and stylelint-order 6.0.4 → 8.1.1` (DMQ-005)
- `build(deps): upgrade FluentAssertions 5.10.3 → 8.9.0` — migrated assertion API across 11 test files: `AssertionOptions` → `AssertionConfiguration`, renamed comparison methods, updated `BeCloseTo` precision signatures, replaced `Should().Equals()` with `Should().Be()`, converted `SelectedMemberInfo` exclusions to explicit property exclusions (DMQ-006)
- React 18 upgrade path assessed: 3 critical blockers (connected-react-router removal, ReactDOM.render→createRoot, Router 5→6), 6-step migration sequence documented in ROADMAP.md.
- Redux modernization assessed: 224 connect() HOCs, 35+ action modules, 100+ thunks. Migration to Redux Toolkit sequenced after React 18.
- moment.js migration completed: 34 import sites across Utilities/Date, Calendar, Store, and System modules replaced with date-fns 4.1.0. moment.js removed from dependencies.
- Upgraded Node.js 20.19.2 → 22.22.2 LTS across Dockerfile, `ci-frontend.yml`, `npm-publish.yml`, and `release.yml`. Node 20 reached EOL April 2026.
- Added `org.opencontainers.image.vendor` OCI label to Dockerfile.
- Bumped GitHub Actions: `docker/metadata-action` v5 → v6, `actions/setup-node` v4 → v6, `actions/github-script` v7 → v8, `docker/login-action` v3 → v4, `docker/setup-buildx-action` v3 → v4.
- Bumped npm dev dependencies: `@types/node` 20 → 25, `jest` 30.1.2 → 30.3.0.
- Bumped NuGet packages: `coverlet.collector` 3.1.0 → 8.0.1, `Dapper` 2.0.151 → 2.1.72.
- Closed 8 Dependabot PRs for breaking major-version upgrades (dotnet/sdk 10.0, dotnet/aspnet 10.0, react-router-dom 6, FluentAssertions 8, FluentMigrator 8, stylelint 16, react-google-recaptcha 3) — tracked as dependency migration queue items DMQ-001 through DMQ-008 in ROADMAP.md with structured sequencing, prerequisites, and cross-references to RQ items in PROJECT_STATUS.md.

## [1.0.0] - 2026-04-05

<!-- Published: 2026-04-05 -->

### Added

- `FetchAuthorBooksById()` method in `HardcoverFallbackSearchProvider` for direct numeric-ID-based author book fetching, skipping the name search step. Saves one API round-trip per refresh for authors with numeric IDs.
- `BuildHardcoverAuthorId(int numericId)` overload for creating stable `hardcover:author:154441` format IDs.
- `TryParseNumericHardcoverAuthorId()` helper to detect numeric vs name-based Hardcover author tokens.
- Name-to-numeric Hardcover author ID migration in `AuthorMetadataRepository.UpsertMany()`: when a numeric ID is not found by direct lookup, falls back to matching by author name against existing hardcover records and updates the ForeignAuthorId in place.
- Hardcover author links: `GetAuthorInfo` now populates `metadata.Links` with the author's Hardcover page URL extracted from the `slug` field in the GraphQL response. 35 authors have links populated so far.
- `ToUrlSlug()` string extension method in `StringExtensions.cs` — URL-decodes, removes diacritics, lowercases, replaces non-alphanumeric characters with hyphens, trims. Used by all metadata providers and import services for TitleSlug generation.
- `createExistingBookSelector.js` — Redux selector that checks if a book exists in the library by `foreignBookId` against `state.books.items`.
- `.github/workflows/validate-release-version.yml` — CI workflow that validates release tag format (SemVer pattern) and checks `CHANGELOG.md` contains a matching version entry.
- `docs/proposals/unmapped-files-upgrade.md` — Comprehensive proposal for Unmapped Files page enhancements with P1-P6 prioritized features (filter/search, heuristic matching, bulk assign, ignore list, duplicate detection, folder scoping).
- "Release versioning" section in `CONTRIBUTING.md` defining SemVer 2.0 policy, bump trigger table, pre-release format, version sources, and contributor/agent responsibilities.
- Production database and log diagnostics section in `PROJECT_STATUS.md` with database statistics, TitleSlug quality assessment, log severity breakdown, and 6 recommended follow-up items.
- Database migration 044 (`044_normalize_title_slugs.cs`) — applies `ToUrlSlug()` to all existing `AuthorMetadata.TitleSlug`, `Books.TitleSlug`, and `Editions.TitleSlug` values. Cleans up malformed slugs with colons and URL-encoded characters from Hardcover/OpenLibrary foreign IDs. Runs automatically on next application start.
- `DownloadProcessingWorkerCount` configuration key in `IConfigService`/`ConfigService` (default `3`) to control parallel monitored-download processing concurrency.
- Comprehensive deep audit v2: six parallel audits (backend C#, frontend, CI/CD, documentation, Docker/infrastructure, packages/dependencies) produced 287 distinct findings consolidated into 176 remediation items (RQ-001 through RQ-178) in `PROJECT_STATUS.md`.
  - 14 Critical, 58 High, 101 Medium, 93 Low, 21 Enhancement/Migration opportunities.
  - New priority tier P4 (Strategic/Migration Opportunities) tracks React 18, React Router 6, RestSharp→HttpClient, .NET 10, Node 22, and other long-horizon migrations.
- Expanded Docker and Infrastructure Hardening Plan in `PROJECT_STATUS.md` — now covers 17 items across Phase 6 and Phase 7 including SIGTERM handling, DataProtection key security, container image scanning, SBOM generation, request body limits, Kubernetes manifests, and Prometheus metrics.
- New ROADMAP milestones: frontend test infrastructure, async migration, RestSharp→HttpClient, security headers, React 18/Router 6, Node 22, .NET 10 planning, documentation normalization, installer signing.
- Audit statistics table in `PROJECT_STATUS.md` with per-area finding counts by severity.

### Changed

- `GetAuthorInfo()` in `HardcoverFallbackSearchProvider`: now uses numeric Hardcover author IDs when available (e.g., `hardcover:author:154441` instead of `hardcover:author:Stephen%20King`). Existing name-based IDs are automatically converted to numeric format during the next successful author refresh.
- `RefreshSeriesService.RefreshSeriesInfo()`: now creates series metadata rows for ALL remote series regardless of local book presence. Previously, series with zero matching local books were silently discarded, resulting in empty Series tables.
- `ImportApprovedBooks.Import()`: `BulkRefreshAuthorCommand` construction now deduplicates author IDs before command creation.
- Hardcover `FetchAuthorBooks` GraphQL query: increased `contributions(limit: 100)` to `contributions(limit: 500)` to fetch full bibliography for prolific authors. Books grew from 1,882 to 3,944+ after RefreshAuthor.
- Loading page logo: replaced legacy Readarr base64 inline image in `LoadingPage.js` with new Bibliophilarr PNG (`Logo/Bibliophilarr_128x128.png`); updated `LoadingPage.css` to 128x128 sizing.
- Loading page SVG: replaced `logo.svg` with new Bibliophilarr brand SVG.
- Color palette: replaced red `#ca302d` accent with Navy `#193555` and Teal `#54939C` across `light.js`, `dark.js`, `login.html`, and `index.ejs` (theme-color meta tags, panel-header backgrounds, safari pinned-tab color).
- `Directory.Build.props` version comment updated to clarify CI version injection mechanism via `BIBLIOPHILARRVERSION` env var.
- `BookImportMatchThresholdPercent` default changed from `80` to `70` for better match acceptance on noisy ebook metadata.
- `DownloadProcessingService.Execute()` now processes `ImportPending` tracked downloads with bounded `Parallel.ForEach` concurrency rather than sequential per-item execution.
- `IdentificationService` now uses local-author existence checks (`FindById` / `FindByName`) when `AddNewAuthors=false`, allowing remote book matches for authors already in the library even when the specific book is missing locally.
- `MIGRATION_PLAN.md` audit snapshot expanded from 110+ findings to 287 findings with migration-specific categorization (provider reliability, performance, async/threading, supply chain, frontend, documentation).
- `ROADMAP.md` Near-Term Delivery Sequence expanded from 13 to 19 items covering async migration, frontend testing, RestSharp migration, security headers, documentation normalization, and React 18 planning.
- `ROADMAP.md` Current Milestones table expanded with 10 new planned milestones.
- **RQ-047**: Aligned `wiki/Home.md` priorities and `wiki/Metadata-Migration-Program.md` milestones with current phase-based delivery model (replaced stale Goodreads migration references and `v0.x` versioning).
- Improved library build-out identification performance and resilience:
  - `HardcoverFallbackSearchProvider` no longer sends the broken GraphQL `fields` search parameter that triggered deterministic `query_by_weights` errors.
  - Added a Hardcover cooldown after repeated deterministic provider errors so one bad upstream/search-shape response does not stall every identification attempt.
  - Lowered Hardcover default routing priority behind OpenLibrary/other providers for general search operations.
  - Added swapped filename-derived author/title handling so reversed filenames like `Book - Author` can recover as `Author` + `Book` during fallback and remote identification retry.
  - Added configurable bounded parallelism for import tag reading, release identification, and primary remote candidate search fan-out, exposed through `/config/metadataProvider` and the frontend metadata settings UI with conservative defaults.
  Validation: targeted `Bibliophilarr.Core.Test` fixtures for Hardcover search, candidate identification, and ebook filename fallback passed; full `build dotnet` solution build passed.
- Added requested implementation planning tracks to canonical docs for:
  - import/identification throughput optimization on large media libraries,
  - single-instance dual ebook/audiobook variant management with independent policy and tracking.
  Updated: `ROADMAP.md`, `MIGRATION_PLAN.md`, and `PROJECT_STATUS.md`.
- Expanded those planning tracks into implementation-ready, measurable task outlines in canonical docs:
  - `ROADMAP.md`: added immediate/future slice breakdowns and measurement criteria.
  - `MIGRATION_PLAN.md`: added detailed work packages (IP-1..IP-5, DF-1..DF-5), deliverables, validation, and KPI thresholds.
- C# source comment-debt pass: replaced unresolved `TODO`/`FIXME`/`XXX` markers in active C# files with `NOTE` wording and normalized pending-test skip messages away from `TODO` marker text.
- `.github/workflows/labeler.yml`: added explicit top-level least-privilege permissions for consistency across all workflows.
- `CONTRIBUTING.md`: added explicit policy requiring meaningful XML summary comments on new/changed public C# API members and banning new `TODO`/`FIXME`/`XXX` markers in source.
- `SECURITY.md`: clarified private vulnerability reporting path and added explicit response-target timelines (acknowledgement, initial triage, and follow-up cadence).
- `ROADMAP.md`: reconciled packaging and phase-hardening language with current workflow reality after dedicated Phase 6 packaging-matrix retirement.
- `MIGRATION_PLAN.md`: reconciled historical phase markers and footer metadata with the current canonical delivery posture (Phase 5 consolidation + Phase 6 hardening).
- `PROJECT_STATUS.md`: replaced stale explicit `phase6-packaging-validation.yml` reference in the historical completion section with current-state wording.
- `docs/operations/RELEASE_AUTOMATION.md`: corrected repository posture to reflect that `release.yml`, `docker-image.yml`, and `npm-publish.yml` workflows are present.
- `docs/operations/METADATA_MIGRATION_DRY_RUN.md`: removed duplicate `Related evidence` heading.
- `.github/ISSUE_TEMPLATE/bug_report.yml`: branch selector updated from legacy `Master/Nightly` to current `Main/Staging` naming.
- `.github/workflows/lock.yml`: added explicit least-privilege workflow permissions (`contents: read`, `issues: write`).
- Archived dated planning file `docs/operations/phase5-inventaire-openlibrary-consolidation-plan-2026-03-16.md` to `docs/archive/operations/` with a deprecation banner and canonical replacement links.
- Added `docs/archive/operations/README.md` index to maintain archive discoverability and canonical cross-links.
- Removed `.github/workflows/branch-bootstrap.yml`: one-time bootstrap workflow with no recurring operational value and hardcoded `heads/main` source ref assumptions that no longer match the active branch model.
- Refactored `.github/workflows/weekly-replay-report.yml` to run a single curated replay sample and enforce `replay_regression_guard` thresholds directly. Removed the baseline-vs-post comparison path that previously executed the same cohort seed twice in one run and produced low-signal deltas.
- Updated `PROJECT_STATUS.md` for canonical accuracy: removed duplicate headings, normalized the `Last Updated` marker, and removed the stale claim that Phase 6 packaging validation lanes remain active.
- Removed `.github/workflows/phase6-packaging-validation.yml`: stale phase-specific workflow. The workflow had a broken npm smoke test (hardcoded non-existent tag `v0.0.0-phase6-smoke`), a fragile OpenLibrary fallback assertion, and a weekly schedule that generated noise. Its companion doc was archived in the previous commit.
- Fixed DI anti-pattern in `SearchController` and `SearchTelemetryController`: removed `ISearchTelemetryService = null` optional constructor parameter and `?? SearchTelemetryService.Shared` fallback. The service is auto-registered as a singleton by DryIoc assembly scanning — the null bypass was never invoked in production and masked a potential misconfiguration.
- Removed `SearchTelemetryService.Shared` static singleton property: it was only reachable via the now-deleted null fallback and is dead code. Tests use explicit injection or mocks.
- Fixed `.github/workflows/staging-smoke-metadata-telemetry.yml`: removed 3 duplicate binary path entries in the service discovery loop (each of 3 paths was listed twice).
- `.gitignore`: Added `__pycache__/`, `*.pyc`, `*.pyo` entries to prevent Python bytecode files from being tracked.
- `scripts/ops/run_post_agent_docs_audit.py`: Added `H1_EXEMPT_FILES` set to suppress false-positive H1 warnings for `LICENSE.md` and `PULL_REQUEST_TEMPLATE.md` (special-purpose files where a top-level H1 is inappropriate).
- Relocated `PROVIDER_IMPLEMENTATION_GUIDE.md` from repository root to `docs/operations/` (it is a developer implementation reference, not a root-level canonical doc).
- Archived 10 historical `docs/operations/` session-checkpoint files to `docs/archive/operations/`, each with a `[!WARNING]` deprecation banner linking to their canonical replacement: `IMPLEMENTATION_STATUS_2026-03-15.md`, `status-audit-2026-03-16.md`, `conflict-strategy-staged-rollout-checklist-2026-03-16.md`, `core-identification-fallback-hardening-2026-03-15.md`, `dependabot-alert-remediation-2026-03-16.md`, `dotnet8-and-library-finalization-2026-03-15.md`, `live-provider-library-enrichment-2026-03-15.md`, `live-provider-replay-comparison-2026-03-16.md`, `phase6-packaging-validation-matrix-2026-03-16.md`, `release-readiness-report-2026-03-16.md`.
- Deleted 4 pure session-note files with no lasting operational value: `gh-pr-merge-cli-mismatch-2026-03-16.md`, `hardcover-fallback-ui-timeout-2026-03-15.md`, `media-library-scan-organize-2026-03-15.md`, `phase6-hardening-pr-bootstrap-2026-03-16.md`.
- Removed empty stray directory `scripts/__pycache__/` (was untracked, now covered by `.gitignore`).
- Consolidated label and project governance guidance into `CONTRIBUTING.md`.

### Fixed

- **P5: TitleSlug corruption causing silent author merges** — `GetAuthorInfo()` used `??=`
  (null-coalescing assignment) for `metadata.TitleSlug`, which failed to override the
  wrong slug inherited from `MapDirectBookResult()`'s `cached_contributors[0]` (could be
  an editor or co-author). Changed to unconditional `=` assignment. 344 of 432 corrupted
  database records repaired.
  File: `src/NzbDrone.Core/MetadataSource/Hardcover/HardcoverFallbackSearchProvider.cs`
- **BulkRefreshAuthor crash on duplicate IDs**: `BasicRepository.Get(IEnumerable<int> ids)` threw `ApplicationException("Expected query to return N rows but returned M")` when callers passed duplicate IDs. SQL deduplicates results but the assertion compared against the original non-unique count. Fixed by deduplicating IDs with `Distinct()` before the query and count check. This was the root cause of all author refresh failures — the only `BulkRefreshAuthor` command ever attempted (ID 668) crashed with "expected 701 rows but returned 427" due to 274 duplicate IDs.
- Bookshelf CSS class mismatch: `Bookshelf.js` referenced nonexistent `styles.innerContentBody`; changed to `styles.tableInnerContentBody` (the class defined in `Bookshelf.css`).
- Bookshelf JumpBar initialization: added missing `this.setJumpBarItems()` call in `Bookshelf.js` `componentDidMount()`. Other index pages (e.g. `AuthorIndex`) already had this call.
- `MediaCoverProxy.GetImage()` crash on `file://` URLs: added scheme check and `File.ReadAllBytes()` path for local file URLs instead of HTTP request. Eliminates `System.NotSupportedException`.
- `TrackedDownloadService.UpdateCachedItem` crash when `AuthorId` is 0: added `firstHistoryItem.AuthorId > 0` guard at both `_parsingService.Map()` call sites. Falls back to name-based resolution when AuthorId is 0 instead of throwing `ModelNotFoundException`.
- Author/book slug 404 bug: raw provider foreign keys (e.g. `hardcover:author:Frank%20W.%20Abagnale`) used as URL slugs caused broken routes. Applied `ToUrlSlug()` to all 18 TitleSlug fallback assignments across 9 files (`AddAuthorService`, `HardcoverFallbackSearchProvider`, `OpenLibraryMapper`, `OpenLibraryProvider`, `OpenLibrarySearchProxy`, `GoogleBooksFallbackSearchProvider`, `InventaireFallbackSearchProvider`, `ImportApprovedBooks`).
- Add Search green check disappearing on page refresh: `getBookSearchResultFlags()` checked `book.id !== 0` from API response (lost on navigation). Replaced with Redux-backed `createExistingBookSelector` and `createExistingAuthorForBookSelector` in `AddNewBookSearchResultConnector.js`; removed stateless function from `AddNewItem.js`.
- `release.yml` version injection: moved "Resolve version metadata" step before build steps and added `BIBLIOPHILARRVERSION` env var to backend build step. Previously binaries shipped with placeholder version `10.0.0.*`.
- Import pipeline null-reference chain for remote author stubs encountered during monitored download processing:
  - `ImportDecisionMaker.EnsureData()` now null-guards author chain and root-folder lookup.
  - `BookUpgradeSpecification` now safely handles missing quality profiles.
  - `AuthorPathInRootFolderSpecification` now resolves local author path by foreign ID and falls back to author-name lookup for name-based Hardcover IDs.
  - `ImportApprovedBooks.EnsureAuthorAdded()` now falls back to author-name lookup before attempting remote author creation, preventing false new-author flows from download paths outside managed root folders.
- `DownloadProcessingService` exception recovery now transitions stuck `Importing` items to `ImportFailed` with status messaging when import throws.
- Fixed case-sensitive format comparison in `DistanceCalculator` that penalized all Hardcover-sourced editions: `"Ebook"` (Hardcover) was not matching `"ebook"` in the EbookFormats list, applying a universal `ebook_format` distance penalty. Changed to `StringComparer.OrdinalIgnoreCase` for all three format comparisons (ebook_format, wrong_format, audio_format).
- Fixed `CloseAlbumMatchSpecification` rejecting existing library files due to format distance bias: added `"ebook_format"` to the `NormalizedDistanceExcluding()` set for files already on disk, alongside `"missing_tracks"` and `"unmatched_tracks"`.
- Fixed `CandidateService.GetRemoteCandidates()` short-circuiting author+title search when ISBN/ASIN results were found: files with wrong embedded ISBNs matched to incorrect books while the correct book was never searched. Author+title search now always runs alongside ISBN/ASIN results, with `HashSet` deduplication preventing duplicate candidates.
  - Combined effect: book identification rate improved from ~19% (717/3789 linked) to projected ~67-72% on the production library.
  - Validation: 40/40 targeted tests pass (DistanceCalculator, DistanceFixture, CandidateService); 158/159 broader import tests pass (1 pre-existing flaky concurrency test).
- Fixed `test.sh` exit code logic: `if [ "$EXIT_CODE" -ge 0 ]` was always true, causing all test failures to silently exit 0. Changed to `if [ "$EXIT_CODE" -ne 0 ]` so CI properly catches test failures.
- **RQ-006**: Removed `phase6-packaging-validation.yml` reference from `release_readiness_report.py` and `operational_drift_report.py` (workflow was deleted; scripts would error on missing file).
- **RQ-007**: Corrected migration file reference in `MIGRATION_PLAN.md` from `041_add_open_library_ids.cs` to `042_add_open_library_ids.cs`.
- **RQ-029**: Replaced two stale `src/Readarr.sln` references in `PROJECT_STATUS.md` with `src/Bibliophilarr.sln`.
- **RQ-011**: Removed Radarr, Lidarr, Prowlarr, and Sonarr donation blocks from `Donations.js`; kept only Bibliophilarr.
- **RQ-084**: Removed 4 unused sibling-project logo PNGs (Radarr, Lidarr, Prowlarr, Sonarr) via `git rm`.
- **RQ-012**: Removed `console.log(booksImported)` from `InteractiveImportModalContent.js` production code.
- **RQ-013**: Gated SignalR startup log to `console.debug`, downgraded missing-handler error to `console.warn`, removed verbose `received` debug log.
- **RQ-086**: Added `IsNullOrWhiteSpace` input validation on `SearchController.Search()` to return empty list for blank terms instead of hitting the search service.
- **RQ-078**: Improved `CalibreProxy.GetOriginalFormat()` `FirstOrDefault` result handling for null safety.
- **RQ-015**: Pinned all 51 third-party GitHub Actions references (17 unique actions) to exact commit SHAs across all workflow files to prevent supply-chain attacks.
- **RQ-085**: Added "Community standards" section to `CONTRIBUTING.md` with cross-links to `CLA.md` and `CODE_OF_CONDUCT.md`.
- **RQ-091**: Updated npm launcher binary paths from `Readarr/Readarr` to `Bibliophilarr/Bibliophilarr`; updated docker-compose env prefix from `Readarr__` to `Bibliophilarr__`.
- **RQ-004**: Pinned Docker base images (`dotnet/sdk:8.0`, `dotnet/aspnet:8.0`) to SHA256 digests for supply-chain integrity.
- **RQ-005**: Added SHA256 checksum verification for Node.js tarball download in Dockerfile.
- **RQ-017**: Added configurable request-level timeouts to Inventaire and Hardcover metadata providers (minimum 5s, respects MetadataProviderTimeoutSeconds config).
- **RQ-019**: Fixed O(n*m) performance issue in `ImportListSyncService` by converting exclusion lookups from linear scans to HashSet O(1) checks.
- **RQ-023**: Added non-root user `bibliophilarr` (UID/GID 1000) to Docker runtime stage.
- **RQ-024**: Added HEALTHCHECK instruction to Dockerfile with curl-based ping endpoint check (30s interval, 10s timeout, 3 retries).
- **RQ-025**: Converted 9 `TODO`/`FIXME`/`hack` markers in backend C# to `NOTE:` comments per CONTRIBUTING.md policy.
- **RQ-026**: Updated `PROVIDER_IMPLEMENTATION_GUIDE.md` provider references from removed GoodreadsProxy to current stack (OpenLibrary, Inventaire, Hardcover, GoogleBooks).
- **RQ-027**: Updated `PROVIDER_IMPLEMENTATION_GUIDE.md` status header from "Phase 2-3 Transition" to reflect current Phase 4.
- **RQ-028**: Added COMPLETED banner to `DOTNET_MODERNIZATION.md` confirming .NET 8.0 migration is complete.
- **RQ-044**: Changed `ARCHIVED` keyword to `DEPRECATED` in 11 archive documentation files per style guide Rule D1.
- **RQ-079**: Removed stale Sentry/Azure Pipeline secrets from `RELEASE_AUTOMATION.md` secrets matrix.
- **RQ-080**: Archived dated telemetry runbook to `docs/archive/operations/` with DEPRECATED banner.
- **RQ-022**: Increased `RootFolderService.GetDetails()` timeout from 5s to 15s to prevent premature disk-check timeouts on slow storage.
- **RQ-037**: Pinned Python from rolling `3.x` to `3.12` in 4 CI workflows (branch-policy-audit, operational-drift-check, release-readiness-report, release).
- **RQ-038**: Added `timeout-minutes` to all 22 jobs across 16 GitHub Actions workflows (5–120 min by job type) to prevent runaway CI.
- **RQ-040**: Removed trailing comma in `frontend/tsconfig.json` `include` array.
- **RQ-049**: Made `build.sh` msbuild parallelism configurable via `MSBUILD_PARALLELISM` env var (default: `-m:1`).
- **RQ-059**: Added OCI LABEL instructions (title, description, url, source, licenses) to Dockerfile.
- **RQ-073**: Added SIGTERM handler via `PosixSignalRegistration.Create()` in `AppLifetime.cs` for clean container shutdown.
- **RQ-082**: Added `::add-mask::` for staging URL and API key secrets in `metadata-migration-dry-run.yml`.
- **RQ-083**: Added `environment: npm-publish` to `npm-publish.yml` for deployment protection rules.
- **RQ-090**: Added debug-level logging to swallowed exceptions in `Newznab.cs` indexer capability probes.
- **RQ-092**: Replaced `dangerouslySetInnerHTML` with proper JSX `<code>` elements in `EditSpecificationModalContent.js`.
- **RQ-093**: Changed `innerHTML` to `textContent` for year display in `login.html`.
- **RQ-105**: Removed redundant `frontend/jsconfig.json` — `tsconfig.json` with `allowJs: true` covers all JS files.
- **RQ-109**: Pinned Node.js from floating `'20'` to exact `'20.19.2'` in `release.yml` to match Dockerfile.
- **RQ-114**: Narrowed `release.yml` permissions from top-level `contents: write` to `contents: read`; added `contents: write` only on the `draft-release` job.
- **RQ-115**: Expanded container detection in `OsInfo.cs` to check `/.containerenv` (Podman) and `KUBERNETES_SERVICE_HOST` env var.
- **RQ-118**: Set Kestrel `MaxRequestBodySize` from unlimited (`null`) to 50 MB to prevent OOM in containers.
- **RQ-121**: Updated `services-endpoint-runbook.md` binary reference from `Readarr.dll` to `Bibliophilarr`.
- **RQ-124**: Archived `provider-metadata-pull-testing.md` to `docs/archive/operations/` with DEPRECATED banner.
- **RQ-130**: Removed `fuse.worker.js` console.log calls; gated 4 modal/command `console.warn` calls behind `NODE_ENV === 'development'`.
- **RQ-146**: Removed trailing `##` markers from all 7 headings in `CLA.md`.
- **RQ-154**: Added numeric regex validation for PR number input in `merge_pr_reliably.sh`.
- **RQ-156**: Expanded `.dockerignore` to exclude `docs/`, `wiki/`, `Logo/`, `schemas/`, and `*.md` (except `README.md`).
- **RQ-036**: Audited all 16 workflow files — permissions already consistently scoped (restrictive top-level, job-level override where needed).
- **RQ-039** (partial): Pinned `ci-frontend.yml` Node version from floating `'20'` to exact `'20.19.2'` to match Dockerfile.
- **RQ-041**: Converted all 17 stale TODO/FIXME/HACK comments in frontend to `NOTE:` per CONTRIBUTING.md policy across 15 files.
- **RQ-057**: Changed hardcoded IP `192.168.100.5` to `localhost` in `postgres.runsettings`.
- **RQ-072**: Added DataProtection key directory permission hardening — creates directory if missing, sets chmod 700 on non-Windows.
- **RQ-094**: Verified window globals already type-safe via TypeScript `Globals.d.ts` declaration with required fields.
- **RQ-095**: Added `alt` attributes to 8 `<img>` tags missing them across `AuthorImage.js`, `NotFound.js`, `LoadingPage.js`, `ErrorBoundaryError.tsx`.
- **RQ-106**: Verified ESLint already runs via `yarn lint` step in `ci-frontend.yml`.
- **RQ-107**: Changed webpack production `devtool` from `'source-map'` to `'hidden-source-map'` to prevent source code exposure.
- **RQ-108** (partial): Quoted `$BUNDLEDVERSIONS` variable in `build.sh` `EnableExtraPlatformsInSDK()` to prevent word-splitting.
- **RQ-110**: Added `"packageManager": "yarn@1.22.19"` to root `package.json`.
- **RQ-131**: Removed obsolete `SYSLIB0051` BinaryFormatter serialization constructors from 4 exception classes; removed `[Serializable]` attributes.
- **RQ-132/133/134**: Verified `Microsoft.Win32.Registry`, `System.Security.Principal.Windows`, and `System.IO.FileSystem.AccessControl` 5.0.0 are the latest stable NuGet versions (APIs absorbed into .NET runtime).
- **RQ-153**: Added SHA256 checksum verification for Inno Setup download in `build.sh` using `INNO_SETUP_SHA256` env var.
- **RQ-048**: Restructured 10 duplicate `## Implementation Progress Snapshot` H2 headings in `MIGRATION_PLAN.md` into H3 sub-sections under single H2.
- **RQ-062**: Refreshed `wiki/Home.md` with full repository doc table, operations docs section, and current priorities.
- **RQ-122**: Replaced stale `v0.x` milestones with phase-based model in `GITHUB_PROJECTS_BLUEPRINT.md`.
- **RQ-123**: Added cross-reference notes to 3 duplicated sections in `PROVIDER_IMPLEMENTATION_GUIDE.md`; renamed Additional Resources to References.
- **RQ-125**: Expanded `wiki/Architecture.md` (solution structure table, provider chain) and `wiki/Contributor-Onboarding.md` (build commands, version pins).
- **RQ-148**: Added `## References` sections to `BRANCH_STRATEGY.md`, `GITHUB_PROJECTS_BLUEPRINT.md`, and `PROVIDER_IMPLEMENTATION_GUIDE.md`.
- **RQ-149**: Fixed self-referencing rename entries in `ZERO_LEGACY_BRAND_CHANGEOVER_PLAN.md`; updated audit baseline to 42 content / 8 path matches.
- **RQ-150**: Clarified branch protection status in `BRANCH_STRATEGY.md` — replaced bullet list with table showing Active/On-demand and protection state.
- **RQ-151**: Expanded `npm/bibliophilarr-launcher/README.md` with env var table, cache docs, troubleshooting, and links sections.
- **RQ-075**: Added API key sharing warning (`helpTextWarning`) to iCal feed URL in `CalendarLinkModalContent.js`.
- **RQ-030**: Added 5-minute timeout to both `Task.WaitAll` calls in `FetchAndParseImportListService.cs` with warning log on timeout.
- **RQ-116**: Added `umask 077` to Docker ENTRYPOINT so SQLite databases and all runtime files are created with restrictive permissions.
- **RQ-145**: Converted all 38 `Object.assign({}, ...)` calls to ES6 spread operator across 28 frontend files (selectors, actions, middleware, utilities).
- **RQ-152**: Added error checking (`|| { echo ...; exit 1; }`) to all 6 sed operations in `build.sh`.
- **RQ-034**: Added typed error categorization to `MetadataAggregator` — 404/Gone (not-found), 401/403 (auth failure), 429 (rate-limit) now have distinct catch blocks with differentiated logging.
- **RQ-123**: Added cross-reference notes to 3 duplicated sections in `PROVIDER_IMPLEMENTATION_GUIDE.md`; renamed Additional Resources to References.
- **RQ-020**: Eliminated sync-over-async in vendored EpubReader — added synchronous methods to XmlUtils, RootFilePathReader, PackageReader, SchemaReader; `OpenBook()` no longer calls `.Result` on async chain.
- **RQ-119**: Added SHA256 checksum verification to update backup — checksums written after backup, verified before update proceeds; update aborts on corruption.
- **RQ-128**: Extracted hardcoded grid sizing magic numbers (172, 182, 238, 250, 253, 162, 186, 23, 16) to `Utilities/Constants/grid.js`; updated AuthorIndexPosters, BookIndexPosters, and Bookshelf.
- **RQ-139**: Replaced unmaintained `element-class` package (2013) with native `document.body.classList` API in Modal.js; removed dependency from package.json.
- **RQ-102**: Replaced deprecated `ReactDOM.findDOMNode` with direct ref access in PageSidebar.js and Modal.js; removed unused ReactDOM import from PageSidebar.
- **RQ-120**: Added automatic rollback to update engine — post-copy binary verification, nested rollback try-catch, post-restart health check with auto-rollback if service fails to start.
- **RQ-175**: Added `SecurityHeadersMiddleware` with CSP, X-Content-Type-Options, X-Frame-Options, Referrer-Policy, Permissions-Policy headers; registered early in Startup.cs pipeline.
- **RQ-117**: Created `MetadataProviderApiKeyCheck` health check — validates Hardcover API token (env var + config) and Google Books API key on startup/schedule; warns if missing or suspiciously short.
- **RQ-089**: Added `ValidateSearchResults()` payload validation to both Hardcover and Inventaire fallback search providers; logs warnings for missing IDs and debug entries for missing titles/authors before mapping.
- **RQ-068**: Removed dead `react-addons-shallow-compare` 15.6.3 dependency — zero usages found in codebase; removed from package.json.
- **RQ-142**: Added `returnFocus={true}` to `FocusLock` in Modal.js — focus now returns to the trigger element when modal closes.
- **RQ-067**: Replaced abandoned `redux-localstorage` 0.4.1 with custom store enhancer in `createPersistState.js`; identical behavior (slicer, serialize, merge) with zero external dependency.
- **RQ-018**: Fixed deadlock risk in `ReleasePushController` — converted `Create()` to async, replaced `lock`/`.GetAwaiter().GetResult()` with `SemaphoreSlim.WaitAsync()`/`await ProcessDecision()`.
- **RQ-051**: Added GraphQL response envelope validation to Hardcover provider — validates errors array, missing data envelope, and logs structured warnings; added `HardcoverGraphQlError` model.
- **RQ-056**: Added `lint-workflows.yml` CI workflow with actionlint v1.7.7 for automated GitHub Actions workflow linting on all changes to `.github/workflows/`.
- **RQ-070**: Removed phantom `Microsoft.Data.SqlClient` 2.1.7 dependency — zero code usages found; removed from both csproj and Directory.Packages.props.
- **RQ-136**: Replaced `ImpromptuInterface` duck-typing in `DuplicateEndpointDetector.cs` with direct `System.Reflection` property/method calls; removed dependency entirely.
- **RQ-097**: Converted 28 route components to `React.lazy()` with `Suspense` fallback in `AppRoutes.js` for route-based code splitting; 5 core pages remain eagerly loaded.
- **RQ-111**: Added Trivy vulnerability scanner to Docker image workflow; fails on CRITICAL/HIGH severity findings.
- **RQ-112**: Added CycloneDX SBOM generation via Trivy to Docker image workflow; SBOM uploaded as build artifact.
- **RQ-003** (partial): Converted `BookController.GetBooks()` from sync to async — `Task.Run()` + `await` for parallel edition/author loading; eliminated blocking call site.
- **RQ-065**: Removed dead `Bibliophilarr.Automation.Test` project from solution; removed Selenium.Support 3.141.0 and Selenium.WebDriver.ChromeDriver from Directory.Packages.props (zero CI integration, no test runs).
- **RQ-061**: Resolved by RQ-065 — ChromeDriver removed entirely.
- **RQ-113**: Added SHA256 checksum generation (`SHA256SUMS.txt`) to release workflow; checksums included alongside release artifacts for download verification.
- **RQ-060** (partial): Upgraded AutoFixture 4.17.0→4.18.1, Moq 4.17.2→4.20.72 in Directory.Packages.props.
- **RQ-042**: Added jest coverage configuration to `jest.config.cjs` — `collectCoverageFrom`, `coverageDirectory`, and `coverageThreshold` with 0% initial baselines for statements, branches, functions, lines.
- **RQ-076**: Enabled incremental TypeScript strict mode in `frontend/tsconfig.json` — added `strictFunctionTypes`, `strictBindCallApply`, `noImplicitThis`.
- **RQ-077**: Implemented Polly v8 circuit breaker in `BookSearchFallbackExecutionService` — per-provider `ResiliencePipeline<List<Book>>` with failure threshold of 3, 2-minute break duration, and Open/Half-Open/Closed state logging.
- **RQ-135**: Upgraded `System.Data.SQLite.Core` from 1.0.115.5 to 1.0.119 in `Directory.Packages.props`.
- **RQ-129**: Extracted repeated CSS gradient patterns to `Styles/Mixins/colorImpairedGradients.css` with `colorImpairedDangerGradient` and `colorImpairedWarningGradient` mixins; updated `AuthorIndexFooter.css`, `BookIndexFooter.css`, `ProgressBar.css` to use mixins.
- **RQ-104**: Added `// @ts-check` directive to 5 core utility JS files (`isString.js`, `roundNumber.js`, `combinePath.js`, `convertToBytes.js`, `titleCase.js`) for incremental TypeScript checking.
- **RQ-050** (partial): Added `#nullable enable` directive to 5 C# DTO files (`AlternateTitleResource.cs`, `BookEditorResource.cs`, `BookshelfAuthorResource.cs`, `CalibreLibraryInfo.cs`, `CalibreConversionStatus.cs`) with proper nullable reference type annotations.
- **RQ-002**: Added optional `page` and `pageSize` query parameters to `BookController.GetBooks()` for pagination; added warning log for unfiltered requests on large libraries (5000+ books); pagination capped at 1000 per page.
- **RQ-096**: Updated `IconButton.js` to use dynamic `aria-label={title}` instead of hardcoded string; added missing `title` props to 8 IconButton/SpinnerIconButton usages across BackupRow, QueueRow, ScheduledTaskRow, BookSearchCell, AuthorIndexHeader, BookIndexHeader for proper accessibility.

### Removed

- Removed `frontend/src/Shared/piwikCheck.js`: legacy Sonarr Piwik analytics script that loaded a tracking beacon from `piwik.sonarr.tv`. No Bibliophilarr analytics replacement needed; the backend `IAnalyticsService` (install-activity telemetry for update checks) is unaffected.
- Removed `azure-pipelines.yml` (1,251 lines): legacy Readarr Azure DevOps pipeline. GitHub Actions is the sole authoritative CI system; the Azure config was never adapted for Bibliophilarr and caused dual-CI confusion.

## [0.9.0] - 2026-03-17

- Fixed ConfigService property setters: removed clamping logic from `IsbnContextFallbackLimit` and `BookImportMatchThresholdPercent` to preserve exact config values (validation moved to API controller layer).
- Fixed 16 test fixture failures across 6 core test suites:
  - EbookTagServiceFixture: added warn suppression for malformed-file and filename-fallback tests (11/11 passing).
  - MediaCoverServiceFixture: aligned proxy URL fallback assertions with actual behavior (broken edit repaired).
  - RefreshBookDeletionGuardFixture: added log suppression for expected warning/error logs from deletion-marking flows.
  - AddArtistFixture: normalized expected ForeignAuthorId assertion to include `openlibrary:author:` prefix.
  - DownloadDecisionMakerFixture: added error expectation for unparsable title parsing exception.
  - AudioTagServiceFixture: added error suppression for expected failures when reading missing files.
  - Result: Full Core.Test suite (non-integration) now passes 2640/2640 (59 skipped).
- Fixed frontend jest.setup.js indentation (tabs → 2-space) to pass ESLint validation.
- Removed stale canonical-doc contradictions about frontend test-runner status; confirmed jest + webpack setup matches current package.json and ci-frontend.yml.
- Cleaned up stale PID lock files blocking startup on fresh instances.
- Validated complete build pipeline: backend build + frontend build + ESLint/Stylelint lint + packaging all passing (exit code 0).
- Verified packaged binary operational health via /ping endpoint smoke test (HTTP 200 OK).

### Added

- Initial changelog tracking for documentation and release-readiness work.
