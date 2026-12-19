using System;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.CharacterReactionDemo
{
    public sealed partial class ReactionDemo : MonoBehaviour
    {
        [SerializeField] TextAsset jointMap;
        [SerializeField] Shader lit;
        TestStage stage;
        ReactionRig rig;
        Mannequin mannequin;
        ImpactMarks marks;
        int view, hits, queued;
        float time;
        bool playing;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            var args = Environment.GetCommandLineArgs();
            if ((Array.IndexOf(args, "-kvReactionDemo") >= 0 || Array.IndexOf(args, "-kvReactionCheck") >= 0)
                && SceneManager.GetActiveScene().name != "CharacterReactionDemo")
                SceneManager.LoadScene("CharacterReactionDemo");
        }

        void Awake()
        {
            checking = Array.IndexOf(Environment.GetCommandLineArgs(), "-kvReactionCheck") >= 0;
            stage = new TestStage(transform, lit);
            rig = new ReactionRig(transform, jointMap);
            mannequin = new Mannequin(stage, rig);
            marks = new ImpactMarks(stage, mannequin);
            Replay(true);
        }

        void Replay(bool auto)
        {
            time = hits = queued = 0;
            playing = auto;
            rig.Reset();
            marks.Clear();
        }

        void Update()
        {
            if (checking) return;
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return;
            if (k.digit1Key.wasPressedThisFrame) view = 0;
            if (k.digit2Key.wasPressedThisFrame) view = 1;
            if (k.digit3Key.wasPressedThisFrame) view = 2;
            if (k.spaceKey.wasPressedThisFrame) queued = 1;
            if (k.fKey.wasPressedThisFrame) queued = 2;
            if (k.rKey.wasPressedThisFrame) Replay(false);
            if (k.enterKey.wasPressedThisFrame) Replay(true);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKeyDown(KeyCode.Alpha1)) view = 0;
            if (Input.GetKeyDown(KeyCode.Alpha2)) view = 1;
            if (Input.GetKeyDown(KeyCode.Alpha3)) view = 2;
            if (Input.GetKeyDown(KeyCode.Space)) queued = 1;
            if (Input.GetKeyDown(KeyCode.F)) queued = 2;
            if (Input.GetKeyDown(KeyCode.R)) Replay(false);
            if (Input.GetKeyDown(KeyCode.Return)) Replay(true);
#endif
            if (queued != 0) playing = false;
        }

        void FixedUpdate()
        {
            if (playing && ((hits == 0 && time >= 1.15f) || (hits == 1 && time >= 2.65f)
                || (hits == 2 && time >= 4.25f))) queued = hits == 2 ? 2 : 1;
            if (queued != 0)
            {
                int side = hits++ % 2 == 0 ? 1 : -1;
                Vector3 contact = marks.Stamp(hits % 3 == 0 ? 0 : side);
                rig.Impact(queued == 2, side, contact);
                if (hits == 3) playing = false;
                queued = 0;
            }
            rig.Step(Time.fixedDeltaTime);
            time += Time.fixedDeltaTime;
        }

        void LateUpdate() => stage.Aim(view, rig.Body[0].transform.position);

        static readonly string[] Keys = { "1 – 3", "Пробел", "F", "R", "Enter" };
        static readonly string[] Commands = { "Ракурс", "Толчок", "Падение", "Сброс", "Повтор" };
        GUIStyle heading, legend;
        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            heading ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 21 };
            legend ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = false };
            float scale = Mathf.Min(Screen.width / 1100f, Screen.height / 620f);
            var old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            string phase = rig.State switch {
                ReactionRig.Phase.Recoil => "Отклик",
                ReactionRig.Phase.Fall => "Падение",
                ReactionRig.Phase.Rise => "Восстановление",
                _ => "Стойка"
            };
            GUI.color = new Color(.04f, .09f, .14f, .87f);
            GUI.DrawTexture(new Rect(24, 23, 254, 79), Texture2D.whiteTexture);
            float right = Screen.width / scale - 202;
            GUI.DrawTexture(new Rect(right, 23, 178, 146), Texture2D.whiteTexture);
            GUI.color = new Color(1, .72f, .30f);
            GUI.DrawTexture(new Rect(24, 23, 4, 79), Texture2D.whiteTexture);
            GUI.Label(new Rect(44, 33, 228, 24), $"КВАРТАЛ  01    /    КАМЕРА  {view + 1}", legend);
            GUI.color = Color.white;
            GUI.Label(new Rect(42, 56, 230, 34), phase, heading);
            for (int i = 0; i < Keys.Length; ++i)
            {
                GUI.color = new Color(.56f, .86f, .91f);
                GUI.Label(new Rect(right + 16, 33 + 25 * i, 70, 24), Keys[i], legend);
                GUI.color = Color.white;
                GUI.Label(new Rect(right + 86, 33 + 25 * i, 90, 24), Commands[i], legend);
            }
            GUI.matrix = old;
        }

        void OnDestroy() => stage?.Dispose();
    }
}
