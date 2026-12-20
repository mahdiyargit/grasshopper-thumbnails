param(
    [string]$Destination = (Join-Path $PSScriptRoot '..\artifacts\packages'),
    [string]$InstallerCompiler
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$null = New-Item -ItemType Directory -Path $Destination -Force
$Destination = [IO.Path]::GetFullPath($Destination)
if (-not $InstallerCompiler) {
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($command) { $InstallerCompiler = $command.Source }
    else {
        $InstallerCompiler = @(
            (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe'),
            (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 7\ISCC.exe'),
            (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe')
        ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    }
}
if (-not $InstallerCompiler -or -not (Test-Path -LiteralPath $InstallerCompiler)) {
    throw 'Inno Setup 6.7 or newer is required to package the installer. Supply -InstallerCompiler with the path to ISCC.exe.'
}
$root = Split-Path -Parent $PSScriptRoot
$buildDirectory = Join-Path $root 'artifacts\bin'
$version = [Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $buildDirectory 'GrasshopperFilePreview.dll')).ProductVersion
$payloadDirectory = & (Join-Path $buildDirectory 'GrasshopperFilePreview.Diagnostics.exe') --payload-directory
if ($LASTEXITCODE -ne 0 -or $payloadDirectory -notmatch ('^' + [regex]::Escape($version) + '-[0-9A-F]{16}$')) {
    throw 'Could not verify the build. Run scripts\Build.ps1 before packaging.'
}
& $InstallerCompiler /Qp "/DBuildDirectory=$buildDirectory" "/DOutputDirectory=$Destination" "/DAppVersion=$version" "/DPayloadDirectory=$payloadDirectory" (Join-Path $root 'installer\Bundle.iss')
if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
$installer = Join-Path $Destination 'GrasshopperThumbnails-Setup.exe'
$hash = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllLines((Join-Path $Destination 'SHA256SUMS.txt'), @("$hash  $([IO.Path]::GetFileName($installer))"), [Text.Encoding]::ASCII)
"Created Windows installer and checksum in $Destination"
