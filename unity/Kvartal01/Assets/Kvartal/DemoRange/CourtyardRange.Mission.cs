using Kvartal.Core.Ballistics;
using Kvartal.DemoPistol;
using Kvartal.DemoReactions;
using Kvartal.Vehicles.Pilot;
using UnityEngine;

namespace Kvartal.DemoRange
{
    /// <summary>Read access for the courtyard mission and its saves.</summary>
    public sealed partial class CourtyardRange
    {
        public NivaPilot Pilot => pilot;
        public Transform Yard => yard;
        public D1Session Session => session;
        public PlayerHealth Health => health;
        public D2Encounter Encounter => encounter;
        public YarikCompanion Yarik { get; private set; }
    }
}
