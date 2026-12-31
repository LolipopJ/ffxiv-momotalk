**English** | [简体中文](CHANGELOG.zh.md)

# Changelog

This file records notable changes to FFXIV MomoTalk. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and version headings use [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Fixed

- Preserve the recovered v1 settings in `.v1.bak` when migrating from a corrupted main configuration file.
- Resize Dalamud plugin installer preview images to fit the 730×380 display limit.

## [v1.10.1.0] - 2026-12-30

### Added

- Add Open Config Folder and Backup & Reset recovery actions to the settings error banner when the configuration file cannot be read.

### Changed

- Switch plugin settings persistence to non-blocking debounced saves backed by Dalamud reliable storage with automatic backup recovery.
- Add smooth hover transitions across buttons, menus, navigation, header and conversation icon buttons, pinned, matched, and anniversary list rows, settings controls, tag chips, and checkboxes.

### Fixed

- Keep the target row highlighted while a context menu is open in the Chats, Hidden Chats, Friends (including anniversary rows), and Groups lists, and use the friend anniversary highlight color for selected pinned rows.

## [v1.10.0.0] - 2026-12-29

### Added

- Add main window edge and corner magnetic auto-hide with theme-colored handles, configurable handle opacity (0-100%), drag edge preview, and General settings controls.
- Add one-way Discord Webhook real-time chat sync across all seven conversation types with per-character bindings, an Integrations settings toggle and audit list, and configuration and status entry points.
- Add Blue Archive-style top-left avatar corner badges on Friends, Groups, and Chats lists for pinned items and Discord sync status.

### Changed

- Coordinate the floating entry button and `/momotalk` with edge auto-hide and collapsed bar mode (tucking docked windows back to the edge while preserving open modals, expanding collapsed windows, adding dynamic action tooltips, and adding Close MomoTalk to the floating entry context menu).

### Fixed

- Fix a crash when deleting the last message of an ended temporary chat, and preserve active custom-named temporary chats, party recovery, and friend or channel cache state across reloads and zone changes.
- Fix chat sending, translation, and AI reply reliability across language switches, request timeouts, transient database errors, and plugin shutdown.
- Fix third-party integration stability, including faster recovery after transient PlayerTrack failures and preventing player context menus from closing unexpectedly when Lifestream busy state changes.
- Fix stuck window drag, resize, settings, color picker, tag, note, and modal states, and preserve typed drafts when sending AI reply suggestions.

## [v1.9.0.0] - 2026-12-27

### Added

- Add Blue Archive-style click and drag pointer effects inside MomoTalk windows.
- Add smooth pop-in animations for the typing bubble and newly received chat messages.
- Add `/momo` as a shortcut command and `settings` / `entry` subcommands to open settings or toggle the floating entry button.
- Add an Integrations settings tab with icon-prefixed context menus for built-in entries and third-party integrations.
- Support multiline friend and group notes.

### Changed

- Align modals, settings, navigation, lists, and controls with the Blue Archive visual system, and consistent press feedback, hand cursors, and loading spinners.
- Deduplicate friends displayed in the Friend Anniversaries section so each friend appears only once in the Friends list.
- Improve runtime performance across Tab auto-translate search, SQLite persistence (WAL mode), list and timeline virtualization, text caches, and startup asset loading.
- **Breaking:** Upgrade per-character `cache.sqlite3` schema from version 4 to version 5 (`player_track_notes`). Existing v4 cache databases are automatically backed up via SQLite backup to `cache.sqlite3.v4.bak` before migrating in place while preserving cached friends, channels, pins, and hidden conversations. To downgrade to an earlier plugin version, close the game, delete any `cache.sqlite3-wal` and `cache.sqlite3-shm` files if present, and replace `cache.sqlite3` with a copy of `cache.sqlite3.v4.bak` (cache changes made after upgrading are not included in the v4 backup).

### Fixed

- Delete all constituent messages when deleting a merged outgoing chat bubble and clean up empty temporary chats when their last message is deleted.
- Prevent untargeted emotes and unrelated system logs from being misattributed to friend chats, and preserve temporary chats, mid-session roster changes, and party messages across login, rename, crash recovery, and window close.
- Fix Tab auto-translate Escape and Backspace handling, atomic editing and cursor snapping for mixed pasted and Tab-inserted tokens, composer clearing after sending, and popup dismissal when switching tabs or opening modals.
- Show a Retry button on the database error banner for transient SQLite failures while keeping incompatible schema errors read-only.
- Fix friend tag `###` collisions and UTF-8 length limits, add scrolling to non-static group detail panels, and improve settings context-limit editing, DeepL API key visibility reset, and holiday theme greeting timing.
- Fix Google, Bing, and DeepL translation error handling, including auth status reporting, empty response validation, DeepL API key format checks, and skipping redundant Bing session retries on rate limits.
- Fix cursor positioning when pasting after moving the caret with arrow keys in multiline notes, and delete or replace pasted emoji and other supplementary Unicode characters cleanly without leaving broken escape text.

## [v1.8.0.0] - 2026-12-19

### Added

- Add Tab auto-translate completion in the chat input box with keyword search, category browsing, and keyboard shortcuts.
- Add temporary party and alliance chats with automatic archiving. Name a chat to keep it or set how long unnamed chats stay hidden before deletion.
- Add non-AI chat translation engines (Google, Bing, and DeepL with optional official API key).
- Add a right-click Delete Message option with confirmation for any chat message.
- Add a right-click menu on the floating entry button to quickly hide it.

### Changed

- Show the ended-chat notice directly inside a disabled input box and prevent focusing or typing in ended temporary chats.
- Streamline friend tag pills with a right-click menu to filter or remove tags.
- Show only non-empty next-level tags when filtering friends by tag.
- Show red notification dots on theme buttons only for newly unlocked themes and clear each dot after its first selection.
- Optimize display of tooltip and dropdown options.

### Fixed

- Render FFXIV special symbols using their in-game colors across messages, previews, and input boxes.
- Fix premature line breaks before Chinese/Japanese text when wrapping notes, chat bubbles, translations, and tooltips containing numbers or mixed scripts.
- Clear cached chat translations and cancel in-flight translations when the effective translation language changes.
- Match chats and hidden chats by friend custom tags in the search box.
- Clear stale message-save failure notices and reload cached friends and group channels after a successful storage migration retry.
- Only offer Hide Chat for conversations stored in the chat list so hidden entries can always be restored.
- Keep the prefilled group name synchronized when the active party changes before the player edits it.
- Isolate storage failure tracking per character so switching characters does not mask or carry over database errors.
- Prevent pending color edits, inline prompt undo/redo inputs, and modal or window state transitions from being dropped or left stale.
- Improve reliability of Lodestone avatar retries, easter-egg sprite rotation, and outgoing chat/trade tracking edge cases.
- Scope friend tag and color/avatar save failures to the target entry, keep unsaved tag drafts on failure, prevent stale list queries from overwriting optimistic changes, and complete in-flight static or chat deletion tasks even when collapsed or closed.
- Synchronize header theme tag fade-out and multi-sprite icon rotation timing so both transition together at the 10-second mark.

## [v1.7.0.0] - 2026-12-14

### Added

- Optimize themes.
- Add an idle pixel Aemeath roaming animation in the AemeathTalk theme that appears after prolonged inactivity or when clicking the header icon, and returns when clicking the header icon or Aemeath again.
- Record item and gil exchange details on completed friend trades and show them in the hover tooltip, right-click `Copy Details` menu, and AI reply context.
- Record shared estate and roommate events (setting, adjusting permissions, relocating, and unsharing) in the corresponding friend's chat timeline.
- Add a header collapse/expand button with a smooth height and chevron transition to fold the window into a compact horizontal title bar and restore its previous height.

### Changed

- Optimize the special theme acquisition mechanism.
- Complete 4-language gameplay localization for AliceTalk and trigger its special theme interaction when clicking its header icon.
- Automatically load earlier chat history when scrolling near the top of the message timeline while keeping the current reading position stable.
- Make the AemeathTalk theme always unlocked by default.
- **Breaking:** Upgraded per-character `messages.sqlite3` schema from version 2 to version 3 (`messages.detail`). Existing v2 message databases are automatically backed up via SQLite backup to `messages.sqlite3.v2.bak` before migrating in place while preserving all messages, conversations, and rejections. To downgrade to an earlier plugin version, close the game and replace `messages.sqlite3` with a copy of `messages.sqlite3.v2.bak` (messages recorded after upgrading are not included in the v2 backup).

### Fixed

- Fix broken white border segments at the rounded corners of the expanded MomoTalk window while keeping the rounded white outer border intact.
- Prevent outgoing or failed private messages matching the configured regex filters from being saved as failed messages.
- Exclude failed messages from neighboring AI chat translation context while still allowing direct translation of a selected failed message.
- Require every party member's identity to be resolved before matching a saved static or sending `/p` messages.
- Prevent delayed rejection notices from attaching to unrelated messages or reused IDs after deleting a conversation.
- Disable note editing until the initial note read succeeds and provide a retry button when loading notes fails.
- Pause automatic database migration retries and repeated backups after a migration failure while allowing manual retry from the error banner.
- Reject malformed or unrelated JSON structures in AI reply parsing instead of presenting error metadata or partial JSON as reply suggestions.
- Require matching message IDs and an explicit translation field (including explicit `null`) before accepting or overwriting AI translations.
- Truncate long friend tags on complete Unicode character boundaries so multi-unit characters and emojis are not corrupted.
- Keep the Hidden Chats preview header's restore button on the Hidden Chats tab and clear the restored preview instead of switching tabs.
- Normalize version inputs and enforce strictly increasing versions in the release script to prevent duplicate assembly releases.
- Limit rejection update queries to the loaded message range in open conversations.

## [v1.6.3.0] - 2026-12-11

### Added

- Optimize themes.

## [v1.6.2.0] - 2026-12-10

### Changed

- **Dont frequently switch lists when using AliceTalk theme.**

## [v1.6.1.0] - 2026-12-10

### Added

- Add an About tab in Settings displaying the localized project introduction, clickable developer GitHub profile and changelog version links, and a GitHub icon button to open the repository.
- Add Simplified Chinese changelog (`CHANGELOG.zh.md`) following Keep a Changelog 1.1.0.

### Changed

- Move release workflow logic into `.github/scripts/`, sync `CHANGELOG.zh.md` and Chinese release notes, and inject plain-text changelog summaries into Dalamud manifests.

### Fixed

- Prevent hidden conversation query completion from clearing in-memory pinned items or dropping an in-flight pinned items query.

## [v1.6.0.0] - 2026-12-09

### Added

- Add 6 character color themes (Momoi, Midori, Yuzu, Aris, Kei, and Yuuka) selectable in General settings, with embedded off/on chibi character sprites, smooth transition animations, layered active selection borders, and theme-matched intro splash backgrounds.
- Support right-clicking friends, groups (Free Company, Linkshells, Cross-World Linkshells, and Statics), and chats to pin or unpin them at the top of their respective list (beneath special sections such as Friend Anniversaries and the currently matched active Static), persisted per character in `cache.sqlite3`.

### Changed

- Upgrade per-character `cache.sqlite3` schema from version 2 to version 3 (`pinned_items`), preserving existing cached friends, channels, metadata, and hidden conversations.
- Check staged C# index snapshots directly in the `pre-commit` hook instead of running working-tree formatting and full-solution builds locally (leaving full build/lint verification to CI).

### Fixed

- Prevent the player context menu from falling back to name-only friend matching when both Content ID and Home World are unavailable, avoiding opening or messaging the wrong Tell target for same-name cross-world characters.

## [v1.5.0.0] - 2026-12-08

### Added

- Add an **Open MomoTalk** entry (with a MomoTalk-pink boxed `M` prefix across all in-game menu entries) to player context menus (such as Chat Log, Party List, Friend List, and other social menus) for friends to immediately open MomoTalk on their Tell conversation.
- Expand the Group Detail Card avatar customization popup with tabbed **Background**, **Icon**, and **Icon Color** controls, adding 54 selectable vector group icons and custom foreground icon colors (resetting icon color restores the luminance-based adaptive light/dark foreground) persisted per character in `group_profiles.sqlite3`.

### Changed

- Adopt CSharpier for C# formatting, expand Roslyn analyzer rules in `.editorconfig` and `Directory.Build.props`, align CI linting, and add Husky.Net `pre-commit` and `commit-msg` hooks.
- **Breaking:** Upgraded per-character `group_profiles.sqlite3` schema from version 1 to version 2 (`group_styles.avatar_icon`, `group_styles.avatar_icon_color_rgb`). Existing v1 databases are automatically backed up via SQLite backup to `group_profiles.sqlite3.v1.bak` before migrating in place while preserving existing group name and avatar background colors. To downgrade to an earlier plugin version, close the game and replace `group_profiles.sqlite3` with a copy of `group_profiles.sqlite3.v1.bak`.

### Fixed

- Eliminate timeline jitter and bottom scroll shortfall when switching conversations by snapping timeline item heights to whole pixels, pre-sizing and scrolling the message pane before rendering, and delaying the loading placeholder on fast local history reads.

## [v1.4.2.0] - 2026-12-06

### Added

- Add a **Hidden Chats** entry in the navigation bar (bottom-left of the wide rail and 4th slot of the narrow bottom bar, icon-only without a count badge) with search filtering, preview-only row selection without unhiding, inline and header restore buttons, and right-click `Restore & Open` / `Delete Chat Permanently` (with a confirmation modal that permanently erases local message history) menu actions.
- Add in-app static creation in the `Groups` tab via a `+ Static` toolbar button (multi-selecting 1–7 friends with search and duplicate-roster blocking) and a one-click banner when the current party (2+ real players) is not yet saved as a static.
- Add `Disband Static` with a confirmation modal from the `Groups` right-click menu, keeping local chat history and notes intact while recording a silent disband notice on existing conversations, blocking sends on disbanded statics in `Chats`, and automatically reusing existing history and notes (with history count notice, prefilled previous name, and silent re-form notice) when re-creating a static with the exact same members.
- Enhance the Static Detail Card with a creation-date badge (hover tooltip showing elapsed duration), live party-presence progress pill, and an interactive member grid with friend name colors, in-party green dot indicators, tooltips, left-click to Friend Profile, double-click to Tell chat, and a member context menu.
- Add customizable group list/nameplate colors and group avatar background colors from the Group Detail Card (reusing the color palette picker and persisting per character in `group_profiles.sqlite3`), with adaptive light/dark avatar foreground icons and deterministic name-based default avatar colors across `Groups`, `Chats`, `Hidden Chats`, and detail cards.

### Changed

- Pin and highlight the currently matched full-party static at the top of the `Groups` list, and omit `Rename Group` from the `Chats` context menu for disbanded statics.
- Rename the `Chats` right-click menu action from `Delete Chat` to `Hide Chat` to reflect that local message history is preserved.
- Match the `+ Static` toolbar button width in `Groups` to the `Friends` `Filter` button without a corner indicator, and show the `Filter` corner indicator only while tag filters are active.

## [v1.4.1.0] - 2026-12-06

### Fixed

- Capture incoming and outgoing targeted friend standard emotes across full and abbreviated in-game name display formats without misattributing or consuming entries from unrelated player emotes.
- Evaluate auto-translate and fixed-macro phrases in chat messages, system logs, and error messages so phrases render cleanly without missing text or duplicate brackets.
- Preserve cross-world separator icons when extracting message text and match completed friend trade system logs even when the partner name is omitted from the localized message body.
- Read original chat sender and message payloads before other plugins can modify them during `ChatMessage` handling.

## [v1.4.0.0] - 2026-11-27

### Added

- Add an `Advanced` tab to Settings with optional user-defined regular expression filters for sender names and message content (filtering out messages matching either pattern).
- Capture interactive and silent system messages across conversations via a shared `LogMessage` observation pipeline:
  - Interactive system messages (`MessageKind.System`, waking/bumping conversations and entering AI reply context): bidirectional friend standard emotes, friend duel outcomes, completed friend trades, and newly added friend notices.
  - Silent archived system messages (`MessageKind.SilentSystem`, persisted to timelines without unhiding/bumping conversations or entering AI reply context): Free Company member changes, governance/housing milestones, deduplicated Free Company announcements, Linkshell and Cross-World Linkshell member/leadership/lifecycle events, matched Static duty milestones (start, end, completion time, first-timer notice, vote abandon), friend removals on existing conversations, and solidified rename/world-transfer notices for friends, Free Companies, Linkshells, Cross-World Linkshells, and Statics.
- Right-click any chat message bubble when AI is configured to choose `Translate Chat`, translating up to 5 preceding messages, the selected message, and up to 4 following messages via the configured LLM and displaying each translation inside its bubble beneath a divider with distinct font size and color.
- Add a `Translation Language` setting in the `AI Settings` tab (defaulting to the current plugin UI language) for chat message translation.
- Store translated messages in an in-memory cache capped at 1,000 entries and add a `Copy Translation` item to the right-click context menu of translated message bubbles.

### Changed

- **Breaking:** Upgraded per-character `messages.sqlite3` schema from version 1 to version 2 (`messages.kind`). Existing v1 message databases are automatically backed up via SQLite backup to `messages.sqlite3.v1.bak` before migrating in place while preserving all messages, conversations, and rejections. To downgrade to an earlier plugin version, close the game and replace `messages.sqlite3` with a copy of `messages.sqlite3.v1.bak` (messages recorded after upgrading are not included in the v1 backup).
- Rename the `AI Reply` settings tab to `AI Settings` (`AI 配置` in Simplified Chinese) across all six localized catalogs.

### Fixed

- Preserve cached Free Company, Linkshell, and Cross-World Linkshell memberships when a native proxy polls empty without a completed refresh request, and show the native list button on left-channel notices.

## [v1.3.0.0] - 2026-11-27

### Added

- Right-click the AI reply button to force reply generation in any of the six supported plugin languages (`English`, `日本語`, `Deutsch`, `Français`, `简体中文`, `繁體中文`) while keeping left-click on automatic language matching.
- Generate translations into the current plugin UI language in the same LLM request whenever an AI reply uses a different language, displaying the translation in a wrapped tooltip on hover.

### Changed

- Centralize AI reply language rules in prompt injection (removing hardcoded language directives from built-in presets) so forced-language requests cleanly override conversation history, presets, and examples.
- Run the regression scripts after the Debug build in CI.

### Fixed

- Keep private chat and notes echoed by AI providers out of plugin logs while showing a redacted error preview in the UI.
- Save failed Tells without a game echo and keep successful retries from inheriting their rejection.
- Match named Tell rejections to the recipient's world, even when the friend list cannot resolve the recipient.
- Clear stale group send targets when a ready native roster is empty, including after a plugin reload.
- Make the configuration migration failure regression test independent of Windows file-locking semantics so it passes on Linux CI runners.

## [v1.2.0.0] - 2026-11-27

### Added

- Display the friend added date (when available from the game's friend list) in a MomoTalk birthday-style badge on the Friend Detail Card, moving `@ World` into a subtitle beneath the friend's name.
- Add custom friend tags on the Friend Detail Card with inline creation, quick assignment from existing tags, removal, search matching, and multi-select (AND) tag filtering in the Friends list.
- Add customizable friend list name colors on the Friend Detail Card supporting hex input, curated MomoTalk presets, and a color palette picker, applied across the Friends list, private Chats rows, the Friend Detail Card, and group chat speaker names.
- Add a MomoTalk-styled Friend Anniversaries section at the top of the Friends list highlighting friends within 7 days of a friendship anniversary (with countdown and anniversary-day highlight), enabled by default and toggleable in General settings.
- Show elapsed friendship duration (natural calendar years, months, and days, omitting zero components) when hovering over the friend added date badge on the Friend Detail Card.

### Changed

- **Breaking:** Upgraded per-character `cache.sqlite3` schema from version 1 to version 2 (`cached_friends.added_at`). Upgrading automatically migrates existing cached friends, channels, and hidden conversation state in place; downgrading to an earlier plugin version rejects the v2 cache file until `cache.sqlite3` is removed and re-synced from the game, without affecting chat history, notes, static rosters, or friend profiles.

## [v1.1.1.0] - 2026-11-26

### Added

- Add six FFXIV job and classic RPG AI reply presets (`Hero`, `Demon Lord`, `Red Mage`, `White Mage`, `Black Mage`, and `Astrologian`) with six curated conversation examples each.
- Check C# formatting and lint on pull requests and pushes to main, with matching local commands.
- Open in-game social lists from compact sync buttons that sit side by side when several lists are available.

### Changed

- **Breaking:** Rename built-in AI reply presets to FFXIV job and character role titles (including Kivotos Sensei), replace the `tavern-*` preset IDs with job-based IDs (`paladin-reliable`, `rogue-cunning`, `sage-wise`, `dark-knight-aloof`, `bard-cheerful`), and rework those five presets with job-flavored prompts and six varied examples each. Saved `v1.1.0.0` selections using the old `tavern-*` IDs reset to `Default` on upgrade, and downgrading to `v1.1.0.0` resets renamed or new preset selections to `Default`, without losing endpoints, keys, or custom prompts and examples.
- Organize the chat window, drawing helpers, social directory, and AI reply code into smaller files by responsibility.

### Fixed

- Allow sending to cached friends and group channels after relogging while the in-game lists load.
- Use consistent dates and times in AI reply prompts across regional settings.

## [v1.1.0.0] - 2026-11-24

### Added

- Localize the plugin in English, Japanese, German, French, Simplified Chinese, and Traditional Chinese. The interface follows the game language by default and can be changed in General settings.
- Choose from seven built-in FFXIV-styled AI reply presets (including Blue Archive Sensei and five Eorzean tavern RP voices) with curated conversation examples, copy a preset into Custom, and edit examples to guide suggestions.

### Changed

- **Breaking:** Configuration now uses version 2. Upgrading keeps existing settings and custom AI prompts and creates a v1 backup beside the configuration. To downgrade, close the game and restore the corresponding `.v1.bak` file to the original configuration filename. The backup contains settings from before the upgrade.

### Fixed

- Preserve cached Free Company, Linkshell, and Cross-World Linkshell groups after relogging while the game loads its channel lists.
- Wrap long AI system prompts in the settings editor and align the language and AI style dropdowns with the settings buttons.
- Load valid version 2 settings when Dalamud cannot resolve the plugin configuration type.
- Open the language and AI style menus at the same width as their dropdown controls.

## [v1.0.0.2] - 2026-11-23

### Changed
- Automatically roll `CHANGELOG.md` `[Unreleased]` entries into the released version section and update compare links in the release workflow.

## [v1.0.0.1] - 2026-11-24 (UTC+8)

### Fixed
- Move the release tag and GitHub Release target to the `chore(release)` commit created by the release workflow instead of leaving it on the previous commit.

## [v1.0.0.0] - 2026-11-24 (UTC+8)

### Added
- Group consecutive messages from the same sender within 500 ms into a single timeline bubble.
- OpenAI-compatible AI reply suggestions via a conditional sparkle button in the chat send bar, generating 1–3 single-line replies from timestamped recent conversation context (defaulting to the last 10 minutes, up to 100 messages, minimum 5) and notes into an in-timeline MomoTalk-styled `Reply` card with click-to-send and automatic dismissal when sending manually.
- Editable inline notes for groups (Free Company, Linkshells, Cross-World Linkshells, and Statics) in the `Groups` detail card, replacing the default group description in the `Groups` list when set and supporting search by note.

### Changed
- Sized chat timeline avatars to span from the top of the sender name to the bottom of the first single-line message bubble.
- Added a close button to dismiss `error` banners above the chat box while keeping persistent `info` reminders (such as a Static group requiring all members in the party to send messages) non-dismissible.
- Refactored the Settings modal into `General` and `AI Reply` tabs with scrollable narrow-window support, tactile button hover/press feedback, LLM Endpoint, masked/toggleable API Key, Model, `Test Connection` endpoint check, configurable `Chat Context` window/limits, editable System Prompt, and `Reset to Default`.
- **Breaking:** Split per-character SQLite storage into four independent domain databases under `characters/{ContentId}/` (`messages.sqlite3`, `notes.sqlite3`, `statics.sqlite3`, and `cache.sqlite3`) with independent `user_version` schemas so future cache or state schema updates never require resetting chat history, user notes, or static rosters; legacy `history/{ContentId}.sqlite3` files are preserved unmodified without migration.

### Fixed
- Recorded and attached message send failure notices directly below the failed message bubble in the timeline so they scroll with the chat history instead of remaining above the chat input box.
- Resolved the local player's full identity and `ContentId` in Static party chats (and other group chats) when FFXIV's in-game log Name Display Type is set to an abbreviated format (`Forename S.`, `F. Surname`, or `F. S.`), displaying self messages on the right with the full name and Lodestone avatar.
- Preserve cached group channels while native membership is unavailable. Clear confirmed departures and require current membership and slots to send.
- Hardened Friends list caching by adopting already-populated native friend buffers on attach and guarding against empty or late cache overwrites.
- Keep drafts when a send is blocked before it reaches the game and preserve edits made while dispatch is pending.
- Attach game rejections to the matching outgoing message, refresh merged lines in open timelines, and sort chats by their latest activity.
- Keep failed note and static group edits available for retry and update the displayed values after saving.
- Use an ID index for live message updates and reuse bubble measurements until their text, width, or font changes.
- Retry AI requests only when the provider reports that it cannot use `response_format`.
- Verify the published ZIP before updating the plugin catalog and resume interrupted releases for the same tag and commit.
- Inject `IconUrl` into the packaged plugin manifest during custom repository releases so installed plugins display the MomoTalk icon in Dalamud.

## [v0.2.0.0] - 2026-11-23 (UTC+8)

### Added
- Free Company (`/fc`), Linkshell 1–8 (`/l1`–`/l8`), and Cross-World Linkshell 1–8 (`/cwl1`–`/cwl8`) group chat capture and sending, using stable channel keys (FC `Id`, Linkshell `Id`, CWLS `FoundationTime`) so history is preserved across leave/rejoin, slot moves, and renames.
- Static party group chats (`/p`) with exact 1:1 member matching across regular, in-duty, and cross-world parties, supporting multiple statics and renaming.
- Native in-game Party List context menu entry (`Create Static Group` / `Open Static Group`) and MomoTalk-styled Create/Rename Static modals.
- `Groups` tab (between `Friends` and `Chats`) with active FC, Linkshell, Cross-World Linkshell, and saved Static list plus a Group Detail Card showing static member avatars and live party match status.
- Per-speaker Lodestone avatars in group chat timelines (with `(World, Name)` cache fallback when `ContentId` is unavailable) and `Speaker: message` previews in the Chats list.

### Changed
- **Breaking:** Upgraded per-character SQLite history schema to `user_version` 3 for unified private/group conversations and static rosters; unrecognized v2 databases are preserved unmodified without migration.
- Expanded wide left rail and narrow bottom navigation to three tabs (`Friends`, `Groups`, `Chats`) using opaque blended icon colors to prevent semi-transparent overlap seams.
- Show right-aligned `You` above outgoing bubbles (and typing indicator) when `Show Self Avatar` is enabled.
- Switched the GitHub Actions release workflow from tag-push triggers to manual `workflow_dispatch` with atomic version bump, build, tag, and release publishing.

### Fixed
- Preserved the active character session and cached Friends list across loading screens, zone list resets, and cross-world duties instead of clearing `cached_friends`.

## [v0.1.0.0] - 2026-11-22 (UTC+8)

### Added
- Initial MomoTalk in-game messenger (`/momotalk`) for FINAL FANTASY XIV Global (Windows x64, .NET 10, Dalamud API 15) with real friend `/tell` capture, sending, and per-character SQLite history keyed by immutable `ContentId`.
- Blue Archive MomoTalk-styled frameless window with wide 4-pane and narrow single-pane responsive layouts, `Friends` and `Chats` tabs, search, `Recent`/`Name` asc/desc sorting, grouped bubbles, time dividers, typing indicator, and unified right-click menus (`Open Lodestone`, `Delete Chat`, `Copy Text`).
- Per-character cached Friend List refreshed on opening the native Friend List, editable inline friend notes, and daily revalidated Lodestone avatars with live texture reload.
- Draggable floating entry button (`entry.png`) with persisted position, cover bounce opening splash (`momotalk-cover.png`), bundled Dalamud plugin icon (`images/icon.png`), and MomoTalk settings modal (`Show Floating Entry`, `Show Intro Animation`, `Show Self Avatar`).
- GitHub custom plugin repository (`pluginmaster.json`), D17/Plogon packaging metadata, English and Simplified Chinese READMEs, and automated release workflow.

### Fixed
- Attached native in-game outgoing Tell rejection errors to matching message bubbles or conversation banners.
- Hidden the floating entry button while logged out or on the title/character select screens.

[unreleased]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.10.1.0...main
[v1.10.1.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.10.0.0...v1.10.1.0
[v1.10.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.9.0.0...v1.10.0.0
[v1.9.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.8.0.0...v1.9.0.0
[v1.8.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.7.0.0...v1.8.0.0
[v1.7.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.6.3.0...v1.7.0.0
[v1.6.3.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.6.2.0...v1.6.3.0
[v1.6.2.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.6.1.0...v1.6.2.0
[v1.6.1.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.6.0.0...v1.6.1.0
[v1.6.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.5.0.0...v1.6.0.0
[v1.5.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.4.2.0...v1.5.0.0
[v1.4.2.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.4.1.0...v1.4.2.0
[v1.4.1.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.4.0.0...v1.4.1.0
[v1.4.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.3.0.0...v1.4.0.0
[v1.3.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.2.0.0...v1.3.0.0
[v1.2.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.1.1.0...v1.2.0.0
[v1.1.1.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.1.0.0...v1.1.1.0
[v1.1.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.0.0.2...v1.1.0.0
[v1.0.0.2]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.0.0.1...v1.0.0.2
[v1.0.0.1]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v1.0.0.0...v1.0.0.1
[v1.0.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v0.2.0.0...v1.0.0.0
[v0.2.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/compare/v0.1.0.0...v0.2.0.0
[v0.1.0.0]: https://github.com/LolipopJ/ffxiv-momotalk/commits/v0.1.0.0
