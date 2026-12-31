#if KVARTAL_ONE_MAP
using System;
using System.Threading.Tasks;
using Kvartal.DemoCompare.Contracts;

namespace Kvartal.Game
{
    // One entry per independent native world. The caller owns every session exclusively
    // until Run returns. SDK lifetime, contacts, recovery and Unity stay on the caller.
    internal sealed class SchoolStepBatch
    {
        struct Entry
        {
            internal DemoSession Session;
            internal Reply Reply;
            internal Action<Reply> Resume;
        }

        readonly ParallelOptions workers = new ParallelOptions
        {
            MaxDegreeOfParallelism = Math.Max(1, Math.Min(6, Environment.ProcessorCount - 1))
        };
        readonly Action<int> step;
        Entry[] entries = new Entry[8];
        internal int Count { get; private set; }

        internal SchoolStepBatch() => step = Simulate;

        internal void Add(DemoSession session, Action<Reply> resume)
        {
            if (Count == entries.Length) Array.Resize(ref entries, Count * 2);
            entries[Count++] = new Entry { Session = session, Resume = resume };
        }

        void Simulate(int index)
        {
            var session = entries[index].Session;
            entries[index].Reply = session.Step(session.Tick + 1);
        }

        internal void Run()
        {
            try
            {
                while (Count != 0)
                {
                    int n = Count;
                    if (n > 2 && workers.MaxDegreeOfParallelism > 1)
                        Parallel.For(0, n, workers, step);
                    else for (int i = 0; i < n; i++) Simulate(i);

                    // Joined. Each continuation may enqueue its own next substep once,
                    // reusing only slots already consumed, in the same actor order.
                    Count = 0;
                    for (int i = 0; i < n; i++)
                    {
                        var done = entries[i];
                        entries[i] = default;
                        done.Resume(done.Reply);
                    }
                }
            }
            catch
            {
                Array.Clear(entries, 0, entries.Length);
                Count = 0;
                throw;
            }
        }
    }
}
#endif
