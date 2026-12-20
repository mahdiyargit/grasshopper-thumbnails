param([string]$BuildDirectory = (Join-Path $PSScriptRoot '..\artifacts\bin'))
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$BuildDirectory = [IO.Path]::GetFullPath($BuildDirectory)
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$runner = Join-Path $BuildDirectory 'Tests.exe'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $references = @(
        '/r:System.IO.Compression.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
        '/r:System.Runtime.Serialization.dll', "/r:$BuildDirectory\GrasshopperFilePreview.dll"
    )
    $sources = @(
        'tests\*.cs', 'src\ComInput.cs', 'src\Registration.cs', 'src\RegistryJournal.cs',
        'src\ThumbnailCache.cs', 'src\ProductInfo.cs', 'src\PreviewTheme.cs'
    )
    & $compiler /nologo /platform:x64 /target:exe /warn:4 /warnaserror+ "/out:$runner" @references @sources
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
    & $runner (Join-Path $root 'tests\fixtures')
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}
finally { Pop-Location }
