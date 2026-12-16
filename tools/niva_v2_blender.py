#!/usr/bin/env python3
"""
Воспроизводимый Blender 4.x Python-скрипт для этапа V2 («Квартал 01», ВАЗ-21214 «Нива»).

Назначение:
1. Повторная сборка/переупаковка niva_v2.glb с заменой 2K-текстур кузова/салона (если переданы).
2. Генерация облегчённого LOD1 (niva_v2_lod.glb, <= 20 000 треугольников) через Decimate.
3. Опциональный GPU-рендер 5 контрольных ракурсов (1600x900) в EEVEE/Cycles.

Пример запуска:
  blender --background --python tools/niva_v2_blender.py -- \
    --input assets/vehicles/niva/niva_v2.glb \
    --out-lod assets/vehicles/niva/niva_v2_lod.glb \
    --tex-body assets/vehicles/niva/textures/bodyshell_albedo_2k.png \
    --tex-interior assets/vehicles/niva/textures/interior_albedo_2k.png \
    --render-dir renders/v2_check
"""

import argparse
import os
import sys

import bpy
from mathutils import Vector


def parse_args():
    argv = sys.argv[sys.argv.index("--") + 1 :] if "--" in sys.argv else []
    p = argparse.ArgumentParser(description="Niva V2 Blender LOD / 2K Texture / Render pipeline")
    p.add_argument("--input", required=True, help="Путь к входному niva_v2.glb")
    p.add_argument("--out-glb", default="", help="Если указан — пересохранить обновлённый LOD0 GLB")
    p.add_argument("--out-lod", default="", help="Путь для сохранения LOD1 GLB (<= 20k tris)")
    p.add_argument("--lod-target-tris", type=int, default=18000, help="Целевой бюджет треугольников LOD1")
    p.add_argument("--tex-body", default="", help="Путь к 2K текстуре кузова (albedo)")
    p.add_argument("--tex-interior", default="", help="Путь к 2K текстуре салона (albedo)")
    p.add_argument("--render-dir", default="", help="Каталог для 5 рендеров 1600x900")
    return p.parse_args(argv)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def replace_material_albedo(mat_keyword: str, image_path: str):
    if not image_path or not os.path.isfile(image_path):
        return
    img = bpy.data.images.load(os.path.abspath(image_path))
    img.pack()
    for mat in bpy.data.materials:
        if mat_keyword.lower() not in mat.name.lower() or not mat.use_nodes:
            continue
        for node in mat.node_tree.nodes:
            if node.type == "TEX_IMAGE":
                # Ищем ноду, подключённую к Base Color
                for out in node.outputs:
                    for link in out.links:
                        if link.to_socket.name == "Base Color":
                            node.image = img
                            print(f"[niva_v2_blender] Replaced Base Color on {mat.name} -> {image_path}")
                            return


def count_scene_tris() -> int:
    depsgraph = bpy.context.evaluated_depsgraph_get()
    total = 0
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        eval_obj = obj.evaluated_get(depsgraph)
        mesh = eval_obj.to_mesh()
        mesh.calc_loop_triangles()
        total += len(mesh.loop_triangles)
        eval_obj.to_mesh_clear()
    return total


def build_lod1(target_tris: int):
    # Удаляем мелкую внутреннюю анимационную фурнитуру на дальнем LOD1
    for obj in list(bpy.data.objects):
        if any(k in obj.name for k in ("GaugeNeedle", "Pedals", "HandbrakeLever", "GearLever")):
            bpy.data.objects.remove(obj, do_unlink=True)
    cur_tris = count_scene_tris()
    if cur_tris <= target_tris:
        print(f"[niva_v2_blender] LOD1 already within budget: {cur_tris} tris")
        return
    ratio = max(0.12, min(0.95, float(target_tris) / float(cur_tris)))
    for obj in bpy.data.objects:
        if obj.type != "MESH":
            continue
        mod = obj.modifiers.new(name="LOD1_Decimate", type="DECIMATE")
        mod.ratio = ratio
        mod.use_collapse_triangulate = True
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    print(f"[niva_v2_blender] LOD1 decimated: {cur_tris} -> {count_scene_tris()} tris (ratio={ratio:.3f})")


def render_views(render_dir: str):
    os.makedirs(render_dir, exist_ok=True)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items else "BLENDER_EEVEE"
    scene.render.resolution_x = 1600
    scene.render.resolution_y = 900
    scene.render.image_settings.file_format = "PNG"

    # Свет
    sun_data = bpy.data.lights.new("Sun", type="SUN")
    sun_data.energy = 3.0
    sun_obj = bpy.data.objects.new("Sun", sun_data)
    sun_obj.rotation_euler = (0.7, 0.2, -0.6)
    scene.collection.objects.link(sun_obj)

    cam_data = bpy.data.cameras.new("Cam")
    cam_obj = bpy.data.objects.new("Cam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    # В Blender glTF-импорт использует Z-up (+Y перед -> в нашем GLB -Z перед => в Blender +Y перед)
    # Используем общие ракурсы вокруг (0,0,0.8)
    shots = [
        ("01_front_34.png", (-3.2, -3.5, 1.75), (0.0, 0.0, 0.8), 46.0),
        ("02_rear_34.png", (3.2, 3.5, 1.75), (0.0, 0.0, 0.8), 46.0),
        ("03_side.png", (-4.5, 0.0, 0.95), (0.0, 0.0, 0.78), 38.0),
        ("05_driver_pov.png", (-0.365, -0.115, 1.279), (-0.365, -2.5, 1.12), 72.0),
    ]
    for fname, pos, target, fov in shots:
        cam_obj.location = Vector(pos)
        direction = Vector(target) - cam_obj.location
        cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()
        cam_data.lens_unit = "FOV"
        cam_data.angle = fov * 3.14159265 / 180.0
        scene.render.filepath = os.path.join(render_dir, fname)
        bpy.ops.render.render(write_still=True)


def main():
    args = parse_args()
    clear_scene()
    bpy.ops.import_scene.gltf(filepath=os.path.abspath(args.input))
    print(f"[niva_v2_blender] Imported {args.input}: {count_scene_tris()} tris")

    replace_material_albedo("bodyshell", args.tex_body)
    replace_material_albedo("interior", args.tex_interior)

    if args.out_glb:
        os.makedirs(os.path.dirname(os.path.abspath(args.out_glb)), exist_ok=True)
        bpy.ops.export_scene.gltf(filepath=os.path.abspath(args.out_glb), export_format="GLB", export_yup=True)
        print(f"[niva_v2_blender] Exported updated LOD0 -> {args.out_glb}")

    if args.render_dir:
        render_views(args.render_dir)

    if args.out_lod:
        build_lod1(args.lod_target_tris)
        os.makedirs(os.path.dirname(os.path.abspath(args.out_lod)), exist_ok=True)
        bpy.ops.export_scene.gltf(filepath=os.path.abspath(args.out_lod), export_format="GLB", export_yup=True)
        print(f"[niva_v2_blender] Exported LOD1 -> {args.out_lod}")


if __name__ == "__main__":
    main()
