using System;
using System.Collections.Generic;
using Kvartal.School.Fracture.Spike;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Kvartal.School.Fracture.SpikeRayFire
{
    // Временный кузов. Вся геометрия, кроме пола и корпуса машины, декоративная.
    internal sealed class CarCourse : IDisposable
    {
        readonly List<Material> palette = new List<Material>();
        readonly List<Transform> wheels = new List<Transform>();
        readonly Material clay, clayInterior, surface;
        public Material WallMaterial => clay;
        public string SurfaceShader => surface.shader.name;

        static bool Supported(Material material) =>
            material && material.shader && material.shader.isSupported &&
            material.shader.name != "Hidden/InternalErrorShader";

        public CarCourse(Transform world, Transform car, Material lit, Material unlit)
        {
            var ground = world.Find("SpikeGround");
            // Prefer a scene-referenced URP Lit material, not the runtime primitive's
            // default (it can be stripped/incompatible and appears magenta).
            surface = Supported(lit) ? lit : Supported(unlit) ? unlit : null;
            if (!surface)
                throw new InvalidOperationException("Neither serialized URP surface shader is supported. Check the build's material references.");
            Material road = Paint(0x414B54), stripe = Paint(0xF2EAD3), amber = Paint(0xFFA122);
            Material blue = Paint(0x187A9D), glass = Paint(0x152F43), rubber = Paint(0x15191D);
            Material steel = Paint(0xA8B5B9), tail = Paint(0xED3925);
            clay = Paint(0xCB603C);
            clayInterior = Paint(0xA2472D);
            ground.localScale = new Vector3(100, 1, 120);
            ground.GetComponent<Renderer>().sharedMaterial = road;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.65f, .70f, .78f);
            float middle = SpikeGeometry.WallCenter.x;
            foreach (int side in new[] { -1, 1 })
            {
                float x = middle + side * 2.8f;
                Part(world, stripe, x, .005f, -13, .09f, .01f, 44);
                for (int i = 0; i < 8; i++)
                {
                    Part(world, amber, x + side * .45f, .008f, -i * 4, .8f, .012f, .16f);
                    Part(world, i % 2 == 0 ? stripe : amber, middle + side * 6, .22f, 6 - i * 5, .52f, .44f, 4.94f);
                }
                Part(world, amber, x, 1.6f, .45f, .14f, 3.2f, .14f);

                Part(car, glass, side * .806f, 1.28f, -.38f, .025f, .42f, 2.24f);
                Part(car, blue, side * .83f, 1.28f, -.34f, .045f, .54f, .11f);
                Part(car, tail, side * .66f, .78f, -1.97f, .34f, .20f, .08f);
                Part(car, stripe, side * .61f, .8f, 1.98f, .37f, .2f, .08f);
                Part(car, steel, side * .68f, 1.645f, -.38f, .06f, .09f, 2.3f);
                foreach (float z in new[] { -1.27f, 1.27f })
                {
                    Transform wheel = new GameObject("Wheel").transform;
                    wheel.SetParent(car, false);
                    wheel.localPosition = new Vector3(side * .86f, .37f, z);
                    wheels.Add(wheel);
                    Tyre(wheel, rubber, .74f, .13f, 0);
                    Tyre(wheel, steel, .47f, .025f, side * .13f);
                    Part(wheel, rubber, side * .16f, 0, 0, .012f, .08f, .36f);
                }
            }
            Part(world, stripe, middle, .006f, -24.5f, 5.5f, .01f, .16f);
            Part(car, blue, 0, .74f, 0, 1.8f, .65f, 3.92f);
            Part(car, blue, 0, 1.28f, -.38f, 1.6f, .54f, 2.54f);
            Part(car, glass, 0, 1.29f, -1.66f, 1.45f, .42f, .05f);
            Part(car, glass, 0, 1.29f, .9f, 1.45f, .42f, .05f);
            Part(car, blue, 0, 1.56f, -.38f, 1.72f, .09f, 2.64f);
            Part(car, rubber, 0, .49f, -1.98f, 1.83f, .18f, .15f);
            Part(car, rubber, 0, .49f, 1.98f, 1.83f, .18f, .15f);
            Part(car, stripe, 0, .75f, -1.97f, .49f, .14f, .05f);
        }

        public void PaintFragment(GameObject target)
        {
            // RayFire may supply separate default materials for interior submeshes.
            // Use known-good references for both surfaces instead of error-pink.
            foreach (var renderer in target.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                if (slots.Length == 0) renderer.sharedMaterial = clay;
                else
                {
                    for (int i = 0; i < slots.Length; i++)
                        slots[i] = i == 0 ? clay : clayInterior;
                    renderer.sharedMaterials = slots;
                }
            }
        }

        Material Paint(int rgb)
        {
            var material = new Material(surface);
            material.color = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", .24f);
            palette.Add(material);
            return material;
        }

        static Transform Part(Transform parent, Material material, float x, float y, float z,
            float width, float height, float depth, PrimitiveType type = PrimitiveType.Cube)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            col.enabled = false;
            Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(x, y, z);
            go.transform.localScale = new Vector3(width, height, depth);
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        static void Tyre(Transform wheel, Material material, float diameter, float halfWidth, float x)
        {
            Part(wheel, material, x, 0, 0, diameter, halfWidth, diameter, PrimitiveType.Cylinder)
                .localRotation = Quaternion.Euler(0, 0, 90);
        }

        public void Roll(float metres)
        {
            foreach (var wheel in wheels) wheel.Rotate(Vector3.right, metres / .37f * Mathf.Rad2Deg);
        }

        public void Dispose()
        {
            foreach (var material in palette) Object.Destroy(material);
        }
    }
}
