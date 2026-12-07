# #922: renders a `HouseBench market` PLY with market.py's lineup camera and light (Cycles, ortho, the game's pitch), so the port sits
# beside the approved renders (F:/GameDev-media/building-looks/market/out/lineup-*.png). Night: the PLY's lamp faces are bright and the
# rest dimmed; every face emits a little of its own colour, so the lit windows and lanterns read.
#   blender --background --factory-startup --python render_market.py -- <in.ply> <out.png> <n> <spacing> <noon|night>
import bpy, sys, math
from mathutils import Vector
argv = sys.argv[sys.argv.index("--") + 1:]
PLY, OUT, N, SP, TIME = argv[0], argv[1], int(argv[2]), float(argv[3]), argv[4]
NIGHT = TIME == "night"
for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.wm.ply_import(filepath=PLY)
obj = bpy.context.selected_objects[0]
m = bpy.data.materials.new("V"); m.use_nodes = True; nt = m.node_tree; bs = nt.nodes['Principled BSDF']
at = nt.nodes.new('ShaderNodeVertexColor'); at.layer_name = obj.data.color_attributes[0].name
nt.links.new(at.outputs['Color'], bs.inputs['Base Color']); bs.inputs['Roughness'].default_value = 0.9
if NIGHT: nt.links.new(at.outputs['Color'], bs.inputs['Emission Color']); bs.inputs['Emission Strength'].default_value = 1.6
obj.data.materials.append(m)
sc = bpy.context.scene
bpy.ops.mesh.primitive_plane_add(size=30, location=(0, 0, 0))
g = bpy.context.object; gm = bpy.data.materials.new("Ground"); gm.use_nodes = True
gm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.26, 0.40, 0.10, 1)
gm.node_tree.nodes['Principled BSDF'].inputs['Roughness'].default_value = 1; g.data.materials.append(gm)
sun = bpy.data.lights.new("sun", 'SUN'); sun.angle = math.radians(4)
if NIGHT: sun.energy = 0.7; sun.color = (0.55, 0.66, 1.0)
else: sun.energy = 3.4; sun.color = (1.0, 0.94, 0.84)
so = bpy.data.objects.new("sun", sun); so.rotation_euler = (math.radians(48), 0, math.radians(-38)); sc.collection.objects.link(so)
w = bpy.data.worlds.new("w"); w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (0.06, 0.08, 0.14, 1) if NIGHT else (0.75, 0.78, 0.85, 1)
w.node_tree.nodes['Background'].inputs[1].default_value = 1.4 if NIGHT else 0.85
sc.world = w
cam = bpy.data.cameras.new("cam"); co = bpy.data.objects.new("cam", cam); sc.collection.objects.link(co); sc.camera = co
cam.type = 'ORTHO'; cam.ortho_scale = max(1.2, N * SP + 0.3)
eye, tgt = Vector((-0.9, -6.6, 4.32)), Vector((0, 0, 0.28))
co.location = eye; co.rotation_euler = (tgt - eye).to_track_quat('-Z', 'Y').to_euler()
sc.render.resolution_x, sc.render.resolution_y = int(560 * N * (0.7 if SP < 0.5 else 1.0)) + 200, 760
sc.render.engine = 'CYCLES'; sc.cycles.samples = 48; sc.cycles.use_denoising = True; sc.cycles.device = 'CPU'
sc.view_settings.view_transform = 'Standard'
sc.render.filepath = OUT
bpy.ops.render.render(write_still=True)
