import bpy, mathutils, os
OUT = r"C:\Users\USER\Documents\Mukyoung\blend_poss"
bpy.ops.wm.open_mainfile(filepath=os.path.join(OUT, "inspect.blend"))
sc = bpy.context.scene
arm = next(o for o in sc.objects if o.type == 'ARMATURE')
heads = [o for o in sc.objects if o.type == 'MESH' and o.name.startswith('tripo_node_d8')]
bodys = [o for o in sc.objects if o.type == 'MESH' and o.parent == arm or (o.type=='MESH' and o not in heads)]
for bn, col in [("mixamorig:Neck",(1,0,0,1)),("mixamorig:Head",(0,1,0,1)),("mixamorig:HeadTop_End",(0,0,1,1))]:
    b = arm.data.bones[bn]; p = arm.matrix_world @ b.head_local
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.02, location=p); s = bpy.context.object
    m = bpy.data.materials.new(bn); m.diffuse_color = col; s.data.materials.append(m)
sc.display.shading.color_type = 'MATERIAL'
for o in sc.objects:
    if o.type=='MESH' and o in bodys: print("BODYMESH", o.name, [round(x,3) for x in o.dimensions])
for tag, hide in [("body", heads), ("head", bodys)]:
    for o in sc.objects: o.hide_render = False
    for o in hide: o.hide_render = True
    sc.render.filepath = os.path.join(OUT, f"only_{tag}_front.png")
    cam = sc.camera; cam.location = mathutils.Vector((0, -3, 0.5)); 
    bpy.ops.render.render(write_still=True)
    cam.location = mathutils.Vector((3, 0, 0.5)); cam.rotation_euler = (1.5708, 0, 1.5708)
    sc.render.filepath = os.path.join(OUT, f"only_{tag}_side.png"); bpy.ops.render.render(write_still=True)
    cam.rotation_euler = (1.5708, 0, 0)
print("DONE")
