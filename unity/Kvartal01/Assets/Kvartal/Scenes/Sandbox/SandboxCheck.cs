using System;
using System.Collections;
using Kvartal.Core.Player.Adapter;
using Kvartal.SandboxPhysics;
using Kvartal.Weapons.Sandbox;
using UnityEngine;

namespace Kvartal.Sandbox
{
    // Opt-in player check. Commands enter at the input snapshot and pistol session,
    // never at a collider, hit receiver or simulated physics result.
    internal static class SandboxCheck
    {
        public static IEnumerator Run(SandboxSession scene, PlayerAdapter player, SandboxInput input,
            SandboxShooting pistol, SandboxInertTarget target, SandboxWindow window)
        {
            var steps = Steps(scene, player, input, pistol, target, window);
            float deadline = Time.realtimeSinceStartup + 60;
            while (true)
            {
                try
                {
                    Require(Time.realtimeSinceStartup < deadline, "timeout");
                    if (!steps.MoveNext()) break;
                }
                catch (Exception e)
                {
                    Debug.LogError("KV-SANDBOX FAIL " + e);
                    Application.Quit(1);
                    yield break;
                }
                yield return steps.Current;
            }
            Debug.Log("KV-SANDBOX PASS 2/2");
            Application.Quit(0);
        }

        static IEnumerator Steps(SandboxSession scene, PlayerAdapter player, SandboxInput input,
            SandboxShooting pistol, SandboxInertTarget target, SandboxWindow window)
        {
            Require(pistol.player == player && pistol.aimCamera == player.cam &&
                pistol.playerRoot == player.transform && player.cam.isActiveAndEnabled, "camera or player binding");
            pistol.controlsEnabled = false;
            var spawn = player.transform.position;
            var tick = new WaitForFixedUpdate();
            for (int pass = 1; pass <= 2; pass++)
            {
                var ammo = pistol.Session.Weapon.Ammo;
                Require(Vector3.Distance(player.transform.position, spawn) < .05f &&
                    ammo.Mag == ammo.MagSize && !ammo.Reloading && target.Hits == 0 &&
                    !window.Adapter.Broken && window.Adapter.paneCollider.enabled &&
                    window.Adapter.paneVisual.activeSelf && window.ActiveDebrisCount == 0 &&
                    pistol.Session.Simulator.Shots.Count == 0, "initial state");
                string state = pass == 1 ? "spawn" : "after-reset";
                Debug.Log($"KV-SANDBOX {pass} state={state} glass=intact shards=0 hits=0 ammo={ammo.Text}");
                for (int i = 0; i < 30; i++) yield return tick;
                input.WalkForCheck(false);
                for (int i = 0; i < 60; i++) yield return tick;
                var startRun = player.transform.position;
                float walk = startRun.z - spawn.z;
                input.WalkForCheck(true);
                float rise = 0;
                for (int i = 0; i < 60; i++)
                {
                    yield return tick;
                    rise = Mathf.Max(rise, player.transform.position.y - startRun.y);
                }
                float run = player.transform.position.z - startRun.z;
                Debug.Log($"KV-SANDBOX {pass} walk={walk:F2} run={run:F2} jump={rise:F2}");
                Require(walk > 2.8f && walk < 3.7f && run > 5 && run < 6.2f &&
                    rise > .75f && rise < 1.15f, "movement");
                input.Clear();
                for (int i = 0; i < 45; i++) yield return tick;

                // Pause after the fixed-step batch, at the same frame boundary as Escape.
                // A slow render frame can have more physics ticks queued after WaitForFixedUpdate.
                yield return null;
                var pausedAt = player.transform.position;
                scene.SetPaused(true);
                yield return null;
                float pauseDrift = Vector3.Distance(player.transform.position, pausedAt);
                Require(Time.timeScale == 0 && !player.controlsEnabled, "pause did not disable time or controls");
                Require(player.transform.position == pausedAt, $"pause drift={pauseDrift:F6}");
                scene.SetPaused(false);
                Require(Time.timeScale == 1 && player.controlsEnabled, "resume");
                Debug.Log($"KV-SANDBOX {pass} pause=ok resume=ok drift={pauseDrift:F6}");

                Aim(player, target.transform.position);
                yield return null;
                pistol.Session.Frame(true, false, 0);
                for (int i = 0; i < 30; i++) yield return tick;
                Require(target.Hits == 1 && ammo.Mag == ammo.MagSize - 1 && !window.Adapter.Broken, "plate");
                Aim(player, window.Adapter.transform.position);
                yield return null;
                pistol.Session.Frame(true, false, 0);
                for (int i = 0; i < 15; i++) yield return tick;
                Require(window.Adapter.Broken && !window.Adapter.paneCollider.enabled &&
                    !window.Adapter.paneVisual.activeSelf && window.ActiveDebrisCount > 0 &&
                    window.ActiveDebrisCount <= window.debrisLimit && target.Hits == 1 &&
                    ammo.Mag == ammo.MagSize - 2, "glass");
                Debug.Log($"KV-SANDBOX {pass} glass=broken hits={target.Hits} shards={window.ActiveDebrisCount} ammo={ammo.Text}");
                if (pass == 1) scene.Restart();
            }
        }

        static void Aim(PlayerAdapter player, Vector3 point)
        {
            var d = point - player.cam.transform.position;
            player.View.LookAt(new System.Numerics.Vector3(d.x, d.y, -d.z));
        }

        static void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidOperationException(step);
        }
    }
}
