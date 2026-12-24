"""Renders a shot of shots.py.

    avt blender --background --python-exit-code 1 --python tools/video/blender/render.py -- SHOT [options]
      --frames 0,90,180     only these frames (default: all)       --part 1/3   one frame out of three, for parallel runs
      --scale 0.5           fraction of 1920x804                   --samples 24 --clearance

A run stops by itself, with the exit code 3, when Skyrim starts; launched again, it goes on with the missing frames.
Frames go to work/video/frames/SHOT/. --clearance renders nothing: every half second, it prints how far the camera is
from the nearest surface of the scene, and what stands between it and the Skyshard of the shot.
"""
import argparse
import subprocess
import sys
import time
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

sys.path[:0] = [str(Path(__file__).resolve().parent), str(Path(__file__).resolve().parents[1])]
import gameworld  # noqa: E402
import cells  # noqa: E402
import flight  # noqa: E402
import grass  # noqa: E402
import world  # noqa: E402
from shots import AURORA, SHOTS  # noqa: E402
from scene import FPS, ROOT, S, SIZE  # noqa: E402

GAME, PAUSED = "SkyrimSE.exe", 3  # the graphics card goes to the game first: exit code when it runs


def camera(shot):
    data = bpy.data.cameras.new("Camera")
    data.lens, data.sensor_width = shot["lens"], flight.SENSOR
    data.clip_start, data.clip_end = 0.1, 40000
    cam = world.link(bpy.data.objects.new("Camera", data))
    bpy.context.scene.camera = cam
    cam.rotation_mode = "QUATERNION"
    previous = None
    for f, (eye, aim) in enumerate(zip(*(map(Vector, a.tolist()) for a in flight.camera(shot)))):
        q = (aim - eye).to_track_quat("-Z", "Y")
        if previous and previous.dot(q) < 0:
            q.negate()
        previous = q
        cam.location, cam.rotation_quaternion = eye, q
        cam.keyframe_insert("location", frame=f)
        cam.keyframe_insert("rotation_quaternion", frame=f)
    return cam


def clearance(shot):
    """Distance from the camera to the nearest surface, in game units, and what hides the Skyshard."""
    sc = bpy.context.scene
    graph = bpy.context.evaluated_depsgraph_get()
    turn = [Vector((np.sin(a) * np.cos(e), np.cos(a) * np.cos(e), np.sin(e)))
            for e in np.radians((-90, -45, 0, 45, 90)) for a in np.radians(range(0, 360, 30))]
    goal = Vector([shot["about"][k] * S for k in "xyz"]) + Vector((0, 0, 30 * S))
    eyes, _ = flight.camera(shot)
    for f in range(0, len(eyes), FPS // 2):
        eye = Vector(eyes[f].tolist())
        near = min(((hit[1] - eye).length / S, hit[4].name) for hit in (sc.ray_cast(graph, eye, d, distance=20.0) for d in turn)
                   if hit[0])
        ahead = goal - eye
        hit = sc.ray_cast(graph, eye, ahead.normalized(), distance=ahead.length - 0.35)
        print(f"{f / FPS:5.1f} s: {near[0]:6.0f} units from {near[1][:34]:36} Skyshard {ahead.length / S:5.0f} away,",
              f"behind {hit[4].name[:34]}" if hit[0] else "in sight", flush=True)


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
    bpy.context.preferences.system.gl_texture_limit = args.textures  # the scenes of the towns fill the graphics card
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
    camera(shot)
    m, area = shot["mood"], shot.get("area")
    fog = world.atmosphere_group(m)
    world.sky(m)
    world.terrain(area, fog, m)
    world.water(fog, m)
    world.objects(cells.around(area), fog, m)
    world.trees(area, fog, m)
    if area:
        materials, land = cells.Materials(fog, m), cells.Land()
        land.build(area, materials, world.link)
        refs = gameworld.references()
        refs = refs[refs["world"] == 0]
        objects = cells.Objects(materials, world.link)
        objects.place(refs, area)
        grass.grow(land, area, flight.camera(shot)[0][::FPS // 2], materials, world.link)
        crystals = refs[(refs["base"] == objects.crystal) & cells.inside(refs["p"], area)]
        mine = np.linalg.norm(crystals["p"] - [shot["about"][k] for k in "xyz"], axis=1) < 1
        assert mine.sum() == 1
        world.crystals(crystals[~mine], fog, m.get("crystal", 0.35))
        world.crystals(crystals[mine], fog, m.get("crystal", 0.35), shot.get("absorbed"))
    if shot.get("aurora"):
        world.aurora(m, AURORA)
    bpy.context.scene.view_settings.exposure = shot.get("exposure", 0.0)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("shot", choices=SHOTS)
    ap.add_argument("--frames")
    ap.add_argument("--part", default="1/1")
    ap.add_argument("--scale", type=float, default=1.0)
    ap.add_argument("--samples", type=int, default=24)
    ap.add_argument("--textures", default="CLAMP_OFF")
    ap.add_argument("--clearance", action="store_true")
    ap.add_argument("--out", default="frames")
    args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    shot = SHOTS[args.shot]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    setup(args)
    t = time.time()
    build(shot)
    print(f"built in {time.time() - t:.1f} s", flush=True)
    if args.clearance and shot.get("about"):
        clearance(shot)
    part, parts = map(int, args.part.split("/"))
    frames = [] if args.clearance and not args.frames else [int(f) for f in args.frames.split(",")] if args.frames else range(part - 1, flight.length(shot), parts)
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
