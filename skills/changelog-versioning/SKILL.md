---
name: changelog-versioning
description: Plan or maintain project versions, changelogs, release notes, and links to them from an application. Use for release documentation and versioning across repositories.
---

# Changelogs and versioning

Inspect the repository's existing version sources, release tags, changelog, workflows, contributor rules and intended audience before proposing changes. Follow established project conventions and explicit user choices; avoid introducing another source of truth or automation without a need.

When no convention exists, prefer a root `CHANGELOG.md` with an `Unreleased` section and dated version sections, following Keep a Changelog. Group relevant entries under Added, Changed, Deprecated, Removed, Fixed and Security as appropriate. Write concise human-facing changes; do not dump the commit log or invent unreleased changes. Use SemVer when it matches the project's versioning policy, and distinguish pre-1.0 and prerelease conventions. Cross-check actual manifests, tags and compatibility before proposing a version bump.

## Writing entries

- Lead with what the reader notices: the feature, setting or behaviour, with interface names in bold as they appear in the application. Explain why only when it changes how someone uses it.
- Keep one entry per user-facing change. While a change is still unreleased, rewrite its entry as the work evolves instead of appending a new entry for each step, so `Unreleased` reads as the result rather than the history.
- Leave implementation details (internal classes, caches, algorithms, allocation counts) to commits and pull requests. Keep a technical point only when it affects users, such as compatibility, data migration or a setting.
- Give performance or size claims as measured before/after figures with their context (dataset size, hardware, who measured: tests or a user), and say "about" when a figure comes from a single run. Do not turn an estimate into a claim.
- State limitations, one-time migrations and data that will be dropped. Say when existing data is recalculated or completed later.
- Mark contributor-only changes (tools, build, repository layout) with a short prefix such as "For contributors:" and keep them brief.
- Keep the order of sections (Added, Changed, Deprecated, Removed, Fixed, Security) and, within a section, put the changes with the most user impact first.
- Before finishing, reread the whole `Unreleased` section: merge duplicates, remove entries made obsolete by later changes (for example a setting added and then removed in the same cycle), and check headings for duplicates.

GitHub Releases are versioned public release notes associated with tags; derive their content from the same versioned changes, tailoring language to the audience. For larger teams consider fragments (such as Changesets or Towncrier) to reduce conflicts. For automated releases, evaluate existing conventions, commit quality and workflows before selecting tools such as release-please or git-cliff. Do not enforce Conventional Commits retroactively or assume an automatic generator writes useful notes.

For application integration, choose based on audience and offline needs: link developer-facing apps to the existing release or changelog; use concise user-facing patch notes where appropriate. If offline access or version-specific accuracy matters, consider embedding the relevant release notes at build time and linking to the complete history. Derive the current version and any version-specific link from a consistent authoritative source. Do not create patch-note pages, release infrastructure or version endpoints unless requested or necessary for the task.

When asked to prepare a release, identify the changes since the last relevant tag, reconcile versions across manifests and lockfiles, prepare a reviewable changelog and release notes, and state verification and remaining manual steps. Creating tags, publishing releases, pushing commits and deploying require authorization in the active task. Do not publish based only on a request to prepare notes.
