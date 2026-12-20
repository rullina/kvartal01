using System;
using System.IO;
using Kvartal.Core.State;

namespace Kvartal.CheckpointPreview
{
    public enum PreviewReadResult { Ok, Missing, Unreadable }

    public readonly struct PreviewView
    {
        public readonly Vec3 Position;
        public readonly double Yaw, Pitch;

        public PreviewView(Vec3 position, double yaw, double pitch)
        {
            Position = position;
            Yaw = yaw;
            Pitch = pitch;
        }
    }

    public static class CheckpointPreviewSlot
    {
        public static readonly PreviewView Start = new PreviewView(new Vec3(0, 1.6f, 0), 0, 0);
        public static readonly PreviewView Second = new PreviewView(new Vec3(6, 1.6f, -3), -Math.PI / 2, -Math.PI / 18);

        public static string PathUnder(string root)
        {
            if (string.IsNullOrWhiteSpace(root)) throw new ArgumentException("A preview storage root is required.", nameof(root));
            return Path.Combine(root, "Kvartal.CheckpointPreview", "view-v1.save");
        }

        public static StoreResult Save(string root, PreviewView view)
        {
            try
            {
                string path = PathUnder(root);
                var data = new CheckpointData
                {
                    Id = "yard",
                    Phase = "sandbox",
                    FreeLayout = true,
                    Position = view.Position,
                    Yaw = view.Yaw,
                    Pitch = view.Pitch
                };
                if (!CheckpointStore.Valid(data)) return StoreResult.InvalidData;
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                return CheckpointStore.Write(data, path);
            }
            catch (Exception e) when (StorageError(e))
            {
                return StoreResult.IoError;
            }
        }

        public static PreviewReadResult Read(string root, out PreviewView view)
        {
            view = default;
            try
            {
                string path = PathUnder(root);
                try { _ = File.GetAttributes(path); }
                catch (FileNotFoundException) { return PreviewReadResult.Missing; }
                catch (DirectoryNotFoundException) { return PreviewReadResult.Missing; }

                var data = CheckpointStore.Read(path);
                if (data == null || data.Id != "yard" || !data.FreeLayout)
                    return PreviewReadResult.Unreadable;
                view = new PreviewView(data.Position, data.Yaw, data.Pitch);
                return PreviewReadResult.Ok;
            }
            catch (Exception e) when (StorageError(e))
            {
                return PreviewReadResult.Unreadable;
            }
        }

        static bool StorageError(Exception e) =>
            e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException;
    }
}
