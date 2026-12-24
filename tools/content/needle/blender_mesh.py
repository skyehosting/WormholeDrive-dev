"""Turns solids into Blender objects and writes them as the .fbx files Keen's builder reads. Runs inside Blender only."""
import math
import bpy
import numpy as np

# How often a material's picture repeats per metre; glowing ones have one plain spot that is used for everything.
PER_METRE = {"Chrome": 0.35, "GratingMetallic": 1.0}
def per_metre(m): return 4.0 if m.startswith("VesperPlastic") else 1.1 if m.startswith("Vesper") and m.endswith("Edge") else 2.0 if m in ("VesperIron", "VesperGunmetal", "VesperFrame") else 0.8 if m.startswith("Vesper") else PER_METRE.get(m, 0.45)
GLOW_SPOT = (0.54, 0.54)
SOFT_ANGLE = math.cos(math.radians(50))  # edges flatter than this are shaded round


def _uv_of(corners, normal, material):
    if material.startswith("Emissive"):
        return [GLOW_SPOT] * len(corners)
    axis, scale = int(np.argmax(np.abs(normal))), per_metre(material)
    a, b = ((2, 1), (0, 2), (0, 1))[axis]
    return [(c[a] * scale, c[b] * scale) for c in corners]


def _corner_normals(verts, faces):
    """Big faces stay flat, bevels between them shade round: the mean of the faces at a corner, weighed by their area."""
    areas = []
    for f in faces:
        p = verts[list(f)]; areas.append(np.sum(np.cross(p[1:-1] - p[0], p[2:] - p[0]), axis=0) / 2)
    unit = [a / max(np.linalg.norm(a), 1e-12) for a in areas]
    # a plate cut into many triangles counts as one face with its whole area, so the bevels round it cast no false creases over it
    plane = [(*(round(float(c), 2) for c in u), round(float(u @ verts[f[0]]), 3)) for u, f in zip(unit, faces)]; whole = {}
    for k, a in zip(plane, areas): whole[k] = whole.get(k, 0.0) + float(np.linalg.norm(a))
    areas = [u * whole[k] for u, k in zip(unit, plane)]
    at = {}
    for i, f in enumerate(faces):
        for v in f:
            at.setdefault(v, []).append(i)
    out = []
    for i, f in enumerate(faces):
        for v in f:
            n = sum((areas[j] for j in at[v] if unit[i] @ unit[j] > SOFT_ANGLE), np.zeros(3)); size = np.linalg.norm(n)
            out.append(n / size if size > 1e-12 else unit[i])
    return out


def to_blender(points):
    p = np.asarray(points, float)
    return np.stack((p[:, 0], -p[:, 2], p[:, 1]), 1)


def _in_triangles(whole, faces, slots, uvs, normals):
    """The same mesh cut into triangles, every corner with its own spot in the picture and its own direction. Left to the .fbx writer, the cut
    comes after the directions are set and bends them: flat plates look dented, and a pane before a display breaks its picture like a lens."""
    whole.calc_loop_triangles(); cuts = whole.loop_triangles; loops = np.array([t.loops for t in cuts]).reshape(-1); corners = np.concatenate([np.asarray(f) for f in faces])[loops]
    mesh = bpy.data.meshes.new(whole.name); mesh.from_pydata([v.co[:] for v in whole.vertices], [], corners.reshape(-1, 3).tolist())
    for m in whole.materials:
        mesh.materials.append(m)
    mesh.polygons.foreach_set("material_index", [slots[t.polygon_index] for t in cuts])
    mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", np.asarray(uvs, float)[loops].reshape(-1).tolist())
    mesh.polygons.foreach_set("use_smooth", [True] * len(cuts)); mesh.normals_split_custom_set(normals[loops].tolist()); bpy.data.meshes.remove(whole); return mesh


def make_object(name, solids, properties=None):
    verts, faces, uvs, normals, slots, materials, base = [], [], [], [], [], [], 0
    for s in solids:
        mats = getattr(s, "mats", None) or [s.material] * len(s.faces)   # a Cast has a material for every face
        for m in mats:
            if m not in materials: materials.append(m)
        corner = iter(_corner_normals(s.verts, s.faces))
        for i, f in enumerate(s.faces):
            p = s.verts[list(f)]; n = np.sum(np.cross(p[1:-1] - p[0], p[2:] - p[0]), axis=0)
            if np.linalg.norm(n) < 1e-9:
                for _ in f: next(corner)
                continue
            faces.append(tuple(v + base for v in f)); slots.append(materials.index(mats[i]))
            uvs += s.uv[i] if s.uv and s.uv[i] else _uv_of(p, n, mats[i]); normals += [next(corner) for _ in f]
        verts.append(s.verts); base += len(s.verts)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(to_blender(np.concatenate(verts)).tolist(), [], faces)
    for m in materials:
        mesh.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
    mesh.polygons.foreach_set("material_index", slots)
    mesh = _in_triangles(mesh, faces, slots, uvs, to_blender(normals))
    thing = bpy.data.objects.new(name, mesh); bpy.context.scene.collection.objects.link(thing)
    for key, value in (properties or {}).items():
        thing[key] = value
    return thing


def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def triangles():
    return sum(len(p.vertices) - 2 for o in bpy.data.objects if o.type == "MESH" for p in o.data.polygons)


def save_fbx(path):
    bpy.ops.export_scene.fbx(filepath=path, object_types={"MESH"}, axis_forward="-Z", axis_up="Y", apply_scale_options="FBX_SCALE_ALL",
                             use_custom_props=True, mesh_smooth_type="OFF", use_mesh_modifiers=False, bake_anim=False)
