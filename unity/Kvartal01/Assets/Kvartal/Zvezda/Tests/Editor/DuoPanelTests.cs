using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Kvartal.I13.Tests
{
    public sealed class DuoPanelTests
    {
        readonly List<(string id, float value)> events = new List<(string, float)>();
        GameObject root;
        DuoPanel panel;

        [SetUp]
        public void SetUp()
        {
            events.Clear();
            root = new GameObject("DuoPanel tests");
            panel = root.AddComponent<DuoPanel>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [Test]
        public void F2EscapePauseAndDisableDoNotEmitCommands()
        {
            Keys(f2: true);
            Assert.That(panel.IsOpen, Is.False);
            Bind();
            Keys(f2: true);
            Assert.That(panel.IsOpen, Is.True);
            Keys(f2: true);
            Assert.That(panel.IsOpen, Is.False);
            Keys(f2: true);
            Keys(escape: true, f2: true);
            Assert.That(panel.IsOpen, Is.False);
            Keys(f2: true);
            panel.SetPaused(true);
            Keys(f2: true);
            Assert.That(panel.IsOpen, Is.False);
            panel.SetPaused(false);
            Assert.That(panel.IsOpen, Is.False);
            Keys(f2: true);
            panel.enabled = false;
            Assert.That(panel.IsOpen, Is.False);
            Slide("speed", .5f);
            Keys(f2: true);
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(events, Is.Empty);
        }

        [Test]
        public void InactivePanelCannotCaptureInputOrChangeSpeed()
        {
            Bind();
            Keys(f2: true);
            Assert.That(panel.IsOpen, Is.True);
            root.SetActive(false);
            Assert.That(panel.IsOpen, Is.False);
            Slide("speed", .5f);
            Keys(f2: true);
            Assert.That(panel.IsOpen, Is.False);
            Assert.That(events, Is.Empty);
        }

        [Test]
        public void SliderUpdatesAreSilentAndOnlyChangedValuesAreEmitted()
        {
            Bind();
            panel.SetSlider("arsa.a", "Mass", -1f, 1f, 4f);
            Keys(f2: true);
            Slide("arsa.a", 1f);
            Slide("arsa.a", .5f);
            Slide("arsa.a", .5f);
            panel.SetSlider("arsa.a", "Mass", -1f, 1f, .25f);
            Slide("arsa.a", .25f);
            Slide("speed", 0f);
            Slide("speed", float.NaN);
            Slide("speed", 2f);
            Keys(escape: true);
            Slide("speed", .75f);
            Assert.That(events, Is.EqualTo(new[] { ("arsa.a", .5f), ("speed", .25f), ("speed", 1f) }));
        }

        [Test]
        public void EachEngineHasThreeSlotsAndUnavailableSettingsCanBeRemoved()
        {
            Bind();
            Assert.That(Bounds().height, Is.EqualTo(204f));
            foreach (string prefix in new[] { "arsa.", "open." })
                for (int i = 0; i < 4; i++) panel.SetSlider(prefix + i, "Parameter", 0f, 1f, 0f);
            panel.SetSlider("unknown", "Parameter", 0f, 1f, 0f);
            panel.SetSlider("open.", "Parameter", 0f, 1f, 0f);
            Assert.That(Bounds().height, Is.EqualTo(512f));
            panel.SetSlider("arsa.1", "Parameter", 0f, 2f, 1f);
            panel.SetSlider("arsa.2", "", 0f, 1f, 0f);
            panel.SetSlider("arsa.3", "Parameter", 0f, 1f, 0f);
            panel.SetSlider("open.2", "Parameter", 1f, 1f, 1f);
            Keys(f2: true);
            foreach (string id in new[] { "arsa.2", "open.2", "open.3", "unknown", "open." }) Slide(id, .5f);
            Slide("arsa.1", 1.5f);
            Slide("arsa.3", .5f);
            Assert.That(events, Is.EqualTo(new[] { ("arsa.1", 1.5f), ("arsa.3", .5f) }));
        }

        [Test]
        public void BindMovesIdentitiesAndReplacesTheReceiverAcrossRestart()
        {
            var camera = root.AddComponent<Camera>();
            camera.aspect = 16f / 9f;
            var left = Point(new Vector3(-1f, 0f, 5f));
            var right = Point(new Vector3(1f, 0f, 5f));
            Bind(camera, left, right);
            panel.SetSlider("open.a", "Parameter", 0f, 1f, .5f);
            Keys(f2: true);
            Assert.That(HeadX("arsaHead"), Is.LessThan(HeadX("openHead")));
            var replacement = new List<(string, float)>();
            panel.Bind(camera, right, left, (id, value) => replacement.Add((id, value)));
            panel.Bind(camera, right, left, (id, value) => replacement.Add((id, value)));
            Assert.That(HeadX("arsaHead"), Is.GreaterThan(HeadX("openHead")));
            panel.SetSlider("open.a", "Parameter", 0f, 1f, .5f);
            panel.SetPaused(true);
            panel.SetPaused(false);
            Keys(f2: true);
            Slide("open.a", .75f);
            Slide("open.a", .75f);
            Assert.That(events, Is.Empty);
            Assert.That(replacement, Is.EqualTo(new[] { ("open.a", .75f) }));
        }

        [Test]
        public void HeadsBehindTheCameraOrOutsideItsFrustumAreHidden()
        {
            var camera = root.AddComponent<Camera>();
            Bind(camera, null, null);
            Assert.That(Project(Point(new Vector3(0f, 0f, 4f)), out var center), Is.True);
            Assert.That(center, Is.EqualTo(new Vector2(640f, 360f)));
            Assert.That(Project(Point(new Vector3(0f, 0f, -4f)), out _), Is.False);
            Assert.That(Project(Point(new Vector3(80f, 0f, 4f)), out _), Is.False);
            var hidden = Point(new Vector3(0f, 0f, 4f));
            hidden.gameObject.SetActive(false);
            Assert.That(Project(hidden, out _), Is.False);
        }

        [TestCase(1280, 720)]
        [TestCase(1920, 1080)]
        public void TagsAvoidTheReticleEachOtherAndThePanel(int screenWidth, int screenHeight)
        {
            foreach (string prefix in new[] { "arsa.", "open." })
                for (int i = 0; i < 3; i++) panel.SetSlider(prefix + i, "Parameter", 0f, 1f, 0f);
            float scale = Mathf.Min(screenWidth / 1280f, screenHeight / 720f);
            float width = screenWidth / scale, height = screenHeight / scale;
            var panelRect = Bounds(width);
            var reticle = new Rect(width / 2f - 56f, height / 2f - 42f, 112f, 84f);
            var aim = new Vector2(width / 2f, height / 2f + 15f);
            var first = Place(aim, 60f, width, panelRect, reticle, default);
            var second = Place(aim, 160f, width, panelRect, reticle, first);
            var atPanel = Place(new Vector2(panelRect.center.x, panelRect.center.y), 160f,
                width, panelRect, reticle, default);
            Assert.That(first.Overlaps(reticle), Is.False);
            Assert.That(second.Overlaps(reticle) || second.Overlaps(first), Is.False);
            Assert.That(atPanel.Overlaps(panelRect), Is.False);
            Assert.That(panelRect.Overlaps(reticle), Is.False);
            foreach (var rect in new[] { first, second, atPanel, panelRect })
            {
                Assert.That(rect.xMin * scale, Is.GreaterThan(0));
                Assert.That(rect.yMin * scale, Is.GreaterThan(0));
                Assert.That(rect.xMax * scale, Is.LessThan(screenWidth));
                Assert.That(rect.yMax * scale, Is.LessThan(screenHeight));
            }
        }

        [Test]
        public void ProjectFontContainsRussianLettersAndMultiplicationSign()
        {
            var font = Resources.Load<Font>("KvartalPauseFont");
            Assert.That(font, Is.Not.Null);
            foreach (char glyph in "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя×")
                Assert.That(font.HasCharacter(glyph), Is.True, $"U+{(int)glyph:X4}");
        }

        void Bind(Camera camera = null, Transform arsa = null, Transform open = null) =>
            panel.Bind(camera, arsa, open, (id, value) => events.Add((id, value)));

        Transform Point(Vector3 position)
        {
            var point = new GameObject("Head point").transform;
            point.SetParent(root.transform);
            point.position = position;
            return point;
        }

        float HeadX(string field)
        {
            var head = (Transform)typeof(DuoPanel).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance)
                .GetValue(panel);
            Assert.That(Project(head, out var pixel), Is.True);
            return pixel.x;
        }

        bool Project(Transform head, out Vector2 pixel)
        {
            object[] args = { head, 1280f, 720f, null };
            bool visible = (bool)Call("TryHeadPoint", args);
            pixel = (Vector2)args[3];
            return visible;
        }

        Rect Place(Vector2 head, float tagWidth, float width, Rect bounds, Rect reticle, Rect other)
        {
            object[] args = { head, tagWidth, width, bounds, reticle, other, null };
            Assert.That(Call("TryPlaceTag", args), Is.True);
            return (Rect)args[6];
        }

        Rect Bounds(float width = 1280f) => (Rect)Call("PanelBounds", width);
        void Keys(bool escape = false, bool f2 = false) => Call("HandleKeys", escape, f2);
        void Slide(string id, float value) => Call("ApplySliderInput", id, value);

        object Call(string name, params object[] args) => typeof(DuoPanel)
            .GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static)
            .Invoke(panel, args);
    }

    static class DuoPanelPreview
    {
        const string PreviewName = "DuoPanel Preview";
        static DuoPanel preview;
        static bool paused, settingsVisible;

        [MenuItem("Kvartal/I-13/Проверка DuoPanel")]
        static void Create()
        {
            var root = new GameObject(PreviewName);
            var camera = Camera.main;
            if (!camera) camera = new GameObject("DuoPanel Camera").AddComponent<Camera>();
            var left = Marker("Left point", .38f, .46f, .18f);
            var right = Marker("Right point", .62f, .46f, .18f);
            Marker("Reticle", .5f, .5f, .033f);
            var panel = root.AddComponent<DuoPanel>();
            preview = panel;
            paused = false;
            settingsVisible = true;
            PublishSettings(panel);
            var leftStart = left.position;
            var rightStart = right.position;
            bool swapped = false;
            Rebind();

            Transform Marker(string name, float x, float y, float size)
            {
                var marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                marker.name = name;
                marker.transform.SetParent(root.transform);
                marker.transform.position = camera.ViewportToWorldPoint(new Vector3(x, y, 5f));
                marker.transform.localScale = Vector3.one * size;
                return marker.transform;
            }

            void Rebind() => panel.Bind(camera, swapped ? right : left, swapped ? left : right, Receive);

            void Receive(string id, float value)
            {
                Debug.Log($"DUO-PANEL {id}={value}");
                switch (id)
                {
                    case "swap":
                        swapped = !swapped;
                        Rebind();
                        break;
                    case "reset":
                        left.position = leftStart;
                        right.position = rightStart;
                        swapped = false;
                        Rebind();
                        break;
                    case "defaults":
                        PublishSettings(panel);
                        break;
                }
            }
        }

        static void PublishSettings(DuoPanel panel)
        {
            foreach (string prefix in new[] { "arsa.", "open." })
            {
                panel.SetSlider(prefix + "first", settingsVisible ? "First parameter" : null, 0f, 1f, .5f);
                panel.SetSlider(prefix + "second", settingsVisible ? "Second parameter" : null, 0f, 1f, .25f);
                panel.SetSlider(prefix + "third", settingsVisible ? "Third parameter" : null, 0f, 1f, .75f);
            }
        }

        [MenuItem("Kvartal/I-13/Проверка DuoPanel", true)]
        static bool CanCreate() => EditorApplication.isPlaying && !GameObject.Find(PreviewName);

        [MenuItem("Kvartal/I-13/Пауза DuoPanel")]
        static void TogglePause() => preview.SetPaused(paused = !paused);

        [MenuItem("Kvartal/I-13/Настройки DuoPanel")]
        static void ToggleSettings()
        {
            settingsVisible = !settingsVisible;
            PublishSettings(preview);
        }

        [MenuItem("Kvartal/I-13/Пауза DuoPanel", true)]
        [MenuItem("Kvartal/I-13/Настройки DuoPanel", true)]
        static bool HavePreview() => EditorApplication.isPlaying && preview;
    }
}
