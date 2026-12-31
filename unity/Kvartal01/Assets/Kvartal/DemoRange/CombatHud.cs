using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Vehicles.Pilot;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Kvartal.DemoRange
{
    /// <summary>Player combat feedback: health, red edge, hit direction arrows and the death screen.</summary>
    public sealed class CombatHud : MonoBehaviour
    {
        System.Func<bool> requestRestart;
        System.Func<bool> inCutscene;
        System.Func<int, int, float> hudScale;
        bool appPaused;
        int focusFrame = -1;
        static readonly Color Blood = new Color(.78f, .05f, .03f);
        static readonly Color ArrowInner = new Color(1f, .25f, .18f);
        static readonly Color ArrowOuter = new Color(.10f, 0f, 0f);

        readonly HurtMeter hurt = new HurtMeter();
        readonly DamageOverlay overlay = new DamageOverlay();
        readonly DownedRestart restart = new DownedRestart();
        PlayerHealth health;
        NivaPilot pilot;
        Camera view;
        Texture2D edge;
        GUIStyle title, caption, hp;

        internal DamageOverlay Overlay => overlay;
        public DamageOverlay.Impact? LatestVisibleHit =>
            overlay.ArrowsVisible && overlay.Impacts.Count > 0
                ? overlay.Impacts[overlay.Impacts.Count - 1] : (DamageOverlay.Impact?)null;

        internal void Bind(PlayerHealth player, NivaPilot driver, Camera camera, System.Func<bool> onRestart,
            System.Func<bool> cinematic, System.Func<int, int, float> scale)
        {
            Unbind();
            requestRestart = onRestart;
            inCutscene = cinematic;
            hudScale = scale;
            health = player;
            pilot = driver;
            view = camera;
            health.Damaged += OnDamaged;
        }

        internal void Unbind()
        {
            if (health != null) health.Damaged -= OnDamaged;
            health = null;
            requestRestart = null;
            inCutscene = null;
            hudScale = null;
            hurt.Reset();
            overlay.Reset();
            restart.Tick(0, false, false);
        }

        void OnDestroy()
        {
            Unbind();
            if (edge) Destroy(edge);
        }

        void OnDamaged(double amount)
        {
            hurt.Add(amount);
            overlay.OnHit(amount, health.HitDirection);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!ReplayWindow.Virtual) focusFrame = Time.frameCount;
        }

        void OnApplicationPause(bool paused)
        {
            appPaused = paused;
            focusFrame = Time.frameCount;
        }

        // LateUpdate sees the menu decision for this frame, including simultaneous Esc and R.
        void LateUpdate()
        {
            if (health == null) return;
            bool active = !appPaused && ReplayWindow.Focused && focusFrame != Time.frameCount &&
                !pilot.MenuPaused && !pilot.ComparisonOpen && Time.timeScale > 0f;
            if (active)
            {
                hurt.Tick(Time.deltaTime);
                overlay.Update(Time.deltaTime, hurt.Value, health.Hp, health.IsDowned);
            }
            restart.Tick(Time.deltaTime, health.IsDowned, active && health.IsDowned && RestartPressed(),
                active, requestRestart);
        }

        static bool RestartPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current?.rKey.wasPressedThisFrame == true;
#else
            return Input.GetKeyDown(KeyCode.R);
#endif
        }

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || health == null || !view ||
                pilot.MenuPaused || pilot.ComparisonOpen || (!health.IsDowned && inCutscene())) return;
            Matrix4x4 matrix = GUI.matrix;
            Color color = GUI.color;
            float scale = hudScale(Screen.width, Screen.height);
            Matrix4x4 scaled = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale, height = Screen.height / scale;
            GUI.matrix = scaled;
            Styles();
            if (health.IsDowned) DrawDowned(width, height);
            else
            {
                DrawEdge(width, height);
                DrawArrows(scaled, width, height);
                GUI.matrix = scaled;
                if (!pilot.IsDriving) DrawHealth();
            }
            GUI.matrix = matrix;
            GUI.color = color;
        }

        void DrawEdge(float width, float height)
        {
            float alpha = (float)System.Math.Max(hurt.Value * .75, overlay.Critical * (.35 + .35 * overlay.Pulse));
            if (alpha <= 0f) return;
            if (!edge) edge = MakeEdge();
            GUI.color = new Color(Blood.r, Blood.g, Blood.b, alpha);
            GUI.DrawTexture(new Rect(0f, 0f, width, height), edge);
        }

        // Transparent in the middle, opaque toward the screen border.
        static Texture2D MakeEdge()
        {
            const int size = 128;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + .5f) / size * 2f - 1f, dy = (y + .5f) / size * 2f - 1f;
                float t = Mathf.InverseLerp(.55f, 1.25f, Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * t * t * (3f - 2f * t)));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        void DrawArrows(Matrix4x4 scaled, float width, float height)
        {
            if (!overlay.ArrowsVisible) return;
            double yaw = UnityAxes.YawToCore(view.transform.eulerAngles.y);
            foreach (var impact in overlay.Impacts)
            {
                if (!DamageOverlay.TryArrow(impact, yaw, width, height, out var arrow)) continue;
                var tip = new Vector2(arrow.Tip.X, arrow.Tip.Y);
                var left = new Vector2(arrow.Left.X, arrow.Left.Y);
                var right = new Vector2(arrow.Right.X, arrow.Right.Y);
                Color outer = ArrowOuter, inner = ArrowInner;
                outer.a = arrow.OuterAlpha;
                inner.a = arrow.InnerAlpha;
                Line(scaled, left, tip, arrow.OuterWidth, outer);
                Line(scaled, tip, right, arrow.OuterWidth, outer);
                Line(scaled, left, tip, arrow.InnerWidth, inner);
                Line(scaled, tip, right, arrow.InnerWidth, inner);
                GUI.matrix = scaled;
                GUI.color = inner;
                GUI.DrawTexture(new Rect(arrow.Dot.X - arrow.DotRadius, arrow.Dot.Y - arrow.DotRadius,
                    arrow.DotRadius * 2f, arrow.DotRadius * 2f), Texture2D.whiteTexture);
            }
        }

        static void Line(Matrix4x4 scaled, Vector2 from, Vector2 to, float width, Color color)
        {
            Vector2 along = to - from;
            float angle = Mathf.Atan2(along.y, along.x) * Mathf.Rad2Deg;
            GUI.matrix = scaled * Matrix4x4.TRS(from, Quaternion.Euler(0f, 0f, angle), Vector3.one);
            GUI.color = color;
            GUI.DrawTexture(new Rect(0f, -width * .5f, along.magnitude, width), Texture2D.whiteTexture);
        }

        void DrawHealth()
        {
            float left = 20f, top = 20f;
            float fraction = Mathf.Clamp01((float)(health.Hp / PlayerHealth.MaxHp));
            Fill(new Rect(left, top, 224f, 28f), new Color(.055f, .073f, .078f, .88f));
            Fill(new Rect(left + 10f, top + 19f, 204f, 4f), new Color(1f, 1f, 1f, .18f));
            Fill(new Rect(left + 10f, top + 19f, 204f * fraction, 4f),
                health.Hp <= DamageOverlay.LowHp ? ArrowInner : Color.white);
            GUI.color = Color.white;
            GUI.Label(new Rect(left + 10f, top - 1f, 204f, 22f), (pilot.District ? "Здоровье " : "Health ") + System.Math.Ceiling(health.Hp).ToString("0"), hp);
        }

        void DrawDowned(float width, float height)
        {
            float fade = Mathf.Clamp01((float)restart.Elapsed);
            Fill(new Rect(0f, 0f, width, height), new Color(.16f, 0f, 0f, Mathf.Lerp(.35f, .82f, fade)));
            GUI.color = Color.white;
            GUI.Label(new Rect(0f, height * .5f - 70f, width, 60f), OneMapText.Ui("You are down"), title);
            string hint = restart.Pending ? "Restarting..." :
                restart.ManualOnly ? "Restart failed. Press R to retry." :
                restart.Failed ? $"Restart failed. Retrying in {System.Math.Ceiling(restart.Remaining):0}" :
                $"Restarting in {System.Math.Ceiling(restart.Remaining):0}";
            if (!restart.Pending && !restart.ManualOnly && restart.Elapsed >= DownedRestart.ManualDelay)
                hint += "    ·    R  restart now";
            if (pilot.District)
            {
                hint = restart.Pending ? "Возвращение…" : restart.ManualOnly ? "Нажмите R, чтобы вернуться" :
                    $"Возвращение через {System.Math.Ceiling(restart.Remaining):0} с";
                if (!restart.Pending && !restart.ManualOnly && restart.Elapsed >= DownedRestart.ManualDelay)
                    hint += "     R   Вернуться сейчас";
            }
            GUI.Label(new Rect(0f, height * .5f + 4f, width, 30f), hint, caption);
        }

        static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }

        void Styles()
        {
            if (title != null) return;
            title = new GUIStyle(GUI.skin.label) { fontSize = 44, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = Color.white;
            caption = new GUIStyle(title) { fontSize = 18 };
            hp = new GUIStyle(GUI.skin.label) { fontSize = 14 };
            hp.normal.textColor = Color.white;
            if (pilot.District) hp.font = title.font = caption.font = Resources.Load<Font>("KvartalPauseFont");
        }
    }
}
