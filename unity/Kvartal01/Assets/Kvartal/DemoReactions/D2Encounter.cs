using System;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoReactions
{
    /// <summary>One encounter per courtyard root. Leave the scene unchanged until Install runs in Play Mode.</summary>
    [DisallowMultipleComponent]
    public sealed class D2Encounter : MonoBehaviour
    {
        public const int BulletMask = 1 | (1 << 8) | (1 << 9) | (1 << 10) | (1 << 11);
        public SwatActor Officer { get; private set; }
        public DemoPane Window { get; private set; }

        public static D2Encounter Install(Transform yard, Transform playerEye,
            BulletSimulator sharedSimulation = null, PlayerHealth playerHealth = null)
        {
            if (!yard || !playerEye) throw new ArgumentNullException(!yard ? nameof(yard) : nameof(playerEye));
            if (yard.TryGetComponent<D2Encounter>(out var existing)) return existing;
            var start = yard.Find("SwatStart");
            var cover = yard.Find("Cover");
            var pane = yard.Find("Pane");
            if (!start || !cover || !pane)
                throw new InvalidOperationException("D2 requires SwatStart, Cover and Pane under the supplied yard.");
            var actor = Resources.Load<GameObject>("D2Officer");
            var window = Resources.Load<GameObject>("D2Window");
            if (!actor || !window) throw new InvalidOperationException("Missing D2Officer or D2Window prefab.");
            var result = yard.gameObject.AddComponent<D2Encounter>();
            result.Window = Instantiate(window, pane.position, pane.rotation, yard).GetComponent<DemoPane>();
            result.Window.Initialize();
            result.Officer = Instantiate(actor, start.position, start.rotation, yard).GetComponent<SwatActor>();
            result.Officer.Bind(start, cover, playerEye, sharedSimulation, playerHealth);
            result.Officer.StandBy();
            return result;
        }

        public void AfterExit()
        {
            if (Officer.gameObject.activeSelf) return;
            Officer.gameObject.SetActive(true);
            Officer.ResetActor();
        }

        // Call after the session owner's ResetSession, before the next drive.
        public void ResetEncounter()
        {
            Officer.StandBy();
            Window.ResetPane();
        }
    }
}
