# renders the harness PLY like houses.py's lineup (ortho, same camera), Workbench with backface culling (an inward face shows as a hole)
import bpy, sys, math
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]
PLY, OUT, VIEW = argv[0], argv[1], argv[2]
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.wm.ply_import(filepath=PLY)
obj = bpy.context.selected_objects[0]
sc = bpy.context.scene
bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0))
g = bpy.context.object
gm = bpy.data.materials.new("G"); g.data.materials.append(gm); gm.diffuse_color = (0.27, 0.40, 0.11, 1)
cam = bpy.data.cameras.new("cam"); co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
def look(eye, at):
    co.location = eye; d = Vector(at) - Vector(eye); co.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
cam.type = 'ORTHO'
if VIEW == 'lineup': cam.ortho_scale = 5.2; look((-1.2, -6.5, 4.6), (0, 0, 0.22)); sc.render.resolution_x, sc.render.resolution_y = 2000, 760
elif VIEW == 'back': cam.ortho_scale = 5.2; look((1.2, 6.5, 4.6), (0, 0, 0.22)); sc.render.resolution_x, sc.render.resolution_y = 2000, 760
elif VIEW.startswith('church'):  # #923: HouseBench church's row (A village, A town, C village, C town at x -1.2..1.2): a pair at church.py's solo camera
    cx = -0.8 if VIEW == 'churchA' else 0.8; cam.ortho_scale = 1.9; look((cx - 1.0, -4.6, 3.4), (cx, 0, 0.3)); sc.render.resolution_x, sc.render.resolution_y = 1300, 1000
elif VIEW[0] in 'bg':  # tester 2026-12-04 / owner 2026-12-06: one house from behind (b<i>) or at its right gable (g<i>)
    i = int(VIEW[1:]); x = (i - 2.5) * 0.82; cam.ortho_scale = 0.9; sc.render.resolution_x, sc.render.resolution_y = 900, 900
    if VIEW[0] == 'b': look((x + 0.9, 2.6, 1.5), (x, 0, 0.22))
    else: look((x + 2.6, -0.9, 1.3), (x, 0, 0.25))
else:
    i = int(VIEW); x = (i - 2.5) * 0.82; cam.ortho_scale = 0.9; look((x - 0.9, -2.6, 1.5), (x, 0, 0.22)); sc.render.resolution_x, sc.render.resolution_y = 900, 900
sc.render.engine = 'BLENDER_WORKBENCH'
sh = sc.display.shading
sh.light = 'STUDIO'; sh.color_type = 'VERTEX'; sh.show_backface_culling = True; sh.show_shadows = True; sh.show_cavity = False
sc.view_settings.view_transform = 'Standard'
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
