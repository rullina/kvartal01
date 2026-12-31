#if KVARTAL_ONE_MAP
using System;
using UnityEngine;

namespace Kvartal.Game.Checks
{
    // Opt in per QA process. Never change the clock, actors, camera or player settings.
    [DefaultExecutionOrder(30000)]
    public sealed class NeckTrace : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Environment.GetEnvironmentVariable("KVARTAL_NECK_TRACE") != "1") return;
            var host = new GameObject("School neck QA");
            DontDestroyOnLoad(host);
            host.AddComponent<NeckTrace>();
        }

        KvartalGame game;
        Sample[] samples = Array.Empty<Sample>();

        void FixedUpdate() => Measure(false);
        void LateUpdate() => Measure(true);

        void Measure(bool late)
        {
            if (!game) game = FindFirstObjectByType<KvartalGame>();
            if (!game) return;
            var actors = game.NativeActors;
            if (samples.Length != actors.Length) Array.Resize(ref samples, actors.Length);
            for (int i = 0; i < actors.Length; ++i)
            {
                var actor = actors[i];
                if (!actor || !actor.isActiveAndEnabled || !actor.Visible || !actor.Fitted) continue;
                var root = actor.Part(0).parent;
                if (samples[i] == null || samples[i].Root != root)
                    samples[i] = new Sample(actor, root);
                samples[i].Read(actor, i, late);
            }
        }

        sealed class Sample
        {
            public readonly Transform Root;
            readonly Transform chest, neck, head;
            readonly int first;
            readonly float cn, nh;
            readonly float[] peak = { -1, -1 };
            readonly Vector2[] rigMax = new Vector2[2], nativeMax = new Vector2[2];
            readonly int[] hits = { -1, -1 }, loads = { -1, -1 };
            readonly string model;
            Vector3 stepChest, stepNeck, stepHead;
            long stepTick = -1;
            float latePeak;

            public Sample(SchoolFixtures actor, Transform root)
            {
                Root = root;
                first = actor.AimPart(false, true);
                model = actor.Civilian ? "Civilian" : "Tactical";
                var prefab = Resources.Load<GameObject>("DemoCompareModels/" + model);
                var rest = prefab.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                var rig = root.GetComponentInChildren<SkinnedMeshRenderer>().bones;
                Transform Bone(Transform[] bones, string name) => Array.Find(bones, t => t.name == name);
                chest = Bone(rig, "Arsa_Chest");
                neck = Bone(rig, "Arsa_Neck");
                head = Bone(rig, "Arsa_Head");
                var r = Bone(rest, "Arsa_Neck");
                cn = Vector3.Distance(Bone(rest, "Arsa_Chest").position, r.position);
                nh = Vector3.Distance(r.position, Bone(rest, "Arsa_Head").position);
            }

            public void Read(SchoolFixtures actor, int index, bool late)
            {
                int k = late ? 1 : 0;
                float a = Vector3.Distance(chest.position, neck.position);
                float b = Vector3.Distance(neck.position, head.position);
                float error = Mathf.Max(Mathf.Abs(a - cn), Mathf.Abs(b - nh));
                if (!float.IsFinite(error)) throw new InvalidOperationException("Invalid fitted neck");
                float drift = 0;
                if (!late)
                {
                    stepChest = chest.position;
                    stepNeck = neck.position;
                    stepHead = head.position;
                    stepTick = actor.Pose.Tick;
                }
                else if (actor.Pose.Tick == stepTick)
                {
                    drift = Mathf.Max(Vector3.Distance(stepChest, chest.position),
                        Mathf.Max(Vector3.Distance(stepNeck, neck.position), Vector3.Distance(stepHead, head.position)));
                }
                var p = actor.Part(first).position;
                var q = actor.Part(first + 1).position;
                var r = actor.Part(first + 2).position;
                var native = new Vector2(Vector3.Distance(p,q), Vector3.Distance(q,r));
                var rig = new Vector2(a,b);
                var old = rigMax[k];
                var raw = nativeMax[k];
                if (error <= peak[k] && drift <= latePeak && hits[k] == actor.CarHits && loads[k] == actor.TyreSteps &&
                    a <= old.x && b <= old.y && native.x <= raw.x && native.y <= raw.y) return;
                rigMax[k] = Vector2.Max(old, rig);
                nativeMax[k] = Vector2.Max(raw, native);
                latePeak = Mathf.Max(latePeak, drift);
                peak[k] = Mathf.Max(error, peak[k]);
                hits[k] = actor.CarHits;
                loads[k] = actor.TyreSteps;
                Debug.Log(FormattableString.Invariant($"KV-NECK actor={index} root={Root.GetInstanceID()} model={model} chest={first} late={k} frame={Time.frameCount} tick={actor.Pose.Tick} hits={hits[k]} loads={loads[k]} rest={cn:F6},{nh:F6} native={native.x:F6},{native.y:F6} rig={a:F6},{b:F6} error={error:F7} peak={peak[k]:F7} lateDrift={latePeak:F7} headGap={Vector3.Distance(r,head.position):F6} angle={Quaternion.Angle(chest.rotation,head.rotation):F2} standing={actor.Pose.Standing} grounded={actor.Pose.Grounded} recovered={actor.Recovered}"));
            }
        }
    }
}
#endif
