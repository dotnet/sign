# Sign CLI

[<img align="right" src="https://xunit.net/images/dotnet-fdn-logo.png" width="100" />](https://www.dotnetfoundation.org/)

This project aims to make it easier to integrate secure code signing into a CI pipeline by using cloud-based hardware security module(HSM)-protected keys. This project is part of the [.NET Foundation](https://www.dotnetfoundation.org/) and operates under their [code of conduct](https://www.dotnetfoundation.org/code-of-conduct). It is licensed under [MIT](https://opensource.org/licenses/MIT) (an OSI approved license).

You can find the latest version of Sign CLI on [NuGet.org](https://www.nuget.org/packages/sign).

## Security assumptions

Sign CLI assumes that all inputs and outputs, including files within containers, are trusted and under your control. The CLI, its inputs and outputs, and their directories must not be modifiable by untrusted parties.

Sign CLI is not designed to process untrusted inputs.

See [Security assumptions](docs/security-assumptions.md) for user responsibilities and platform and service dependencies.

## Prerequisites

- An up-to-date x64 or ARM64 version of Windows currently in [mainstream support](https://learn.microsoft.com/lifecycle/products/)
- A supported, patched [.NET SDK](https://dotnet.microsoft.com/download) (.NET 10 or later)
- On x64: [Microsoft Visual C++ 14 runtime](https://aka.ms/vs/17/release/vc_redist.x64.exe)
- For ClickOnce and VSTO signing: a recent [.NET Framework](https://dotnet.microsoft.com/download/dotnet-framework), with version 4.8.1 or later required on ARM64

Dynamics Business Central `.app` signing requires Windows x64. Its native signing plugin, `NavSip.dll`, is not available for ARM64. The same Sign CLI package supports both architectures for other file types.

Sign CLI targets .NET 10 and can roll forward to a newer runtime. .NET 8 and .NET 9 are no longer supported.

## Certificate file compatibility

For `certificate-store --certificate-file`, Sign CLI supports X.509 certificates, PKCS#12 (PFX), and PKCS#7 files.
Windows serialized certificates/stores and Authenticode files are no longer supported as certificate-file inputs; re-export their certificates in one of the supported formats.

Sign CLI does not support RC4-encrypted PFX files supplied through `certificate-store --certificate-file`.
Re-export the existing certificate and private key to an AES-encrypted PFX; no new certificate or signing key is required.

Sign CLI also rejects raw base64-encoded PKCS#7 files with trailing NUL (`\0`) characters, which earlier .NET 8 builds accepted.
Remove the trailing NUL from existing files. Exporters using [`CryptBinaryToString`](https://learn.microsoft.com/windows/win32/api/wincrypt/nf-wincrypt-cryptbinarytostringw) should write only the returned character count, which excludes the terminator, rather than the entire allocated buffer.

## Install

To install Sign CLI in the current directory, open a command prompt and execute:

```
dotnet tool install --tool-path . --prerelease sign
```

To run Sign CLI, execute `sign` from the same directory.

## Signing examples

The following PowerShell examples use Sign CLI `0.9.1-beta.26475.3` on Windows, installed in the current directory as described above. Replace the placeholder values with your own configuration and sign in with Azure CLI (`az login`) using an identity that has access to your signing service.

### Sign an MSIX bundle with Azure Key Vault

Use an existing code signing certificate in Azure Key Vault. Configure the signing identity's permissions as described in [Best Practices](#best-practices).

```powershell
.\sign.exe code azure-key-vault `
  "MyApp.msixbundle" `
  --base-directory "C:\build\out" `
  --azure-key-vault-url "https://<vault-name>.vault.azure.net/" `
  --azure-key-vault-certificate "<certificate-name>" `
  --azure-credential-type azure-cli
```

`--azure-key-vault-certificate` is the certificate name in the vault, not a local certificate file.

### Sign an MSIX bundle with Artifact Signing

Use an existing Artifact Signing account and certificate profile. The signing identity needs the certificate profile signer role; see [Artifact Signing integration](docs/artifact-signing-integration.md) for setup and authentication details.

```powershell
.\sign.exe code artifact-signing `
  "MyApp.msixbundle" `
  --base-directory "C:\build\out" `
  --artifact-signing-endpoint "https://<region>.codesigning.azure.net/" `
  --artifact-signing-account "<account-name>" `
  --artifact-signing-certificate-profile "<profile-name>" `
  --azure-credential-type azure-cli
```

Use the endpoint for the region containing your Artifact Signing account and profile.

### Select files and discover options

Both commands select `C:\build\out\MyApp.msixbundle`. To select all MSIX bundles below that directory, replace `"MyApp.msixbundle"` with the quoted relative glob `"**/*.msixbundle"`. See [File List Filtering and Globbing](docs/file-globbing.md) for more selection options.

Signing updates the selected files in place unless `--output` is specified. Containers are processed from the inside out: their signable contents are signed before the enclosing container. MSIX and other Authenticode signing require Windows.

These examples explicitly use your Azure CLI login. If you omit `--azure-credential-type`, Sign CLI uses `DefaultAzureCredential`. For CI, prefer workload identity or managed identity; see [Best Practices](#best-practices) and [Sample Workflows](#sample-workflows).

To view the options supported by your installed version:

```powershell
.\sign.exe code azure-key-vault --help
.\sign.exe code artifact-signing --help
```

## Design

Given an initial file path or glob pattern, this tool recursively searches directories and containers to find signable files and containers.  For each signable artifact, the tool uses an implementation of [`System.Security.Cryptography.RSA`](https://learn.microsoft.com/dotnet/api/system.security.cryptography.rsa?view=net-10.0) that delegates the signing operation to Azure Key Vault.  The tool computes a digest (or hash) of the to-be-signed content and submits the digest --- not the original content --- to Azure Key Vault for digest signing.  The returned raw signature value is then incorporated in whatever signature format is appropriate for the file type.  Signable content is not sent to Azure Key Vault.

While the current version is limited to RSA and Azure Key Vault, it is desirable to support ECDSA and other cloud providers in the future.

## Supported File Types

- `.msi`, `.msp`, `.msm`, `.cab`, `.dll`, `.exe`, `.appx`, `.appxbundle`, `.msix`, `.msixbundle`, `.sys`, `.vxd`, `.ps1`, `.psm1`, and any portable executable (PE) file (via [AzureSignTool](https://github.com/vcsjones/AzureSignTool))
- `.vsix`
- ClickOnce `.application` and `.vsto` (via `Mage`). Notes below.
- `.nupkg`

## ClickOnce
There are a couple of possibilities for signing ClickOnce packages.

Generally you will want to sign an entire package and all its contents i.e. the deployment manifest (`.application` or `.vsto`),
application manifest (`.exe.manifest` or `.dll.manifest`) and the underlying `.exe` and `.dll` files themselves.
To do this, ensure that the entire contents of the package are available (i.e. the whole `publish` folder from your build) and pass
the deployment manifest as the file to sign - the rest of the files will be detected and signed in the proper order automatically.

You can also re-sign just the deployment manifest in case you want to e.g. change the Deployment URL but leave the rest of the contents the
same. To do this, pass the deployment manifest as the file to sign as in the case above, but just don't have the rest of the files
present on-disk alongside it. This tool will detect that they're missing and just update the signature on the deployment manifest.
Note that this is strictly for re-signing an already-signed deployment manifest - you cannot have a signed deployment manifest that
points to an un-signed application manifest. You must also take care to sign all manifests with the same certificate otherwise the application
will not install.

You should also use the `filter` parameter with the file list to sign, something like this:
```
**/ProjectAddIn1.*
**/setup.exe
```

## Best Practices

* Create a [ServicePrincipal with minimum permissions](https://learn.microsoft.com/azure/active-directory/develop/howto-create-service-principal-portal). Note that you do not need to assign any subscription-level roles to this identity. Only access to Key Vault is required.
* Follow [Best practices for using Azure Key Vault](https://learn.microsoft.com/azure/key-vault/general/best-practices). The Premium SKU is required for code signing certificates to meet key storage requirements.
   * If using Azure role-based access control (RBAC), [configure your signing account to have these roles](https://learn.microsoft.com/azure/key-vault/general/rbac-guide?tabs=azure-portal):
     - Key Vault Reader
     - Key Vault Crypto User
   * If using Azure Key Vault access policies, [configure an access policy](https://learn.microsoft.com/azure/key-vault/general/assign-access-policy?tabs=azure-portal) for your signing account to have minimal permissions:
     - Key permissions
       - Cryptographic Operations
         - Sign
       - Key Management Operations
         - Get  _(Note:  this is only for the public key not the private key.)_
     - Certificate permissions
       - Certificate Management Operations
         - Get
* Isolate signing operations in a separate leg of your build pipeline.
* Ensure that this CLI and all input and output files are in a directory under your control.
* Execute this CLI as a standard user.  Elevation is not required.
* Use [OIDC authentication from your GitHub Action to Azure](https://learn.microsoft.com/azure/developer/github/connect-from-azure?tabs=azure-portal%2Cwindows#use-the-azure-login-action-with-openid-connect).

## Sample Workflows

* [Azure DevOps Pipelines](./docs/azdo-build-and-sign.yml)
* [GitHub Actions](./docs/gh-build-and-sign.yml)

Code signing is a complex process that may involve multiple signing formats and artifact types. Some artifacts are containers that contain other signable file types. For example, NuGet Packages (`.nupkg`) frequently contain `.dll` files. The signing tool will sign all files inside-out, starting with the most nested files and then the outer files, ensuring everything is signed in the correct order.

Signing `.exe`/`.dll` files, and other Authenticode file types is only possible on Windows at this time. The recommended solution is to build on one agent and sign on another using jobs or stages where the signing steps run on Windows. Running code signing on a separate stage to ensure secrets aren't exposed to the build stage.

### Build Variables

The following information is needed for the signing build:

* `Tenant Id` Azure AD tenant
* `Client Id` / `Application Id` ServicePrincipal identifier
* `Key Vault Url` Url to Key Vault. Must be a Premium Sku for EV code signing certificates and all certificates issued after June 2023
* `Certificate Id` Id of the certificate in Key Vault.
* `Client Secret` for Azure DevOps Pipelines
* `Subscription Id` for GitHub Actions

## Creating a code signing certificate in Azure Key Vault

Code signing certificates must use the `RSA-HSM` key type to ensure the private keys are stored in a FIPS 140-2 compliant manner. While you can import a certificate from a PFX file, if available, the most secure option is to create a new Certificate Signing Request to provide to your certificate authority, and then merge in the public certificate they issue. Detailed steps are available [here](https://learn.microsoft.com/answers/questions/732422/ev-code-signing-with-azure-keyvault-and-azure-pipe).

## Migrating from the legacy code signing service

If you've been using the legacy code signing service, using `SignClient.exe` to upload files for signing, you can use your existing certificate and Key Vault with this new tool. You will need to create a new ServicePrincipal and assign it permissions as described above.

## FAQ

### What signature algorithms are supported?

At this time, only RSA PKCS #1 v1.5 is supported.

ECDSA is not supported.  Not only do some signature providers not support ECDSA, [the Microsoft Trusted Root Program does not support ECDSA code signing.](https://learn.microsoft.com/security/trusted-root/program-requirements#b-signature-requirements)

> **Please Note**: Signatures using elliptical curve cryptography (ECC), such as ECDSA, aren't supported in Windows and newer Windows security features. Users utilizing these algorithms and certificates will face various errors and potential security risks. The Microsoft Trusted Root Program recommends that ECC/ECDSA certificates shouldn't be issued to subscribers due to this known incompatibility and risk.

## Useful Links

* [Sign CLI Primer](docs/primer.md) (for maintainers: cryptography vocabulary, signature-format details)
* [Issue Triage Policy](triage-policy.md)
