using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Story.Yarik.UnityAdapters;
using UnityEngine;
using Xunit;
using StoryVec3 = Kvartal.Story.Vec3;

namespace Kvartal.Story.Yarik.Tests
{
    /// <summary>Тесты Unity-адаптера U-82 (действия, ведущий, крышка-щит) против минимальных заглушек UnityEngine.</summary>
    [Collection("yarik-unity-statics")]
    public class YarikAdapterTests
    {
        sealed class NullVoice : IVoiceOutput
        {
            public int Calls;
            public float? Play(string key) { Calls++; return null; }
            public void Stop() { }
        }

        sealed class RecordingSfx : ISfx
        {
            public readonly List<(string key, float db, StoryVec3? pos)> Played = new List<(string, float, StoryVec3?)>();
            public ISoundHandle Play(string key, float db, StoryVec3? pos)
            {
                Played.Add((key, db, pos));
                return null;
            }
        }

        public YarikAdapterTests()
        {
            Physics.Reset();
            Time.deltaTime = 1f / 60f;
            Time.fixedDeltaTime = 1f / 60f;
            Time.timeAsDouble = 0.0;
        }

        [Fact]
        public void YarikAxes_converts_position_yaw_and_carry_transform()
        {
            var g = new StoryVec3(2f, 3f, -7f);
            Vector3 u = YarikAxes.ToUnity(g);
            Assert.Equal(2f, u.x);
            Assert.Equal(3f, u.y);
            Assert.Equal(7f, u.z);
            Assert.Equal(g, YarikAxes.ToStory(u));

            Assert.InRange(YarikAxes.YawToUnityDegrees((float)(Math.PI * 0.5)), -90.1f, -89.9f);

            float[] carry = YarikActions.CarryTransform();
            YarikAxes.CarryPoseToUnity(carry, out Vector3 localPos, out Quaternion localRot);
            Assert.Equal(carry[0], localPos.x);
            Assert.Equal(carry[1], localPos.y);
            Assert.Equal(-carry[2], localPos.z);
            float norm = (float)Math.Sqrt(localRot.x * localRot.x + localRot.y * localRot.y + localRot.z * localRot.z + localRot.w * localRot.w);
            Assert.InRange(norm, 0.99f, 1.01f);
        }

        [Fact]
        public void UnityYarikWorld_uses_contract_layers_and_skips_glass_and_light_debris()
        {
            var world = new UnityYarikWorld();
            Assert.Equal(CollisionLayers.ToUnityMask(LayerMasks.WorldOnly), world.GroundLayerMask);
            Assert.Equal(CollisionLayers.ToUnityMask(LayerMasks.SchoolDebris), world.BlockedLayerMask);

            int capturedGroundMask = 0;
            Vector3 capturedOrigin = Vector3.zero;
            Physics.RaycastHandler = (origin, dir, dist, mask) =>
            {
                capturedOrigin = origin;
                capturedGroundMask = mask;
                return (true, new RaycastHit { point = new Vector3(origin.x, 4.43f, origin.z) });
            };

            float? gy = world.GroundY(new StoryVec3(-5f, 5f, 9f), 0.8f, 1.5f);
            Assert.Equal(4.43f, gy);
            Assert.Equal(1 << 8, capturedGroundMask);
            Assert.Equal(-9f, capturedOrigin.z);

            // Стекло + лёгкий обломок (< 6 кг) не блокируют путь ведущего
            var glassCol = new Collider();
            glassCol.AttachComponent(new UnityGlassAdapter());
            var lightDebrisCol = new Collider { attachedRigidbody = new Rigidbody { mass = 3.5f } };

            Physics.RaycastAllHandler = (_, _, _, mask) =>
            {
                Assert.Equal((1 << 8) | (1 << 12), mask);
                return new[]
                {
                    new RaycastHit { collider = glassCol },
                    new RaycastHit { collider = lightDebrisCol },
                };
            };
            Assert.False(world.Blocked(new StoryVec3(0, 1, 0), new StoryVec3(0, 0, -1), 1.5f));

            // Тяжёлый обломок (>= 6 кг) блокирует
            var heavyCol = new Collider { attachedRigidbody = new Rigidbody { mass = 14f } };
            Physics.RaycastAllHandler = (_, _, _, _) => new[] { new RaycastHit { collider = heavyCol } };
            Assert.True(world.Blocked(new StoryVec3(0, 1, 0), new StoryVec3(0, 0, -1), 1.5f));
        }

        [Fact]
        public void YarikBody_say_shows_subtitles_without_synthetic_voice()
        {
            var voice = new NullVoice();
            var speech = new SpeechService(voice);
            string spokenWho = "", spokenText = "";
            speech.Spoken += (who, text, _) => { spokenWho = who; spokenText = text; };

            var root = new Transform();
            var body = new UnityYarikBody(root, speech);
            body.Say("", "Держи!", 1.0f);

            Assert.Equal(0, voice.Calls);
            Assert.Equal("Ярик", spokenWho);
            Assert.Equal("Держи!", spokenText);
            Assert.Equal(1.0f, body.Talking);
        }

        [Fact]
        public void Director_counts_down_speech_once_per_visual_frame_without_audio()
        {
            var speech = new SpeechService(null);
            string subtitle = "";
            speech.Spoken += (_, text, _) => subtitle = text;
            var body = new UnityYarikBody(new Transform(), speech);
            var director = new YarikDirectorBehaviour();
            director.Bind(body, null);

            body.Say("hand_over", "Держи!", 1f);

            director.StepFixed(0.25f);
            director.StepVisual(0f);
            Assert.Equal(1f, body.Talking);
            director.StepVisual(0.25f);
            Assert.Equal(0.75f, body.Talking);
            director.StepVisual(1f);
            Assert.Equal(0f, body.Talking);
            Assert.Equal("Держи!", subtitle);
        }

        [Fact]
        public void Director_runs_HandOver_attaches_prop_and_grants_item()
        {
            Physics.RaycastHandler = (origin, _, _, _) => (true, new RaycastHit { point = new Vector3(origin.x, 0f, origin.z) });

            var speech = new SpeechService(new NullVoice());
            string subtitle = "";
            speech.Spoken += (_, text, _) => subtitle = text;

            var yarikTf = new Transform { position = new Vector3(0f, 0f, 0f) };
            var leftHand = new Transform();
            var propTf = new Transform();
            var playerTf = new Transform { position = new Vector3(0f, 0f, -2.5f) };
            var camTf = new Transform { position = new Vector3(0f, 1.65f, -2.5f) };

            var body = new UnityYarikBody(yarikTf, speech);
            var player = new UnityPlayerRef(playerTf, camTf);
            var world = new UnityYarikWorld();
            var actions = new YarikActions(body, player, world);
            var director = new YarikDirectorBehaviour();
            director.Bind(body, actions);

            var prop = new UnityCarryProp(propTf, leftHand);
            bool granted = false;
            string doneName = "";
            actions.ActionDone += n => doneName = n;

            actions.HandOver(prop, "rifle", () => granted = true);
            Assert.Same(leftHand, propTf.parent);
            Assert.True(prop.Visible);

            for (int i = 0; i < 240 && actions.Busy != ""; i++)
            {
                director.StepFixed(1f / 60f);
                director.StepVisual(1f / 60f);
            }

            Assert.Equal("", actions.Busy);
            Assert.Equal("hand_over", doneName);
            Assert.True(granted);
            Assert.False(prop.Visible);
            Assert.Equal("Держи!", subtitle);
        }

        [Fact]
        public void LidShield_behaviour_handles_hit_sparks_sfx_and_damps_shake()
        {
            var sfx = new RecordingSfx();
            var pivot = new Transform { localEulerAngles = new Vector3(0f, 0f, 15f) };
            var behaviour = new UnityLidShieldBehaviour();
            behaviour.Bind(pivot, sfx);

            bool consumed = behaviour.OnBulletHit(new Vector3(1f, 8f, -4f));
            Assert.False(consumed); // Ballistics рисует дырку и искры
            Assert.Equal(1, behaviour.Shield.Hits);
            Assert.Single(sfx.Played);
            Assert.Equal("metal", sfx.Played[0].key);
            Assert.Equal(4f, sfx.Played[0].pos.Value.Z); // Unity Z=-4 -> Godot Z=+4

            behaviour.Step(0.05f, 100.0);
            Assert.NotEqual(15f, pivot.localEulerAngles.z);

            // Затухание обратно к базовому углу 15°
            for (int i = 0; i < 30; i++) behaviour.Step(0.05f, 100.0 + i * 50.0);
            Assert.InRange(pivot.localEulerAngles.z, 14.99f, 15.01f);
        }

        [Fact]
        public void Desk_and_Hatch_and_ThreatRegistry_convert_coordinates_cleanly()
        {
            var rb = new Rigidbody { position = new Vector3(3f, 0f, -6f), isKinematic = true };
            var desk = new UnityDesk(rb);
            Assert.True(desk.IsValid);
            Assert.True(desk.Frozen);
            Assert.Equal(6f, desk.Position.Z);

            desk.Frozen = false;
            desk.LinearVelocity = new StoryVec3(1f, 0f, -2f);
            Assert.False(rb.isKinematic);
            Assert.Equal(2f, rb.linearVelocity.z);

            var hatch = new UnityHatchAdapter(
                new Transform { position = new Vector3(0f, 8f, -5f) },
                new Transform { position = new Vector3(-1f, 8f, -5f) },
                new Transform { position = new Vector3(-0.5f, 8.1f, -5f) },
                new[]
                {
                    new Transform { position = new Vector3(0f, 8f, -5f) },
                    new Transform { position = new Vector3(0f, 4.4f, -5f) },
                });
            Assert.Equal(5f, hatch.Center.Z);
            Assert.Equal(2, hatch.DescendPath.Count);
            hatch.Open(0.9f);
            hatch.InstallLid();
            Assert.True(hatch.IsOpen);
            Assert.True(hatch.LidInstalled);

            var reg = new UnityThreatRegistry();
            var t1 = new UnityThreatRef(new Transform { position = new Vector3(10f, 0f, -20f) }, () => true);
            reg.Register("swat", t1);
            var list = new List<IThreat>(reg.InGroups("swat", "heli"));
            Assert.Single(list);
            Assert.Equal(20f, list[0].Position.Z);
            Assert.True(list[0].Alive);
        }

        [Fact]
        public void LidShield_implements_IBulletTarget_and_Leader_shatters_window_glass()
        {
            var sfx = new RecordingSfx();
            var pivot = new Transform { localEulerAngles = new Vector3(0f, 0f, 10f) };
            var lid = new UnityLidShieldBehaviour();
            lid.Bind(pivot, sfx);

            IBulletTarget target = lid;
            bool handled = target.BulletHit(new BulletHitInfo { Position = new Kvartal.Contracts.Vec3(1, 8, 4) });
            Assert.False(handled);
            Assert.Equal(1, lid.Shield.Hits);

            // Сквозная проверка ведущего с остановкой у окна и разбитием UnityGlassAdapter
            Physics.RaycastHandler = (origin, _, _, _) => (true, new RaycastHit { point = new Vector3(origin.x, 0f, origin.z) });
            var yarikTf = new Transform { position = new Vector3(0f, 0f, 0f) };
            var playerTf = new Transform { position = new Vector3(0f, 0f, 1f) };
            var body = new UnityYarikBody(yarikTf, new SpeechService(null));
            var player = new UnityPlayerRef(playerTf);
            var world = new UnityYarikWorld();
            var threats = new UnityThreatRegistry();
            threats.Register("swat", new UnityThreatRef(new Transform { position = new Vector3(12f, 0f, -5f) }, () => true));

            var gun = new FakeGun();
            var leader = new YarikLeader(body, player, world, new SystemYarikRandom(1), gun, threats);
            leader.WindowChance = 1.0f;
            leader.SetPath(new[] { new StoryVec3(0f, 0f, 0f), new StoryVec3(0f, 0f, 10f) });
            var glass = new UnityGlassAdapter();
            leader.FindWindows(new[] { new WindowInfo { Pos = new StoryVec3(2f, 1.8f, 5f), Out = new StoryVec3(1f, 0f, 0f), Glass = glass } });

            var actions = new YarikActions(body, player, world, sfx, gun);
            var director = new YarikDirectorBehaviour();
            director.Bind(body, actions, leader);
            leader.Go();

            for (int i = 0; i < 400 && !glass.Broken; i++)
            {
                playerTf.position = new Vector3(0f, 0f, -(float)Math.Max(0.0, leader.S - 2.0));
                director.StepFixed(1f / 60f);
                director.StepVisual(1f / 60f);
            }

            Assert.True(glass.Broken);
            Assert.False(glass.gameObject.activeSelf);
        }

        sealed class FakeGun : IYarikGun
        {
            public bool Enabled { get; set; }
            public bool BodyTurn { get; set; }
            public bool NeedsLos { get; set; }
            public float PauseScale { get; set; }
            public bool HasTarget => true;
            public void SetTargetGroups(params string[] groups) { }
            public void Lower() { }
        }
    }
}
