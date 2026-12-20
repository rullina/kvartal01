using System;
using Kvartal.Duel;
class Program
{
    static void Main()
    {
        foreach(var trial in Trial.All())
        {
            var bout = new Bout(null,trial.Distance,trial.Seed);
            Console.Write(trial.Name+" ");
            bout.Event += e => { if(e.Cue == Cue.Contact || e.Cue == Cue.Miss || e.Cue == Cue.Fall || e.Cue==Cue.Control||e.Cue==Cue.Interrupted) Console.Write($"{e.Tick}:{e.Actor}/{(e.Impact.Result==0?e.Cue.ToString():e.Impact.Result.ToString())} ");};
            for(int i=0;i<trial.Duration;i++) trial.Play(bout);
            Console.WriteLine($" hp {bout.Player.Health:0}/{bout.Rival.Health:0}");
        }
    }
}
