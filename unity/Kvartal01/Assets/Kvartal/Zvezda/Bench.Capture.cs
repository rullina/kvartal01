using System;
using UnityEngine;
using System.IO;

namespace Kvartal.I13
{
    public partial class Bench
    {
        bool RecordTrial=>!study&&Arg("-film")&&pair==1&&(trial==3||trial==7||trial==10||trial==11||trial==5||trial==8||trial==12||trial==0);
        bool FilmWindow=>scene!=2?frame<=144:car.transform.position.z>-14 && (contact<0?car.transform.position.z<5:frame-contact<133);
        bool CapturePair(){
            if(!capture || frame%5!=0 || !FilmWindow)return false;
            CaptureFrame(Cases[trial]);
            return true;
        }
        void CaptureFrame(string name){
            string file=Path.Combine(Folder,name+(sdk?"B":"A")+frame.ToString("D4")+".png");
            ScreenCapture.CaptureScreenshot(file);
        }
    }
}
