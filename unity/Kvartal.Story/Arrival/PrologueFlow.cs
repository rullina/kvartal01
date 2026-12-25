using System;
using System.Collections.Generic;

namespace Kvartal.Story.Arrival
{
    public enum PrologueKey { E, Space, Enter, R, F2, Escape }

    /// <summary>
    /// Niva prologue from prologue.gd without nodes. Beat order is DRIVE → PARK → BOOT → LIFT → ROOM →
    /// REPLY → EVAC → HATCH → CLIMB → RADIO → LIVE → LATER. Handles dialogue windows, subtitles, one-shot sounds and prompts.
    /// The adapter handles cameras, lighting, models, audio and the scene by listening for events and reading state.
    /// Call Tick(dt) during the physics step. Godot uses _process, but the test uses a fixed step.
    /// Keep the dialogue's edge. Never synthesize Yarik's voice. <see cref="VoiceRequested"/> requests a recording.
    /// Always show the subtitle when <see cref="SubtitlesEnabled"/> is true.
    /// </summary>
    public sealed class PrologueFlow
    {
        // Times for automatic transitions and enabling manual input, in seconds since the beat began.
        public const float DriveSeconds = 6.4f;
        public const float BootReady = 1.05f;
        public const float LiftEnds = 4.99f;
        public const float RoomReady = 3.7f;
        public const float ReplyEnds = 18.47f;
        public const float EvacEnds = 18.23f;
        public const float ClimbEnds = 6.13f;
        public const float LiveEnds = 7.83f;
        public const float RoofAt = 1.68f;

        public Beat State { get; private set; } = Beat.Drive;
        public float T { get; private set; }
        public bool Running { get; private set; }
        /// <summary>The prologue returned control to the rooftop sequence when LATER reached 1.68 s.</summary>
        public bool RoofResumed { get; private set; }
        public bool SubtitlesEnabled = true;
        public bool SpeakerStarted { get; private set; }

        // What the player sees this frame.
        public string Caption { get; private set; } = "";
        public string Action { get; private set; } = "";
        public string Subtitle { get; private set; } = "";
        public string Skip { get; private set; } = "";
        public float ShadeAlpha { get; private set; }

        // Key labels for prompts (Settings.key_name in Godot).
        public string KeyE = "E";
        public string KeySpace = "Пробел";

        // World state set in one operation by a beat.
        public bool BirdVisible, AudienceVisible, CasesVisible, ReceiverVisible, RainVisible = true;
        public float Rain = 0.84f, Wind = 0.52f, SchoolLights = 1f, LampEnergy;
        public string StationText = "";
        public bool HatchOpen;
        public float HatchAngle;

        // DRIVE uses normalized time (0..1), path progress and speeds.
        public float DriveU { get; private set; }
        public float DriveProgress { get; private set; }
        public float Brake { get; private set; }
        public float Throttle { get; private set; }
        public float BootOpen { get; private set; }

        public readonly CaseLift Cases = new CaseLift();

        /// <summary>Entered a beat after setting up the world.</summary>
        public event Action<Beat> BeatEntered;
        /// <summary>Sound effect name and level in dB (stuk, clank, steps).</summary>
        public event Action<string, float> Sound;
        /// <summary>Tap on the microphone.</summary>
        public event Action Tap;
        /// <summary>A line started. The adapter displays a subtitle if no recording is available.</summary>
        public event Action<Cue> CueStarted;
        /// <summary>Request playback of "roll_&lt;id&gt;". Play nothing if the recording is missing.</summary>
        public event Action<string> VoiceRequested;
        /// <summary>Seconds remaining in Yarik's line for mouth animation.</summary>
        public event Action<float> YarikSpeaks;
        /// <summary>One-shot stage event. Values are "ask" (audience question), "speaker", "turn" (Yarik turns) and "rx" (radio reception).</summary>
        public event Action<string> StageEvent;
        public event Action RoofRequested;

        private readonly HashSet<string> _events = new HashSet<string>();
        private string _lastCue = "";
        private readonly List<Cue> _none = new List<Cue>();

        public PrologueFlow()
        {
            Cases.Sound += (name, db) => Sound?.Invoke(name, db);
        }

        /// <summary>start() begins the prologue from the start with the car and rain.</summary>
        public void Start()
        {
            Running = true;
            Restart();
        }

        /// <summary>start_in_room() goes straight to room 203 after arrival.</summary>
        public void StartInRoom()
        {
            Running = true;
            EnterBeat(Beat.Room);
        }

        /// <summary>R restarts the drive.</summary>
        public void Restart()
        {
            SpeakerStarted = false;
            BirdVisible = false;
            AudienceVisible = false;
            Cases.Reset();
            CasesVisible = true;
            ReceiverVisible = false;
            HatchOpen = false;
            HatchAngle = 0f;
            LampEnergy = 0f;
            SchoolLights = 1f;
            RainVisible = true;
            Rain = 0.84f;
            Wind = 0.52f;
            BootOpen = 0f;
            StationText = "";
            EnterBeat(Beat.Drive);
        }

        public void HandleKey(PrologueKey key)
        {
            if (!Running) return;
            switch (key)
            {
                case PrologueKey.R: Restart(); break;
                case PrologueKey.F2: if (State != Beat.Later) EnterBeat(Beat.Later); break;
                case PrologueKey.E:
                case PrologueKey.Space:
                case PrologueKey.Enter: Advance(); break;
            }
        }

        /// <summary>Advance manually with E, Space or Enter only when the current beat and timing allow.</summary>
        public void Advance()
        {
            switch (State)
            {
                case Beat.Drive: EnterBeat(Beat.Park); break;
                case Beat.Park: EnterBeat(Beat.Boot); break;
                case Beat.Boot: if (T >= BootReady) EnterBeat(Beat.Lift); break;
                case Beat.Room: if (T >= RoomReady) EnterBeat(Beat.Reply); break;
                case Beat.Hatch: EnterBeat(Beat.Climb); break;
                case Beat.Radio: EnterBeat(Beat.Live); break;
            }
        }

        public void Tick(float dt)
        {
            if (Running) Frame(dt);
        }

        private bool Once(string key, float at)
        {
            if (T < at || _events.Contains(key)) return false;
            _events.Add(key);
            return true;
        }

        private void EnterBeat(Beat next)
        {
            State = next;
            _events.Clear();
            _lastCue = "";
            T = 0f;
            switch (State)
            {
                case Beat.Boot:
                    break;
                case Beat.Room:
                    Cases.Reset();
                    CasesVisible = false;
                    BootOpen = 0f;
                    AudienceVisible = true;
                    BirdVisible = true;
                    RainVisible = false;
                    Rain = 0.15f;
                    Wind = 0.08f;
                    break;
                case Beat.Evac:
                    SchoolLights = 0.3f;
                    break;
                case Beat.Hatch:
                    AudienceVisible = false;
                    BirdVisible = true;
                    LampEnergy = 0f;
                    break;
                case Beat.Climb:
                    Sound?.Invoke("metal", -16f);
                    break;
                case Beat.Radio:
                    HatchOpen = false;
                    HatchAngle = 0f;
                    ReceiverVisible = true;
                    StationText = "ОЖИД.";
                    RainVisible = true;
                    Rain = 0.85f;
                    Wind = 0.53f;
                    break;
                case Beat.Live:
                    StationText = "ЭФИР";
                    break;
            }
            BeatEntered?.Invoke(State);
            Frame(0f);
        }

        private void Dialogue()
        {
            foreach (var cue in ArrivalLines.For(State))
            {
                if (T < cue.Start || T >= cue.End) continue;
                if (SubtitlesEnabled) Subtitle = cue.Speaker + "    " + cue.Text;
                string key = cue.Start.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "_" + cue.Id;
                if (_lastCue != key)
                {
                    _lastCue = key;
                    if (cue.IsYarik)
                    {
                        SpeakerStarted = true;
                        YarikSpeaks?.Invoke(cue.End - T);
                    }
                    CueStarted?.Invoke(cue);
                    VoiceRequested?.Invoke(cue.VoiceKey);
                }
                break;
            }
        }

        private void Frame(float dt)
        {
            T += dt;
            Caption = "";
            Action = "";
            Subtitle = "";
            Skip = "F2   К крыше";
            ShadeAlpha = 0f;
            Dialogue();
            if (State == Beat.Drive || State == Beat.Live)
            {
                if (Once("tap1", 0.08f) || Once("tap2", 0.33f)) Tap?.Invoke();
            }
            switch (State)
            {
                case Beat.Drive:
                {
                    float u = Math.Min(1f, Math.Max(0f, T / DriveSeconds));
                    DriveU = u;
                    DriveProgress = 1.5f * u - 0.5f * u * u * u;
                    Brake = Ease.Smoothstep(0.62f, 0.87f, u) * (1f - Ease.Smoothstep(0.89f, 1.0f, u));
                    Throttle = 1f - u * u;
                    ShadeAlpha = 1f - Ease.Smoothstep(0f, 0.54f, T);
                    Caption = "КВАРТАЛ  01     /     ПЕРЕКЛИЧКА";
                    Action = "Пробел   Пропустить поездку";
                    if (u >= 1f) EnterBeat(Beat.Park);
                    break;
                }
                case Beat.Park:
                    Action = "E   Открыть багажник";
                    break;
                case Beat.Boot:
                {
                    float k = Ease.Smoothstep(0f, 1.05f, T);
                    BootOpen = k;
                    if (k >= 1f) Action = "Мышь   Осмотреться      E   Забрать кофры";
                    break;
                }
                case Beat.Lift:
                    Cases.Update(T);
                    ShadeAlpha = Ease.Smoothstep(4.35f, 4.91f, T);
                    if (T >= LiftEnds)
                    {
                        Sound?.Invoke("boot1", -16f);
                        EnterBeat(Beat.Room);
                    }
                    break;
                case Beat.Room:
                    Caption = T < RoomReady ? "КАБИНЕТ  203" : "ПО ОТЧЁТУ ВЫВЕЗЕНЫ    74 / 74";
                    ShadeAlpha = 1f - Ease.Smoothstep(0f, 0.58f, T);
                    if (T >= RoomReady) Action = "Мышь   Осмотреться      E   Прислушаться";
                    break;
                case Beat.Reply:
                    if ((T >= 1.86f && T < 2.59f) || (T >= 10.67f && T < 11.40f))
                        Caption = "ГРОМКАЯ СВЯЗЬ     /     [кашель]";
                    if (Once("ask", 3.85f)) StageEvent?.Invoke("ask");
                    if (Once("speaker", 8.93f)) StageEvent?.Invoke("speaker");
                    if (Once("turn", 12.46f)) StageEvent?.Invoke("turn");
                    if (T >= ReplyEnds) EnterBeat(Beat.Evac);
                    break;
                case Beat.Evac:
                    LampEnergy = 0.82f * Ease.Smoothstep(0.4f, 0.8f, T);
                    ShadeAlpha = 0.92f * (1f - Ease.Smoothstep(0.1f, 0.56f, T)) + Ease.Smoothstep(17.65f, 18.17f, T);
                    if (T >= EvacEnds) EnterBeat(Beat.Hatch);
                    break;
                case Beat.Hatch:
                    ShadeAlpha = 1f - Ease.Smoothstep(0f, 0.42f, T);
                    Action = "E   Подняться за Яриком";
                    break;
                case Beat.Climb:
                    HatchAngle = 1.83f * Ease.Smoothstep(0.1f, 0.89f, T);
                    for (int i = 0; i < 7; i++)
                        if (Once("step" + i, 1.72f + i * 0.54f)) Sound?.Invoke("rung" + (i % 2), -16f);
                    ShadeAlpha = Ease.Smoothstep(5.53f, 6.08f, T);
                    if (T >= ClimbEnds) EnterBeat(Beat.Radio);
                    break;
                case Beat.Radio:
                    ShadeAlpha = 1f - Ease.Smoothstep(0f, 0.5f, T);
                    Action = "E   Выйти в эфир";
                    break;
                case Beat.Live:
                    if (Once("rx", 3.47f))
                    {
                        StationText = "ПРИЁМ";
                        StageEvent?.Invoke("rx");
                    }
                    if (T >= LiveEnds) EnterBeat(Beat.Later);
                    break;
                case Beat.Later:
                    Skip = "";
                    ShadeAlpha = Ease.Smoothstep(0f, 0.38f, T);
                    if (T >= 0.39f) Subtitle = "КВАРТАЛ 01     /     ОТВЕТ СО СТАДИОНА";
                    if (T >= RoofAt && Running)
                    {
                        Running = false;
                        RoofResumed = true;
                        RoofRequested?.Invoke();
                    }
                    break;
            }
            Action = Action.Replace("E   ", KeyE + "   ").Replace("Пробел   ", KeySpace + "   ");
        }
    }
}
