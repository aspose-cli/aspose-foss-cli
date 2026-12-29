# Contributing to Aspose FOSS CLI

Only collaborators open pull requests; others report problems and proposals through an issue, and
vulnerabilities through [SECURITY.md](SECURITY.md). Code rules are in [AGENTS.md](AGENTS.md).

## Prerequisites

Windows x64, Linux x64/ARM64, or macOS ARM64 with a .NET 10 SDK at or above the version in `global.json`. A Linux system
also needs what the README's [Install](README.md#install) lists: ICU, a font and fontconfig.

## Build and test

```sh
dotnet build Aspose.Foss.Cli.slnx -c Release
dotnet test Aspose.Foss.Cli.slnx -c Release --no-build
```

CI runs on all four declared platforms (Windows x64, Linux x64, Linux ARM64 and macOS ARM64), then
makes the packages with `dotnet run eng/pack.cs` and runs every example of the Skill once with the
unpacked archive and once with the installed .NET tool. To do that yourself, set `ASPOSE_FOSS_CLI`
to an installed `aspose-foss` and run the tests of `tests/Aspose.Foss.Cli.Tests`.

What a product declares, a row, an add, an action or a member of an enumeration, enters only with
a test that passes on the real engine. Where a change writes a workbook or a presentation, open
what it writes in Excel or PowerPoint too, and say so in the pull request.

An engine upgrade is its package version in `Directory.Packages.props` and that one product's
project. Run the tests on all declared platforms: a declared capability whose test no longer passes
leaves the declaration.

## Pull requests

- **Branch:** `<type>/<kebab-case-summary>` from the latest `master`. Automated `dependabot/*` and
  GitHub-generated `revert-<number>-...` branches are also accepted. Rebase on `master`, never merge
  it in.
- **Updates:** change a pull request by pushing to its branch; after a rebase or a folded fix, push
  with `--force-with-lease`. CI reruns on every push.
- **Title and every commit subject:** `<type>(<scope>): <summary>`, imperative, lower case, no
  final period, at most 85 characters. Types: `feat`, `fix`, `refactor`, `perf`, `test`, `docs`,
  `build`, `ci`, `chore`, `revert`. Optional scopes: `core`, `host`, `cli`, `cells`, `pdf`,
  `slides`, `skills`, `release`, `deps`. Automated `dependabot/*` pull requests are exempt from the
  85-character limit; on a GitHub-generated `revert-<number>-...` branch, its generated
  `Revert "..."` commit subject is accepted while the pull request title still follows the form
  above.
- **Commits:** every commit builds, review fixes are folded into the commits they fix, and a pull
  request holds at most 100 commits (the most GitHub can rebase-merge).
- **Merge:** by rebase, after the required `verify` and `conventions` checks pass.

## Releases

In a pull request, raise `Version` in `Directory.Build.props` and add the release notes as
`.github/releases/v<version>.md`. Once it is merged and CI on `master` has passed, the owner pushes
the tag `v<version>` on that commit. The release workflow packages it and publishes the GitHub
release with the notes and the checksums of the packages.
