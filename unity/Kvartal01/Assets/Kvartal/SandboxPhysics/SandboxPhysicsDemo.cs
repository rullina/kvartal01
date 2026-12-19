using System.Collections;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.School.Destruction.UnityAdapters;
using UnityEngine;

namespace Kvartal.SandboxPhysics
{
    // Isolated fixture only. No weapon, actors or player controller needed.
    public sealed class SandboxPhysicsDemo : MonoBehaviour
    {
        public SandboxWindow windowPrefab;
        public SandboxPhysicsProp cratePrefab, rollPrefab;
        public Material floorMaterial;
        SandboxWindow window;
        SandboxPhysicsProp[] props;
        string status = "Ready";
        public bool IsRunning { get; private set; }

        void Start()
        {
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Test floor";
            floor.layer = DestructionAxes.WorldLayer;
            floor.transform.position = new Vector3(0,-.15f,0);
            floor.transform.localScale = new Vector3(12,.3f,12);
            floor.GetComponent<Renderer>().sharedMaterial = floorMaterial;
            floor.transform.SetParent(transform);
            window = Instantiate(windowPrefab,new Vector3(-1.6f,.9f,1.3f),Quaternion.identity,transform);
            props = new[] {
                Instantiate(cratePrefab,new Vector3(.3f,0.002f,0),Quaternion.identity,transform),
                Instantiate(rollPrefab,new Vector3(2f,0.002f,0),Quaternion.identity,transform),
                Instantiate(cratePrefab,new Vector3(.3f,0.002f,2),Quaternion.identity,transform)
            };
            var cameraObject = new GameObject("Test camera");
            cameraObject.transform.SetParent(transform);
            cameraObject.transform.position = new Vector3(4,3.8f,-7.2f);
            cameraObject.transform.LookAt(new Vector3(0,1.1f,.6f));
            cameraObject.AddComponent<Camera>().fieldOfView = 52;
            var light = new GameObject("Test light");
            light.transform.SetParent(transform);
            light.transform.rotation = Quaternion.Euler(45,-25,0);
            light.AddComponent<Light>().type = LightType.Directional;
        }

        bool HitPane()
        {
            Physics.SyncTransforms();
            var center = window.Adapter.transform.position;
            if (!Physics.Raycast(center - Vector3.forward*2,Vector3.forward,out var hit,3,
                1 << DestructionAxes.WorldLayer)) return false;
            var collider = new UnityBulletCollider(hit.collider);
            return collider.Target?.BulletHit(new BulletHitInfo {
                Position = UnityAxes.ToCore(hit.point), Normal = UnityAxes.ToCore(hit.normal),
                Velocity = UnityAxes.ToCore(Vector3.forward), Collider = collider, Source = "sandbox-test"
            }) == true;
        }

        void Nudge()
        {
            foreach (var prop in props)
                prop.Body.AddForceAtPosition(new Vector3(.6f,1.1f,.25f)*prop.Body.mass,
                    prop.Body.worldCenterOfMass + Vector3.up*.12f,ForceMode.Impulse);
        }

        void OnGUI()
        {
            if (!window) return;
            GUILayout.BeginArea(new Rect(12,12,320,220),GUI.skin.box);
            GUILayout.Label(status);
            GUILayout.Label("Debris: "+window.ActiveDebrisCount);
            GUI.enabled = !IsRunning;
            if (GUILayout.Button("Test glass hit")) status = HitPane() ? "Hit handled" : "No pane hit";
            if (GUILayout.Button("Nudge props")) Nudge();
            if (GUILayout.Button("Reset all")) { SandboxPhysicsReset.ResetUnder(transform); status="Reset"; }
            if (GUILayout.Button("Run 3 reset cycles")) RunResetCycles();
            GUI.enabled = true;
            GUILayout.EndArea();
        }

        public void RunResetCycles()
        {
            if (window && !IsRunning) StartCoroutine(Cycles());
        }

        IEnumerator Cycles()
        {
            IsRunning = true;
            SandboxPhysicsReset.ResetUnder(transform);
            var initial = new Vector3[props.Length];
            var rotations = new Quaternion[props.Length];
            for (int i=0;i<props.Length;i++) { initial[i] = props[i].Body.position; rotations[i] = props[i].Body.rotation; }
            bool ok = true;
            for (int cycle=0;cycle<3;cycle++)
            {
                bool cycleOk = true;
                status = "Cycle "+(cycle+1)+"/3: props";
                Nudge();
                yield return new WaitForSeconds(.35f);
                for (int i=0;i<props.Length;i++)
                    cycleOk &= props[i].Body.linearVelocity.magnitude > .1f ||
                          Vector3.Distance(props[i].Body.position,initial[i]) > .1f;
                yield return new WaitForSeconds(5);
                foreach (var prop in props)
                    cycleOk &= prop.Body.linearVelocity.magnitude < .3f && prop.Body.angularVelocity.magnitude < .5f;
                status = "Cycle "+(cycle+1)+"/3: glass";
                cycleOk &= HitPane() && window.Adapter.Broken &&
                      !window.Adapter.paneCollider.enabled && window.ActiveDebrisCount > 0 &&
                      window.ActiveDebrisCount <= window.debrisLimit;
                int shards = window.ActiveDebrisCount;
                // Repeated notification must not spawn another set.
                window.Adapter.BulletHit(new BulletHitInfo());
                cycleOk &= window.ActiveDebrisCount == shards;
                yield return new WaitForSeconds(.4f);
                SandboxPhysicsReset.ResetUnder(transform);
                yield return null;
                cycleOk &= !window.Adapter.Broken && window.Adapter.paneCollider.enabled &&
                      window.Adapter.paneVisual.activeSelf && window.ActiveDebrisCount == 0 &&
                      window.GetComponentsInChildren<Rigidbody>(true).Length == 0;
                for (int i=0;i<props.Length;i++)
                    cycleOk &= Vector3.Distance(initial[i],props[i].Body.position) < .02f &&
                          props[i].Body.linearVelocity.sqrMagnitude < .01f &&
                          Quaternion.Angle(rotations[i],props[i].Body.rotation) < 1f &&
                          props[i].Body.angularVelocity.sqrMagnitude < .01f;
                ok &= cycleOk;
                Debug.Log("Sandbox physics cycle "+(cycle+1)+": "+(cycleOk ? "PASS" : "FAIL"));
            }
            status = ok ? "PASS: 3 cycles" : "FAIL: see Unity Console";
            if (ok) Debug.Log(status); else Debug.LogError(status);
            IsRunning = false;
        }
    }
}
