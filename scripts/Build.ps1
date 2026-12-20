param([string]$OutputDirectory = (Join-Path $PSScriptRoot '..\artifacts\bin'))
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework 4.x x64 compiler is required.' }
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$null = New-Item -ItemType Directory -Path $OutputDirectory -Force
$common = @('/nologo', '/platform:x64', '/optimize+', '/warn:4', '/warnaserror+', '/r:System.IO.Compression.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll')
Push-Location (Split-Path -Parent $PSScriptRoot)
try {
    $library = Join-Path $OutputDirectory 'GrasshopperFilePreview.dll'
    $preview = @(
        'src\ProductInfo.cs', 'src\BitmapReader.cs', 'src\PreviewImages.cs', 'src\ComInput.cs',
        'src\Handler.cs', 'src\ThumbnailHandler.cs', 'src\ShellInterfaces.cs',
        'src\PreviewSurface.cs', 'src\PreviewTheme.cs', 'src\PreviewSession.cs'
    )
    & $compiler @common /target:library "/out:$library" @preview
    if ($LASTEXITCODE -ne 0) { throw 'Preview DLL build failed.' }

    $registration = @('src\ProductInfo.cs', 'src\Registration.cs', 'src\RegistryJournal.cs', 'src\ThumbnailCache.cs')
    $common += @('/r:System.Runtime.Serialization.dll', "/r:$library")
    $setup = Join-Path $OutputDirectory 'GrasshopperFilePreview.Setup.exe'
    $diagnostics = Join-Path $OutputDirectory 'GrasshopperFilePreview.Diagnostics.exe'
    & $compiler @common /target:winexe "/out:$setup" src\App.cs @registration
    if ($LASTEXITCODE -ne 0) { throw 'Setup build failed.' }
    & $compiler @common /target:exe "/out:$diagnostics" src\Diagnostics.cs @registration
    if ($LASTEXITCODE -ne 0) { throw 'Diagnostics build failed.' }
    Copy-Item -LiteralPath 'src\App.config' -Destination "$setup.config" -Force
    Copy-Item -LiteralPath 'src\App.config' -Destination "$diagnostics.config" -Force
    Copy-Item -LiteralPath 'assets\Grasshopper.ico', 'assets\GrasshopperXml.ico', 'assets\Grasshopper2.ico', 'LICENSE', 'THIRD_PARTY_NOTICES.md', 'README.md' -Destination $OutputDirectory -Force
    "Built Windows x64 release in $OutputDirectory"
}
finally { Pop-Location }
