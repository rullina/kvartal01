using UnityEngine;
using System.Collections.Generic;

// CharacterController callbacks are sent to the player object.
public class ChairPush: MonoBehaviour {
    public Vector3 wish;
    public string lastHit;
    public bool push=true;
    public HashSet<Rigidbody> touched=new HashSet<Rigidbody>();
    void OnControllerColliderHit(ControllerColliderHit hit) {
        if(Mathf.Abs(hit.normal.y)>.65f) return;
        lastHit=hit.collider.name;
        var body=hit.rigidbody;
        if(!push || !body || body.name!="MovableChair" || !touched.Add(body)) return;
        Vector3 direction=-new Vector3(hit.normal.x,0,hit.normal.z).normalized;
        float approach=Vector3.Dot(wish,direction);
        if(approach<=.1f) return;
#if UNITY_6000_0_OR_NEWER
        Vector3 speed=body.linearVelocity;
#else
        Vector3 speed=body.velocity;
#endif
        float impulse=Mathf.Min((approach-Vector3.Dot(speed,direction))*body.mass,
            (65+32*approach)*Time.fixedDeltaTime);
        if(impulse<=0) return;
        body.isKinematic=false;
        body.AddForceAtPosition(direction*impulse,hit.point,ForceMode.Impulse);
    }
}
