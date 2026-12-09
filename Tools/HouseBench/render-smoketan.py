# #878: renders HouseBench's smokehouse / tannery PLYs (`HouseBench smoketan <dir>`) with smoketan.py's "front" camera (set A left, set C
# right, each turned 30 degrees), so the port sits beside the approved renders (F:/GameDev-media/building-looks/smokehouse-tannery/
# smokehouse-B-front.png, tannery-B-front.png). Workbench with backface culling by default (an inward face shows as a hole); add `cycles` for
# smoketan.py's sun, sky and ground.
# blender --background --factory-startup --python render-smoketan.py -- <in.ply> <out.png> smoke|tan [cycles]
import bpy, sys, math
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]
PLY, OUT, BLD = argv[0], argv[1], argv[2]
CYCLES = len(argv) > 3 and argv[3] == 'cycles'
NIGHT = 'night' in PLY
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.wm.ply_import(filepath=PLY)
sc = bpy.context.scene
obj = [o for o in sc.objects if o.type == 'MESH'][0]
bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0))
g = bpy.context.object; gm = bpy.data.materials.new("G"); g.data.materials.append(gm); gm.diffuse_color = (0.27, 0.40, 0.11, 1)
cam = bpy.data.cameras.new("cam"); co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
def look(eye, at):
    co.location = eye; d = Vector(at) - Vector(eye); co.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
cam.type = 'ORTHO'; cam.ortho_scale = 1.85 if BLD == 'smoke' else 1.75
tz = 0.42 if BLD == 'smoke' else 0.32
look((-1.2, -6.5, 4.6 + tz), (0, 0.02, tz)); sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
if CYCLES:
    m = bpy.data.materials.new("V"); m.use_nodes = True; N = m.node_tree.nodes
    at = N.new('ShaderNodeAttribute'); at.attribute_name = obj.data.color_attributes[0].name
    bs = N['Principled BSDF']; m.node_tree.links.new(at.outputs['Color'], bs.inputs['Base Color']); bs.inputs['Roughness'].default_value = 0.9
    if NIGHT: m.node_tree.links.new(at.outputs['Color'], bs.inputs['Emission Color']); bs.inputs['Emission Strength'].default_value = 0.6
    obj.data.materials.append(m)
    gm.use_nodes = True; gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.27, 0.40, 0.11, 1)
    sun = bpy.data.lights.new("sun", 'SUN'); sun.angle = math.radians(4)
    if NIGHT: sun.energy = 0.25; sun.color = (0.55, 0.65, 1.0)
    else: sun.energy = 3.4; sun.color = (1.0, 0.94, 0.84)
    so = bpy.data.objects.new("sun", sun); so.rotation_euler = (math.radians(48), 0, math.radians(-38)); sc.collection.objects.link(so)
    w = bpy.data.worlds.new("w"); w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (0.1, 0.13, 0.24, 1) if NIGHT else (0.75, 0.78, 0.85, 1)
    w.node_tree.nodes['Background'].inputs[1].default_value = 0.35 if NIGHT else 0.85
    sc.world = w
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 32; sc.cycles.use_denoising = True; sc.cycles.device = 'CPU'
else:
    sc.render.engine = 'BLENDER_WORKBENCH'
    sh = sc.display.shading
    sh.light = 'STUDIO'; sh.color_type = 'VERTEX'; sh.show_backface_culling = True; sh.show_shadows = True; sh.show_cavity = False
sc.view_settings.view_transform = 'Standard'
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
