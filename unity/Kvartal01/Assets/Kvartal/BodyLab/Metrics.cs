using System;
using UnityEngine;

namespace Kvartal.BodyLab
{
    public sealed partial class BodyLab
    {
        static readonly Trial[] Cases={Trial.Light,Trial.Heavy,Trial.Stairs,Trial.Wall,Trial.Leg,Trial.Arm,Trial.Torso,Trial.Car};
        int current=-1,frames,failed,hood;
        readonly float[] samples=new float[60];
        bool benchmark,under,inside,wallHit,stepSupport;
        float low,high,reach,initialReach,knee,arm,chest,lean;
        Vector3 armStart,chestStart;
        void BeginMetrics()
        {
            low=reach=100;
            high=knee=lean=arm=chest=0;
            frames=hood=0;
            under=inside=wallHit=stepSupport=false;
        }
        void NextCheck()
        {
            current++;
            int trials=2*Cases.Length;
            if(current==trials+Counts.Length)
            {
                log.Flush();
                Debug.Log($"P21 COMPLETE {engine} failures={failed}");
                Application.Quit(failed==0?0:1);
                return;
            }
            benchmark=current>=trials;
            armor=!benchmark && current>=Cases.Length;
            if(benchmark) amount=Counts[current-trials];
            ResetTrial(benchmark?Trial.Light:Cases[current%Cases.Length]);
        }
        void Observe()
        {
            if(benchmark || tick<90) return;
            Vector3 P(int i)=>Lead.At(i);
            float gap=Vector3.Distance(P(7),P(11));
            if(tick==90)
            {
                armStart=P(5)-P(2); chestStart=P(2)-P(0); initialReach=gap;
                stepSupport=P(13).y>.7f && P(13).y<.88f && P(16).y>.7f && P(16).y<.88f;
            }
            low=Mathf.Min(low,Lead.Height);
            high=Mathf.Max(high,P(0).y);
            reach=Mathf.Min(reach,gap);
            knee=Mathf.Max(knee,Vector3.Angle(P(11)-P(12),P(12)-P(13)));
            lean=Mathf.Max(lean,Vector3.Angle(P(2)-P(0),Vector3.up));
            arm=Mathf.Max(arm,(armStart-(P(5)-P(2))).magnitude);
            chest=Mathf.Max(chest,(chestStart-(P(2)-P(0))).magnitude);
            foreach(var part in Lead.Body.Pose)
            {
                Vector3 p=part.Position;
                if(Mathf.Abs(p.x+5)<2.5f && p.z<-.87f) wallHit=true;
                if(Mathf.Abs(p.x+5)<2.5f && p.z< -1.04f) inside=true;
                if(Mathf.Abs(p.x)<.8f && Mathf.Abs(p.z-z)<1.55f && p.y<.24f) under=true;
            }
            if(P(0).y>.96f && P(0).z>z-1.6f && P(0).z<z-.4f && Mathf.Abs(P(0).x)<.82f) hood++;
        }
        void Evaluate(float dt)
        {
            if(benchmark)
            {
                if(++frames<=15) return;
                samples[frames-16]=dt*1000;
                if(frames<75) return;
                Array.Sort(samples);
                Debug.Log($"P21 FRAME {engine} n={amount} samples=60 median={samples[30]:F2}ms p95={samples[56]:F2}ms");
            }
            else
            {
                if(tick<720) return;
                bool grounded=true;
                foreach(int i in new[]{13,16})
                {
                    var p=Lead.At(i);
                    grounded &= Mathf.Abs(p.y-Course.Ground(p))<.16f;
                }
                bool up=Lead.Height>.72f && Lead.At(4).y>Lead.At(0).y+.45f && grounded && !inside;
                bool fell=low<.53f;
                bool pass=trial switch {
                    Trial.Light=>!fell && up,
                    Trial.Heavy=>fell && up,
                    Trial.Wall=>wallHit && !inside && up,
                    Trial.Stairs=>stepSupport && fell && Lead.At(0).z<-.3f && up,
                    Trial.Leg=>knee>22 && lean>10 && reach<initialReach-.035f,
                    Trial.Arm=>arm>.04f,
                    Trial.Torso=>chest>.04f,
                    Trial.Car=>Lead.Hit && hood>=6 && !under && Lead.Transfer>0 && lean>30,
                    _=>false
                };
                if(!pass) failed++;
                Debug.Log($"P21 CHECK {engine} {Lead.Kg:F0}kg {trial} {(pass?"PASS":"FAIL")} low={low:F2} high={high:F2} up={up} step={stepSupport} wall={wallHit} inside={inside} knee={knee:F0} lean={lean:F0} reach={initialReach:F4}->{reach:F4} arm={arm:F2} torso={chest:F4} hoodTicks={hood} under={under} transfer={Lead.Transfer:F1}Ns");
            }
            NextCheck();
        }
    }
}
