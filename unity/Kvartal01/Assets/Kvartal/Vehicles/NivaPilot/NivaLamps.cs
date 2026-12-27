using System;
using Kvartal.Vehicles.Niva.UnityAdapters;
using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    /// <summary>Headlamps (L key) and brake lamps on the model's lamp nodes. A hit breaks a lamp until repair.</summary>
    internal sealed class NivaLamps
    {
        static readonly string[] Names = { "HeadlampL", "HeadlampR", "TailLampL", "TailLampR" };
        const int Heads = 2;

        readonly Transform[] nodes = new Transform[4];
        readonly Light[] lights = new Light[4];
        readonly Renderer[] glows = new Renderer[4];
        readonly bool[] broken = new bool[4];
        UnityNivaDamageBehaviour damage;

        public bool AnyBroken => Broken(0) || Broken(1) || Broken(2) || Broken(3);
        public bool Lit(int lamp) => lights[lamp] && lights[lamp].enabled;

        // A crash can break a headlamp lens in the body damage model too.
        public bool Broken(int lamp) =>
            broken[lamp] || lamp < Heads && damage && (damage.Damage?.LensBroken(LensName(lamp)) ?? false);

        static string LensName(int lamp) => lamp == 0 ? "HeadlampLensL" : "HeadlampLensR";

        public static NivaLamps Attach(Transform car, Transform[] model, UnityNivaDamageBehaviour damage)
        {
            var result = new NivaLamps { damage = damage };
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            for (int i = 0; i < Names.Length; i++)
            {
                Transform node = Array.Find(model, item => item.name == Names[i]);
                if (!node) return null;
                bool head = i < Heads;
                Vector3 facing = head ? car.forward : -car.forward;
                result.nodes[i] = node;

                var light = new GameObject(Names[i] + " light").AddComponent<Light>();
                light.transform.SetPositionAndRotation(node.position + facing * .1f,
                    Quaternion.LookRotation(facing, car.up) * Quaternion.Euler(head ? 5f : 0f, 0f, 0f));
                light.transform.SetParent(node, true);
                light.type = head ? LightType.Spot : LightType.Point;
                light.color = head ? new Color(1f, .93f, .78f) : new Color(1f, .06f, .03f);
                light.intensity = head ? 9f : 1.4f;
                light.range = head ? 24f : 2.6f;
                if (head) light.spotAngle = 58f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                result.lights[i] = light;

                if (!shader) continue;
                // Daylight hides the beams, so the lens itself glows.
                var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                glow.name = Names[i] + " glow";
                var collider = glow.GetComponent<Collider>();
                collider.enabled = false;
                UnityEngine.Object.DestroyImmediate(collider);
                glow.transform.localScale = head ? new Vector3(.15f, .15f, .02f) : new Vector3(.28f, .09f, .02f);
                glow.transform.SetPositionAndRotation(node.position + facing * (head ? .062f : .046f), car.rotation);
                glow.transform.SetParent(node, true);
                var renderer = glow.GetComponent<Renderer>();
                renderer.sharedMaterial = new Material(shader) { color = head ? new Color(1f, .97f, .86f) : new Color(1f, .12f, .07f) };
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                renderer.enabled = false;
                result.glows[i] = renderer;
            }
            return result;
        }

        /// <summary>Breaks every lamp within <paramref name="reach"/> of the point; true if one was there.</summary>
        public bool Strike(Vector3 point, float reach)
        {
            bool hit = false;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (Broken(i) || (nodes[i].position - point).sqrMagnitude > reach * reach) continue;
                broken[i] = hit = true;
                if (i < Heads) damage.Damage?.BreakLens(LensName(i));
            }
            return hit;
        }

        public void Show(bool headlights, bool braking)
        {
            for (int i = 0; i < nodes.Length; i++)
            {
                bool head = i < Heads, whole = !Broken(i);
                if (lights[i]) lights[i].enabled = whole && (head ? headlights : braking);
                if (glows[i]) glows[i].enabled = whole && (head ? headlights : braking || headlights);
            }
        }

        public void Repair() => Array.Clear(broken, 0, broken.Length);
    }
}
