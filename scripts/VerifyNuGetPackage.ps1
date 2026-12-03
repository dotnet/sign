param
(
    [Parameter(Mandatory = $True)]
    [string] $PackageDirectoryPath,

    [Parameter(Mandatory = $True)]
    [string] $TargetFramework
)

Add-Type -AssemblyName 'System.IO.Compression'

[int] $ErrorExitCode = 1

Function VerifyPackage([System.IO.FileInfo] $packageFile, [string[]] $expectedEntryFullNames, [string] $expectedTargetFramework)
{
    [System.IO.FileStream] $stream = $packageFile.OpenRead()

    Try
    {
        $zipArchive = New-Object System.IO.Compression.ZipArchive -ArgumentList @($stream, [System.IO.Compression.ZipArchiveMode]::Read)

        Try
        {
            ForEach ($entry in $zipArchive.Entries)
            {
                If ($entry.FullName -match '^tools/([^/]+)/' -and $Matches[1] -ne $expectedTargetFramework)
                {
                    Throw "The NuGet package contains an unexpected target framework: $($Matches[1])"
                }
            }

            ForEach ($expectedEntryFullName in $expectedEntryFullNames)
            {
                [System.IO.Compression.ZipArchiveEntry] $actualEntry = $zipArchive.GetEntry($expectedEntryFullName)

                If ($actualEntry)
                {
                    Write-Host "The NuGet package contains $expectedEntryFullName"
                }
                Else
                {
                    Throw "The NuGet package does not contain $expectedEntryFullName"
                }
            }
        }
        Finally
        {
            $zipArchive.Dispose()
        }
    }
    Finally
    {
        $stream.Dispose()
    }
}

[string[]] $packageFilePaths = [System.IO.Directory]::GetFiles($PackageDirectoryPath, '*.nupkg')

If ($packageFilePaths.Count -ne 1)
{
    Write-Error "Exactly one package was expected (but not found) in $PackageDirectoryPath"

    Exit $ErrorExitCode
}

[string] $sourcePackageFilePath = $packageFilePaths[0]
[System.IO.FileInfo] $destinationFile = [System.IO.FileInfo]::new(
    [System.IO.Path]::Combine(
        [System.IO.Path]::GetTempPath(),
        "$([System.IO.Path]::GetRandomFileName()).zip"))
[bool] $overwrite = $True
[System.IO.File]::Copy($sourcePackageFilePath, $destinationFile.FullName, $overwrite)

[string[]] $expectedRelativePaths =
    'sign.dll',
    'sign.deps.json',
    'sign.runtimeconfig.json',
    'DotnetToolSettings.xml',
    'Microsoft.Build.Framework.dll',
    'Microsoft.Build.Tasks.Core.dll',
    'Microsoft.Build.Utilities.Core.dll',
    'Microsoft.NET.StringTools.dll',
    'tools/SDK/x64/appxpackaging.dll',
    'tools/SDK/x64/appxsip.dll',
    'tools/SDK/x64/makeappx.exe',
    'tools/SDK/x64/makepri.exe',
    'tools/SDK/x64/Microsoft.Windows.Build.Appx.AppxPackaging.dll.manifest',
    'tools/SDK/x64/Microsoft.Windows.Build.Appx.AppxSip.dll.manifest',
    'tools/SDK/x64/Microsoft.Windows.Build.Appx.OpcServices.dll.manifest',
    'tools/SDK/x64/Microsoft.Windows.Build.Signing.mssign32.dll.manifest',
    'tools/SDK/x64/Microsoft.Windows.Build.Signing.wintrust.dll.manifest',
    'tools/SDK/x64/mssign32.dll',
    'tools/SDK/x64/NavSip.dll',
    'tools/SDK/x64/opcservices.dll',
    'tools/SDK/x64/SignTool.exe.manifest',
    'tools/SDK/x64/wintrust.dll',
    'tools/SDK/x64/wintrust.dll.ini',
    'tools/SDK/x86/mage.exe',
    'tools/SDK/arm64/appxpackaging.dll',
    'tools/SDK/arm64/appxsip.dll',
    'tools/SDK/arm64/makeappx.exe',
    'tools/SDK/arm64/makepri.exe',
    'tools/SDK/arm64/Microsoft.Windows.Build.Appx.AppxPackaging.dll.manifest',
    'tools/SDK/arm64/Microsoft.Windows.Build.Appx.AppxSip.dll.manifest',
    'tools/SDK/arm64/Microsoft.Windows.Build.Appx.OpcServices.dll.manifest',
    'tools/SDK/arm64/Microsoft.Windows.Build.Signing.mssign32.dll.manifest',
    'tools/SDK/arm64/Microsoft.Windows.Build.Signing.wintrust.dll.manifest',
    'tools/SDK/arm64/mssign32.dll',
    'tools/SDK/arm64/opcservices.dll',
    'tools/SDK/arm64/SignTool.exe.manifest',
    'tools/SDK/arm64/wintrust.dll',
    'tools/SDK/arm64/wintrust.dll.ini'

[string[]] $expectedEntryFullNames = ForEach ($relativePath in $expectedRelativePaths)
{
    "tools/$TargetFramework/any/$relativePath"
}

Try
{
    VerifyPackage -packageFile $destinationFile -expectedEntryFullNames $expectedEntryFullNames -expectedTargetFramework $TargetFramework
}
Catch
{
    Write-Error $_.Exception.Message

    Exit $ErrorExitCode
}
Finally
{
    $destinationFile.Delete()
}
