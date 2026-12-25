using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.OfficerImpactLab
{
    internal sealed class OfficerLabView : IDisposable
    {
        [Serializable]
        public struct Shot
        {
            public Vector3 position, target;
            public float verticalFov;
        }

        public readonly Shot PlayerCamera = new Shot
        {
            position = new Vector3(.38f, 1.62f, 3.60f),
            target = new Vector3(.04f, .74f, .08f),
            verticalFov = 57
        };
        readonly Shot? pairedSideCamera;
        public Shot SideCamera => pairedSideCamera ?? (stage.Trial != null && stage.Trial.Id.StartsWith("B50", StringComparison.Ordinal)
            ? new Shot { position = new Vector3(3.75f, 1.58f, 1.05f), target = new Vector3(.18f, .82f, .43f), verticalFov = 43 }
            : StandardCamera);
        static readonly Shot StandardCamera = new Shot
        {
            position = new Vector3(3.13f, 1.6f, .83f),
            target = new Vector3(.02f, .94f, .1f),
            verticalFov = 43
        };

        readonly OfficerLabStage stage;
        readonly GameObject content;
        readonly List<Material> materials = new List<Material>();
        readonly Transform obstacle;
        readonly Transform pelvis, left, right, applied;
        readonly LineRenderer grip, barrel;
        readonly Material grounded, airborne, blocked;
        readonly Light sun;
        readonly AmbientMode priorAmbientMode;
        readonly Color priorAmbient;

        public Camera Camera { get; }

        public OfficerLabView(Transform host, OfficerLabStage stage)
        {
            this.stage = stage;
            content = new GameObject("I-13 · съёмка");
            content.transform.SetParent(host, false);
            Camera = new GameObject("Камера стенда").AddComponent<Camera>();
            Camera.transform.SetParent(content.transform, false);
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(.115f, .145f, .18f);
            Camera.nearClipPlane = .03f;
            Camera.farClipPlane = 35;
            if (OfficerLab.Pairs)
            {
                pairedSideCamera = new Shot { position = new Vector3(3.65f, 1.38f, .62f),
                    target = new Vector3(.18f, .82f, .62f), verticalFov = 43 };
                PlayerCamera = new Shot { position = new Vector3(.08f, 1.46f, 4.45f),
                    target = new Vector3(.18f, .84f, .55f), verticalFov = 45 };
            }
            SetView(false);

            sun = new GameObject("Свет стенда").AddComponent<Light>();
            sun.transform.SetParent(content.transform, false);
            sun.transform.rotation = Quaternion.Euler(49, -42, 0);
            sun.type = LightType.Directional;
            sun.intensity = 1.65f;
            sun.shadows = LightShadows.Soft;
            var fill = new GameObject("Фронтальный свет").AddComponent<Light>();
            fill.transform.SetParent(content.transform, false);
            fill.transform.rotation = Quaternion.Euler(32, 165, 0);
            fill.type = LightType.Directional;
            fill.intensity = .55f;
            priorAmbientMode = RenderSettings.ambientMode;
            priorAmbient = RenderSettings.ambientLight;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.49f, .55f, .63f);

            var graphite = Material(new Color(.20f, .25f, .30f));
            var grid = Material(new Color(.36f, .42f, .43f));
            blocked = Material(new Color(.92f, .54f, .14f));
            grounded = Material(new Color(.32f, .86f, .47f));
            airborne = Material(new Color(.46f, .57f, .68f));
            var cyan = Material(new Color(.18f, .79f, .88f));
            var scarlet = Material(new Color(.88f, .29f, .17f));
            PaintBox(stage.Floor, graphite);
            obstacle = Object(PrimitiveType.Cube, stage.Block.transform, stage.Block.center, stage.Block.size, blocked);
            for (int i = -10; i <= 10; ++i)
            {
                float v = i * .5f;
                Object(PrimitiveType.Cube, content.transform, new Vector3(v, .001f, 0),
                    new Vector3(.008f, .002f, 10), grid);
                Object(PrimitiveType.Cube, content.transform, new Vector3(0, .001f, v),
                    new Vector3(10, .002f, .008f), grid);
            }

            pelvis = Point(cyan, .075f);
            left = Point(airborne, .064f);
            right = Point(airborne, .064f);
            applied = Point(scarlet, .10f);
            grip = Line(scarlet, .018f);
            barrel = Line(cyan, .015f);
        }

        Material Material(Color color)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = color };
            material.SetFloat("_Smoothness", .12f);
            materials.Add(material);
            return material;
        }

        void PaintBox(BoxCollider box, Material material) =>
            Object(PrimitiveType.Cube, box.transform, box.center, box.size, material);

        Transform Point(Material material, float size) =>
            Object(PrimitiveType.Sphere, content.transform, Vector3.zero, Vector3.one * size, material);

        static Transform Object(PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            var shape = obj.GetComponent<Collider>();
            shape.enabled = false;
            OfficerLabStage.Release(shape);
            var mesh = obj.GetComponent<MeshRenderer>();
            mesh.sharedMaterial = material;
            mesh.shadowCastingMode = ShadowCastingMode.Off;
            return obj.transform;
        }

        LineRenderer Line(Material material, float width)
        {
            var line = new GameObject("Траектория").AddComponent<LineRenderer>();
            line.transform.SetParent(content.transform, false);
            line.positionCount = 2;
            line.sharedMaterial = material;
            line.startWidth = line.endWidth = width;
            line.shadowCastingMode = ShadowCastingMode.Off;
            return line;
        }

        public void SetView(bool player)
        {
            var shot = player ? PlayerCamera : SideCamera;
            Camera.fieldOfView = shot.verticalFov;
            Camera.transform.position = shot.position;
            Camera.transform.LookAt(shot.target);
        }

        public void Draw(OfficerLabStage.Frame frame, bool visible, Vector3? input)
        {
            obstacle.localScale = stage.Block.size;
            pelvis.gameObject.SetActive(visible);
            left.gameObject.SetActive(visible);
            right.gameObject.SetActive(visible);
            barrel.enabled = grip.enabled = visible;
            applied.gameObject.SetActive(visible && input.HasValue);
            if (!visible) return;

            pelvis.position = frame.Pelvis;
            DrawFoot(left, frame.LeftFoot, frame.LeftGap, frame.LeftGround, frame.LeftBlock, frame.LeftDepth);
            DrawFoot(right, frame.RightFoot, frame.RightGap, frame.RightGround, frame.RightBlock, frame.RightDepth);
            grip.SetPosition(0, frame.Wrist);
            grip.SetPosition(1, frame.Grip);
            barrel.SetPosition(0, frame.Muzzle);
            barrel.SetPosition(1, frame.Muzzle + frame.Axis * .48f);
            if (input.HasValue) applied.position = input.Value;
        }

        void DrawFoot(Transform marker, Vector3 point, float gap, bool ground, bool block, float depth)
        {
            marker.position = point + Vector3.up * .065f;
            marker.GetComponent<MeshRenderer>().sharedMaterial = block || depth > .001f ? blocked :
                OfficerLabStage.Planted(gap, ground, block) ? grounded : airborne;
        }

        public void Dispose()
        {
            RenderSettings.ambientMode = priorAmbientMode;
            RenderSettings.ambientLight = priorAmbient;
            content.SetActive(false);
            OfficerLabStage.Release(content);
            foreach (var material in materials) OfficerLabStage.Release(material);
        }
    }
}
