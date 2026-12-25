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
    internal sealed class RoomFirstPerson : IWeaponUser, IDisposable
    {
        const string ArtPath = "DemoCompareFirstPerson/Pistol";
        readonly Camera camera;
        readonly D1View view;
        readonly D1Loop loop;
        readonly D1Impact marks;
        readonly AudioSource speaker, wallSpeaker;
        readonly AudioClip shot, reload, stone;
        readonly Transform traces;
        readonly Material tint;
        readonly Dictionary<Bullet, LineRenderer> lines = new Dictionary<Bullet, LineRenderer>();
        readonly HashSet<Bullet> active = new HashSet<Bullet>();
        readonly List<Bullet> expired = new List<Bullet>();

        public bool Ready => view && view.HasArt;
        public int Magazine => loop.Weapon.Ammo.Mag;
        public int Reserve => loop.Weapon.Ammo.Reserve;
        public bool Reloading => loop.Weapon.Ammo.Reloading;

        public RoomFirstPerson(Camera camera, Transform owner)
        {
            this.camera = camera;
            view = owner.gameObject.AddComponent<D1View>();
            view.artPrefab = Resources.Load<GameObject>(ArtPath);
            if (view.artPrefab) view.Bind(camera);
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

            loop = new D1Loop(this, new SystemRandomSource(121));
            loop.Shot += _ =>
            {
                view.Flash();
                speaker.PlayOneShot(shot, .48f);
            };
            loop.Reload += () => speaker.PlayOneShot(reload, .42f);
            loop.Simulation.SurfaceImpact += (hit, surface) =>
            {
                marks.Show(hit, surface, false);
                wallSpeaker.transform.position = UnityAxes.ToUnity(hit.Position);
                wallSpeaker.PlayOneShot(stone, .42f);
            };
        }

        public void Frame(bool usable, bool left, bool aim, bool reloadHeld, bool fire, bool reloadEdge,
            bool clear, float dt)
        {
            loop.Frame(usable && Ready, left, aim, reloadHeld, fire, reloadEdge, clear, dt);
            float reloadProgress = Reloading ? (float)(loop.Weapon.Ammo.T / loop.Weapon.Ammo.Length) : -1f;
            view.Present(usable, loop.Aiming, reloadProgress, dt);
        }

        public void Step(float seconds, IBulletWorld world) => loop.Step(seconds, world);

        public void PresentTraces()
        {
            active.Clear();
            foreach (var bullet in loop.Simulation.Shots)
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
                var point = UnityAxes.ToUnity(bullet.Pos);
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
            view.Bind(null);
            UnityEngine.Object.Destroy(tint);
            UnityEngine.Object.Destroy(shot);
            UnityEngine.Object.Destroy(reload);
            UnityEngine.Object.Destroy(stone);
        }

        // Match the authored D1 barrel and aim at the screen center several metres down the range.
        public Vector3 Muzzle => camera.transform.TransformPoint(new Vector3(.019f, -.062f, .57f));
        public double Crouch => 0;
        public double Zoom => loop.Aiming ? 1d : 0d;
        public bool Held => loop.Enabled;
        public double Pitch { get; set; }
        public double Yaw { get; set; }
        public BallisticVec CamPosition => UnityAxes.ToCore(Muzzle);
        public BallisticVec CamForward => UnityAxes.ToCore(
            (camera.transform.position + camera.transform.forward * 7f - Muzzle).normalized);
        public BallisticVec CamRight => UnityAxes.ToCore(camera.transform.right);
        public BallisticVec CamUp => UnityAxes.ToCore(camera.transform.up);
    }
}
