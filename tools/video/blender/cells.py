"""The real outdoor cells of Skyrim around the camera: every object of the game's plugins with its full model, at its
position, rotation and scale; the landscape with its painted textures; grass; and the water that falls.

Reads what tools/video/GameWorld and tools/video/meshes.py leave in work/video/."""
import json
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import gameworld  # noqa: E402
import meshes  # noqa: E402
from nodes import clock, material  # noqa: E402
from scene import CELL, FPS, S, SCENE, X0, Y1  # noqa: E402

UNITS = gameworld.CELL
TILE = 4096 / 12  # a landscape texture covers a twelfth of a cell
EFFECTS = ("waterfall", "rapids", "creek", "splashlarge", "splashheavy")  # what runs and falls; no drifting mist card
REACH = 6  # cells
LIFT = 0.4  # units between a surface and what is painted over it
SNOW = "textures/landscape/snow02landscape.dds"
LEFT_OUT = ("critter", "/sky/", "fxamb", "mistblast", "volume", "shaderbox")
_grid = np.arange(17)


def around(area):
    """The cells where mountains and buildings wear their full models, although the rest is the distant landscape."""
    return area and (area[0] - REACH, area[1] + REACH, area[2] - REACH, area[3] + REACH)


def inside(p, area):
    x, y = p[:, 0] / UNITS, p[:, 1] / UNITS
    return (x >= area[0]) & (x < area[1]) & (y >= area[2]) & (y < area[3])


def picture(path, colour=True):
    """A texture of the game; its alpha holds something else than an opacity as often as not."""
    file = meshes.FILES / path
    if not file.is_file():
        return None
    img = bpy.data.images.load(str(file), check_existing=True)
    img.alpha_mode = "CHANNEL_PACKED"
    if not colour:
        img.colorspace_settings.name = "Non-Color"
    return img


def fade(t):
    return t.node("ShaderNodeAttribute", attribute_type="GEOMETRY", attribute_name="Fade").outputs["Fac"]


def laid_on(shape):
    """Moss, snow, dirt: painted on a second surface that lies exactly on the first one. The deferred pass of EEVEE leaves
    black holes where such a surface is cut out: it is blended instead, and lifted a little."""
    return "alpha" in shape and not shape.get("tree") and not shape.get("plant") and bool(
        shape.get("decal") or shape.get("vertex_alpha") or shape["alpha"]["flags"] & 1)


def build_mesh(name, v, t, uv, colour, normals, slots=None):
    """Triangles with one UV map, vertex colours "Col" (sRGB as in the game), their opacity "Fade" and the normals of the
    game. EEVEE loses the alpha of a colour attribute in its depth pass, hence the second attribute."""
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(v))
    me.vertices.foreach_set("co", np.asarray(v, np.float32).ravel())
    me.loops.add(t.size)
    me.loops.foreach_set("vertex_index", t.astype(np.int32).ravel())
    me.polygons.add(len(t))
    me.polygons.foreach_set("loop_start", np.arange(0, t.size, 3, dtype=np.int32))
    if slots is not None:
        me.polygons.foreach_set("material_index", np.asarray(slots, np.int32))
    me.uv_layers.new(name="UV").data.foreach_set("uv", np.asarray(uv, np.float32)[t.ravel()].ravel())
    me.attributes.new("Col", "BYTE_COLOR", "POINT").data.foreach_set("color_srgb", np.asarray(colour, np.float32).ravel())
    me.attributes.new("Fade", "FLOAT", "POINT").data.foreach_set("value", np.asarray(colour, np.float32)[:, 3].ravel())
    me.polygons.foreach_set("use_smooth", np.ones(len(t), bool))
    me.update(calc_edges=True)
    if normals is not None:
        me.normals_split_custom_set_from_vertices(np.asarray(normals, np.float32))
    return me


# ---------------------------------------------------------------- materials
class Materials:
    """One Blender material per distinct surface of the game; the same surface is shared by all the models that wear it."""

    def __init__(self, fog, mood):
        self.fog, self.mood, self.made = fog, mood, {}

    def of(self, shape, snow=None):
        key = json.dumps([{k: v for k, v in shape.items() if k not in ("name", "uv")}, snow], sort_keys=True)
        if key not in self.made:
            build = {"effect": self.effect, "water": self.water}.get(shape["kind"], self.lighting)
            self.made[key] = build(shape, snow)
        return self.made[key]

    def normal(self, t, path, uv, strength=1.0):
        """(normal, specular mask) of a normal map; its green points down, as Direct3D wants it."""
        img = path and picture(path, False)
        if not img:
            return None, 0.3
        colour, alpha = t.image(img, uv)
        x, y, z = t.xyz(colour)
        n = t.node("ShaderNodeNormalMap")
        n.inputs["Strength"].default_value = strength
        t.link(t.combine(x, t.sub(1.0, y), z), n.inputs["Color"])
        return n.outputs[0], alpha

    def lighting(self, shape, snow):
        mat, t, out = material(shape["textures"].get("Diffuse", "none").rsplit("/", 1)[-1])
        uv = t.node("ShaderNodeUVMap").outputs[0]
        if any(shape["scroll"]):
            uv = t.vec("ADD", uv, t.vec("SCALE", t.combine(shape["scroll"][0], -shape["scroll"][1]), scale=clock(t, FPS)))
        img = picture(shape["textures"].get("Diffuse", ""))
        colour, alpha = t.image(img, uv) if img else ((0.2, 0.2, 0.2), 1.0)
        paint = t.node("ShaderNodeVertexColor", layer_name="Col")
        leaf = shape["tree"] or shape.get("plant") or "/plants/" in shape["textures"].get("Diffuse", "")
        if not shape["tree"]:  # those of the trees hold the way they bend in the wind
            colour = t.mix(1.0, colour, paint.outputs["Color"], "MULTIPLY")
        normal, mask = self.normal(t, shape["textures"].get("Normal"), uv)
        rough = 0.88
        if snow:
            geo = t.node("ShaderNodeNewGeometry")
            flat = t.xyz(normal)[2] if normal is not None else t.xyz(geo.outputs["Normal"])[2]
            up = t.add(t.mul(flat, 0.35), t.mul(t.xyz(geo.outputs["Normal"])[2], 0.65))
            grain = t.mul(t.sub(t.noise(geo.outputs["Position"], 0.9, 5.0), 0.5), 0.35)
            lies = t.smooth(t.add(up, grain), snow[0], min(snow[0] + snow[1] * 1.6, 1.0))
            white = t.image(picture(SNOW), t.vec("SCALE", geo.outputs["Position"], scale=1 / (TILE * S)))[0]
            colour = t.mix(lies, colour, white)
            rough = t.sub(0.88, t.mul(lies, 0.25))
        rough = t.sub(rough, t.mul(mask, 0.30 if shape["specular"] else 0.0))
        extra = {}
        if shape["emits"] and shape["emissive_mult"] > 0 and any(shape["emissive"][:3]):
            glow = picture(shape["textures"].get("Glow", "")) if shape["glow"] else None
            lit = t.mix(1.0, t.image(glow, uv)[0] if glow else colour, shape["emissive"][:3], "MULTIPLY")
            extra = dict(Emission_Color=lit, Emission_Strength=min(shape["emissive_mult"], 3.0))
        shine = t.mul(mask, 0.5) if shape["specular"] else 0.1
        body = t.principled(colour, rough, normal, Specular_IOR_Level=shine, **extra)
        if leaf:  # light comes through the leaves
            thin = t.node("ShaderNodeBsdfTranslucent")
            t.link(t.mix(1.0, colour, (1.25, 1.35, 0.75), "MULTIPLY"), thin.inputs["Color"])
            body = t.mix_shader(0.30, body, thin.outputs[0])
        body = t.group(self.fog, Shader=body)
        rule = shape.get("alpha")
        if rule:
            if shape["vertex_alpha"] and not shape["tree"]:
                alpha = t.mul(alpha, fade(t))
            if rule["flags"] & 0x200:
                cut = t.math("GREATER_THAN", alpha, max(rule["threshold"] / 255, 0.02))
                alpha = t.mul(cut, alpha) if rule["flags"] & 1 else cut
            body = t.mix_shader(alpha, t.transparent(), body)
        out(body)
        mat.surface_render_method = "BLENDED" if laid_on(shape) else "DITHERED"
        mat.use_backface_culling = not shape["two_sided"] and not leaf
        return mat

    def effect(self, shape, _):
        """Falling and running water: a texture that slides, turned into colour and opacity by a gradient."""
        mat, t, out = material("effect " + shape["textures"].get("Diffuse", "none").rsplit("/", 1)[-1])
        uv = t.vec("ADD", t.node("ShaderNodeUVMap").outputs[0],
                   t.vec("SCALE", t.combine(shape["scroll"][0], -shape["scroll"][1]), scale=clock(t, FPS)))
        paint = t.node("ShaderNodeVertexColor", layer_name="Col")
        tone = shape["colour"]
        img, ramp = (picture(shape["textures"].get(k, "")) for k in ("Diffuse", "Greyscale"))
        colour, alpha = t.image(img, uv) if img else ((1.0, 1.0, 1.0), 1.0)
        strength = t.mul(fade(t), tone[3])
        grey_colour, grey_alpha = shape["grey"]
        opacity = t.mul(alpha, strength)
        if ramp and grey_alpha:
            opacity = t.image(ramp, t.combine(alpha, t.sub(1.0, strength)), "EXTEND")[1]
        if ramp and grey_colour:
            colour = t.image(ramp, t.combine(t.xyz(colour)[1], t.sub(1.0, t.lum(paint.outputs["Color"]))), "EXTEND")[0]
        else:
            colour = t.mix(1.0, colour, t.mix(1.0, paint.outputs["Color"], tone[:3], "MULTIPLY"), "MULTIPLY")
        if shape.get("alpha", {}).get("flags", 0) >> 5 & 15 == 0:  # added to the picture: lights, such as the lit windows
            lit = self.mood.get("lamps", 0.0) if "window" in shape["textures"].get("Diffuse", "") else 1.0
            out(t.add_shader(t.transparent(), t.emission(colour, t.mul(opacity, min(shape["scale"], 2.0) * lit))))
            mat.surface_render_method = "BLENDED"
            return mat
        foam = t.principled(t.mix(1.0, colour, (0.85, 0.92, 1.0), "MULTIPLY"), 0.6, None, Specular_IOR_Level=0.2)
        out(t.mix_shader(t.math("MINIMUM", opacity, 1.0), t.transparent(), t.group(self.fog, Shader=foam)))
        mat.surface_render_method = "BLENDED"
        return mat

    def water(self, *_):
        return bpy.data.materials["Water"]

    def ground(self, count):
        """A quarter of a landscape cell: up to `count` textures, weighted at each vertex of the landscape."""
        def made(textures):
            key = ("ground", *textures)
            if key in self.made:
                return self.made[key]
            mat, t, out = material("Ground")
            uv = t.node("ShaderNodeUVMap").outputs[0]
            weights = []
            for layer in range((count + 3) // 4):
                n = t.node("ShaderNodeVertexColor", layer_name=f"W{layer}")
                weights += [*t.xyz(n.outputs["Color"]), n.outputs["Alpha"]]
            colour, bend, shine = (0.0, 0.0, 0.0), (0.0, 0.0, 0.0), 0.0
            for (diffuse, normal), w in zip(textures, weights):
                texel = t.image(picture(diffuse), uv)[0]
                colour = t.vec("ADD", colour, t.vec("SCALE", texel, scale=w))
                rgb, a = t.image(picture(normal, False), uv)
                bend = t.vec("ADD", bend, t.vec("SCALE", rgb, scale=w))
                shine = t.add(shine, t.mul(a, w))
            x, y, z = t.xyz(bend)
            n = t.node("ShaderNodeNormalMap")
            t.link(t.combine(x, t.sub(1.0, y), z), n.inputs["Color"])
            paint = t.node("ShaderNodeVertexColor", layer_name="Col").outputs["Color"]
            body = t.principled(t.mix(1.0, colour, paint, "MULTIPLY"), t.sub(0.95, t.mul(shine, 0.3)), n.outputs[0],
                                Specular_IOR_Level=t.mul(shine, 0.5))
            out(t.group(self.fog, Shader=body))
            self.made[key] = mat
            return mat
        return made


# ---------------------------------------------------------------- landscape
class Land:
    """Heights, normals and painted textures of the landscape."""

    def __init__(self):
        self.h = np.load(SCENE / "heights.npy", mmap_mode="r")
        self.cells = gameworld.land()
        self.textures = gameworld.bases()[1]

    def heights(self, c0, r0, cols, rows):
        """Block of heights from the south-west corner (c0, r0), counted in 128-unit steps from the origin of the game."""
        r = Y1 * 32 - 1 - (r0 + np.arange(rows))
        return np.asarray(self.h[r[0] - rows + 1:r[0] + 1, c0 - X0 * 32:c0 - X0 * 32 + cols][::-1], np.float32)

    def files(self, index):
        t = self.textures[index if index >= 0 else 5]["textures"]  # no texture: the dirt of the engine
        return meshes.norm(t[0], "textures"), meshes.norm(t[1], "textures")

    def weights(self, x, y):
        """Per quadrant (SW, SE, NW, NE): textures and their weights (17, 17, n), the smallest left out past eight."""
        cell, quads = self.cells[x, y], []
        for q in range(4):
            found = [(cell["ground"][q], np.zeros((17, 17)))]
            for quadrant, texture, opacity in cell["layers"]:
                if quadrant == q:
                    found.append((texture, opacity / 255.0))
            total = sum(w for _, w in found)
            found[0] = found[0][0], np.maximum(1 - total, 0)
            merged = {}
            for texture, w in found:
                merged[texture] = merged.get(texture, 0) + w
            top = sorted(merged.items(), key=lambda kv: -kv[1].sum())[:8]
            top = [(k, w) for k, w in top if w.max() > 0.02] or top[:1]
            w = np.stack([w for _, w in top], -1)
            quads.append(([k for k, _ in top], w / np.maximum(w.sum(-1, keepdims=True), 1e-3)))
        return quads

    def build(self, area, materials, link):
        wanted = {f for x in range(area[0], area[1]) for y in range(area[2], area[3]) if (x, y) in self.cells
                  for textures, _ in self.weights(x, y) for k in textures for f in self.files(k)}
        meshes.textures(wanted)
        for x in range(area[0], area[1]):
            for y in range(area[2], area[3]):
                if (x, y) in self.cells:
                    self.cell(x, y, area, materials, link)

    def cell(self, x, y, area, materials, link):
        z = self.heights(x * 32 - 1, y * 32 - 1, 35, 35)
        slope = np.stack([z[1:-1, :-2] - z[1:-1, 2:], z[:-2, 1:-1] - z[2:, 1:-1], np.full((33, 33), 256.0)], -1)
        normals = slope / np.linalg.norm(slope, axis=-1, keepdims=True)
        z = z[1:-1, 1:-1].copy()
        for edge, outer in ((z[0], y == area[2]), (z[-1], y == area[3] - 1), (z[:, 0], x == area[0]), (z[:, -1], x == area[1] - 1)):
            if outer:  # met there by the distant landscape, half as fine
                edge[1:-1:2] = (edge[:-2:2] + edge[2::2]) / 2
        colours = self.cells[x, y]["colours"] / 255.0
        for q, (textures, w) in enumerate(self.weights(x, y)):
            ox, oy = 16 * (q & 1), 16 * (q >> 1)
            part = np.s_[oy:oy + 17, ox:ox + 17]
            gx, gy = np.meshgrid(x * 32 + ox + _grid, y * 32 + oy + _grid)
            v = np.stack([gx * 128, gy * 128, z[part]], -1).reshape(-1, 3) * S
            i = np.arange(289).reshape(17, 17)
            a, b, c, d = i[:-1, :-1], i[:-1, 1:], i[1:, 1:], i[1:, :-1]
            even = ((gx + gy)[:-1, :-1] % 2 == 0)[..., None]
            tri = np.concatenate([np.where(even, np.stack([a, b, c], -1), np.stack([a, b, d], -1)),
                                  np.where(even, np.stack([a, c, d], -1), np.stack([b, c, d], -1))]).reshape(-1, 3)
            uv = np.stack([gx, gy], -1).reshape(-1, 2) * 128 / TILE
            rgba = np.concatenate([colours[part], np.ones((17, 17, 1))], -1).reshape(-1, 4)
            me = build_mesh(f"Land {x} {y} {q}", v, tri, uv - np.floor(uv.min(0)), rgba, normals[part].reshape(-1, 3))
            count = len(textures)
            packed = np.zeros((289, 8), np.float32)
            packed[:, :count] = w.reshape(289, -1)
            for layer in range((count + 3) // 4):
                me.attributes.new(f"W{layer}", "FLOAT_COLOR", "POINT").data.foreach_set(
                    "color", packed[:, 4 * layer:4 * layer + 4].ravel())
            me.materials.append(materials.ground(count)([self.files(k) for k in textures]))
            link(bpy.data.objects.new(me.name, me))


# ---------------------------------------------------------------- objects
class Objects:
    def __init__(self, materials, link):
        self.objects, _ = gameworld.bases()
        self.crystal = next(i for i, o in enumerate(self.objects) if o["id"] == "DMN_Skyshard")
        self.materials, self.link, self.made = materials, link, {}

    def wanted(self, base):
        o = self.objects[base]
        model = (o["model"] or "").lower().replace("\\", "/")
        if not model.endswith(".nif") or any(k in model for k in LEFT_OUT) or "skyshard" in model:
            return False
        return "/effects/" not in model or any(k in model for k in EFFECTS)

    def shapes(self, base):
        """Arrays of the model and its materials, wearing the textures and the snow of this object."""
        o = self.objects[base]
        path = meshes.cache_path(o["model"])
        if not path.exists():
            return None, []
        d = np.load(path)
        shapes = json.loads(str(d["shapes"]))
        for swap in o["swaps"] or []:
            for i, s in enumerate(shapes):
                if s["name"] == swap["name"]:
                    for slot, texture in zip(("Diffuse", "Normal", "Glow"), swap["textures"]):
                        if texture:
                            s["textures"][slot] = meshes.norm(texture, "textures")
        return d, shapes

    def textures(self, bases):
        found = {SNOW}
        for b in bases:
            for s in self.shapes(b)[1]:
                found |= {f for k, f in s["textures"].items() if k in ("Diffuse", "Normal", "Glow", "Greyscale")}
        return found

    def mesh(self, base):
        if base in self.made:
            return self.made[base]
        d, shapes = self.shapes(base)
        rule = self.objects[base]["material"]
        snow = rule and rule["snow"] and [rule["falloffBias"], rule["falloffScale"]]
        parts, slots, mats, at = [], [], [], 0
        for i, s in enumerate(shapes):
            if s["kind"] == "lighting" and not s["textures"].get("Diffuse"):
                continue
            v, t = d[f"v{i}"], d[f"t{i}"]
            uv = (d[f"uv{i}"] if f"uv{i}" in d else np.zeros((len(v), 2), np.float32)) * s["uv"][2:] + s["uv"][:2]
            uv[:, 1] = 1 - uv[:, 1]
            c = d[f"c{i}"] if f"c{i}" in d and s.get("vertex_colours", True) else np.ones((len(v), 4), np.float32)
            n = d[f"n{i}"] if f"n{i}" in d else np.zeros_like(v)
            if s["kind"] == "lighting" and laid_on(s):
                v = v + n * LIFT
            parts.append((v * S, t + at, uv, c, n))
            slots.append(np.full(len(t), len(mats)))
            mats.append(self.materials.of(s, snow))
            at += len(v)
        me = None
        if parts:
            v, t, uv, c, n = (np.concatenate(x) for x in zip(*parts))
            me = build_mesh(self.objects[base]["id"] or "object", v, t, uv, np.clip(c, 0, 1), n, np.concatenate(slots))
            for m in mats:
                me.materials.append(m)
        self.made[base] = me
        return me

    def place(self, refs, area):
        """Everything in the cells of `area`; in the ones around it, what has a distant model: mountains, buildings."""
        near = inside(refs["p"], area)
        far = np.array([bool(o["distant"]) for o in self.objects])[refs["base"]]
        refs = refs[near | (far & inside(refs["p"], around(area)))]
        keep = {b: self.wanted(b) for b in np.unique(refs["base"])}
        refs = refs[[keep[b] for b in refs["base"]]]
        absent = meshes.textures(self.textures(np.unique(refs["base"])))
        turns = gameworld.rotation(refs["r"])
        count = triangles = 0
        for q, r in zip(refs, turns):
            me = self.mesh(int(q["base"]))
            if me is None:
                continue
            o = bpy.data.objects.new(f"{self.objects[q['base']]['id']} {q['form']:08X}", me)
            m = Matrix((r * float(q["scale"])).tolist()).to_4x4()
            m.translation = [float(v) * S for v in q["p"]]
            o.matrix_world = m
            self.link(o)
            count += 1
            triangles += len(me.polygons)
        print(f"{count} objects of the game, {len(self.made)} models, {triangles / 1e6:.1f} M triangles,"
              f" {len(self.materials.made)} materials; textures in no archive: {absent[:4]}", flush=True)
        return refs
