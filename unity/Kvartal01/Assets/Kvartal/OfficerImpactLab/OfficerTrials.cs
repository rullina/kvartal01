using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.OfficerImpactLab
{
    public sealed class OfficerTrial
    {
        public const int PreRoll = 24;
        public const float Step = 1f / 60f;
        public const float WalkSpeed = 1.25f;
        public static readonly Vector3 LocalPoint = new Vector3(0, .08f, .04f);
        public static readonly Vector3 BlockSize = new Vector3(.35f, .18f, .76f);

        public readonly string Id, Label, Control;
        public readonly float Phase, Impulse;
        public readonly int Side, EndTick;
        public readonly bool Blocked, Holdout, RepeatOnRise, Capture;
        public readonly int[] HitTicks;
        public readonly float Damage;

        public bool Walk => Phase >= 0;
        public readonly bool Gameplay;
        public Vector3 Size => Gameplay && Blocked ? new Vector3(.84f, .65f, .42f) : BlockSize;
        public Vector3 BlockCenter => Gameplay && Blocked ? new Vector3(0, Size.y * .5f, .92f) : new Vector3(Side * .56f, BlockSize.y * .5f, .08f);
        public Vector3 ImpulseVector => Vector3.right * (Side * Impulse);

        OfficerTrial(string id, string label, string control = "", float phase = -1, int side = 1,
            float impulse = 0, bool blocked = false, bool holdout = false, int endTick = 144,
            float damage = 0, int[] hits = null, bool repeatOnRise = false, bool capture = false,
            bool gameplay = false)
        {
            Id = id;
            Label = label;
            Control = control;
            Phase = phase;
            Side = side;
            Impulse = impulse;
            Blocked = blocked;
            Holdout = holdout;
            EndTick = endTick;
            Damage = damage;
            HitTicks = hits ?? System.Array.Empty<int>();
            RepeatOnRise = repeatOnRise;
            Capture = capture;
            Gameplay = gameplay || HitTicks.Length > 0;
        }

        public static readonly OfficerTrial Obstacle = new OfficerTrial("B50-block", "Игра · 50 урона · тумба",
            "B-control", blocked: true, endTick: 360, damage: 50, hits: new[] { 0 });

        // Every pair has its own ordinary-motion reference. The fifth phase is held out.
        static IEnumerable<OfficerTrial> Cases()
        {
            foreach (var t in new[]
            {
                (id: "A01", name: "Стойка, вправо", phase: -1f, side: 1, holdout: false),
                (id: "A02", name: "Стойка, влево", phase: -1f, side: -1, holdout: false),
                (id: "A03", name: "Ходьба, фаза 0,05, вправо", phase: .05f, side: 1, holdout: false),
                (id: "A04", name: "Ходьба, правая опора, влево", phase: .65f, side: -1, holdout: false),
                (id: "A05", name: "Ходьба, фаза 0,30, влево", phase: .30f, side: -1, holdout: true)
            })
            {
                string control = t.id + "-control";
                yield return new OfficerTrial(control, t.name + " · контроль", phase: t.phase,
                    side: t.side, holdout: t.holdout);
                if (t.id == "A01")
                {
                    yield return new OfficerTrial("A-pilot-weak", "Проба · 8 Н·с", control, impulse: 8);
                    yield return new OfficerTrial("A-pilot-mid", "Проба · 28 Н·с", control, impulse: 28);
                    yield return new OfficerTrial("A-pilot-strong", "Проба · 72 Н·с", control, impulse: 72);
                }
                yield return new OfficerTrial(t.id + "-open", t.name + " · свободно", control, t.phase,
                    t.side, 28, holdout: t.holdout, capture: t.id == "A01");
                yield return new OfficerTrial(t.id + "-block", t.name + " · тумба", control, t.phase,
                    t.side, 28, blocked: true, holdout: t.holdout, capture: t.id == "A01");
            }

            const string gameControl = "B-control";
            yield return new OfficerTrial(gameControl, "Игра · без входящего попадания", endTick: 510, gameplay: true);
            yield return new OfficerTrial("B49", "Игра · 49 урона", gameControl, endTick: 240, damage: 49,
                hits: new[] { 0 }, capture: true);
            yield return new OfficerTrial("B50", "Игра · 50 урона", gameControl, endTick: 360, damage: 50,
                hits: new[] { 0 });
            yield return new OfficerTrial("B-series", "Игра · 3 × 28 урона", gameControl, endTick: 360, damage: 28,
                hits: new[] { 0, 30, 60 });
            yield return new OfficerTrial("B-rise", "Игра · повтор при подъёме", gameControl, endTick: 510, damage: 50,
                hits: new[] { 0 }, repeatOnRise: true, capture: true);
            yield return new OfficerTrial("B-dead", "Игра · выведен из строя", gameControl, endTick: 450, damage: 700,
                hits: new[] { 0 });
        }

        public static readonly IReadOnlyList<OfficerTrial> All = new List<OfficerTrial>(Cases()).AsReadOnly();
    }
}
