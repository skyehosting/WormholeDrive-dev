"""Turns solids into Blender objects and writes them as the .fbx files Keen's builder reads. Runs inside Blender only."""
import math
import bpy
import numpy as np

# How often a material's picture repeats per metre; glowing ones have one plain spot that is used for everything.
PER_METRE = {"Chrome": 0.35, "GratingMetallic": 1.0}
GLOW_SPOT = (0.54, 0.54)
SOFT_ANGLE = math.cos(math.radians(50))  # edges flatter than this are shaded round


def _uv_of(corners, normal, material):
    if material.startswith("Emissive"):
        return [GLOW_SPOT] * len(corners)
    axis, scale = int(np.argmax(np.abs(normal))), PER_METRE.get(material, 0.45)
    a, b = ((2, 1), (0, 2), (0, 1))[axis]
    return [(c[a] * scale, c[b] * scale) for c in corners]


def _corner_normals(verts, faces):
    """Big faces stay flat, bevels between them shade round: the mean of the faces at a corner, weighed by their area."""
    areas = []
    for f in faces:
        p = verts[list(f)]; areas.append(np.sum(np.cross(p[1:-1] - p[0], p[2:] - p[0]), axis=0) / 2)
    unit = [a / max(np.linalg.norm(a), 1e-12) for a in areas]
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


def make_object(name, solids, properties=None):
    verts, faces, uvs, normals, slots, materials, base = [], [], [], [], [], [], 0
    for s in solids:
        if s.material not in materials:
            materials.append(s.material)
        corner = iter(_corner_normals(s.verts, s.faces))
        for i, f in enumerate(s.faces):
            p = s.verts[list(f)]; n = np.sum(np.cross(p[1:-1] - p[0], p[2:] - p[0]), axis=0)
            if np.linalg.norm(n) < 1e-9:
                for _ in f: next(corner)
                continue
            faces.append(tuple(v + base for v in f)); slots.append(materials.index(s.material))
            uvs += s.uv[i] if s.uv else _uv_of(p, n, s.material); normals += [next(corner) for _ in f]
        verts.append(s.verts); base += len(s.verts)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(to_blender(np.concatenate(verts)).tolist(), [], faces)
    for m in materials:
        mesh.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
    mesh.polygons.foreach_set("material_index", slots)
    mesh.uv_layers.new(name="UVMap").data.foreach_set("uv", [x for uv in uvs for x in uv])
    mesh.polygons.foreach_set("use_smooth", [True] * len(faces))
    mesh.normals_split_custom_set(to_blender(normals).tolist())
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
                             use_custom_props=True, mesh_smooth_type="OFF", use_mesh_modifiers=False, bake_anim=False, use_triangles=True)
