# HouseBench (#894)

Builds the house looks (`View/PiecesHouseLooks.cs`) outside Unity: triangles and bounds per house, and PLY files to render.

    cd Tools/HouseBench && dotnet build -nologo -v q
    dotnet bin/Debug/net8.0/HouseBench.dll <outDir> <homeW> <homeD> <tavernW> <tavernD>     # e.g. . 0.41 0.46 0.5 0.42
    "/c/Program Files/Blender Foundation/Blender 4.5/blender.exe" --background --factory-startup --python render.py -- <outDir>/seta.ply out.png lineup   # or back, or 0..5

    dotnet bin/Debug/net8.0/HouseBench.dll fit        # #919: every look of both sets on every home and tavern lot size: how far it reaches past the lot
    FIT_WHO=1 dotnet bin/Debug/net8.0/HouseBench.dll fit   # ... and which parts (by colour and height)
    dotnet bin/Debug/net8.0/HouseBench.dll windows    # owner 2026-12-06: a back window on every look, set C's gable glints, windows dark by day
    HB_SET=C dotnet bin/Debug/net8.0/HouseBench.dll <outDir> ...                        # set C's PLYs (setc.ply, setc-night.ply)
    dotnet build -nologo -v q -p:ViewSrc=<dir> -o <binDir>                               # a "before" bench from `git show <commit>:<file>` copies of the three View files
    render.py views: lineup, back, <i> (one house, front), b<i> (from behind), g<i> (its right gable)

The bench compiles both sets (`PiecesHouseLooks.cs`, `PiecesHouseSetC.cs`); the lineup renders set A. `fit` is the offline twin of
`View/Tests/HouseLookFitTests` (EditMode).
`seta-night.ply` approximates the night (lamp faces warm, the rest dark). Workbench renders with backface culling: an inward face
shows as a hole. `PaletteShim.cs` copies `View/Palette.cs` without the engine's colour parser and `RoleAccent`: keep the two in step (a build error
naming a missing `Palette` colour means the shim is stale: regenerate it from `Palette.cs`).
Tooling note: docs/tooling.md 2026-12-04 "Porting houses.py builders to Pieces".

## `mills` (#924)
`dotnet run --project Tools/HouseBench -- mills [outDir]`: the post mill, smock mill and watermill looks (`View/PiecesMills.cs`) in sets
A and C: triangles, lot fit, windows dark by day, the sails' hub against WindView, the stage under the sails' tips. Prints "all good" or
the problems (exit 1). With an outDir, PLYs for `render-mills.py` (Blender 4.5; add `cycles` for the approved renders' lighting).

## `smoketan` (#878)
`dotnet run --project Tools/HouseBench -- smoketan [outDir]`: the town's smokehouse B and tannery B (`View/PiecesSmokeTan.cs`) in sets A and
C: triangles, vertices against the town trade budget, the fit on every encyclopedia lot corner, windows dark by day and lit at night, the
B91.11 spots (`Life/SmokeTanSpots.cs`) on the lot. Prints "all good" or the problems (exit 1). With an outDir, `smoke.ply` / `tan.ply`
(+ `-night`) with set A left and set C right, for `render-smoketan.py` (smoketan.py's front camera; `cycles` for the approved renders'
light): `blender --background --factory-startup --python render-smoketan.py -- <ply> <png> smoke|tan [cycles]`.
