"""Renders a shot of shots.py.

    avt blender --background --python-exit-code 1 --python tools/video/blender/render.py -- SHOT [options]
      --frames 0,90,180     only these frames (default: all)       --part 1/3   one frame out of three, for parallel runs
      --scale 0.5           fraction of 1920x804                   --samples 24 --clearance

A run stops by itself, with the exit code 3, when Skyrim starts; launched again, it goes on with the missing frames.
Frames go to work/video/frames/SHOT/. --clearance renders nothing: it prints how far the camera passes from the ground,
the rocks, the buildings and the trees.
"""
import argparse
import subprocess
import sys
import time
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, str(Path(__file__).resolve().parent))
import flight  # noqa: E402
import world  # noqa: E402
from shots import AURORA, SHOTS  # noqa: E402
from scene import CELL, FPS, ROOT, S, SCENE, SIZE, Y1, X0  # noqa: E402

GAME, PAUSED = "SkyrimSE.exe", 3  # the graphics card goes to the game first: exit code when it runs


def camera(shot):
    data = bpy.data.cameras.new("Camera")
    data.lens, data.sensor_width = shot["lens"], flight.SENSOR
    data.clip_start, data.clip_end = 0.1, 40000
    cam = world.link(bpy.data.objects.new("Camera", data))
    bpy.context.scene.camera = cam
    cam.rotation_mode = "QUATERNION"
    if shot.get("orbit"):
        data.dof.use_dof, data.dof.aperture_fstop = True, 1.2
    previous = None
    for f, (eye, aim) in enumerate(zip(*(map(Vector, a.tolist()) for a in flight.camera(shot)))):
        q = (aim - eye).to_track_quat("-Z", "Y")
        if previous and previous.dot(q) < 0:
            q.negate()
        previous = q
        cam.location, cam.rotation_quaternion = eye, q
        cam.keyframe_insert("location", frame=f)
        cam.keyframe_insert("rotation_quaternion", frame=f)
        if shot.get("orbit"):
            data.dof.focus_distance = (eye - Vector((0, 0, 0.35))).length - 0.1
            data.dof.keyframe_insert("focus_distance", frame=f)
    return cam


def clearance(shot, cam):
    """Distance from the camera to the ground, the rocks and buildings, and the trees, in game units, every half second."""
    eyes = [bpy.context.scene.frame_set(f) or cam.matrix_world.translation.copy() for f in range(0, flight.length(shot), FPS // 2)]
    heights = np.load(SCENE / "heights.npy")
    box = np.array(eyes)
    low, high = box.min(0) - 30, box.max(0) + 30
    trees = []
    for name in ("atlas", "rock"):
        d = np.load(SCENE / f"objects_{name}.npz")
        v = d["v"] * S
        near = ((v > low) & (v < high)).all(1)
        faces = d["t"][near[d["t"]].any(1)]
        if len(faces):
            used, index = np.unique(faces, return_inverse=True)
            trees.append(BVHTree.FromPolygons([Vector(q) for q in v[used].tolist()], index.reshape(-1, 3).tolist()))
    forest = np.load(SCENE / "trees.npz")["trees"][:, 1:4] * S
    print("second: above ground, to a building, to a rock, to a tree")
    for i, e in enumerate(eyes):
        r = min(round(Y1 * 32 - 1 - e.y / CELL * 32), heights.shape[0] - 1)
        c = round((e.x / CELL - X0) * 32)
        ground = (e.z - heights[r, c] * S) / S
        solid = [t.find_nearest(e, 30)[3] for t in trees]
        wood = np.hypot(*(forest[:, :2] - np.array(e)[:2]).T)
        wood = wood[np.abs(forest[:, 2] - e.z) < 14].min(initial=99) / S
        print(f"{i / 2:5.1f}: {ground:7.0f}", *(f"{d / S:7.0f}" if d else "      -" for d in solid), f"{wood:7.0f}")


def bloom():
    """Compositor: the glare of bright things, as the eye and a lens give it."""
    tree = bpy.data.node_groups.new("Film", "CompositorNodeTree")
    tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    bpy.context.scene.compositing_node_group = tree
    picture, glare, out = (tree.nodes.new(k) for k in ("CompositorNodeRLayers", "CompositorNodeGlare", "NodeGroupOutput"))
    for name, value in (("Type", "Bloom"), ("Quality", "High"), ("Threshold", 1.0), ("Smoothness", 0.4),
                        ("Strength", 0.35), ("Size", 0.7)):
        glare.inputs[name].default_value = value
    tree.links.new(picture.outputs["Image"], glare.inputs["Image"])
    tree.links.new(glare.outputs["Image"], out.inputs[0])


def game_runs():
    r = subprocess.run(["tasklist", "/FI", f"IMAGENAME eq {GAME}", "/NH"], capture_output=True)
    return GAME.lower().encode() in r.stdout.lower()


def setup(args):
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = SIZE
    sc.render.resolution_percentage = round(args.scale * 100)
    sc.render.fps = FPS
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.compression = 10
    sc.eevee.taa_render_samples = args.samples
    sc.eevee.use_raytracing = True
    sc.eevee.use_shadows = True
    sc.eevee.shadow_pool_size = "1024"
    sc.eevee.shadow_resolution_scale = 0.6
    sc.render.use_motion_blur, sc.render.motion_blur_shutter, sc.eevee.motion_blur_steps = True, 0.5, 1
    bloom()
    sc.view_settings.view_transform = "AgX"
    sc.view_settings.look = "AgX - Medium High Contrast"


def build(shot):
    cam = camera(shot)
    if shot.get("orbit"):
        world.studio()
        return cam
    m = shot["mood"]
    fog = world.atmosphere_group(m)
    world.sky(m)
    world.terrain(shot["near"], fog, m)
    world.water(fog, m)
    world.objects(fog, m)
    world.trees(fog, m)
    if shot.get("shard"):
        place, absorbed = shot["shard"]
        x, y, z = place["x"] * S, place["y"] * S, place["z"] * S
        world.crystals([(x, y, z, 30)], fog, 1.1, absorbed)
        world.halo((x, y, z + 0.3), 2.4, (0.06, 0.34, 1.0), 0.30, absorbed)
        world.point_light((x, y, z + 0.9), (0.12, 0.5, 1.0), 110, 0.4, absorbed)
    if shot.get("beams"):
        world.beams(m, **shot["beams"])
    if shot.get("aurora"):
        world.aurora(m, AURORA)
    bpy.context.scene.view_settings.exposure = shot.get("exposure", 0.0)
    return cam


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("shot", choices=SHOTS)
    ap.add_argument("--frames")
    ap.add_argument("--part", default="1/1")
    ap.add_argument("--scale", type=float, default=1.0)
    ap.add_argument("--samples", type=int, default=24)
    ap.add_argument("--clearance", action="store_true")
    ap.add_argument("--out", default="frames")
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    shot = SHOTS[args.shot]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    setup(args)
    if args.clearance:
        clearance(shot, camera(shot))
        return
    t = time.time()
    build(shot)
    print(f"built in {time.time() - t:.1f} s", flush=True)
    part, parts = map(int, args.part.split("/"))
    frames = [int(f) for f in args.frames.split(",")] if args.frames else range(part - 1, flight.length(shot), parts)
    out = ROOT / "work" / "video" / args.out / args.shot
    out.mkdir(parents=True, exist_ok=True)
    sc = bpy.context.scene
    checked = 0.0
    for f in frames:
        path = out / f"f{f:04}.png"
        if path.exists() and not args.frames:  # a run stopped half way goes on where it was
            continue
        if time.time() - checked > 3:
            if game_runs():
                print(f"{GAME} runs: stopped before frame {f}", flush=True)
                sys.exit(PAUSED)
            checked = time.time()
        t = time.time()
        sc.frame_set(f)
        partial = out / f"part-{f:04}.png"  # renamed once whole, so that an interruption leaves no broken frame
        sc.render.filepath = str(partial)
        bpy.ops.render.render(write_still=True)
        partial.replace(path)
        print(f"frame {f}: {time.time() - t:.1f} s", flush=True)


main()
