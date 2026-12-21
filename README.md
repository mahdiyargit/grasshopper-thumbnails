# Grasshopper Thumbnails

See saved Grasshopper 1 and 2 thumbnails and previews in Windows File Explorer. The extension reads the files directly, without running the definition or requiring Rhino.

## Install

1. [Download the Windows installer](https://github.com/mahdiyargit/grasshopper-thumbnails/releases/latest/download/GrasshopperThumbnails-Setup.exe).
2. Choose **Only for me** or **All users**. All users requires administrator rights.
3. Reopen your folder. Select **Large icons** for thumbnails or press **Alt+P** for the Preview pane.

Requires Windows x64 and .NET Framework 4.8 or newer. Tested on Windows 11. The installer is unsigned. Each [release](https://github.com/mahdiyargit/grasshopper-thumbnails/releases/latest) includes a SHA-256 checksum.

## Supported files

| Format | What Explorer shows | Availability |
| --- | --- | --- |
| Grasshopper 1 (`.gh`, `.ghx`) | Saved bitmap | v1.0 and later |
| Grasshopper 2 (`.ghz`) | Rhino viewport above the canvas, or whichever image is available | v1.1 and later |

The preview follows the Windows app theme. Files without a saved image keep their icon. For GHZ files the installer supplies a Grasshopper 2 icon when none is registered.

## Troubleshooting

- **Missing thumbnails** — Refresh the folder or run **Install / update** again to reset the thumbnail cache.
- **Downloaded files** — Windows may require you to select **Preview anyway**.
- **Update or remove** — Rerun the installer or uninstall from Windows Installed apps. Uninstall before changing the account scope.

## Build from source

Run these commands from the repository root in Windows PowerShell. Packaging requires Inno Setup 6.7 or newer.

```powershell
.\scripts\Build.ps1
.\scripts\Test.ps1
.\scripts\Package.ps1
```

Find the installer and checksum in `artifacts/packages`. See [testing and diagnostics](tests/README.md) for build options, integration checks and file limits.

## License

Original code and test data use the [MIT license](LICENSE). Bundled McNeel icons are covered separately in [third-party notices](THIRD_PARTY_NOTICES.md); redistribution permission has not been verified. This project is independent of McNeel.
