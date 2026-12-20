# Tests and diagnostics

Run `.\scripts\Build.ps1` and `.\scripts\Test.ps1` from the repository root on Windows x64 with .NET Framework 4.8. Build output goes to `artifacts/bin`. No Rhino SDK or NuGet packages are required.

Package with [Inno Setup 6.7 or newer](https://jrsoftware.org/isdl.php). For a portable compiler, run `.\scripts\Package.ps1 -InstallerCompiler 'C:\path\to\ISCC.exe'`.

## Coverage

The suite
covers image decoding, joined preview layouts, very thin images, light/dark and high-contrast colors, stacked GHZ thumbnails, malformed data, limits, cancellation, native thumbnails (including DPI-independent sizing),
COM streams, file staging, registry rollback, association preservation, paths,
GH/GHX/GHZ badge selection, and GHZ fallback icon ownership across installation scopes. Registry tests use isolated temporary keys.

## File limits

The reader accepts PNG canvases and JPEG viewports up to 16 MiB each, 8192 pixels per dimension and 16 million pixels per image. Archive reads have a 256 MiB limit and a cooperative 15-second timeout. Blocking system calls can take longer. XML processing disables DTDs and external resolution.

For GHZ files, the reader looks only for `canvas.png` and `viewport.jpg` at the archive root. A missing or damaged image falls back to the other saved image. ZIP metadata reads are limited to 4 MiB and 4096 entries.

## Integration checks

Run from the repository root after building and packaging:

```powershell
# Installs/reinstalls for the current account. Use a non-elevated desktop session.
.\tests\Test-Installer.ps1

# Requires installed handlers; tests all three formats with download zones 3 and 4.
.\tests\Test-BlockedFiles.ps1

# Elevated disposable account/CI only: tests Program Files installation and removal.
.\tests\Test-Installer.ps1 -AllUsers -RemoveAfter
```

These tests change handler registration and reset the current account's thumbnail
cache. They check payload hashes, installation rollback, failed removal, scope
conflicts, registered preview lifecycles, and thumbnail-cache recovery. Source
files, timestamps, and download markers must remain unchanged. Only use
`-RemoveAfter` when the installation should be removed after testing.

CI checks both account scopes. Its elevated runner uses `-SkipShellIntegration`
for current-user installation because elevated COM cannot load per-user classes;
all-users registration receives full Shell integration checks.

On some Windows builds, an immediate post-install thumbnail request can return
`0x8007138E`; a subsequent ordinary request succeeds. The regression test reports
this failure without retries. Also check the Explorer preview pane directly:
COM activation alone does not exercise Explorer's downloaded-file permission gate.

Before releasing, check the account selector, install/update, uninstall and its
cancellation, previews while resizing or switching files, all three badges, and files
without embedded images. Close the setup wizard before automated installer tests.

## Diagnostics

Run from `artifacts/bin` or an installed version directory:

```powershell
.\GrasshopperFilePreview.Diagnostics.exe --status
.\GrasshopperFilePreview.Diagnostics.exe --payload-directory
.\GrasshopperFilePreview.Diagnostics.exe --read "example.gh"
.\GrasshopperFilePreview.Diagnostics.exe --extract "example.ghx" "bitmap.png"
.\GrasshopperFilePreview.Diagnostics.exe --probe "example.gh"
.\GrasshopperFilePreview.Diagnostics.exe --thumbnail "example.ghx" "thumbnail.png"
```

`--probe` and `--thumbnail` need installed handlers. Reading and extraction do not.
Use non-confidential files when reporting issues.

## Fixtures

`fixtures/` contains synthetic GH1 archives written with GH_IO and GH2 ZIP
containers with root `canvas.png` and optional `viewport.jpg` entries.
`Two bitmaps.ghz` includes a generated progressive JPEG viewport. The original
300 x 200 generated bitmap is `Expected.png`. Archives include chunks before and
after `Thumbnail`; missing-image fixtures omit it. No tutorial definitions,
third-party geometry, Rhino libraries, or user files are included. Generated
output stays under ignored `artifacts/`.
