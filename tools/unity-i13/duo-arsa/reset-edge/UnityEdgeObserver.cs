// Optional TEST PLAYER source only. Copy into Assets/Kvartal/Zvezda of an expendable
// checkout before building. No project or binary modifications are shipped.
// Does not inject B, fire, change targets, advance time, or fix reported misses.
#if !I13_PORTABLE
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
namespace Kvartal.I13 {
    public sealed partial class DuoSession {
        internal int EdgeTick => tick;
        internal DuoFighter EdgeArsa => arsa;
    }
    public sealed partial class NativeBody {
        internal int EdgeReadHead(Vector3 from,Vector3 dir) {
            return kv_duo_arsa_part(w,from.x,from.y,-from.z,dir.x,dir.y,-dir.z,1);
        }
    }
    [DefaultExecutionOrder(320)]
    public sealed class UnityEdgeObserver : MonoBehaviour {
        static readonly string[] names={"native_center","d2_center","d2_x_plus","d2_x_minus","d2_y_plus","d2_y_minus","both_miss"};
        readonly Dictionary<int,Ray[]> frozen=new Dictionary<int,Ray[]>();
        int scene=-1,generation=-1,resetSignals,lastTick=-1;
        bool invalid;
        DuoFighter actor;
        DuoSession current;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() {
            if (Array.IndexOf(Environment.GetCommandLineArgs(),"-duoEdgeAudit")<0 || !DuoSession.Requested) return;
            if (UnityEngine.Object.FindAnyObjectByType<UnityEdgeObserver>())return;
            var obj=new GameObject("Duo / read-only edge audit");
            DontDestroyOnLoad(obj);obj.AddComponent<UnityEdgeObserver>();
        }
        void OnEnable()=>Application.logMessageReceived+=ObserveReset;
        void OnDisable()=>Application.logMessageReceived-=ObserveReset;
        void ObserveReset(string m,string trace,LogType type) {
            if(m.StartsWith("KV-RANGE RESET ",StringComparison.Ordinal))++resetSignals;
        }
        static string F(float v)=>v.ToString("R",CultureInfo.InvariantCulture);
        static string V(Vector3 p)=>F(p.x)+","+F(p.y)+","+F(p.z);
        void FixedUpdate() {
            if(invalid || generation>2)return;
            if(!current || !current.isActiveAndEnabled)current=UnityEngine.Object.FindAnyObjectByType<DuoSession>();
            var s=current;
            if(!s || !s.enabled || s.EdgeArsa==null)return;
            var a=s.EdgeArsa;int handle=s.gameObject.scene.handle,t=s.EdgeTick;
            if(handle!=scene){
                scene=handle;generation++;lastTick=-1;actor=a;
                if(resetSignals!=generation){Debug.LogError("DUO_EDGE_INVALID scene change without one B per generation");invalid=true;return;}
            }else if(!ReferenceEquals(a,actor)){
                Debug.LogError("DUO_EDGE_INVALID actor replaced without B; do not use F2 or -duoCheck");invalid=true;return;
            }
            if(generation>2 || lastTick==t || (t!=1&&t!=15&&t!=30))return;
            lastTick=t;
            var col=a.Rig.targets[12];var c=col.bounds.center;var h=a.Body.P[12]+a.Origin;
            if(generation==0){
                var at=new[]{h,c,c+Vector3.right*.115f,c-Vector3.right*.115f,c+Vector3.up*.115f,c-Vector3.up*.115f,c+Vector3.right*.25f};
                var rs=new Ray[at.Length];
                for(int i=0;i<rs.Length;i++)rs[i]=new Ray(new Vector3(at[i].x,at[i].y,c.z-3f),Vector3.forward);
                frozen.Add(t,rs);
            }
            if(!frozen.TryGetValue(t,out var rays)){
                Debug.LogError("DUO_EDGE_INVALID no baseline for tick "+t);invalid=true;return;
            }
            for(int i=0;i<rays.Length;i++){
                var r=rays[i];var origin=r.origin-a.Origin;
                bool phys=col.Raycast(r,out var contact,100);
                bool any=Physics.Raycast(r,out var nearest,100,1<<9,QueryTriggerInteraction.Collide);
                var headQ=a.Body.Q[12];
                int part=a.Body.EdgeReadHead(origin,r.direction);
                // no SyncTransforms here: observation uses existing queries for this tick
                Debug.Log("DUO_EDGE_CSV "+string.Join(",",new[]{
                  generation.ToString(),resetSignals.ToString(),handle.ToString(),t.ToString(),names[i],V(r.origin),V(r.direction),
                  V(a.Origin),V(origin),V(c),F(col.bounds.extents.x),V(col.transform.position),V(h),F(headQ.x),F(headQ.y),F(headQ.z),F(headQ.w),
                  phys?"1":"0",phys?F(contact.distance):"",any&&nearest.collider==col?"1":"0",part.ToString()}));
            }
            if(generation==2&&t==30){
                Debug.Log("DUO_EDGE_END check all 63 rows, reset count, and matching rays (no PASS inferred)");
                enabled=false;
            }
        }
    }
}
#endif
