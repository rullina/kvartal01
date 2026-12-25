using System;
using System.Linq;
using UnityEngine;
using Kvartal.DemoAudio;

namespace Kvartal.I13
{
    public partial class Bench
    {
        void ProbePistol()
        {
            scene = 1;
            ResetRun(false);
            var audioSources = GetComponent<CombatAudio>().GetComponentsInChildren<AudioSource>();
            for (int n = 0; n < 13; n++) Tick(default);
            if (gun.BenchDrawn) throw new InvalidOperationException("PM draw hint ended before frame 13");
            Tick(new Cmd { fire = true });
            int earlyAmmo = gun.Magazine;
            if (gun.Shots != 0 || earlyAmmo != 8 || !gun.BenchDrawn)
                throw new InvalidOperationException("PM draw boundary");

            // fire is an edge in Cmd. The next tick represents a fresh press.
            var shot = new Cmd { fire = true, hold = true };
            Tick(shot);
            int firstAmmo = gun.Magazine;
            int firstBullets = gun.ActiveBullets;
            if (gun.Shots != 1 || firstAmmo != 7 || firstBullets != 1 || !gun.IsAiming)
                throw new InvalidOperationException("PM shot after draw");
            int shotClips = CountClips(audioSources);

            var oldSession = gun;
            ResetRun(false);
            if (oldSession.ActiveBullets != 0 || oldSession.Shots != 0 || oldSession.HitLandedCount != 0)
                throw new InvalidOperationException("PM discarded session still has activity");
            CheckPistolReset();
            int resetClips = CountClips(audioSources);
            int idleClips = 0;
            for (int n = 0; n < 90; n++)
            {
                Tick(default);
                idleClips = Math.Max(idleClips, CountClips(audioSources));
            }
            CheckPistolReset();
            if (resetClips != 0 || idleClips != 0)
                throw new InvalidOperationException("PM reset left a queued audio clip");

            Tick(shot);
            if (gun.Shots != 1 || gun.Magazine != 7 || gun.ActiveBullets != 1 || !gun.IsAiming)
                throw new InvalidOperationException("PM first shot after reset");
            int nextShotClips = CountClips(audioSources);
            Tick(new Cmd { reload = true });
            if (!gun.IsReloading) throw new InvalidOperationException("PM reload did not start");
            int reloadClips = CountClips(audioSources);
            for (int n = 0; n < 100; n++) Tick(default);
            if (gun.IsReloading || gun.Magazine != 8 || gun.Reserve != 39 || gun.Shots != 1)
                throw new InvalidOperationException("PM reload did not finish");

            Debug.Log($"I13 PM {body.Name} frame13={earlyAmmo} frame14={firstAmmo} reset=8/40 " +
                $"frame14_bullets={firstBullets} reset_bullets=0 reset_shots=0 reset_hits=0 " +
                $"post_reset_shots={gun.Shots} reload={gun.Magazine}/{gun.Reserve} " +
                $"audio_clips={shotClips}/{resetClips}/{idleClips}/{nextShotClips}/{reloadClips}");
        }

        void CheckPistolReset()
        {
            if (gun.Shots != 0 || gun.ActiveBullets != 0 || gun.HitLandedCount != 0 || hits != 0 ||
                gun.Magazine != 8 || gun.Reserve != 40)
                throw new InvalidOperationException("PM reset");
        }

        static int CountClips(AudioSource[] sources) => sources.Count(source => source.clip != null);
    }
}
