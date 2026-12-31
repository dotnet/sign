# Do not sign ASP.NET Core static web assets in NuGet packages

- Date: 2026-12-30
- Related: [#1045](https://github.com/dotnet/sign/issues/1045), [#1055](https://github.com/dotnet/sign/pull/1055), [IgniteUI/igniteui-blazor#267](https://github.com/IgniteUI/igniteui-blazor/issues/267)

## Problem

Razor class libraries (reusable ASP.NET Core UI libraries) can include [static web assets](https://learn.microsoft.com/aspnet/core/razor-pages/ui-class#create-an-rcl-with-static-assets): files such as JavaScript and CSS that consuming apps serve to browsers. Their NuGet packages store these files under `staticwebassets/`. Since the .NET 9 SDK, packing for .NET 6 or later records each asset's length and SHA-256 integrity hash in package metadata:

- .NET 6 through .NET 10: `build/Microsoft.AspNetCore.StaticWebAssets.props` and `build/Microsoft.AspNetCore.StaticWebAssetEndpoints.props`.
- .NET 11 or later (by default): `build/Microsoft.AspNetCore.StaticWebAssets.targets` and `build/<PackageId>.PackageAssets.json`.

A package for multiple target frameworks contains only one of these formats. Which one can depend on the order of the target frameworks.

Without an exclusion, signing one of these packages also signs, by default, signable files under `staticwebassets/`, such as JavaScript files (which Windows Script Host can run) and portable executable (PE) files (for example, `.dll` files), so the recorded lengths and hashes no longer match. Tests with minimal test packages, signed by Sign CLI with a test certificate and consumed by apps over HTTP and in Microsoft Edge, showed:

- Standalone Blazor WebAssembly apps that load a signed [JavaScript initializer](https://learn.microsoft.com/aspnet/core/blazor/fundamentals/startup#javascript-initializers) failed to start in development. When published to a static host, the .NET 11 app also failed, but the .NET 10 app worked.
- Published apps that serve assets with [`MapStaticAssets`](https://learn.microsoft.com/aspnet/core/fundamentals/static-files) truncated uncompressed responses to the recorded length, which cut the signatures off JavaScript and PE files, so apps can appear to work while serving unsigned files.
- Compressed responses contained the full signed files, which did not match the [original hashes that the app gave the browser](https://developer.mozilla.org/docs/Web/Security/Subresource_Integrity), so Microsoft Edge blocked a JavaScript module in a published .NET 11 Blazor Web App.

Signing assets before packing produces correct metadata, but signing the package's contents afterward signs those assets again and invalidates their hashes.

## Decision

A marker file is `build/Microsoft.AspNetCore.StaticWebAssets.props` or `build/Microsoft.AspNetCore.StaticWebAssets.targets` at the root of a NuGet package (a `.nupkg` file). Sign CLI checks only NuGet packages, not ZIP files or other containers, even if their layout matches. Path matching is case-insensitive. When a package has a marker file, Sign CLI does not sign any file under the package's root `staticwebassets/` folder, or any file inside a container there, even if [`--file-list`](../file-globbing.md#packages-and-zip-files) matches it, and logs a warning, naming the package and the file's path inside it, for each file it would otherwise have signed. No option overrides this exclusion: signing a file after packing changes it, so its recorded hash no longer matches.

This applies wherever Sign CLI signs a package's contents, including packages nested in other containers. Other files and the package itself follow the usual signing rules. When the package is signed, its NuGet package signature still covers the skipped files.

Why:

- When a package records hashes, signing an asset inside it, whatever its file type, makes the metadata wrong and can break consuming apps. This is true even if the asset was signed before packing, because Sign CLI signs it again.
- Marker files have fixed package paths and identify both metadata formats, so Sign CLI does not need to parse metadata whose format varies by SDK version. The SDK writes them only to `build/`; its `buildTransitive/` and `buildMultiTargeting/` files import from `build/`.
- There is no opt-out. Assets that need signatures can be signed before packing. Signing inside the package is safe only for files without recorded hashes, such as unlisted files or assets in packages built with the .NET 8 SDK or only for .NET 5 (both [out of support](https://dotnet.microsoft.com/platform/support/policy/dotnet-core)). An opt-out can be added if a real need arises.

## Consequences

- Sign CLI no longer signs static web assets inside these packages. To ship signed assets, sign each one after it is produced and [before its project computes static web asset hashes](https://learn.microsoft.com/aspnet/core/fundamentals/static-files#integrate-build-generated-files-into-static-web-assets). Sign CLI then leaves them unchanged. If an MSBuild target does the signing, make it incremental so that it signs only when its input changes: `dotnet pack` can run build targets more than once, and each signing produces different bytes.
- Files under `staticwebassets/` that the package metadata does not list are also skipped. By default, consuming apps do not serve them.
- Assets in packages that record no hashes, such as those built with the .NET 8 SDK or only for .NET 5, are also skipped, even though signing them would be safe.
- Packages built with `DisableStaticWebAssetsBuildPropsFileGeneration` have no marker files unless the package author supplies them. Without marker files, their assets are still signed, but consuming apps fail to build.
- Sign CLI depends on [the SDK's package layout](https://github.com/dotnet/sdk/tree/main/src/StaticWebAssetsSdk). If the marker file names or `staticwebassets/` folder change, Sign CLI must be updated. The ASP.NET Core SDK team suggested documenting this signing exception in dotnet/sdk, which would make the layout a documented contract.

## Alternatives considered

- **Skip only JavaScript files.** PE files and other signable assets break the same way.
- **Detect only `Microsoft.AspNetCore.StaticWebAssets.props`.** This misses packages that use the default .NET 11 format.
- **Skip only assets with recorded hashes.** This requires parsing SDK metadata whose format varies by SDK version.
- **Skip only assets that are already signed.** Unsigned assets would still be signed and break.
- **Update asset metadata after signing.** This requires rewriting SDK-owned hashes and lengths in multiple formats.
- **Sign assets with detached signatures or a catalog.** This leaves asset bytes unchanged, but browsers and ASP.NET Core do not verify such signatures. The NuGet package signature already covers the assets without changing them.
- **Let `--file-list` override the exclusion.** A broad pattern such as `**/*` would still break packages.
- **Document workarounds** (`--file-list` exclusions or `--recurse-containers false`). Users would still break packages by default, and disabling recursion leaves other package contents unsigned.