# #924: renders HouseBench's mill PLYs (`HouseBench mills <dir>`) with mills.py's cameras, Workbench with backface culling (an inward face
# shows as a hole), so they can be laid beside research 37's approved renders (F:/GameDev-media/building-looks/mills/out/).
# blender --background --factory-startup --python render-mills.py -- <in.ply> <out.png> lineup|lineup-back|water|close<x>|back<x> [cycles]
import bpy, sys
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]
PLY, OUT, VIEW = argv[0], argv[1], argv[2]
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.wm.ply_import(filepath=PLY)
sc = bpy.context.scene
bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0))
g = bpy.context.object; gm = bpy.data.materials.new("G"); g.data.materials.append(gm); gm.diffuse_color = (0.27, 0.40, 0.11, 1)
cam = bpy.data.cameras.new("cam"); co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
def look(eye, at):
    co.location = eye; d = Vector(at) - Vector(eye); co.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
cam.type = 'ORTHO'
if VIEW == 'lineup': cam.ortho_scale = 4.6; look((-1.2, -6.5, 4.6), (0, 0, 0.3)); sc.render.resolution_x, sc.render.resolution_y = 2000, 900
elif VIEW == 'lineup-back': cam.ortho_scale = 4.6; look((1.2, 6.5, 4.6), (0, 0, 0.3)); sc.render.resolution_x, sc.render.resolution_y = 2000, 900
elif VIEW == 'water': cam.ortho_scale = 2.6; look((-1.2, -6.5, 4.6), (0, 0.4, 0.3)); sc.render.resolution_x, sc.render.resolution_y = 1400, 1100
elif VIEW.startswith('close'):  # one mill close up, from the front-left, the game camera's pitch
    x = float(VIEW[5:]); cam.ortho_scale = 1.4; look((x - 1.0, -3.2, 2.4), (x, 0, 0.42)); sc.render.resolution_x, sc.render.resolution_y = 1000, 1100
elif VIEW.startswith('back'):  # one mill from behind: the ladder, the tail pole, the door
    x = float(VIEW[4:]); cam.ortho_scale = 1.4; look((x + 1.4, 3.0, 2.0), (x, 0, 0.4)); sc.render.resolution_x, sc.render.resolution_y = 1000, 1100
NIGHT = 'night' in PLY
if len(argv) > 3 and argv[3] == 'cycles':
    # mills.py's light and ground (sun, sky, grass), so the port sits beside the approved renders; Cycles shades back faces, so check
    # the winding with the Workbench render (the default)
    import math
    obj = [o for o in sc.objects if o.type == 'MESH' and o != g][0]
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
