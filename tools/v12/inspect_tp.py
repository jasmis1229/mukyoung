# Tripo GLB 크기·방향·재질 확인 + 앞/옆 렌더
import bpy, sys, os, math
from mathutils import Vector
A = sys.argv[sys.argv.index('--') + 1:]
g, ren = A[0], A[1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=g)
obs = [o for o in bpy.context.scene.objects if o.type == 'MESH']
vs = [o.matrix_world @ v.co for o in obs for v in o.data.vertices]
mn = Vector((min(v.x for v in vs), min(v.y for v in vs), min(v.z for v in vs))); mx = Vector((max(v.x for v in vs), max(v.y for v in vs), max(v.z for v in vs)))
print('TP size', tuple(round(x, 3) for x in (mx - mn)), 'tris', sum(len(p.vertices) - 2 for o in obs for p in o.data.polygons))
for m in bpy.data.materials: print('TP mat', m.name, [n.image.name + ' %dx%d' % tuple(n.image.size) for n in m.node_tree.nodes if n.type == 'TEX_IMAGE'] if m.use_nodes else '')
sc = bpy.context.scene; sc.render.engine = 'BLENDER_EEVEE'; sc.render.resolution_x = 900; sc.render.resolution_y = 500
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 1.5
c = (mn + mx) / 2; r = (mx - mn).length
cd = bpy.data.cameras.new('c'); cam = bpy.data.objects.new('c', cd); sc.collection.objects.link(cam); sc.camera = cam
for nm, d in (('negY', Vector((0, -1, 0.3))), ('posX', Vector((1, 0, 0.3)))):
    cam.location = c + d.normalized() * r * 1.6; cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = os.path.join(ren, os.path.basename(g) + '_' + nm + '.png'); bpy.ops.render.render(write_still=True)
