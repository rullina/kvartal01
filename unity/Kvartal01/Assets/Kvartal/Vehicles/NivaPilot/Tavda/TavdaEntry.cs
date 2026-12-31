using UnityEngine;

namespace Kvartal.Vehicles.Pilot
{
    // Only the generated Tavda scene carries this bootstrap. There is no secondary map.
    [DefaultExecutionOrder(-400)]
    public sealed class TavdaEntry : MonoBehaviour
    {
        void Awake()
        {
            var pilot = GetComponent<NivaPilot>();
            try
            {
                if (gameObject.scene.name != "Tavda" || !pilot || !pilot.Car)
                    throw new System.InvalidOperationException("Missing Tavda player or vehicle");
                TavdaWorld.OpenGame(pilot);
            }
            catch (System.Exception error)
            {
                if (pilot) pilot.enabled = false;
                Debug.LogError("KV-ONE OFFLINE " + error);
                gameObject.AddComponent<TavdaOffline>();
            }
        }
    }
}
