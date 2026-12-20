# Third-party notices

## Installer

The self-extracting installer is built with [Inno Setup](https://jrsoftware.org/),
copyright Jordan Russell and Martijn Laan. Its compiler is a build tool and is
not included in the app's source or runtime files.

## McNeel Grasshopper icons

This distribution bundles three unmodified icons from the McNeel Grasshopper
distribution:

| Bundled asset | Original asset | Use |
| --- | --- | --- |
| `assets/Grasshopper.ico` | `GH_Binary.ico` | Blue `.gh` thumbnail corner badge |
| `assets/GrasshopperXml.ico` | `GH_Xml.ico` | Purple `.ghx` thumbnail corner badge |
| `assets/Grasshopper2.ico` | `Grasshopper.Resources.Icons.FileFormats.GHZ.ghz.ico` | Teal `.ghz` file icon and thumbnail corner badge |

The installer embeds these files and places them beside the installed handler DLL.
The GH1 icons were copied from the `Icons` directory in the installed Rhino 9
Grasshopper distribution. The GHZ icon was extracted unchanged from the embedded
resource listed above in `Grasshopper2/net48/Grasshopper2.dll`, also distributed
with Rhino 9. No McNeel DLL is bundled or required at runtime.

Grasshopper, Rhino, and these icon assets belong to Robert McNeel & Associates.
The project's MIT license applies to its original code, documentation, and
original test data; it does **not** relicense the McNeel icons or trademarks.
No separate icon redistribution permission has been verified for this project.
Attribution does not itself grant such permission.

This is an independent utility and is not affiliated with or endorsed by McNeel.
See [McNeel](https://www.mcneel.com/) and [Grasshopper](https://www.grasshopper3d.com/).

## Test fixtures

The fixtures contain original generated bitmap and archive data. No Rhino or
GH_IO libraries, tutorial definitions, or third-party geometry are distributed.
