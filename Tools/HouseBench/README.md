# HouseBench (#894)

Builds the house looks (`View/PiecesHouseLooks.cs`) outside Unity: triangles and bounds per house, and PLY files to render.

    cd Tools/HouseBench && dotnet build -nologo -v q
    dotnet bin/Debug/net8.0/HouseBench.dll <outDir> <homeW> <homeD> <tavernW> <tavernD>     # e.g. . 0.41 0.46 0.5 0.42
    "/c/Program Files/Blender Foundation/Blender 4.5/blender.exe" --background --factory-startup --python render.py -- <outDir>/seta.ply out.png lineup   # or back, or 0..5

`seta-night.ply` approximates the night (lamp faces warm, the rest dark). Workbench renders with backface culling: an inward face
shows as a hole. `PaletteShim.cs` copies `View/Palette.cs` without the engine's colour parser: keep the two in step.
Tooling note: docs/tooling.md 2026-12-04 "Porting houses.py builders to Pieces".
