using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.DemoAudio;
using Kvartal.DemoPistol;
using Kvartal.Weapons;
using UnityEngine;
using BallisticVec = Kvartal.Contracts.Vec3;

namespace Kvartal.DemoCompare.RoomRuntime
{
    internal enum RoomWeapon { Pistol, Rifle, Knife }

    // M1911, AKX200 and knife from the weapon stand. Without its staged packages: the PM pistol only.
    internal sealed class RoomFirstPerson : IWeaponUser, IBulletSink, IDisposable
    {
        const string ArtPath = "DemoCompareFirstPerson/Pistol";
        const string RigPath = "DemoCompareFirstPerson/Weapons";
        const float BladeLandsAt = .35f; // share of the swing
        const float Speed = 32f;
        readonly Camera camera;
        readonly FpsViewmodelLab.FpsViewmodelLab rig;
        readonly Transform holder;
        readonly float nearClip;
        readonly D1View view;
        readonly BulletSimulator simulation = new BulletSimulator();
        readonly PmWeapon pistol;
        readonly AkWeapon rifle;
        readonly D1Impact marks;
        readonly AudioSource speaker, wallSpeaker;
        readonly AudioClip shot, reload, stone;
        readonly Transform traces;
        readonly Material tint;
        readonly Dictionary<Bullet, LineRenderer> lines = new Dictionary<Bullet, LineRenderer>();
        readonly HashSet<Bullet> active = new HashSet<Bullet>();
        readonly List<Bullet> expired = new List<Bullet>();
        RoomWeapon selected;
        bool enabled, aiming, held, leftBlocked, rightBlocked, reloadBlocked;
        float swingLeft, strikeIn = -1f;

        public event Action Stab;
        public bool Ready => rig || (view && view.HasArt);
        MagazineWeapon Gun => selected == RoomWeapon.Pistol ? pistol
            : selected == RoomWeapon.Rifle ? (MagazineWeapon)rifle : null;
        public string Status
        {
            get
            {
                if (!rig) return $"PM {pistol.Ammo.Text}   E — магазин";
                var name = selected == RoomWeapon.Pistol ? "M1911" : selected == RoomWeapon.Rifle ? "AKX200" : "Нож";
                var ammo = Gun == null ? "" : $" {Gun.Ammo.Text}   E — магазин";
                return $"{name}{ammo}   3 M1911 · 4 AKX200 · 5 нож";
            }
        }

        public RoomFirstPerson(Camera camera, Transform owner)
        {
            this.camera = camera;
            nearClip = camera.nearClipPlane;
            var prefab = Resources.Load<GameObject>(RigPath);
            if (prefab)
            {
                rig = UnityEngine.Object.Instantiate(prefab).GetComponent<FpsViewmodelLab.FpsViewmodelLab>();
                holder = rig.Attach(camera);
                holder.gameObject.SetActive(false);
                camera.nearClipPlane = .015f;
            }
            else
            {
                view = owner.gameObject.AddComponent<D1View>();
                view.artPrefab = Resources.Load<GameObject>(ArtPath);
                if (view.artPrefab) view.Bind(camera);
            }
            marks = owner.gameObject.AddComponent<D1Impact>();
            speaker = owner.gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            shot = CombatClip.Create(CombatCue.Pistol);
            reload = CombatClip.Create(CombatCue.Reload);
            var wallAudio = new GameObject("Звук поверхности");
            wallAudio.transform.SetParent(owner, false);
            wallSpeaker = wallAudio.AddComponent<AudioSource>();
            wallSpeaker.playOnAwake = false;
            wallSpeaker.spatialBlend = 1f;
            wallSpeaker.minDistance = 1.5f;
            wallSpeaker.maxDistance = 14f;
            stone = CombatClip.Create(CombatCue.Stone);
            var shader = Resources.Load<Shader>("DemoCompareActor319/C2Surface");
            if (!shader) throw new InvalidOperationException("DemoCompare: отсутствует шейдер трассера.");
            tint = new Material(shader);
            tint.SetColor("_BaseColor", new Color(1f, .72f, .29f));
            traces = new GameObject("Трассеры").transform;
            traces.SetParent(owner, false);

            pistol = new PmWeapon(this, this, new SystemRandomSource(121), Options(RoomWeapon.Pistol, 1.4, 1.6));
            rifle = new AkWeapon(this, this, new SystemRandomSource(74), Options(RoomWeapon.Rifle, 2.3, 2.9));
            Wire(pistol);
            Wire(rifle);
            simulation.SurfaceImpact += (hit, surface) =>
            {
                marks.Show(hit, surface, false);
                wallSpeaker.transform.position = UnityAxes.ToUnity(hit.Position);
                wallSpeaker.PlayOneShot(stone, .42f);
            };
        }

        WeaponOptions Options(RoomWeapon weapon, double tactical, double empty)
        {
            if (rig)
            {
                tactical = rig.Duration((int)weapon, FpsViewmodelLab.FpsViewmodelLab.Action.Secondary);
                empty = rig.Duration((int)weapon, FpsViewmodelLab.FpsViewmodelLab.Action.EmptyReload);
            }
            return new WeaponOptions { HasViewModel = true, ReloadClipSeconds = tactical, ReloadFullClipSeconds = empty };
        }

        void Wire(MagazineWeapon weapon)
        {
            weapon.ShotSound += _ =>
            {
                if (rig) rig.Play(FpsViewmodelLab.FpsViewmodelLab.Action.Primary);
                else
                {
                    view.Flash();
                    speaker.PlayOneShot(shot, .48f);
                }
            };
            weapon.ReloadStarted += (empty, _) =>
            {
                if (rig) rig.Play(empty ? FpsViewmodelLab.FpsViewmodelLab.Action.EmptyReload
                    : FpsViewmodelLab.FpsViewmodelLab.Action.Secondary);
                else speaker.PlayOneShot(reload, .42f);
            };
        }

        public void Reload() => Gun?.Reload();
        public bool Hidden { get; set; } // the unattended edge check looks at the fighters alone

        // Where the knife hand is on screen, for the unattended check.
        public Vector3 RightHand
        {
            get
            {
                if (!holder) return Vector3.zero;
                foreach (var bone in holder.GetComponentsInChildren<Transform>(true))
                {
                    if (bone.name != "hand_r") continue;
                    for (var parent = bone.parent; parent; parent = parent.parent)
                        if (parent.name == "KINEMATION Arms")
                            return camera.transform.InverseTransformPoint(bone.position);
                }
                return Vector3.zero;
            }
        }

        public void Select(RoomWeapon weapon)
        {
            if (!rig || weapon == selected) return;
            if (enabled) Gun?.OnHolster();
            selected = weapon;
            rig.SelectItem((int)weapon);
            strikeIn = -1f;
            swingLeft = 0f;
            leftBlocked = true;
            if (enabled) Gun?.OnDraw();
        }

        public void Frame(bool usable, bool left, bool aim, bool reloadHeld, bool fire, bool reloadEdge,
            bool clear, float dt)
        {
            usable &= Ready;
            if (usable != enabled)
            {
                enabled = usable;
                if (usable) Gun?.OnDraw(); else Gun?.OnHolster();
                leftBlocked = left; rightBlocked = aim; reloadBlocked = reloadHeld;
                strikeIn = -1f;
            }
            if (holder) holder.gameObject.SetActive(enabled && !Hidden);
            if (!left) leftBlocked = false;
            if (!aim) rightBlocked = false;
            if (!reloadHeld) reloadBlocked = false;
            aiming = enabled && aim && !rightBlocked;
            held = enabled && left && !leftBlocked;
            var gun = Gun;
            if (enabled && gun == null)
            {
                if (fire && !leftBlocked && swingLeft <= 0f)
                {
                    swingLeft = rig.Swing();
                    strikeIn = swingLeft * BladeLandsAt;
                }
            }
            else if (enabled)
            {
                if (reloadEdge && !reloadBlocked) gun.Reload();
                // An empty trigger is inert: only a fresh E starts a reload.
                if (clear && gun.Ammo.Mag > 0)
                {
                    if (fire && !leftBlocked) gun.Trigger();
                    else if (held && gun == rifle) gun.Hold();
                }
                gun.Process(dt);
            }
            if (view)
            {
                float progress = pistol.Ammo.Reloading ? (float)(pistol.Ammo.T / pistol.Ammo.Length) : -1f;
                view.Present(enabled, aiming, progress, dt);
            }
        }

        public void Step(float seconds, IBulletWorld world)
        {
            if (enabled) Gun?.PhysicsStep(seconds);
            swingLeft = Mathf.Max(0f, swingLeft - seconds);
            if (strikeIn >= 0f)
            {
                strikeIn -= seconds;
                if (strikeIn < 0f && enabled) Stab?.Invoke();
            }
            simulation.Step(seconds, world);
        }

        // The room fires an abstract slow tracer, as the pistol bench does: no real ballistics.
        // It flies from the eye along the crosshair, so it strikes what the player aims at.
        void IBulletSink.Fire(BallisticVec origin, BallisticVec velocity, double gravity, double drag, double damage,
            string source, bool tracer) =>
            simulation.Fire(CamPosition, velocity.Normalized() * Speed, 1.4, 0.1, D1Loop.TargetDamage, source);

        public void PresentTraces()
        {
            active.Clear();
            foreach (var bullet in simulation.Shots)
            {
                active.Add(bullet);
                if (!lines.TryGetValue(bullet, out var line))
                {
                    line = new GameObject("Игровой снаряд").AddComponent<LineRenderer>();
                    line.transform.SetParent(traces, false);
                    line.sharedMaterial = tint;
                    line.useWorldSpace = true;
                    line.positionCount = 2;
                    line.widthMultiplier = .018f;
                    line.generateLightingData = true;
                    lines.Add(bullet, line);
                }
                // Draw the tracer leaving the barrel and joining the true path within a few metres.
                var barrel = camera.transform.TransformVector(new Vector3(.019f, -.062f, 0f));
                var point = UnityAxes.ToUnity(bullet.Pos)
                    + barrel * Mathf.Clamp01(1f - (float)bullet.Age * Speed / 7f);
                var direction = UnityAxes.ToUnity(bullet.Vel).normalized;
                line.SetPosition(0, point);
                line.SetPosition(1, point - direction * Mathf.Min(.24f, (float)bullet.Age * 12f));
            }

            expired.Clear();
            foreach (var item in lines)
                if (!active.Contains(item.Key)) expired.Add(item.Key);
            foreach (var bullet in expired)
            {
                var line = lines[bullet];
                line.enabled = false;
                UnityEngine.Object.Destroy(line.gameObject);
                lines.Remove(bullet);
            }
        }

        public void Dispose()
        {
            marks.ClearMarks();
            if (view) view.Bind(null);
            if (holder) UnityEngine.Object.Destroy(holder.gameObject);
            if (camera) camera.nearClipPlane = nearClip;
            UnityEngine.Object.Destroy(tint);
            UnityEngine.Object.Destroy(shot);
            UnityEngine.Object.Destroy(reload);
            UnityEngine.Object.Destroy(stone);
        }

        // Matches the authored D1 barrel; used to stop a shot through a wall the gun pokes into.
        public Vector3 Muzzle => camera.transform.TransformPoint(new Vector3(.019f, -.062f, .57f));
        public double Crouch => 0;
        public double Zoom => aiming ? 1d : 0d;
        public bool Held => held;
        public double Pitch { get; set; }
        public double Yaw { get; set; }
        public BallisticVec CamPosition => UnityAxes.ToCore(camera.transform.position);
        public BallisticVec CamForward => UnityAxes.ToCore(camera.transform.forward);
        public BallisticVec CamRight => UnityAxes.ToCore(camera.transform.right);
        public BallisticVec CamUp => UnityAxes.ToCore(camera.transform.up);
    }
}
