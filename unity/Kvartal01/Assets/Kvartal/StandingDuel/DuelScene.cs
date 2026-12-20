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
        Font hudFont;
        GUIStyle label, toggle;
        Command pending;
        Notice last;
        float impulse, flash;
        double bank;
        bool paused, playback, side, debugHit, debugBot, proof, suppressMouse;
        bool visible, inputCheck, live, moved, looked;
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
            inputCheck = Array.IndexOf(args, "-kvDuelKeys") >= 0;
            int index = Array.IndexOf(args, "-kvDuelProof");
            proof = index >= 0 && index + 1 < args.Length;
            if (proof)
            {
                StartCoroutine(DuelProof.Capture(stage, args[index + 1]));
                return;
            }
            hudFont = Resources.Load<Font>("KvartalPauseFont");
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
            if (inputCheck) Debug.Log("KV-DUEL FOCUS " + focus);
            if (!proof && !focus && stage != null) Pause(true);
        }

        void Pause(bool value)
        {
            paused = value;
            pending = default;
            suppressMouse = true;
            Cursor.lockState = value ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = value;
            if (inputCheck && paused) Debug.Log("KV-DUEL PAUSED");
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
            live = false;
            Pause(false);
            if (inputCheck) Debug.Log(playback ? "KV-DUEL REPLAY" : "KV-DUEL RESET");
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

        static void VerifyExit(Scene scene, LoadSceneMode mode)
        {
            SceneManager.sceneLoaded -= VerifyExit;
            bool ok = scene.buildIndex == 0 && mode == LoadSceneMode.Single;
            Debug.Log("KV-DUEL EXIT " + scene.name);
            Application.Quit(ok ? 0 : 1);
        }

        void Update()
        {
            if (proof) return;
            var k = Keyboard.current;
            var m = Mouse.current;
            if (inputCheck && Time.frameCount % 120 == 0)
                Debug.Log($"KV-DUEL FRAME {Time.frameCount} keyboard={k != null} mouse={m != null} focus={Application.isFocused} pause={paused} tick={bout.Tick}");
            if (k == null || m == null) return;
            if (inputCheck && (k.anyKey.wasPressedThisFrame || m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame))
                Debug.Log($"KV-DUEL DEVICE key={k.anyKey.isPressed} left={m.leftButton.isPressed} right={m.rightButton.isPressed}");
#if ENABLE_LEGACY_INPUT_MANAGER
            if (inputCheck && Input.anyKeyDown) Debug.Log("KV-DUEL LEGACY input received");
#endif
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
                if (inputCheck) Debug.Log("KV-DUEL VIEW " + (side ? "Side" : "Eyes"));
            }
            if (paused)
            {
                if (k.enterKey.wasPressedThisFrame && Application.isFocused) Pause(false);
                if (k.backspaceKey.wasPressedThisFrame)
                {
                    if (SceneManager.GetActiveScene().buildIndex > 0)
                    {
                        if (inputCheck) SceneManager.sceneLoaded += VerifyExit;
                        SceneManager.LoadScene(0, LoadSceneMode.Single);
                    }
                    else Application.Quit();
                }
                return;
            }
            // The first unscaled delta can include loading the courtyard and the ring.
            // Start the clock from the first visible pose, also after reset and resume.
            float elapsed = suppressMouse ? 0 : Time.unscaledDeltaTime;
            if (!playback)
            {
                if (!suppressMouse)
                {
                    Vector2 delta = m.delta.ReadValue() * ((float)Kvartal.Core.Player.PlayerView.MouseSens * sensitivity);
                    pending.Turn += delta.x;
                    pending.Pitch += delta.y;
                }
                if (m.leftButton.wasPressedThisFrame) pending.Attack = Strike.Jab;
                if (m.rightButton.wasPressedThisFrame) pending.Attack = Strike.Cross;
                if (k.eKey.wasPressedThisFrame) pending.Attack = Strike.Kick;
                if (inputCheck && pending.Attack != Strike.None)
                    Debug.Log($"KV-DUEL BUTTON {pending.Attack} tick={bout.Tick} free={bout.Player.Free}");
                pending.Guard = k.fKey.isPressed ? Cover.High : k.cKey.isPressed ? Cover.Ribs : Cover.Open;
                pending.Forward = (k.wKey.isPressed ? 1 : 0) - (k.sKey.isPressed ? 1 : 0);
                pending.Right = (k.dKey.isPressed ? 1 : 0) - (k.aKey.isPressed ? 1 : 0);
                pending.Step |= k.spaceKey.wasPressedThisFrame;
                pending.Cancel |= k.qKey.wasPressedThisFrame;
            }
            suppressMouse = false;
            bank += elapsed * (playback && k.leftShiftKey.isPressed ? .25 : 1);
            while (bank >= Bout.Dt)
            {
                bank -= Bout.Dt;
                if (playback && bout.Tick >= tape.Count) { Pause(true); break; }
                if (!playback && bout.Stopped && Mathf.Max(bout.Player.FallTime, bout.Rival.FallTime) > .85f)
                {
                    bank = 0;
                    break;
                }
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
                if (inputCheck && !playback)
                {
                    if (!moved && cmd.Forward > 0 && bout.Player.Velocity.LengthSquared() > 0)
                    {
                        moved = true;
                        Debug.Log($"KV-DUEL MOVE {bout.Player.Root}");
                    }
                    if (!looked && cmd.Turn != 0 && bout.Player.Yaw != 0)
                    {
                        looked = true;
                        Debug.Log($"KV-DUEL LOOK {bout.Player.Yaw}");
                    }
                }
            }
            stage.Present(bout, horizontalFov, feedback ? impulse : 0);
            if (inputCheck && !live && !playback && Application.isFocused && bout.Tick >= 5)
            {
                live = true;
                Debug.Log($"KV-DUEL LIVE tick={bout.Tick} cursor={Cursor.lockState}");
            }
        }

        void React(Notice n)
        {
            if (inputCheck && n.Actor == 0 && (n.Cue == Cue.Start || n.Cue == Cue.Ready || n.Cue == Cue.Step))
                Debug.Log($"KV-DUEL INPUT {n.Cue} {n.Strike} {n.High} {n.Low}");
            if (n.Cue != Cue.Contact) return;
            last = n;
            flash = .28f;
            var contact = new DuelFeedback(n);
            impulse = contact.Angle;
            speaker.PlayOneShot(sounds[contact.Sound], contact.Volume);
        }

        static AudioClip Sound(int type)
        {
            var samples = DuelFeedback.Samples(type);
            var clip = AudioClip.Create("Контакт " + type, samples.Length, 1, DuelFeedback.Rate, false);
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
            label ??= new GUIStyle(GUI.skin.label) { font = hudFont, fontSize = 17, alignment = TextAnchor.MiddleCenter };
            toggle ??= new GUIStyle(GUI.skin.toggle) { font = hudFont, fontSize = 17 };
            void Panel(float x, float y, float width, string line)
            {
                GUI.color = new Color(.04f, .07f, .1f, .86f);
                GUI.DrawTexture(new Rect(x, y, width, 36), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(x, y, width, 36), line, label);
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
                feedback = GUI.Toggle(new Rect(x + 240, y + 144, 280, 30), feedback, "Отклик камеры", toggle);
                if (saved != null) Panel(x, y + 182, 680, saved);
            }
            GUI.matrix = old;
        }
    }
}
