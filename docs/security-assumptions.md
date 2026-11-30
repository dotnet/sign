# Security assumptions

Sign CLI assumes that all inputs and outputs, including files within containers, are trusted and under the user's control. The CLI, its inputs and outputs, and their directories must not be modifiable by untrusted parties. Sign CLI is not designed to process untrusted inputs.

## User responsibilities

The user is responsible for:

- Securing Sign CLI, its configuration, input files, output files and directories, and PFX files with appropriate operating system permissions.
- Securing the execution environment, including the process, all environment variables provided to Sign CLI, and the temporary directory used for signing.
- Securing Azure subscriptions and credentials, including managed identities, service principals, and workload identities. Avoid passing client secrets as CLI arguments.
- Protecting PFX files with strong passwords and file permissions, and protecting those passwords from disclosure. When using `certificate-store --password`, protect access to process arguments and logs.
- Running supported versions of Windows and .NET 10 or later with the latest updates, including .NET Framework when required.
- When using Azure Key Vault or Artifact Signing, enabling diagnostic logging and configuring appropriate log retention.
- Capturing and retaining Sign CLI's standard output and standard error, as build systems typically do, and securing the retained logs.
- Obtaining Sign CLI and its dependencies from trusted sources, such as [NuGet.org](https://www.nuget.org/packages/sign), and verifying package signatures.

## Platform and service dependencies

Sign CLI depends on the security properties of the platforms, libraries, and services it uses:

- **Windows:** File system permissions and process isolation are enforced, including for the configured temporary directory. Certificate store and cryptographic APIs operate correctly and are protected from unauthorized interference.
- **.NET and libraries:** Managed code has the runtime's documented memory and type safety. Runtime APIs correctly handle cryptographic operations, PFX loading, path normalization, and random temporary file names. System.CommandLine correctly parses command-line arguments.
- **Azure SDK:** Authentication and HTTPS communication, including TLS certificate validation, work as intended. The configured retry policy applies exponential backoff to retryable failures.
- **Azure services:** Azure Key Vault and Artifact Signing enforce access controls, protect signing keys, and provide diagnostic logs when configured by the user.
