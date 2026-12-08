---
name: update-dependencies
description: Update this repository's .NET SDK, .NET runtimes, and centrally managed NuGet package versions to the latest stable releases compatible with the repository's target framework. Use when asked to update, refresh, upgrade, or check dependencies.
---

# Update dependencies

Update dependency pins without changing the repository's target framework or accepting prerelease versions.

## 1. Create a topic branch from the latest main branch

Do not update dependencies directly on `main`.

1. Check `git status --short`. If the worktree contains changes that would be overwritten or mixed into the dependency update, stop and ask the user how to proceed. Do not stash or discard changes without permission.
2. Fetch the latest main branch:

   ```powershell
   git fetch origin main
   ```

3. Create and switch to a new topic branch based directly on `origin/main`. Use a concise name such as `dependency-updates/YYYY-MM-DD`; add a short numeric suffix if that branch already exists.

   ```powershell
   git switch --create dependency-updates/YYYY-MM-DD origin/main
   ```

4. Confirm that the branch's starting commit is the current `origin/main` commit before editing files.

## Repository constraints

- Read `Directory.Build.props` first and treat its `TargetFramework`, currently `net10.0`, as the compatibility boundary.
- Preserve the existing runtime identifiers and package source configuration.
- Never select a version containing a SemVer prerelease suffix such as `-preview`, `-rc`, `-beta`, or any other text after `-`.
- Keep `Microsoft.Build.Tasks.Core` and its adjacent comment unchanged unless the checks in section 3 establish that a newer compatible package contains the fix for [dotnet/msbuild#14881](https://github.com/dotnet/msbuild/issues/14881).
- Do not update `global.json` entries other than:
  - `tools.dotnet`
  - `tools.runtimes.dotnet/x64`
  - `tools.runtimes.windowsdesktop/x64`
  - `sdk.version`
- Keep `tools.dotnet` and `sdk.version` identical.
- Keep the two .NET 10 runtime pins identical unless official release metadata proves that their latest stable releases differ.
- Make only dependency-related edits, including the conditional skill update described below. Preserve XML/JSON layout and unrelated comments and settings.

## 2. Determine stable SDK and runtime releases

Use the official .NET release metadata, not search-result snippets or prerelease feeds:

- .NET 10: `https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/10.0/releases.json`

From the .NET 10 metadata, select the newest stable `10.0.xxx` SDK release and assign it to both `tools.dotnet` and `sdk.version`.

From the .NET 10 metadata, select the newest stable `10.0.xx` runtime release. Confirm that the release contains both x64 .NET Runtime and Windows Desktop Runtime artifacts, then assign the release version as the sole entry in each array:

- `tools.runtimes.dotnet/x64`
- `tools.runtimes.windowsdesktop/x64`

Reject any value that is not a numeric three-part release version.

## 3. Update central package versions

Process every `PackageVersion` in `Directory.Packages.props` except `Microsoft.Build.Tasks.Core`, which is evaluated separately below.

For each package:

1. Query authoritative NuGet V3 metadata for all available versions. Respect `NuGet.Config` and use NuGet.org metadata only for packages mirrored by the configured feeds.
2. Exclude unlisted and prerelease versions.
3. A package ships with .NET when its nuspec repository URL is `https://github.com/dotnet/dotnet` or `https://github.com/dotnet/runtime` and it has stable three-part versions in the target framework's `<major>.0.<patch>` line (`10.0.*` for `net10.0`). For such packages, consider only versions in that line, even when a newer major release such as `11.0.*` exists. Newer majors bypass .NET 10 runtime servicing and can conflict with framework references such as Windows Desktop. Packages from other repositories that coincidentally use a matching version line, such as `coverlet.collector`, follow the normal rules.
4. Consider versions from newest to oldest using NuGet version ordering.
5. Select the first version whose package assets and dependency groups are compatible with every target framework and runtime that consumes it, especially `net10.0` and Windows x64 and ARM64.
6. Pin the exact version in `Directory.Packages.props`; do not use ranges or floating versions.

Do not assume that the numerically newest stable package supports `net10.0`. NuGet restore is the authoritative compatibility check. If a candidate causes `NU1202`, `NU1603`, `NU1605`, `NU1701`, an unavailable-package error, or an incompatible transitive graph, choose the next newest stable compatible version instead of suppressing the diagnostic.

Keep related package families on a mutually compatible stable release set when their dependency constraints require it. In particular, evaluate the resolved graph rather than updating each direct pin in isolation.

### Evaluate the `Microsoft.Build.Tasks.Core` exception

Search the configured feeds for listed, stable versions newer than the existing pin, considering candidates from newest to oldest. Evaluate each candidate in a temporary copy of `Directory.Packages.props` with a fresh, isolated `ArtifactsDir`; do not change the working-tree pin or reuse normal build outputs during candidate evaluation. For each candidate:

1. Verify that NuGet selects a usable runtime assembly for `net10.0` and that the dependency graph supports Windows x64 and ARM64. Inspect the package and resolved runtime assets; a `netstandard2.0` reference assembly alone does not establish runtime compatibility.
2. Verify that the published package includes the fix for [dotnet/msbuild#14881](https://github.com/dotnet/msbuild/issues/14881), using its source revision or documented equivalent backport. Do not infer this from version numbers or publication dates.
3. Use a candidate props file with only `Microsoft.Build.Tasks.Core` changed to the candidate version. Pass both candidate properties to every build/test command; `eng\common\build.cmd` forwards these MSBuild properties:

   ```powershell
   $candidateProps = (Resolve-Path .\path\to\candidate.Directory.Packages.props).Path
   $candidateArtifacts = [System.IO.Path]::GetFullPath('.\artifacts\candidate-build\')
   $candidateProperties = @(
       "/p:DirectoryPackagesPropsPath=$candidateProps",
       "/p:ArtifactsDir=$candidateArtifacts"
   )

   .\eng\common\build.cmd -configuration Release -restore @candidateProperties
   .\eng\common\build.cmd -configuration Release -restore -rebuild -test @candidateProperties
   .\.dotnet\dotnet.exe pack .\src\Sign.Cli\Sign.Cli.csproj --configuration Release --no-restore `
       "/p:DirectoryPackagesPropsPath=$candidateProps" "/p:ArtifactsDir=$candidateArtifacts"
   ```

   Inspect every consuming project's `project.assets.json` under `$candidateArtifacts` to confirm that its `net10.0` target resolves the exact candidate version and selects a runtime assembly. Compare the packaged `Microsoft.Build.Tasks.Core.dll` with the selected NuGet runtime asset by hash, and confirm the CLI package contains only the expected `net10.0` tool payload. The `dotnet package list` command in section 4 does not accept MSBuild property overrides; do not use it as candidate evidence or let it read the normal assets.
4. Run `ClickOnceManifestReaderTests.WriteManifest_WhenInputStreamIsPreserved_LeavesStreamOpenAcrossWrites` and `ClickOnceManifestReaderTests.ApplicationManifestAdapter_WhenWrittenTwice_PreservesVstoXml` against the candidate's actual runtime assembly. Confirm the full candidate test run above includes the permanent regression test.

If a candidate passes these checks, apply the version update to `Directory.Packages.props` without prompting. Remove the obsolete comment and update this skill to remove the exception, so future runs process the package normally. Then run all final validation commands in section 4 against the updated working-tree pin. Retain the permanent regression test and its validation requirement below. Report the update and its supporting evidence.

If no candidate qualifies, retain the existing pin, comment, and skill exception and continue the other updates without prompting. Report why the package remains pinned. If the checks cannot be completed, retain the pin and report the failure explicitly rather than claiming no compatible fixed package exists.

## 4. Rebuild and run all tests

After editing, run from the repository root:

```powershell
.\eng\common\build.cmd -configuration Release -restore
.\.dotnet\dotnet.exe package list --project .\sign.sln --include-transitive --no-restore
.\eng\common\build.cmd -configuration Release -restore -rebuild -test
```

The first command bootstraps the exact SDK and runtimes pinned in `global.json` before restoring. Use that repository-local SDK for dependency graph inspection instead of assuming the newly selected SDK is already installed globally.

The full suite must include `ClickOnceManifestReaderTests.WriteManifest_WhenInputStreamIsPreserved_LeavesStreamOpenAcrossWrites`. Retain this regression test and validation requirement even after removing the package exception.

If the repository-local SDK does not support the noun-first package command, use this equivalent:

```powershell
.\.dotnet\dotnet.exe list .\sign.sln package --include-transitive --no-restore
```

Review restore and build output for compatibility, downgrade, fallback, or unresolved dependency warnings. Do not suppress such warnings. For a failure introduced by an updated package, move only that package or tightly coupled package family to the next newest stable compatible version and rerun all validation commands.

Also confirm before finishing that:

- `tools.dotnet` equals `sdk.version`.
- Both runtime pins are the latest stable .NET 10 runtime release.
- Every changed package version is stable.
- The `Microsoft.Build.Tasks.Core` pin, comment, and skill exception remain unchanged if no candidate qualified; otherwise the verified upgrade, comment removal, and skill update are present together.
- The dependency and conditional skill diffs contain no unrelated edits.

Do not offer to create an issue or pull request unless the restore, complete Release rebuild, and all tests succeed.

## 5. Offer to create an issue and pull request

After all validation succeeds, report the selected SDK, runtime, and package versions, and identify any package that could not use its absolute latest stable release because of `net10.0` compatibility or the .NET release-line rule. Report the `Microsoft.Build.Tasks.Core` decision and its supporting evidence. Then ask whether the user wants you to create both a GitHub issue and pull request.

Do not create either item without confirmation. If confirmed:

1. Create a concise issue that explains:
   - The dependency update scope.
   - The stable SDK and runtime versions selected.
   - That central packages will use the latest stable `net10.0`-compatible releases, with packages that ship with .NET on the latest .NET 10 patch.
   - Whether `Microsoft.Build.Tasks.Core` remains pinned or is being upgraded with the verified fix.
   - Acceptance criteria limited to successful restore, Release rebuild, and all tests.
2. Commit only the intended dependency files and, if the exception is removed, the updated skill, with a short imperative commit subject.
3. Push the topic branch.
4. Create a pull request targeting `main` that links and closes the issue.

Keep the issue and pull request concise and review-friendly:

- Use a specific title such as `Update .NET SDK, runtimes, and dependencies`.
- Summarize the SDK, runtime, and package changes without narrating the update process.
- Call out compatibility-driven exceptions and the `Microsoft.Build.Tasks.Core` decision.
- Include a short validation section listing the successful restore, Release rebuild, and complete test run.
- Avoid boilerplate, generated dependency changelogs, raw command output, and exhaustive transitive-package lists.
- Use `Fixes #<issue-number>` in the pull request body.
