function Get-PreviewFixture([string]$Extension) {
    $name = if ($Extension -eq 'ghz') { 'Two bitmaps.ghz' } else { "Embedded bitmap.$Extension" }
    return Join-Path $PSScriptRoot "fixtures\$name"
}
