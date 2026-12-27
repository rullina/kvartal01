using UnityEngine;
using UnityEngine.SceneManagement;

namespace Kvartal.EnemyBrain.Lab
{
    // Standalone scene. It never attaches to a live officer or the game camera.
    public sealed class BrainLab : MonoBehaviour
    {
        readonly Replay[] actors = new Replay[3];
        readonly string[] labels = new string[3];
        readonly string[] details = new string[3];
        readonly Color ink = new Color(.065f, .09f, .12f);
        readonly Color panel = new Color(.105f, .15f, .19f);
        readonly Color mint = new Color(.32f, .88f, .74f);
        readonly Color amber = new Color(1, .72f, .35f);
        GUIStyle title, body, caption;
        float accumulator;
        bool paused;

        // Test builds open the standalone scene from the courtyard player.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Launch()
        {
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-kvBrainLab") >= 0
                && SceneManager.GetActiveScene().name != "EnemyBrain" && Application.CanStreamedLevelBeLoaded("EnemyBrain"))
                SceneManager.LoadScene("EnemyBrain");
        }

        void Awake()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Debug.Log("KV-BRAIN READY");
            var camera = gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = ink;
            camera.cullingMask = 0;
            Restart();
        }

        void Restart()
        {
            accumulator = 0;
            for (int i = 0; i < actors.Length; i++)
            {
                actors[i] = new Replay((Personality)i, (uint)(7 + i));
                UpdateLabel(i);
            }
        }

        void UpdateLabel(int i)
        {
            var actor = actors[i];
            var b = actor.Brain;
            labels[i] = $"{actor.Personality}     /     {b.Current}";
            details[i] = $"Will  {b.Will:P0}       Balance  {actor.Body.State.Balance:P0}       Aim error  {b.LastRequest.ErrorDegrees:F2}°";
        }

        void Step()
        {
            if (actors[0].Frame >= 1080) Restart();
            for (int i = 0; i < actors.Length; i++)
                if (actors[i].Step()) UpdateLabel(i);
        }

        void Update()
        {
            if (paused) return;
            accumulator += Time.unscaledDeltaTime;
            while (accumulator >= 1f / 60)
            {
                accumulator -= 1f / 60;
                Step();
            }
        }

        static void Fill(float x, float y, float w, float h, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        void OnGUI()
        {
            if (title == null)
            {
                title = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
                body = new GUIStyle(GUI.skin.label) { fontSize = 18 };
                caption = new GUIStyle(GUI.skin.label) { fontSize = 15 };
                title.normal.textColor = body.normal.textColor = Color.white;
                caption.normal.textColor = mint;
            }
            var previous = GUI.matrix;
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 600f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 960 * scale) / 2,
                (Screen.height - 600 * scale) / 2), Quaternion.identity, Vector3.one * scale);
            GUI.Label(new Rect(40, 22, 510, 38), "P2.3    /    Enemy decisions", title);
            GUI.Label(new Rect(40, 66, 440, 32), actors[0].Stage, body);
            if (GUI.Button(new Rect(603, 35, 96, 36), paused ? "Resume" : "Pause")) paused = !paused;
            if (GUI.Button(new Rect(712, 35, 96, 36), "Step")) { paused = true; Step(); }
            if (GUI.Button(new Rect(821, 35, 96, 36), "Restart")) Restart();
            Fill(40, 106, 880, 3, panel);
            Fill(40, 106, 880 * actors[0].Frame / 1080f, 3, amber);
            for (int i = 0; i < actors.Length; i++)
            {
                var actor = actors[i];
                int y = 132 + 136 * i;
                Fill(40, y, 880, 120, panel);
                Fill(40, y, 4, 120, actor.Brain.Will < Tuning.Break ? amber : mint);
                GUI.Label(new Rect(62, y + 16, 420, 35), labels[i], title);
                GUI.Label(new Rect(62, y + 66, 400, 36), actor.Brain.Reason, caption);
                GUI.Label(new Rect(476, y + 22, 438, 36), details[i], body);
                Fill(480, y + 72, 174, 8, ink);
                Fill(480, y + 72, 174 * actor.Brain.Will, 8, mint);
                Fill(680, y + 72, 208, 8, ink);
                Fill(680, y + 72, 208 * actor.Body.State.Balance, 8, amber);
            }
            GUI.Label(new Rect(40, 554, 890, 32), "Adult test actors    /    Fake bodies    /    18 s replay    /    Smaller aim error means tighter shots", caption);
            GUI.matrix = previous;
        }
    }
}
