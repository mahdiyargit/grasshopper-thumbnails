# Grasshopper Thumbnails

See saved Grasshopper images in File Explorer thumbnails and the Preview pane. The app reads files directly, so you can use it without installing Rhino.

The **v1.0 installer** supports Grasshopper 1 (`.gh` and `.ghx`). The current source also supports Grasshopper 2 (`.ghz`). To try GHZ before the next release, follow the build instructions below.

## Install

1. [Download the installer](https://github.com/mahdiyargit/grasshopper-thumbnails/releases/latest/download/GrasshopperThumbnails-Setup.exe).
2. Choose **Only for me** or **All users**. All users requires administrator rights.
3. Reopen your Explorer folders. Use **Large icons** for thumbnails and **Alt+P** for the preview pane.

Requires **Windows x64 and .NET Framework 4.8 or newer**. Tested on Windows 11.

Run the installer again to update or uninstall. You can also remove **Grasshopper Thumbnails & Preview** from Windows Installed apps. Uninstall first if you want to change the account scope.

## Notes

- GHZ thumbnails stack the saved Rhino viewport above the Grasshopper canvas. The preview pane joins both images without a gap and follows Windows' light or dark app theme. If only one is available, it fills the thumbnail.
- GHZ files use the original Grasshopper 2 icon in Small icons and Details views when no file icon is already registered.
- Files need a saved bitmap. Files without one keep their normal icon.
- The app reads the image without running the definition or changing your files.
- Setup refreshes your thumbnail cache. If a thumbnail is missing, refresh or reopen the folder. You can run **Install / update** to clear old cached failures.
- Downloaded files are supported on tested Windows 11 builds. Some Windows settings may still require **Preview anyway**.

The installer is unsigned. A SHA-256 checksum is included with the [release](https://github.com/mahdiyargit/grasshopper-thumbnails/releases/latest).

<details>
<summary>Build and test</summary>

Run in PowerShell on Windows x64. Packaging requires [Inno Setup 6.7 or newer](https://jrsoftware.org/isdl.php). No Rhino SDK or NuGet packages are needed.

```powershell
.\Build.ps1
.\Test.ps1
.\Package.ps1
```

Build output goes to `artifacts/bin`. Run `artifacts/packages/GrasshopperThumbnails-Setup.exe` to install your build. The checksum is in the same folder. For a portable compiler, use `Package.ps1 -InstallerCompiler 'C:\path\to\ISCC.exe'`.

See [tests/README.md](tests/README.md) for integration checks and diagnostics.

The reader supports saved PNG canvas and JPEG viewport images up to 16 MiB each, 8192 pixels per dimension, and 16 million pixels per image. Archive reads are limited to 256 MiB and have a cooperative 15-second deadline. Blocking system calls may take longer. XML disables DTDs and external resolution. GH2 reads only the root `canvas.png` and `viewport.jpg` ZIP entries; it does not render the definition. A missing or damaged image falls back to the other saved image. ZIP metadata reads are limited to 4 MiB and 4096 entries. Nonstandard archive layouts may not work.

</details>

## License

Original code and test data use the [MIT license](LICENSE). Bundled McNeel icons are covered separately in [third-party notices](THIRD_PARTY_NOTICES.md); redistribution permission has not been verified. This project is independent of McNeel.
