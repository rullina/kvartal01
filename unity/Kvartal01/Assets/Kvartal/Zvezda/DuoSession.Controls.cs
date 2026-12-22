#if !I13_PORTABLE
using System;
using System.Runtime.InteropServices;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.I13
{
    public sealed partial class NativeBody
    {
        [DllImport(A)] static extern void arsa_world_update_all_profiles(IntPtr world, float height, float mass, float muscle);
        [DllImport(B)] static extern int nm_agent_set_strength(IntPtr agent, float strength);
        internal void Strength(float value)
        {
            if (open) Check(nm_agent_set_strength(a, value));
            else arsa_world_update_all_profiles(w, 1.78f, 75f, value);
        }
    }

    public sealed partial class DuoSession
    {
        DuoCombat combat;
        DuoPanel panel;
        float arsaStrength = 1, openStrength = 1, speed = 1;
        float messageUntil;
        string message;
        GUIStyle notice;
        MeshFilter[] carParts;
        int[] wheelIndex;
        readonly Matrix4x4[] wheelMatrices = new Matrix4x4[4];

        void BindReplayParts()
        {
            carParts = car.GetComponentsInChildren<MeshFilter>();
            wheelIndex = new int[carParts.Length];
            for (int i = 0; i < carParts.Length; i++)
            {
                wheelIndex[i] = -1;
                for (int j = 0; j < wheelMatrices.Length; j++)
                    if (carParts[i].transform.IsChildOf(vehicle.WheelPivot(j)))
                    {
                        wheelIndex[i] = j;
                        break;
                    }
            }
        }

        // Draw the two copies without colliders, audio or a second chassis simulation.
        void LateUpdate()
        {
            if (!drawReplay) return;
            if (carParts == null) BindReplayParts();
            for (int j = 0; j < wheelMatrices.Length; j++)
            {
                var pivot = vehicle.WheelPivot(j);
                var wheel = replay.WheelPoses[j];
                // Cancel the live pivot, keep its scale and any mesh-to-pivot offsets.
                wheelMatrices[j] = Matrix4x4.TRS(wheel.position, wheel.rotation, pivot.localScale)
                    * pivot.worldToLocalMatrix;
            }
            for (int index = 0; index < carParts.Length; index++)
            {
                var part = carParts[index];
                if (!part || !part.sharedMesh || !part.TryGetComponent<MeshRenderer>(out var renderer)
                    || !renderer.enabled || !part.gameObject.activeInHierarchy) continue;
                var mesh = part.sharedMesh;
                var materials = renderer.sharedMaterials;
                int wheel = wheelIndex[index];
                var local = (wheel < 0 ? car.transform.worldToLocalMatrix : wheelMatrices[wheel])
                    * part.transform.localToWorldMatrix;
                DrawReplica(arsa.Spawn);
                DrawReplica(open.Spawn);

                void DrawReplica(Vector3 origin)
                {
                    var pose = replay.Pose;
                    var transformMatrix = Matrix4x4.TRS(origin + pose.position,pose.rotation,Vector3.one) * local;
                    for (int i = 0; i < mesh.subMeshCount && i < materials.Length; i++)
                        if (materials[i]) Graphics.DrawMesh(mesh, transformMatrix, materials[i], 0, view, i);
                }
            }
        }

        void BindControls()
        {
            pilot.ComparisonMode = true;
            gun.IncludeLegacyMouse = true;
            if (traceInput) gun.HitLanded += TraceHit;
            combat = gameObject.AddComponent<DuoCombat>();
            combat.Bind(view, gun, Punch);
            panel = gameObject.AddComponent<DuoPanel>();
            Sliders();
        }

        void Sliders()
        {
            panel.SetSlider("arsa.strength", "Сила мышц", .5f, 1.5f, arsaStrength);
            panel.SetSlider("open.strength", "Сила мышц", .5f, 1.5f, openStrength);
        }

        void Rebind()
        {
            combat.ResetDuo();
            if (arsaStrength != 1) arsa.Body.Strength(arsaStrength);
            if (openStrength != 1) open.Body.Strength(openStrength);
            panel.Bind(view, arsa.Rig.Bone[12], open.Rig.Bone[12], Command);
        }

        public void AfterView(bool ready)
        {
            if (!enabled) return;
            ready = ready && !panel.IsOpen && !drive.Playing;
            combat.Tick(ready);
            TraceInput(ready);
        }

        void Update()
        {
            panel.SetPaused(pilot.MenuPaused);
            if (pilot.MenuPaused)
            {
                combat.Tick(false);
                TraceInput(false);
                pilot.ComparisonOpen = false;
                return;
            }
            if (pilot.ComparisonOpen != panel.IsOpen)
            {
                pilot.ComparisonOpen = panel.IsOpen;
                Cursor.lockState = panel.IsOpen ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = panel.IsOpen;
            }
        }

        void Shot(DuoFighter who, int slot, BulletHitInfo hit)
        {
            Vector3 point = UnityAxes.ToUnity(hit.Position);
            Vector3 dir = UnityAxes.ToUnity(hit.Velocity).normalized;
            float distance = Vector3.Distance(view.transform.position, point);
            Contact(who, true, slot, point - distance * dir, point, dir);
        }

        void Punch(Segment segment, Vector3 from, Vector3 at, Vector3 direction)
        {
            foreach (var who in new[] { arsa, open })
                if (who.Rig.targets[segment.slot].gameObject == segment.gameObject)
                {
                    Contact(who, false, segment.slot, from, at, direction);
                    break;
                }
        }

        bool Contact(DuoFighter who, bool shot, int slot, Vector3 from, Vector3 at, Vector3 dir)
        {
            from -= who.Origin;
            at -= who.Origin;
            var body = who.Body;
            string status;
            bool ok = who.Open
                ? shot ? body.DuoOpenShot(slot,from,at,dir,out status) : body.DuoOpenPunch(slot,from,at,dir,out status)
                : shot ? body.DuoArsaShot(slot,from,at,dir,out status) : body.DuoArsaPunch(slot,from,at,dir,out status);
            Debug.Log($"DUO CONTACT tick={tick} engine={body.Name} shot={shot} slot={slot} ok={ok} {status}");
            if (!ok) Notify(body.Name + "   /   контакт не подтверждён");
            return ok;
        }

        bool Compare(DuoFighter who, bool shot)
        {
            const int chest = 10;
            Vector3 at = who.Origin + who.Body.P[chest];
            return Contact(who,shot,chest,at - Vector3.forward * (shot ? 3f : .7f),at,Vector3.forward);
        }

        void Command(string id, float value)
        {
            try
            {
                Debug.Log($"DUO COMMAND {id}={value}");
                switch (id)
                {
                    case "speed": speed = Time.timeScale = value; break;
                    case "arsa.strength": arsa.Body.Strength(arsaStrength = value); break;
                    case "open.strength": open.Body.Strength(openStrength = value); break;
                    case "defaults":
                        arsa.Body.Strength(arsaStrength = 1);
                        open.Body.Strength(openStrength = 1);
                        Sliders();
                        break;
                    case "swap": swap = !swap; ResetPair(); break;
                    case "reset": ResetPair(); break;
                    case "drive":
                        if (!drive.Ready) { Notify("Сначала проедьте рядом с одним из бойцов"); break; }
                        ResetPair();
                        drive.Replay();
                        break;
                    case "shot":
                    case "punch":
                        ResetPair();
                        bool first = Compare(arsa, id == "shot");
                        bool second = Compare(open, id == "shot");
                        if (probe && !(first && second)) throw new InvalidOperationException("Rejected " + id);
                        break;
                }
            }
            catch (Exception error) { Fail(error); }
        }

        void Notify(string text)
        {
            message = text;
            messageUntil = Time.unscaledTime + 2.5f;
        }

        void OnGUI()
        {
            if (Time.unscaledTime >= messageUntil || pilot.MenuPaused) return;
            if (notice == null) notice = new GUIStyle(GUI.skin.box) {
                font = Resources.Load<Font>("KvartalPauseFont"), fontSize = 16, alignment = TextAnchor.MiddleCenter };
            GUI.Box(new Rect(15,12,420,36),message,notice);
        }

        void ReleaseControls()
        {
            if (combat) combat.enabled = false;
            if (gun)
            {
                if (traceInput) gun.HitLanded -= TraceHit;
                gun.IncludeLegacyMouse = false;
            }
            if (panel) panel.enabled = false;
            if (pilot) pilot.ComparisonMode = pilot.ComparisonOpen = false;
            if (speed != 1 && Time.timeScale > 0) Time.timeScale = 1;
        }
    }
}
#endif
