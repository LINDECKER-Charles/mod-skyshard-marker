"""Skyrim, rebuilt in Blender from work/video/scene/ (tools/video/prep.py): terrain, water, distant objects, trees,
Skyshard beams, height fog and sky. World units are the game's, times S; x is east, y north, z up."""
import json
import math
import sys
from pathlib import Path

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import gameworld  # noqa: E402
import meshes  # noqa: E402
from nodes import Tree, clock, material  # noqa: E402
from scene import CELL, FPS, S, SCENE, X0, Y1  # noqa: E402


def image(name, colour=True):
    img = bpy.data.images.load(str(SCENE / f"{name}.png"), check_existing=True)
    if not colour:
        img.colorspace_settings.name = "Non-Color"
    return img


def link(obj, collection=None):
    (collection or bpy.context.scene.collection).objects.link(obj)
    return obj


def mesh(name, verts, faces, uv=None, smooth=True):
    """Mesh object from arrays; `faces` is (n, 3) or (n, 4), `uv` per vertex."""
    me = bpy.data.meshes.new(name)
    k = faces.shape[1]
    me.vertices.add(len(verts))
    me.vertices.foreach_set("co", np.asarray(verts, np.float32).ravel())
    me.loops.add(faces.size)
    me.loops.foreach_set("vertex_index", faces.astype(np.int32).ravel())
    me.polygons.add(len(faces))
    me.polygons.foreach_set("loop_start", np.arange(0, faces.size, k, dtype=np.int32))
    if uv is not None:
        me.uv_layers.new(name="UV").data.foreach_set("uv", np.asarray(uv, np.float32)[faces.ravel()].ravel())
    me.polygons.foreach_set("use_smooth", np.full(len(faces), smooth))
    me.update(calc_edges=True)
    return bpy.data.objects.new(name, me)


# ---------------------------------------------------------------- atmosphere
def atmosphere_group(m):
    """Height fog in every material: exact optical depth of an exponential layer, tinted towards the sun."""
    g = bpy.data.node_groups.new("Atmosphere", "ShaderNodeTree")
    g.interface.new_socket("Shader", in_out="INPUT", socket_type="NodeSocketShader")
    g.interface.new_socket("Shader", in_out="OUTPUT", socket_type="NodeSocketShader")
    t = Tree(g)
    gin, gout = t.node("NodeGroupInput"), t.node("NodeGroupOutput")
    geo = t.node("ShaderNodeNewGeometry")
    dist = t.node("ShaderNodeCameraData").outputs["View Distance"]
    pz, iz = t.xyz(geo.outputs["Position"])[2], t.xyz(geo.outputs["Incoming"])[2]
    cam_z = t.add(pz, t.mul(iz, dist))
    def density(z):
        return t.math("EXPONENT", t.div(t.sub(m["fog_base"], z), m["fog_height"]))

    climb = t.div(t.sub(cam_z, pz), m["fog_height"])
    flat = t.math("LESS_THAN", t.math("ABSOLUTE", climb), 0.01)
    column = t.div(t.sub(density(pz), density(cam_z)), t.add(climb, t.mul(flat, 10.0)))
    column = t.add(t.mul(column, t.sub(1.0, flat)), t.mul(density(pz), flat))
    depth = t.mul(t.mul(dist, m["fog"]), column)
    haze = t.pow(t.mul(dist, m["haze"]), 2.0)  # nothing nearby, everything at the edge of the world
    f = t.sub(1.0, t.math("EXPONENT", t.mul(t.add(depth, haze), -1.0)))
    towards = t.math("MAXIMUM", t.vec("DOT_PRODUCT", t.vec("SCALE", geo.outputs["Incoming"], scale=-1.0),
                                      tuple(m["sun"])), 0.0)
    colour = t.mix(t.mul(t.pow(towards, m["glow_power"]), m["glow_mix"]), m["fog_colour"], m["glow_colour"])
    camera = t.node("ShaderNodeLightPath").outputs["Is Camera Ray"]
    t.link(t.mix_shader(t.mul(f, camera), gin.outputs[0], t.emission(colour, 1.0)), gout.inputs[0])
    return g


def sky(m):
    w = bpy.data.worlds.new("Sky")
    bpy.context.scene.world = w
    w.node_tree.nodes.clear()
    t = Tree(w.node_tree)
    out = t.node("ShaderNodeOutputWorld")
    d = t.vec("NORMALIZE", t.node("ShaderNodeTexCoord").outputs["Generated"])
    x, y, z = t.xyz(d)
    up = t.math("MAXIMUM", z, 0.0)
    colour = t.mix(t.smooth(up, 0.0, 0.30), m["fog_colour"], m["sky_mid"])
    colour = t.mix(t.smooth(up, 0.18, 0.95), colour, m["sky_top"])
    towards = t.math("MAXIMUM", t.vec("DOT_PRODUCT", d, tuple(m["sun"])), 0.0)
    colour = t.mix(t.mul(t.pow(towards, m["glow_power"]), m["glow_mix"]), colour, m["glow_colour"])
    now = clock(t, FPS)
    flat = t.math("MAXIMUM", t.add(z, 0.08), 0.02)
    plane = t.combine(t.div(x, flat), t.div(y, flat))
    if m.get("stars"):
        polar = t.combine(t.mul(x, 5.0), t.mul(y, 5.0))
        stars = t.image(image("sky_skystars"), polar)[0]
        colour = t.mix(1.0, colour, t.mix(t.mul(t.smooth(z, 0.0, 0.25), m["stars"]), (0, 0, 0), stars), "ADD")
        band = t.combine(t.add(t.mul(x, 0.35), 0.3), t.add(t.mul(t.add(y, t.mul(x, 0.5)), 0.55), 0.35))
        milky = t.image(image("sky_skyrimgalaxy"), band)[0]
        colour = t.mix(1.0, colour, t.mix(t.mul(t.smooth(z, 0.02, 0.3), m["stars"] * 0.35), (0, 0, 0), milky), "ADD")
    if m.get("clouds"):
        drift = t.combine(t.mul(now, 0.0035), t.mul(now, 0.0012))
        for name, scale, amount in (("sky_skyrimcloudsupper01", 0.10, 1.0), ("sky_skyrimcloudsupper02", 0.17, 0.7)):
            uv = t.vec("ADD", t.vec("SCALE", plane, scale=scale), drift)
            a = t.image(image(name), uv)[1]
            lit = t.mix(t.mul(t.pow(towards, 6.0), 0.85), m["cloud_colour"], m["glow_colour"])
            colour = t.mix(t.mul(t.mul(a, t.smooth(z, 0.02, 0.25)), m["clouds"] * amount), colour, lit)
    if m.get("sun_disc"):
        colour = t.mix(t.mul(t.smooth(towards, 0.99985, 0.99995), 1.0), colour, m["sun_disc"], "ADD")
    bg = t.node("ShaderNodeBackground")
    t.link(colour, bg.inputs[0])
    camera = t.node("ShaderNodeLightPath").outputs["Is Camera Ray"]
    t.link(t.add(t.mul(camera, 1.0 - m["ambient"]), m["ambient"]), bg.inputs[1])
    w.node_tree.links.new(bg.outputs[0], out.inputs[0])

    sun = bpy.data.lights.new("Sun", "SUN")
    sun.energy, sun.color, sun.angle = m["sun_energy"], m["sun_colour"], math.radians(m.get("sun_angle", 1.2))
    obj = link(bpy.data.objects.new("Sun", sun))
    obj.rotation_euler = Vector(m["sun"]).to_track_quat("Z", "Y").to_euler()
    return w


# ---------------------------------------------------------------- land
def _positions(rows, cols):
    x = (X0 + cols / 32) * CELL
    y = (Y1 * 32 - 1 - rows) / 32 * CELL
    return np.meshgrid(x, y)


def _grid_faces(nr, nc):
    i = np.arange(nr * nc).reshape(nr, nc)
    return np.stack([i[:-1, :-1], i[1:, :-1], i[1:, 1:], i[:-1, 1:]], -1)


def terrain(area, fog, m):
    """Distant landscape, one point every 256 units, with a hole over `area` = (x0, x1, y0, y1): the cells of cells.py."""
    h = np.load(SCENE / "heights.npy")
    rows, cols = np.arange(1, h.shape[0], 2), np.arange(0, h.shape[1], 2)
    x, y = _positions(rows, cols)
    faces = _grid_faces(len(rows), len(cols))
    if area:
        x0, x1, y0, y1 = area
        faces[(Y1 - y1) * 16 - 1:(Y1 - y0) * 16 - 1, (x0 - X0) * 16:(x1 - X0) * 16] = -1
    faces = faces.reshape(-1, 4)
    far = link(mesh("Terrain far", np.stack([x, y, h[np.ix_(rows, cols)] * S], -1).reshape(-1, 3), faces[faces[:, 0] >= 0]))
    far.data.materials.append(terrain_material(fog, m))


def outside(x, y, area):
    """Which places, in scene units, the detailed cells do not cover."""
    if not area:
        return np.ones(len(x), bool)
    x0, x1, y0, y1 = (k * CELL for k in area)
    return ~((x >= x0) & (x < x1) & (y >= y0) & (y < y1))


def terrain_material(fog, m):
    mat, t, out = material("Terrain")
    geo = t.node("ShaderNodeNewGeometry")
    p, n = geo.outputs["Position"], geo.outputs["Normal"]
    x, y, z = t.xyz(p)
    atlas = image("terrain_colour")
    cols, rows = atlas.size[0] / 64, atlas.size[1] / 64
    u = t.div(t.sub(t.div(x, CELL), X0), cols)
    v = t.sub(1.0, t.div(t.sub(float(Y1), t.div(y, CELL)), rows))
    base = t.image(atlas, t.combine(u, v), "EXTEND", "Cubic")[0]

    nz = t.xyz(n)[2]
    hsv = t.node("ShaderNodeSeparateColor", mode="HSV")
    t.link(base, hsv.inputs[0])
    wobble = t.mul(t.sub(t.noise(p, 0.35, 5.0), 0.5), 0.35)
    snow = t.mul(t.smooth(t.add(t.lum(base), wobble), 0.13, 0.30), t.smooth(hsv.outputs[1], 0.42, 0.20))
    rock = t.smooth(t.add(nz, wobble), 0.80, 0.62)

    def ground(name, size):
        """Game ground texture, two scales to hide the tiling; returns its colour over its mean."""
        a = t.image(image(f"land_{name}"), t.vec("SCALE", p, scale=1 / (size * S)))[0]
        b = t.image(image(f"land_{name}"), t.vec("SCALE", p, scale=1 / (size * 3.7 * S)))[0]
        return t.mix(0.5, a, b)

    side = t.combine(t.add(x, t.mul(y, 0.7)), z)
    cliff_a = t.image(image("land_rocks01"), t.vec("SCALE", side, scale=1 / (900 * S)))[0]
    cliff_b = t.image(image("land_rocks01"), t.vec("SCALE", side, scale=1 / (3400 * S)))[0]
    cliff = t.mix(0.5, cliff_a, cliff_b)
    detail = t.mix(rock, ground("tundra01", 700), cliff)
    detail = t.mix(snow, detail, ground("snow01", 800))
    level = t.mix(snow, t.mix(rock, (0.085,) * 3, (0.10,) * 3), (0.42,) * 3)
    ratio = t.div(t.lum(detail), t.add(t.lum(level), 1e-3))
    ratio = t.math("MINIMUM", t.math("MAXIMUM", ratio, 0.35), 2.2)
    colour = t.mix(1.0, base, t.combine(ratio, ratio, ratio), "MULTIPLY")
    grade = t.node("ShaderNodeHueSaturation")
    grade.inputs["Saturation"].default_value = m.get("ground_saturation", 1.12)
    grade.inputs["Value"].default_value = m.get("ground_value", 1.25)
    t.link(colour, grade.inputs["Color"])
    macro = t.noise(p, 0.12, 8.0, 0.62)
    bump = t.bump(t.add(t.mul(t.lum(detail), 1.0), t.mul(macro, 1.4)), 0.55, 1.2)
    rough = t.sub(0.95, t.mul(snow, 0.35))
    out(t.group(fog, Shader=t.principled(grade.outputs[0], rough, bump, Specular_IOR_Level=0.25)))
    return mat


def water(fog, m):
    level = np.load(SCENE / "water.npy")
    h = np.load(SCENE / "heights.npy")
    low = h.reshape(level.shape[0], 32, level.shape[1], 32).min((1, 3))
    r, c = np.nonzero(low < level)
    x, y, z = (X0 + c) * CELL, (Y1 - 1 - r) * CELL, level[r, c] * S
    quad = np.stack([np.stack([x + dx * CELL, y + dy * CELL, z], -1) for dx, dy in ((0, 0), (1, 0), (1, 1), (0, 1))], 1)
    far, low = 30000.0, -14000 * S - 0.4  # the sea goes on past the edges of the game's world
    quad = np.concatenate([quad, [[(-far, -far, low), (far, -far, low), (far, far, low), (-far, far, low)]]])
    o = link(mesh("Water", quad.reshape(-1, 3), np.arange(len(quad) * 4).reshape(-1, 4), smooth=False))
    mat, t, out = material("Water")
    p = t.node("ShaderNodeNewGeometry").outputs["Position"]
    now = clock(t, FPS)
    ripple = 0.0
    for size, speed, weight in ((520, 0.030, 0.5), (1500, 0.016, 0.8), (190, 0.05, 0.25)):
        uv = t.vec("ADD", t.vec("SCALE", p, scale=1 / (size * S)), t.combine(t.mul(now, speed), t.mul(now, -speed * 0.6)))
        ripple = t.add(ripple, t.mul(t.lum(t.image(image("water_n", False), uv)[0]), weight))
    dist = t.node("ShaderNodeCameraData").outputs["View Distance"]
    bump = t.bump(ripple, t.mul(t.smooth(dist, 900.0, 30.0), m.get("ripple", 0.22)), 0.5)
    out(t.group(fog, Shader=t.principled(m["water"], 0.07, bump, IOR=1.33)))
    o.data.materials.append(mat)


def objects(area, fog, m):
    """Buildings with the atlas of the distant objects, rocks with the game's repeating mountain texture."""
    for name in ("atlas", "rock"):
        d = np.load(SCENE / f"objects_{name}.npz")
        uv = d["uv"].copy()
        uv[:, 1] = 1 - uv[:, 1]
        rock = name == "rock"
        v = d["v"] * S
        centre = v[d["t"]].mean(1)
        o = link(mesh(f"Distant {name}", v, d["t"][outside(centre[:, 0], centre[:, 1], area)], uv, smooth=rock))
        mat, t, out = material(f"Distant {name}")
        uvm = t.node("ShaderNodeUVMap").outputs[0]
        geo = t.node("ShaderNodeNewGeometry")
        p = geo.outputs["Position"]
        grit = t.noise(p, 1.6, 6.0, 0.65)
        colour = t.image(image("rock" if rock else "objects"), uvm)[0]
        if rock:
            near = t.image(image("rock"), t.vec("SCALE", uvm, scale=4.3))[0]  # the LOD stretches it: a finer octave
            colour = t.mix(0.45, colour, near)
            shade = t.add(0.42, t.mul(grit, 0.62))
            normal = t.bump(t.add(t.lum(colour), t.mul(grit, 0.25)), 0.7, 0.6)
        else:
            shade = t.add(0.65, t.mul(grit, 1.05))
            normal = t.bump(t.add(t.lum(colour), t.mul(grit, 0.3)), 0.5, 0.3)
        colour = t.mix(1.0, colour, t.combine(shade, shade, shade), "MULTIPLY")
        # Snow settles on them in the snowy land, where the terrain under them is white.
        atlas = image("terrain_colour")
        x, y, _ = t.xyz(p)
        u = t.div(t.sub(t.div(x, CELL), X0), atlas.size[0] / 64)
        v = t.sub(1.0, t.div(t.sub(float(Y1), t.div(y, CELL)), atlas.size[1] / 64))
        under = t.image(atlas, t.combine(u, v), "EXTEND")[0]
        white = t.mul(t.smooth(t.lum(under), 0.16, 0.30),
                      t.smooth(t.add(t.xyz(geo.outputs["Normal"])[2], t.mul(grit, 0.4)), 0.62, 0.86))
        colour = t.mix(white, colour, t.mix(1.0, under, (1.3, 1.3, 1.3), "MULTIPLY"))
        out(t.group(fog, Shader=t.principled(colour, 0.9, normal, Specular_IOR_Level=0.2)))
        o.data.materials.append(mat)


def trees(area, fog, m):
    """Every distant tree of the game: crossed billboards of its tree LOD atlas, instanced at their positions."""
    d = np.load(SCENE / "trees.npz")
    protos = bpy.data.collections.new("Tree types")
    mat, t, out = material("Trees")
    uvm = t.node("ShaderNodeUVMap").outputs[0]
    colour, alpha = t.image(image("trees"), uvm)
    geo = t.node("ShaderNodeNewGeometry")
    local = t.node("ShaderNodeTexCoord").outputs["Object"]
    lx, ly, lz = t.xyz(local)
    outward = t.vec("NORMALIZE", t.combine(lx, ly, t.add(t.mul(lz, 0.06), 0.9)))
    turn = t.node("ShaderNodeVectorTransform", vector_type="NORMAL", convert_from="OBJECT", convert_to="WORLD")
    t.link(outward, turn.inputs[0])
    vary = t.node("ShaderNodeObjectInfo").outputs["Random"]
    shade = t.add(0.75, t.mul(vary, 0.6))
    shade = t.mul(shade, t.add(0.45, t.mul(t.smooth(lz, 0.0, 9.0), 0.75)))
    colour = t.mix(1.0, colour, t.combine(shade, shade, shade), "MULTIPLY")
    body = t.principled(colour, 0.95, turn.outputs[0], Specular_IOR_Level=0.1)
    cut = t.math("GREATER_THAN", alpha, 0.42)
    out(t.mix_shader(cut, t.transparent(), t.group(fog, Shader=body)))
    mat.surface_render_method = "DITHERED"
    index = {}
    for i, (kind, w, h, u0, v0, u1, v1) in enumerate(d["kinds"]):
        index[int(kind)] = i
        w, h = w * S / 2, h * S
        verts, faces, uv = [], [], []
        for a in (0, 60, 120):
            c, s = math.cos(math.radians(a)) * w, math.sin(math.radians(a)) * w
            n = len(verts)
            verts += [(-c, -s, 0), (c, s, 0), (c, s, h), (-c, -s, h)]
            uv += [(u0, 1 - v1), (u1, 1 - v1), (u1, 1 - v0), (u0, 1 - v0)]
            faces.append((n, n + 1, n + 2, n + 3))
        o = mesh(f"tree_{i:02}", np.array(verts), np.array(faces), np.array(uv), smooth=False)
        o.data.materials.append(mat)
        protos.objects.link(o)

    a = d["trees"]
    a = a[outside(a[:, 1] * S, a[:, 2] * S, area)]
    pts = bpy.data.meshes.new("Forest")
    pts.vertices.add(len(a))
    pts.vertices.foreach_set("co", (a[:, 1:4] * S).astype(np.float32).ravel())
    for name, kind, values in (("kind", "INT", [index[int(k)] for k in a[:, 0]]), ("rot", "FLOAT", a[:, 4]),
                               ("size", "FLOAT", a[:, 5])):
        pts.attributes.new(name, kind, "POINT").data.foreach_set("value", np.asarray(values, "i" if kind == "INT" else "f"))
    forest = link(bpy.data.objects.new("Forest", pts))
    g = bpy.data.node_groups.new("Forest", "GeometryNodeTree")
    g.interface.new_socket("Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    g.interface.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    t = Tree(g)
    gin, gout = t.node("NodeGroupInput"), t.node("NodeGroupOutput")

    def attribute(name, kind):
        n = t.node("GeometryNodeInputNamedAttribute", data_type=kind)
        n.inputs["Name"].default_value = name
        return n.outputs["Attribute"]

    info = t.node("GeometryNodeCollectionInfo")
    info.inputs["Collection"].default_value = protos
    info.inputs["Separate Children"].default_value = True
    info.inputs["Reset Children"].default_value = True
    inst = t.node("GeometryNodeInstanceOnPoints")
    g.links.new(gin.outputs[0], inst.inputs["Points"])
    g.links.new(info.outputs[0], inst.inputs["Instance"])
    inst.inputs["Pick Instance"].default_value = True
    g.links.new(attribute("kind", "INT"), inst.inputs["Instance Index"])
    g.links.new(t.combine(0.0, 0.0, attribute("rot", "FLOAT")), inst.inputs["Rotation"])
    g.links.new(attribute("size", "FLOAT"), inst.inputs["Scale"])
    g.links.new(inst.outputs[0], gout.inputs[0])
    forest.modifiers.new("Forest", "NODES").node_group = g


# ---------------------------------------------------------------- Skyshards
GLOW = 11  # watts, for a Skyshard of the strength 1


def aurora(m, curtains):
    """Northern lights: wavy curtains wearing the game's aurora streaks. Each curtain: azimuth, span, distance, base,
    height (degrees and world units), colour, strength."""
    for i, (az, span, dist, base, height, colour, strength) in enumerate(curtains):
        n = 240
        k = np.linspace(0, 1, n)
        a = np.radians(az + span * (k - 0.5))
        r = dist * (1 + 0.16 * np.sin(k * 11 + i * 1.7) + 0.07 * np.sin(k * 29 + i))
        x, y = np.sin(a) * r, np.cos(a) * r
        lift = base + dist * 0.025 * np.sin(k * 7 + i * 2.1)
        verts = np.concatenate([np.stack([x, y, lift], -1), np.stack([x * 1.05, y * 1.05, lift + height], -1)])
        faces = np.stack([np.arange(n - 1), np.arange(1, n), np.arange(n + 1, 2 * n), np.arange(n, 2 * n - 1)], -1)
        uv = np.concatenate([np.stack([k * span / 26, np.zeros(n)], -1), np.stack([k * span / 26, np.ones(n)], -1)])
        o = link(mesh(f"Aurora {i}", verts, faces, uv))
        mat, t, out = material(f"Aurora {i}")
        u, v, _ = t.xyz(t.node("ShaderNodeUVMap").outputs[0])
        now = clock(t, FPS)
        su = t.add(u, t.mul(now, 0.006 * (1 if i % 2 else -1)))
        a1 = t.image(image("sky_skyrimaurorastreak01"), t.combine(su, t.add(t.mul(v, 0.72), 0.14)), "REPEAT")[1]
        a2 = t.image(image("sky_skyrimaurorastreak02"), t.combine(t.add(t.mul(su, 1.7), 0.3), t.add(t.mul(v, 0.72), 0.12)))[1]
        ends = t.mul(t.smooth(u, 0.0, span / 26 * 0.22), t.smooth(u, span / 26, span / 26 * 0.78))
        tall = t.mul(t.math("POWER", t.smooth(v, 0.0, 0.42), 1.6), t.smooth(v, 1.0, 0.30))
        wave = t.mul(t.smooth(t.noise(t.combine(t.mul(u, 1.3), 0.0), 1.0, 3.0, w=t.mul(now, 0.10)), 0.30, 0.68), 1.25)
        power = t.mul(t.mul(t.mul(t.add(t.mul(a1, 0.8), t.mul(a2, 0.9)), ends), tall), wave)
        tint = t.mix(t.smooth(v, 0.15, 0.85), colour, (0.30, 0.10, 0.55))
        out(t.add_shader(t.emission(tint, t.mul(power, strength)), t.transparent()))
        mat.surface_render_method = "BLENDED"
        o.data.materials.append(mat)
        o.visible_shadow = False
        c = o.constraints.new("COPY_LOCATION")
        c.target = bpy.context.scene.camera
        c.use_z = False


def crystals(refs, fog, power=1.0, absorbed_at=None):
    """The Skyshard of Deadmano's mod, from its own mesh and textures: an inner glow seen through the facets, bright
    veins, and the additive shell of its effect shader. `refs`: its references in the plugin (gameworld.py)."""
    d = np.load(meshes.cache_path("Deadmano/Skyshards/Skyshard.nif"))
    for i, shape in enumerate(json.loads(str(d["shapes"]))):
        part = shape["name"]
        uv = d[f"uv{i}"].copy()
        uv[:, 1] = 1 - uv[:, 1]
        proto = mesh(part, d[f"v{i}"] * S, d[f"t{i}"], uv, smooth=False)
        mat, t, out = material(part)
        uvm = t.node("ShaderNodeUVMap").outputs[0]
        geo = t.node("ShaderNodeNewGeometry")
        now = clock(t, FPS)
        life = 1.0
        if absorbed_at is not None:  # the light goes out when the Skyshard is absorbed
            life = t.add(0.03, t.mul(0.97, t.smooth(now, absorbed_at + 0.9, absorbed_at)))
        facing = t.node("ShaderNodeLayerWeight")
        facing.inputs["Blend"].default_value = 0.35
        if part == "SkyshardBase":
            look = t.node("ShaderNodeVectorTransform", vector_type="VECTOR", convert_from="WORLD", convert_to="OBJECT")
            t.link(geo.outputs["Incoming"], look.inputs[0])
            depth = t.vec("SCALE", look.outputs[0], scale=0.16)
            inner = t.image(image("shard_b"), t.vec("ADD", t.vec("SCALE", uvm, scale=1.15), depth))[0]
            deep = t.image(image("shard_b"), t.vec("ADD", t.vec("SCALE", uvm, scale=0.6), t.vec("SCALE", depth, scale=2.4)))[0]
            veins = t.math("SUBTRACT", 1.0, t.xyz(t.image(image("shard_n", False), uvm)[0])[2], clamp=True)
            glow = t.image(image("shard_g"), uvm)[0]
            beat = t.add(1.0, t.mul(t.math("SINE", t.mul(now, 2.3)), 0.12))
            light = t.mix(1.0, t.mix(1.0, inner, (0.10, 0.42, 1.0), "MULTIPLY"),
                          t.mix(1.0, deep, (0.02, 0.16, 0.55), "MULTIPLY"), "ADD")
            light = t.mix(1.0, light, t.mix(1.0, glow, (0.10, 0.10, 0.16), "MULTIPLY"), "ADD")
            light = t.mix(1.0, light, t.mix(t.mul(veins, 2.2), (0, 0, 0), (0.35, 0.80, 1.0)), "ADD")
            normal = t.node("ShaderNodeNormalMap")
            t.link(t.image(image("shard_n", False), uvm)[0], normal.inputs["Color"])
            normal.inputs["Strength"].default_value = 0.8
            body = t.principled(t.mix(0.75, t.image(image("shard_d"), uvm)[0], (0.01, 0.05, 0.16)), 0.10,
                                normal.outputs[0], IOR=1.6)
            shader = t.add_shader(body, t.emission(light, t.mul(t.mul(beat, life), 1.5 * power)))
            out(t.group(fog, Shader=shader))
        else:
            u, v, _ = t.xyz(uvm)
            fx = t.lum(t.image(image("shard_fx"), t.combine(t.add(u, t.mul(now, 0.05)), t.add(v, t.mul(now, 0.02))))[0])
            rim = t.pow(facing.outputs["Facing"], 2.2)
            glowing = t.mul(t.mul(t.add(t.mul(fx, 1.6), t.mul(rim, 0.55)), life), 0.9 * power)
            out(t.add_shader(t.emission((0.12, 0.55, 1.0), glowing), t.transparent()))
            mat.surface_render_method = "BLENDED"
        proto.data.materials.append(mat)
        for ref, turn in zip(refs, gameworld.rotation(refs["r"])):
            o = link(bpy.data.objects.new(part, proto.data))
            m = Matrix((turn * float(ref["scale"])).tolist()).to_4x4()
            m.translation = [float(v) * S for v in ref["p"]]
            o.matrix_world = m
            o.visible_shadow = part == "SkyshardBase"
    for ref in refs:  # its glow on the ground around it
        glow = bpy.data.lights.new("Skyshard", "POINT")
        glow.color, glow.energy, glow.shadow_soft_size, glow.use_shadow = (0.12, 0.45, 1.0), GLOW * power, 12 * S, False
        glow.use_custom_distance, glow.cutoff_distance = True, 220 * S
        if absorbed_at is not None:
            glow.keyframe_insert("energy", frame=absorbed_at * FPS)
            glow.energy = 0
            glow.keyframe_insert("energy", frame=(absorbed_at + 0.9) * FPS)
        link(bpy.data.objects.new("Skyshard", glow)).location = [float(v + d) * S for v, d in zip(ref["p"], (0, 0, 26))]
