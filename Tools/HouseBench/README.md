# HouseBench (#894)

Builds the house looks (`View/PiecesHouseLooks.cs`) outside Unity: triangles and bounds per house, and PLY files to render.

    cd Tools/HouseBench && dotnet build -nologo -v q
    dotnet bin/Debug/net8.0/HouseBench.dll <outDir> <homeW> <homeD> <tavernW> <tavernD>     # e.g. . 0.41 0.46 0.5 0.42
    "/c/Program Files/Blender Foundation/Blender 4.5/blender.exe" --background --factory-startup --python render.py -- <outDir>/seta.ply out.png lineup   # or back, or 0..5

    dotnet bin/Debug/net8.0/HouseBench.dll fit        # #919: every look of both sets on every home and tavern lot size: how far it reaches past the lot
    FIT_WHO=1 dotnet bin/Debug/net8.0/HouseBench.dll fit   # ... and which parts (by colour and height)

The bench compiles both sets (`PiecesHouseLooks.cs`, `PiecesHouseSetC.cs`); the lineup renders set A. `fit` is the offline twin of
`View/Tests/HouseLookFitTests` (EditMode).
`seta-night.ply` approximates the night (lamp faces warm, the rest dark). Workbench renders with backface culling: an inward face
shows as a hole. `PaletteShim.cs` copies `View/Palette.cs` without the engine's colour parser and `RoleAccent`: keep the two in step (a build error
naming a missing `Palette` colour means the shim is stale: regenerate it from `Palette.cs`).
Tooling note: docs/tooling.md 2026-12-04 "Porting houses.py builders to Pieces".
