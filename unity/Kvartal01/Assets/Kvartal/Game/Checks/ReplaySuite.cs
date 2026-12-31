#if KVARTAL_ONE_MAP
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Kvartal.Contracts;

namespace Kvartal.Game.Checks
{
    public sealed partial class GameReplay
    {
        // Only enabled by an isolated replay. Commands are case names, never paths or code.
        static readonly Queue<string> pendingCases = new Queue<string>();
        static int serial, failures;
        static bool started, watch, screenshots;
        static string directory;
        static double previousEnd;
        string[] caseArgs;
        string caseName, caseDir;
        bool queueIdle, ended;
        double caseStart, nextPoll;
        int errors;
        string firstError;

        static string[] Flags(string name)
        {
            switch(name)
            {
                case "standing": case "retaliate": case "balance": case "injury": case "patrol": case "traffic": case "campus": case "map": case "people": case "animals": case "damage":
                case "team": case "cars": case "carry": case "arsenal": case "forward": case "range": case "drivetrain": case "patroldrive": case "bumpers": case "bloodmenu": case "presets":
                case "carcrowd": case "patrolcrowd": case "contactarsa": case "contactopen":
                case "mud": case "mudwalk": case "mudpatrol": case "mudcontrol": case "muddeep": case "mudsteps":
                case "recoverymenu": case "recoverygroup": case "profile": case "restore": case "wheels": case "offroad": case "bodies": case "limbs": case "united": case "together": case "bolts": case "foot": case "walk": case "restart": case "fresh":
                    return new[]{"-kvOneRoute",name};
            }
            var parts=name.Split('-');
            if ((parts.Length==3 || parts.Length==4 && parts[3]=="long") &&
                parts[0] is "arsa" or "open" && parts[1] is "arrow" or "bolt" &&
                parts[2] is "torso" or "limb" or "release" or "reset" or "far" or "side")
            {
                var flags=new List<string>{"-kvLodgedArrow","-kvShots",parts[0],
                    "-kvPin"+char.ToUpperInvariant(parts[2][0])+parts[2].Substring(1)};
                if (parts[1]=="bolt") flags.Add("-kvBolt");
                if (parts.Length==4) flags.Add("-kvLongHold");
                return flags.ToArray();
            }
            throw new InvalidDataException("Unknown replay case");
        }

        static void Enqueue(string list)
        {
            if (list.Length>4096) throw new InvalidDataException("Too many replay requests");
            var cases=list.Split(',');
            if (cases.Length>96) throw new InvalidDataException("Replay queue limit");
            foreach(var item in cases) Flags(item);
            foreach(var item in cases) pendingCases.Enqueue(item);
        }

        string[] SuiteArgs(string[] args,string profile)
        {
            int i=Array.IndexOf(args,"-kvSuite");
            if (i<0) return args;
            if (!ReplayWindow.Virtual || mode!="play" || i+1>=args.Length ||
                i!=Array.LastIndexOf(args,"-kvSuite") || Array.Exists(args,
                    a=>a.StartsWith("-kv",StringComparison.Ordinal) &&
                    a is not ("-kvGameReplay" or "-kvSuite" or "-kvWatch" or "-kvPictures")))
                throw new InvalidOperationException("Use an isolated suite");
            if(!started)
            {
                directory=profile;
                watch=Array.IndexOf(args,"-kvWatch")>=0;
                screenshots=Array.IndexOf(args,"-kvPictures")>=0;
                Enqueue(args[i+1]);
                fps=Application.targetFrameRate;
                started=true;
            }
            caseName=pendingCases.Dequeue();
            caseArgs=Flags(caseName);
            caseStart=Time.realtimeSinceStartupAsDouble;
            caseDir=Path.Combine(directory,(++serial).ToString("D3")+"-"+caseName);
            Directory.CreateDirectory(caseDir);
            if(screenshots && caseArgs[0]=="-kvOneRoute") captureProfile=caseDir;
            Application.logMessageReceived+=RecordError;
            Debug.Log(FormattableString.Invariant($"KV-SUITE START id={serial} name={caseName} ready={caseStart:F3} load={caseStart-previousEnd:F3} scene={SceneManager.GetActiveScene().handle}"));
            return caseArgs;
        }

        void RecordError(string log,string trace,LogType type)
        {
            if (type!=LogType.Error && type!=LogType.Assert && type!=LogType.Exception) return;
            if(errors++==0) firstError=log.Split('\n')[0];
        }

        bool EndCase(string reason=null)
        {
            if(caseName==null || queueIdle || ended) return false;
            ended=true;
            Application.logMessageReceived-=RecordError;
            finished=true;
            reason??=firstError;
            if(reason!=null) failures++;
            previousEnd=Time.realtimeSinceStartupAsDouble;
            string result=reason==null ? "OK" : "FAIL";
            var line=FormattableString.Invariant($"KV-SUITE END id={serial} name={caseName} status={result} seconds={previousEnd-caseStart:F3} frames={testFrame+arrowFrames} errors={errors}");
            Debug.Log(line);
            File.WriteAllText(Path.Combine(caseDir,"result.txt"),line+"\n"+reason);
            InputSystem.QueueStateEvent(keyboard,default(UnityEngine.InputSystem.LowLevel.KeyboardState));
            InputSystem.QueueStateEvent(mouse,default(UnityEngine.InputSystem.LowLevel.MouseState));
            if(pendingCases.Count>0) Reload();
            else if(watch)
            {
                queueIdle=true;
                Time.timeScale=0;
                Application.targetFrameRate=8;
                File.WriteAllText(Path.Combine(directory,"ready.txt"),serial.ToString());
                Debug.Log("KV-SUITE READY");
            }
            else FinishSuite();
            return true;
        }

        void PollQueue()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            if (now<nextPoll) return;
            nextPoll=now+.20;
            var file=Path.Combine(directory,"next.txt");
            if (!File.Exists(file))
            {
                if (now-previousEnd>120) FinishSuite();
                return;
            }
            var taken=Path.Combine(directory,"taken-"+serial+".txt");
            File.Move(file,taken);
            string command=File.ReadAllText(taken).Trim();
            if(command=="quit") { FinishSuite(); return; }
            Enqueue(command);
            previousEnd=now;
            File.Delete(Path.Combine(directory,"ready.txt"));
            Reload();
        }

        void FinishSuite()
        {
            queueIdle=false;
            if (watch) File.Delete(Path.Combine(directory,"ready.txt"));
            Debug.Log($"KV-SUITE DONE total={serial} failed={failures}");
            Application.Quit(failures==0 ? 0 : 2);
        }

        static int fps;
        void Reload()
        {
            queueIdle=false;
            Application.targetFrameRate=fps;
            Destroy(gameObject);
            ResetSchool();
        }

        internal static void ResetSchool()
        {
            var scene=SceneManager.GetActiveScene();
            if (scene.name!="Tavda" || scene.buildIndex!=0) throw new InvalidOperationException("Wrong district");
            Time.timeScale=1;
            SceneManager.LoadSceneAsync(scene.buildIndex,LoadSceneMode.Single);
        }

        internal static void ManualReset()
        {
            if (!run) { ResetSchool(); return; }
            if (run.caseName!="restart" || pendingCases.Count<1 || pendingCases.Peek()!="fresh")
                throw new InvalidOperationException("Reset proof requires a clean-state check");
            Debug.Log("KV-SUITE MENU RESET");
            run.EndCase();
        }
    }
}
#endif
