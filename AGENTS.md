# NinjaSlayer project instructions

## Theater recording

- Production and theater edits share this main project; do not create a recording code fork.
- Start with `tools/smoke-harness/theater/README.md`. Routine choreography belongs in `promo-fight.json`.
- `Invoke-TheaterPreview.ps1` exports current resources and builds both hosts on every run; do not substitute old DLLs, PCKs or audio banks.
- Record on the isolated background desktop, never install into the daily game or take the foreground.

## Architecture constraints

- These constraints are non-negotiable. Refactor deletion-first: remove unnecessary layers before adding code, and do not treat existing internal abstractions as required precedent.
- Validate only real trust boundaries. When an internal invariant is broken, fix the producer or throw; do not translate it into `null`, `false`, an empty collection, a default value, or a silent fallback.
- Must not reintroduce runtime capability graphs or feature state machines, a global `GameCompatibility` facade, method-body fingerprint platforms, speculative historical-alignment paths, or global GC controls.
- Synchronization and performance infrastructure require demonstrated production concurrency or measurements. Keep supported-host differences compile-time and feature-local.
- Delete or inline a single-caller thin abstraction, never recreate a deleted layer under another name, and keep tests focused on player-observable behavior.

## Supported game versions and source retention

- Maintain only the current official stable release and the latest preview in `eng/compatibility.json`; this means 0.111.1 and 0.115.0 as of 2026-12-11. Do not interpret this as the two highest version numbers. 0.111.0, 0.113.1 and 0.114.0 are retired.
- Keep their recovered reference projects together under `../Slay the Spire 2/Slay the Spire 2 v<gameApiVersion>/`. When a channel advances, retire its previous target, remove its redundant source export after the cleanup checks below, and retain compact recovery/validation evidence.
- Do not retain compatibility branches or package variants solely for retired hosts. Shared tool runtimes and other mods' dependencies are outside this project's source-cleanup scope.

## Skill routing

- Use `sts2-ritsulib-modding` for ordinary feature implementation and bug fixes involving documented RitsuLib, Godot, content, resource, or Patch integration.
- Use `sts2-original-code-reference` only as a behavioral oracle when current tutorials and public APIs do not establish exact vanilla behavior; never use it as a Mod architecture template.
- Use `ninjaslayer-code-quality` for architecture review, deletion-first refactoring, AI-slop removal, compatibility simplification, and internal ownership changes.
- Use `ninjaslayer-lore` first whenever canon, characterization, flavor, naming, or theme affects the design.
- Load `$gpt-image-2-style-library` only when the user explicitly requests style selection or prompt-contract calibration. Do not reload it during an established production batch.

## Original-novel evidence

- For lore-driven work, read the relevant `Docs/lore/` index, search the private `.lore-cache/` corpus, cite the chunk line, and seek a second passage for broad claims.
- Label conclusions as `原文事实`, `设计推论`, or `不确定`. Do not present design interpretation as canon.
- Never commit EPUB files or extracted prose. Establish lore evidence before routing implementation to the appropriate code skill.

## Card-art batches

- Generate exactly four candidate images for each card unless the user changes that requirement.
- Continue through the queued batch without pausing after every card or every four images unless a configured validation gate fails.
- A single coordinator owns the manifest, filenames, QA decisions, and `run-state.json`. Parallel workers must not write shared batch state.
- Use one production image engine per batch. Do not silently switch between bundled `imagegen` and the `$gpt-image` CLI pipeline.

## Release storage cleanup

- After publishing and re-downloading a release to verify all files, remove redundant local release packages, superseded build outputs and completed test caches. Do not retain a full local copy for every version.
- Keep compact release evidence, source and artifact hashes, and validation summaries. Preserve source files, uncommitted work, intentional archives, production assets, normal saves, and the reference runtimes still needed for supported-host validation.
- Inspect active processes and resolved paths before deleting generated directories. Use the app's archive-worktree tool for eligible managed checkouts; never shell-delete a worktree or a parent containing one.
- On Windows, inspect cleanup targets in a separate read-only step, preserve their validation logs, then remove each verified generated directory with native PowerShell `Remove-Item -LiteralPath` and its explicit absolute path. Do not use computed deletion loops, cross-shell commands, or `-Force` by default.

## Workshop publication policy

- Workshop change notes use concise Chinese, one player-visible change per line. Numeric changes compare old and new values; `→` means base-to-upgrade and `+` means upgraded-only. Feedback fixes use `修复了用户反馈中xx的问题。`, with `xx` at most 10 characters, and require evidence of a fix in that published version. Do not claim unresolved or third-party failures are fixed.
- `Workshop/change-note.md` is the approved note source; keep `Workshop/workshop.json.changeNote` identical. Uploaders must use the committed/frozen note without replacing it with boilerplate. Prepare a new note for each release. Historical edits affect existing entries only, preserve their IDs/order, and keep original text plus version/evidence mappings. Do not rewrite an entry whose release cannot be established.
- Every release's Workshop announcement must have separate language fields for all 16 languages in `Workshop/languages.json`. Archive the Chinese source and all translations in `Workshop/changelog-translations.json`, using that release's localized names and preserving every change, value and condition. After the single package upload, edit the same announcement through Steam's website: save Simplified Chinese before replacing the English default, then save and reload every language. Never upload 16 packages or create duplicate announcement entries. Follow `Workshop/README.md` for verification and evidence.
- The next game release after 0.3.9 is **1.0.0**. Website-only changes do not bump the game version.
- When syncing a verified Workshop release to the website, classify it in `Website/content/card-version-groups.json`. A release without card-rule changes joins the preceding card version; changes to costs, values, pools, resolution order, keywords or related card mechanics start a new group. Cosmetic and website changes do not split statistics. Keep actual versions on feedback, replays and immutable catalogs.
- Also publish verified Mod release notes to the designated Discord announcement channel in Simplified Chinese, Japanese, Korean, and English. The user has authorized this release step; do not ask for posting permission again. Use the same verified release notes and the shipped localization for names and terminology, preserve every change and numeric meaning, and verify the posted messages. Version 1.2.8 has already been announced; consult `Docs/validation/discord-1.2.8-evidence.json` to avoid duplicates. Follow `Workshop/README.md` for the destination and publication records.
