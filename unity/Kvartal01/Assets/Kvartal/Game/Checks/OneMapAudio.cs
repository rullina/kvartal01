#if KVARTAL_ONE_MAP
using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        // Read only the app's own render mix, without changing the Windows device or saving audio.
        IEnumerable CheckAudio()
        {
            Expect(timing!=null && Application.isFocused && !Application.isBatchMode && !AudioListener.pause,"live audio route");
            var values=new float[1024];
            int audible=0;
            double max=0;
            foreach(var key in new[]{Key.F2,Key.Digit1,Key.Digit4,Key.F11})
            {
                foreach (var step in KeyTap(key,42)) yield return step;
                bool bow=key==Key.Digit4;
                double start=AudioSettings.dspTime;
                int n=0,nonzero=0;
                double power=0,peak=0;
                int press=bow?118:key==Key.Digit1?1:0;
                for(int i=0;i<press+72;i++)
                {
                    Type(fire:i<press);
                    AudioListener.GetOutputData(values,0);
                    double sq=0;
                    foreach(float value in values)
                    {
                        double a=Math.Abs(value);
                        peak=Math.Max(peak,a);
                        sq+=a*a;
                    }
                    if (sq>1e-6) nonzero++;
                    power+=sq;
                    n+=values.Length;
                    yield return null;
                }
                double elapsed=AudioSettings.dspTime-start;
                double rms=Math.Sqrt(power/n);
                Debug.Log(FormattableString.Invariant($"KV-ONE MIX key={key} area={guide.Area} sampleRate={AudioSettings.outputSampleRate} dsp={elapsed:F4} windows={n/values.Length} nonzero={nonzero} rms={rms:F6} peak={peak:F6} shots={session.Shots}"));
                if(press>0 && nonzero>0 && peak>.0005 && elapsed>0) audible++;
                max=Math.Max(max,peak);
            }
            Expect(session.Shots==2 && audible==2 && max>0,"no rendered game audio for both shots");
        }
    }
}
#endif
