using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Kvartal.Vehicles.Pilot.Tests
{
    public sealed class CourtyardPauseBindingsTests
    {
        [UnityTest]
        public IEnumerator KeyboardNavigationCallbacksAndReloadGuard()
        {
            yield return new EnterPlayMode();
            var scene = SceneManager.CreateScene("Pause bindings");
            var previousLock = Cursor.lockState;
            bool visible = Cursor.visible, audio = AudioListener.pause;
            float scale = Time.timeScale, volume = AudioListener.volume;
            var directory = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
            var menu = new CourtyardPauseMenu(scene, directory);
            try
            {
                bool saved = false, night = false, scenes = true;
                float intensity = 1;
                int loads = 0, restarts = 0;
                var actions = new CourtyardMenuActions
                {
                    Save = () => saved = true,
                    CanLoad = () => saved,
                    Load = () => ++loads == 2,
                    Restart = () => { restarts++; return false; },
                    IsEvening = () => night,
                    SetEvening = value => night = value,
                    CutscenesEnabled = () => scenes,
                    SetCutscenesEnabled = value => scenes = value,
                    StainIntensity = () => intensity,
                    SetStainIntensity = value => intensity = value,
                    TreatmentHint = "Hold J for 2 s on foot to stop bleeding",
                    Archery = true
                };
                menu.Bind(actions);
                Assert.IsFalse(menu.RequestRestart(Time.frameCount), "Unbound prompt");
                actions.AllowRestartPrompt = () => true;
                Assert.IsTrue(menu.RequestRestart(Time.frameCount));
                Assert.IsFalse(menu.RequestRestart(Time.frameCount));
                Assert.IsTrue(menu.Paused && AudioListener.pause);
                Assert.AreEqual(0f, Time.timeScale);
                var choices = menu.Root.GetComponentsInChildren<Button>();
                Assert.AreEqual(2, choices.Length);
                Assert.AreEqual("Cancel", choices[0].name);
                Assert.AreSame(choices[0].gameObject, EventSystem.current.currentSelectedGameObject);
                Assert.AreSame(choices[1], choices[0].navigation.selectOnRight);
                Assert.AreSame(choices[0], choices[1].navigation.selectOnLeft);
                EventSystem.current.SetSelectedGameObject(null);
                menu.KeepRestartSelection();
                Assert.AreSame(choices[0].gameObject, EventSystem.current.currentSelectedGameObject);
                EventSystem.current.SetSelectedGameObject(null);
                ExecuteEvents.Execute(menu.Root, new PointerEventData(EventSystem.current),
                    ExecuteEvents.pointerDownHandler);
                Assert.AreSame(choices[0].gameObject, EventSystem.current.currentSelectedGameObject);
                menu.Escape();
                Assert.AreEqual(0, restarts);
                Assert.IsFalse(menu.Paused);
                Assert.IsFalse(menu.RequestRestart(Time.frameCount), "Resume frame");
                yield return null;
                if (Application.isFocused)
                {
                    Assert.IsTrue(menu.RequestRestart(Time.frameCount));
                    var move = new AxisEventData(EventSystem.current)
                        { moveDir = MoveDirection.Right, moveVector = Vector2.right };
                    ExecuteEvents.Execute(choices[0].gameObject, move, ExecuteEvents.moveHandler);
                    menu.KeepRestartSelection();
                    Assert.AreSame(choices[1].gameObject, EventSystem.current.currentSelectedGameObject);
                    ExecuteEvents.Execute(choices[1].gameObject, new BaseEventData(EventSystem.current),
                        ExecuteEvents.submitHandler);
                    Assert.AreEqual(1, restarts, "Keyboard submit");
                    var click = new PointerEventData(EventSystem.current)
                        { button = PointerEventData.InputButton.Left };
                    ExecuteEvents.Execute(choices[1].gameObject, click, ExecuteEvents.pointerClickHandler);
                    Assert.AreEqual(2, restarts, "Pointer retry");
                    Assert.IsTrue(menu.Paused, "Rejected checkpoint");
                    ExecuteEvents.Execute(choices[0].gameObject, click, ExecuteEvents.pointerClickHandler);
                    Assert.IsFalse(menu.Paused, "Pointer cancellation");
                    yield return null;
                }
                menu.Escape();
                yield return null;
                var buttons = menu.Root.GetComponentsInChildren<Button>();
                var sliders = menu.Root.GetComponentsInChildren<Slider>();
                Assert.AreEqual(3, sliders.Length);
                Assert.AreEqual("Resume", buttons[0].name);
                Assert.AreEqual("Restart courtyard", buttons[1].name);
                Assert.AreSame(buttons[0].gameObject, EventSystem.current.currentSelectedGameObject);
                Button Find(string name) => Array.Find(buttons, button => button.name == name);
                var save = Find("Save game");
                var load = Find("Load game");
                Assert.IsFalse(load.interactable);
                Assert.AreSame(Find("Quit"), save.navigation.selectOnDown);
                Assert.AreSame(sliders[0], Find("Quit").navigation.selectOnDown);
                Assert.AreSame(buttons[0], Find("Blood stains").navigation.selectOnDown);
                Assert.IsNull(sliders[0].navigation.selectOnRight);
                Assert.IsNull(sliders[0].navigation.selectOnLeft);
                buttons[1].onClick.Invoke();
                Assert.IsTrue(menu.Paused);
                save.onClick.Invoke();
                Assert.IsTrue(menu.Paused && saved && load.interactable);
                Assert.AreSame(load, save.navigation.selectOnDown);
                Find("Lighting").onClick.Invoke();
                Find("Cutscenes").onClick.Invoke();
                Find("Blood stains").onClick.Invoke();
                Assert.IsTrue(night);
                Assert.IsFalse(scenes);
                Assert.AreEqual(0, intensity);
                load.onClick.Invoke();
                Assert.IsTrue(menu.Paused);
                menu.Escape();
                Assert.IsFalse(menu.Paused);
                Assert.IsTrue(menu.BlocksInput(Time.frameCount));
                menu.Escape();
                load.onClick.Invoke();
                load.onClick.Invoke();
                menu.Escape();
                Assert.AreEqual(2, loads);
                Assert.IsTrue(menu.Paused);
                Assert.AreEqual(0f, Time.timeScale);
            }
            finally
            {
                menu.Close();
                menu.DestroyUi();
                Time.timeScale = scale;
                AudioListener.volume = volume;
                AudioListener.pause = audio;
                Cursor.lockState = previousLock;
                Cursor.visible = visible;
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
                SceneManager.UnloadSceneAsync(scene);
            }
        }

        [UnityTearDown]
        public IEnumerator Exit()
        {
            if (Application.isPlaying) yield return new ExitPlayMode();
        }
    }
}
