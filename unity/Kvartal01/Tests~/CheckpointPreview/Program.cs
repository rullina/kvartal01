using System;
using System.IO;
using Kvartal.CheckpointPreview;
using Kvartal.Core.State;

static class Program
{
    const string Marker = ".kvartal-checkpoint-preview-test";
    static readonly byte[] MainSlot = { 0x6b, 0x76, 0x2d, 0x31, 0x34, 0x30 };

    static int Main(string[] args)
    {
        string root = Directory.GetCurrentDirectory();
        if (args.Length != 1 || !File.Exists(Path.Combine(root, Marker)))
            throw new InvalidOperationException("Run check.sh to create a dedicated temporary test directory.");
        string path = CheckpointPreviewSlot.PathUnder(root);
        string actualMain = Path.Combine(root, CheckpointStore.DefaultFile);
        string sharedPath = CheckpointStore.SlotPath;

        switch (args[0])
        {
            case "empty":
                using (var file = new FileStream(actualMain, FileMode.CreateNew))
                    file.Write(MainSlot, 0, MainSlot.Length);
                Require(CheckpointPreviewSlot.Read(root, out _) == PreviewReadResult.Missing, "empty preview slot");
                Require(!Directory.Exists(Path.GetDirectoryName(path)), "a read created the preview directory");
                break;
            case "save":
                Require(CheckpointPreviewSlot.Save(root, CheckpointPreviewSlot.Second) == StoreResult.Ok, "write");
                Require(File.Exists(path) && !File.Exists(path + ".tmp"), "atomic preview slot file");
                break;
            case "restore":
                Require(CheckpointPreviewSlot.Read(root, out var view) == PreviewReadResult.Ok, "cold restore");
                var expected = CheckpointPreviewSlot.Second;
                Require(view.Position == expected.Position && view.Yaw == expected.Yaw && view.Pitch == expected.Pitch,
                    "all three coordinates, yaw and pitch must round-trip");
                var saved = File.ReadAllBytes(path);
                Require(CheckpointPreviewSlot.Save(root, new PreviewView(expected.Position, double.NaN, 0)) ==
                    StoreResult.InvalidData, "reject invalid write");
                Require(saved.AsSpan().SequenceEqual(File.ReadAllBytes(path)), "invalid write changed the existing slot");
                break;
            case "overwrite":
                Require(CheckpointPreviewSlot.Save(root, CheckpointPreviewSlot.Start) == StoreResult.Ok, "replace existing preview slot");
                Require(!File.Exists(path + ".tmp"), "preview replace left a temporary file");
                break;
            case "restore-start":
                Require(CheckpointPreviewSlot.Read(root, out var replaced) == PreviewReadResult.Ok, "cold restore after replacing");
                Require(replaced.Position == CheckpointPreviewSlot.Start.Position && replaced.Yaw == 0 && replaced.Pitch == 0,
                    "replaced slot still reads stale station");
                break;
            case "corrupt":
                var bytes = File.ReadAllBytes(path);
                bytes[^1] ^= 0x80;
                File.WriteAllBytes(path, bytes);
                Require(CheckpointPreviewSlot.Read(root, out _) == PreviewReadResult.Unreadable, "reject corrupt slot");
                Require(bytes.AsSpan().SequenceEqual(File.ReadAllBytes(path)), "corrupt read rewrote the file");
                break;
            default:
                throw new ArgumentException($"Unknown mode: {args[0]}");
        }
        Require(CheckpointStore.SlotPath == sharedPath, "global slot path changed");
        Require(MainSlot.AsSpan().SequenceEqual(File.ReadAllBytes(actualMain)), "normal slot overwritten");
        Console.WriteLine($"KV-I24 PASS {args[0]}");
        return 0;
    }

    static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException("KV-I24 FAIL " + message);
    }
}
