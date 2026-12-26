using Kvartal.Story.Yarik;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.DemoRange
{
    internal sealed class GuideTrial : MonoBehaviour
    {
        const int Limit = 30;
        const string StartHint = "30s round trip | G to let Yarik lead to Room 203 | F8 restart";
        enum Stage { StartLine, Outbound, Room, Return, End }

        NivaPilot pilot;
        NivaPilotCar car;
        YarikCompanion yarik;
        Vector3 start, room;
        Stage stage;
        float elapsed;
        bool wasLeading;
        int shownSeconds;
        string shownCue;

        public string Hint { get; private set; }

        public void Begin(NivaPilot pilot)
        {
            this.pilot = pilot;
            yarik = FindFirstObjectByType<YarikCompanion>();
            car = FindFirstObjectByType<NivaPilotCar>();
            if (!pilot || !yarik || !car || !yarik.Bird)
            {
                Hint = "Guide trial unavailable. Yarik and the Niva are required.";
                enabled = false;
                return;
            }

            var yard = yarik.transform.parent;
            var route = YarikCompanion.Route;
            start = yard.TransformPoint(route[0]);
            room = yard.TransformPoint(route[route.Length - 1]);
            Hint = StartHint;
        }

        // Read both commands and the player's movement after their Update methods.
        void LateUpdate()
        {
            if (!pilot || !yarik || !car || !yarik.Bird || !Application.isFocused ||
                pilot.MenuPaused || pilot.ComparisonOpen || Time.timeScale <= 0f) return;

#if ENABLE_INPUT_SYSTEM
            bool restart = Keyboard.current?.f8Key.wasPressedThisFrame == true;
#else
            bool restart = Input.GetKeyDown(KeyCode.F8);
#endif
            bool leading = yarik.Leading;
            bool started = leading && !wasLeading && !restart;
            bool switched = wasLeading && yarik.Following;
            wasLeading = leading;
            if (restart || (pilot.IsDriving && stage != Stage.End))
            {
                elapsed = 0f;
                shownCue = null;
                stage = Stage.StartLine;
            }
            if (stage == Stage.End) return;
            if (pilot.IsDriving)
            {
                Hint = "On foot only | Park by the start and press E to exit";
                return;
            }

            Vector3 player = pilot.PlayerPosition;
            Vector3 guide = yarik.Bird.transform.position;
            Vector3 parked = car.transform.position;
            if (stage == Stage.StartLine)
            {
                if (!Near(parked, start, 6f) || car.Speed > .25f)
                    Hint = "Park the Niva by Yarik's starting spot to begin";
                else if (!Near(player, start, 3.5f) || !Near(guide, start, 3.5f))
                    Hint = yarik.Following ? "Walk back together to the start by the Niva"
                                           : "T to bring Yarik back to the start by the Niva";
                else if (!started)
                    Hint = leading ? "G to stop Yarik, then G again to start"
                                   : StartHint;
                else
                    stage = Stage.Outbound;
                if (stage == Stage.StartLine) return;
            }
            else elapsed += Time.deltaTime;

            if (elapsed >= Limit)
            {
                stage = Stage.End;
                Hint = "Time up | F8 restart";
                return;
            }

            if (stage == Stage.Outbound)
            {
                // T can halt the leader on the arrival frame, before we observe Done.
                if (Near(guide, room, 1f) && (yarik.Leader.State == LeaderState.Done || switched))
                    stage = Stage.Room;
                else
                {
                    Cue(leading ? "1/2 Follow Yarik into Room 203"
                                : "1/2 G to have Yarik lead to Room 203");
                    return;
                }
            }

            if (stage == Stage.Room)
            {
                if (!Near(player, room, 1.6f) || !Near(guide, room, 1.6f))
                {
                    Cue("1/2 Join Yarik inside Room 203");
                    return;
                }
                if (!yarik.Following)
                {
                    Cue("1/2 Room 203 | T to make Yarik follow you");
                    return;
                }
                stage = Stage.Return;
            }

            if (!yarik.Following) Cue("2/2 T to have Yarik follow you");
            else if (!Near(player, parked, 2.5f)) Cue("2/2 Lead Yarik back to the Niva");
            else if (car.Speed > .25f) Cue("2/2 Wait for the Niva to stop");
            else if (!Near(guide, player, 3f)) Cue("2/2 Wait for Yarik by the Niva");
            else
            {
                stage = Stage.End;
                Hint = $"2/2 Home together in {elapsed:F1}s | F8 restart";
            }
        }

        void Cue(string message)
        {
            int seconds = Mathf.CeilToInt(Limit - elapsed);
            if (seconds == shownSeconds && message == shownCue) return;
            shownSeconds = seconds;
            shownCue = message;
            Hint = $"{seconds}s | {message} | F8 restart";
        }

        static bool Near(Vector3 a, Vector3 b, float radius) =>
            (a - b).sqrMagnitude <= radius * radius;
    }
}
