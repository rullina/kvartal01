using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using static Kvartal.Duel.DuelStage;

namespace Kvartal.Duel
{
    [DisallowMultipleComponent]
    public sealed class DuelScene : MonoBehaviour
    {
        [SerializeField] Shader lit;
        [SerializeField] Rules rules = new Rules();
        [SerializeField, Range(70, 110)] float horizontalFov = 94;
        [SerializeField, Range(.2f, 3)] float sensitivity = 1;
        [SerializeField] bool feedback = true;
        readonly List<Command> tape = new List<Command>();
        readonly AudioClip[] sounds = new AudioClip[6];
        Bout bout;
        DuelStage stage;
        AudioSource speaker;
        Command pending;
        Notice last;
        float impulse, flash;
        double bank;
        bool paused, playback, side, debugHit, debugBot, proof, suppressMouse;
        bool visible;
        CursorLockMode cursor;
        string saved;
        const uint Seed = 219;
        const string SceneName = "StandingDuel";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            var args = Environment.GetCommandLineArgs();
            if ((Array.IndexOf(args, "-kvDuel") >= 0 || Array.IndexOf(args, "-kvDuelProof") >= 0)
                && SceneManager.GetActiveScene().name != SceneName && Application.CanStreamedLevelBeLoaded(SceneName))
                SceneManager.LoadScene(SceneName, LoadSceneMode.Single);
        }

        void Awake()
        {
            cursor = Cursor.lockState;
            visible = Cursor.visible;
            stage = new DuelStage(transform, lit);
            speaker = gameObject.AddComponent<AudioSource>();
            for (int i = 0; i < sounds.Length; ++i) sounds[i] = stage.Own(Sound(i));
            bout = new Bout(rules);
            bout.Event += React;
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-kvDuelProof");
            proof = index >= 0 && index + 1 < args.Length;
            if (proof)
            {
                StartCoroutine(DuelProof.Capture(stage, args[index + 1]));
                return;
            }
            Restart(false);
        }

        void OnDestroy()
        {
            stage?.Dispose();
            Cursor.lockState = cursor;
            Cursor.visible = visible;
        }

        void OnApplicationFocus(bool focus)
        {
            if (!proof && !focus && stage != null) Pause(true);
        }

        void Pause(bool value)
        {
            paused = value;
            pending = default;
            suppressMouse = true;
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
        }

        void Restart(bool replay)
        {
            playback = replay && tape.Count > 0;
            if (!playback) tape.Clear();
            bank = impulse = flash = 0;
            last = default;
            saved = null;
            speaker.Stop();
            bout.Reset();
            Pause(false);
        }

        void Save()
        {
            string file = "duel-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".csv";
            var copy = new Bout(rules);
            using var log = new DuelLog(Path.Combine(Application.persistentDataPath, file));
            log.Begin(copy, "local", Seed);
            foreach (var cmd in tape) log.Record(cmd, copy.Play(cmd));
            saved = file;
        }

        void Update()
        {
            if (proof) return;
            var k = Keyboard.current;
            var m = Mouse.current;
            if (k == null || m == null) return;
            if (k.escapeKey.wasPressedThisFrame) Pause(!paused);
            if (k.rKey.wasPressedThisFrame) Restart(false);
            if (k.tKey.wasPressedThisFrame) Restart(true);
            if (k.f9Key.wasPressedThisFrame) Save();
            if (k.f3Key.wasPressedThisFrame) debugHit = !debugHit;
            if (k.f4Key.wasPressedThisFrame) debugBot = !debugBot;
            if (k.vKey.wasPressedThisFrame)
            {
                side = !side;
                stage.Side.enabled = side;
                stage.Eyes.enabled = !side;
            }
            if (paused)
            {
                if (k.enterKey.wasPressedThisFrame && Application.isFocused) Pause(false);
                if (k.backspaceKey.wasPressedThisFrame)
                {
                    if (SceneManager.GetActiveScene().buildIndex > 0) SceneManager.LoadScene(0, LoadSceneMode.Single);
                    else Application.Quit();
                }
                return;
            }
            if (!playback)
            {
                if (!suppressMouse)
                {
                    Vector2 delta = m.delta.ReadValue() * ((float)Kvartal.Core.Player.PlayerView.MouseSens * sensitivity);
                    pending.Turn += delta.x;
                    pending.Pitch += delta.y;
                    if (m.leftButton.wasPressedThisFrame) pending.Attack = Strike.Jab;
                    if (m.rightButton.wasPressedThisFrame) pending.Attack = Strike.Cross;
                }
                suppressMouse = false;
                if (k.eKey.wasPressedThisFrame) pending.Attack = Strike.Kick;
                pending.Guard = k.fKey.isPressed ? Cover.High : k.cKey.isPressed ? Cover.Ribs : Cover.Open;
                pending.Forward = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);
                pending.Right = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
                pending.Step |= k.spaceKey.wasPressedThisFrame;
                pending.Cancel |= k.qKey.wasPressedThisFrame;
            }
            bank += Time.unscaledDeltaTime * (playback && k.leftShiftKey.isPressed ? .25 : 1);
            while (bank >= Bout.Dt)
            {
                bank -= Bout.Dt;
                if (playback && bout.Tick >= tape.Count) { Pause(true); break; }
                if (!playback && bout.Stopped && Mathf.Max(bout.Player.FallTime, bout.Rival.FallTime) > .7f)
                    break;
                var cmd = playback ? tape[bout.Tick] : pending;
                if (!playback)
                {
                    cmd.Turn = Mathf.Clamp(cmd.Turn, -.23f, .23f);
                    cmd.Pitch = Mathf.Clamp(cmd.Pitch, -.23f, .23f);
                    pending.Turn -= cmd.Turn;
                    pending.Pitch -= cmd.Pitch;
                    pending.Attack = Strike.None;
                    pending.Step = pending.Cancel = false;
                    tape.Add(cmd);
                }
                impulse *= .84f;
                flash -= Bout.Dt;
                bout.Play(cmd);
            }
            stage.Present(bout, horizontalFov, feedback ? impulse : 0);
        }

        void React(Notice n)
        {
            if (n.Cue != Cue.Contact) return;
            last = n;
            flash = .28f;
            bool incoming = n.Actor == 1, block = n.Impact.Result == Result.Block;
            impulse = incoming ? (block ? .38f : Mathf.Min(1.8f, n.Impact.Force * 1.5f)) : -.25f;
            int sound = (block ? 0 : n.Impact.Zone == Zone.Head ? 2 : 4) + (incoming ? 1 : 0);
            speaker.PlayOneShot(sounds[sound], .18f + .33f * Mathf.Clamp01(n.Impact.Force));
        }

        static AudioClip Sound(int type)
        {
            const int rate = 24000;
            var clip = AudioClip.Create("Контакт " + type, 4320, 1, rate, false);
            var samples = new float[clip.samples];
            var random = new System.Random(721 + type);
            float hz = type < 2 ? 216 : type < 4 ? 128 : 84;
            if (type % 2 != 0) hz *= .75f;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float grit = (float)(random.NextDouble() * 2 - 1);
                samples[i] = .53f * Mathf.Exp(-t * 29) * Mathf.Sin(6.283f * t * hz * (1.4f - 2.3f * t))
                    + .33f * grit * Mathf.Exp(-t * (type < 2 ? 92 : 154));
            }
            clip.SetData(samples, 0);
            return clip;
        }

        static string Outcome(Result result) => result switch {
            Result.Partial => "ЧАСТИЧНО", Result.Block => "БЛОК", Result.Glance => "ВСКОЛЬЗЬ", _ => "ПОПАДАНИЕ"
        };

        void OnGUI()
        {
            if (proof) return;
            float scale = Mathf.Min(Screen.width / 1180f, Screen.height / 640f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float w = Screen.width / scale, h = Screen.height / scale;
            var text = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter };
            void Panel(float x, float y, float width, string line)
            {
                GUI.color = new Color(.04f, .07f, .1f, .86f);
                GUI.DrawTexture(new Rect(x, y, width, 36), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(x, y, width, 36), line, text);
            }
            Panel(22, 18, 358, $"Вы   {bout.Player.Health:F0}     Силы  {100 - bout.Player.Fatigue * 100:F0}%     Опора  {bout.Player.Support * 100:F0}%");
            Panel(w - 235, 18, 213, $"Соперник   {bout.Rival.Health:F0}");
            if (debugBot) Panel(22, 62, 425, "NPC   " + bout.Decision);
            if (playback) Panel(w / 2 - 92, 18, 184, "ПОВТОР  ·  Shift ¼");
            if (flash > 0)
            {
                bool hit = last.Actor == 1;
                var dir = (hit ? -1 : 1) * Vector3.Dot(World(last.Impact.Direction), World(Motion.Right(bout.Player.Yaw)));
                Panel(w / 2 - 145, 68, 290, (hit ? "По вам  " : "Вы  ") + Outcome(last.Impact.Result) +
                    (dir < -.2f ? "  ←" : dir > .2f ? "  →" : "  ↑"));
                if (debugHit)
                {
                    Vector3 p = (side ? stage.Side : stage.Eyes).WorldToScreenPoint(World(last.Impact.Point));
                    GUI.color = last.Impact.Result == Result.Block ? Color.cyan : Color.yellow;
                    if (p.z > 0) GUI.DrawTexture(new Rect(p.x / scale - 6, h - p.y / scale - 6, 12, 12), Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    Panel(22, 104, 425, $"{last.Impact.Zone}   {last.Impact.Speed:F1} м/с    {last.Distance:F2} м");
                }
            }
            if (paused || bout.Tick < 600)
                Panel(w / 2 - 526, h - 54, 1052, "WASD  ход     ЛКМ / ПКМ  прямые     E  нога     F / C  верх / корпус     Пробел  шаг     Q  отмена     Esc  пауза");
            if (bout.Stopped) Panel(w / 2 - 246, h * .36f, 492,
                (bout.Player.Down ? "Вы потеряли опору" : "Соперник на полу") + "    ·    R  заново    T  повтор");
            if (paused)
            {
                float x = w / 2 - 340, y = h / 2 - 92;
                Panel(x, y, 680, "Enter  продолжить     R  сброс     T  повтор     V  ракурс     Backspace  выход");
                Panel(x, y + 38, 680, "F3  контакты      F4  решения NPC      F9  сохранить CSV");
                Panel(x, y + 76, 680, $"Обзор   {horizontalFov:F0}°                       Чувствительность   {sensitivity:F1}");
                horizontalFov = GUI.HorizontalSlider(new Rect(x + 62, y + 116, 230, 20), horizontalFov, 70, 110);
                sensitivity = GUI.HorizontalSlider(new Rect(x + 375, y + 116, 230, 20), sensitivity, .2f, 3);
                feedback = GUI.Toggle(new Rect(x + 240, y + 144, 280, 30), feedback, "Отклик камеры");
                if (saved != null) Panel(x, y + 182, 680, saved);
            }
            GUI.matrix = old;
        }
    }
}
