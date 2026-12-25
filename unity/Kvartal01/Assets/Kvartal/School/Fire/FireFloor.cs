using System;
using System.Collections.Generic;

namespace Kvartal.School.Fire
{
    /// <summary>Rectangular slab or floor finish section (port of a fire_floor.pieces entry).</summary>
    public sealed class FloorPiece
    {
        public Rect2 Rect;
        /// <summary>True for a structural slab with collision, false for finish only.</summary>
        public bool HasShape;
        /// <summary>Host object (mesh and collision). The simulation never reads it.</summary>
        public object Handle;
    }

    /// <summary>
    /// Floor collapse (port of fire_floor.gd). Cut only affected rectangles.
    /// Exclude stairs, foundation and roof. The host creates meshes and debris.
    /// </summary>
    public sealed class FireFloor
    {
        public const int MaxHoles = 16;

        public readonly List<FloorPiece> Pieces = new List<FloorPiece>();
        public readonly Dictionary<string, Rect2> RoomHoles = new Dictionary<string, Rect2>();
        public int Holes;

        public FloorPiece Track(Rect2 rect, object handle, bool hasShape)
        {
            var piece = new FloorPiece { Rect = rect, Handle = handle, HasShape = hasShape };
            Pieces.Add(piece);
            return piece;
        }

        /// <summary>
        /// Attempts to cut out rect. removePiece removes the original mesh and collision.
        /// createPart builds a remaining section's mesh and, if structural, collision, then returns its handle.
        /// Returns false at the limit, after collapse in that room, near another collapse or without support.
        /// </summary>
        public bool Collapse(Rect2 rect, string room, Action<FloorPiece> removePiece, Func<FloorPiece, Rect2, object> createPart)
        {
            if (Holes >= MaxHoles || RoomHoles.ContainsKey(room)) return false;
            foreach (var hole in RoomHoles.Values)
                if (hole.Grow(0.5f).Intersects(rect)) return false;
            bool supported = false;
            foreach (var piece in Pieces)
            {
                if (piece.HasShape && piece.Rect.Encloses(rect)) { supported = true; break; }
            }
            if (!supported) return false;
            RoomHoles[room] = rect;
            Holes++;
            for (int i = Pieces.Count - 1; i >= 0; i--)
            {
                var piece = Pieces[i];
                var original = piece.Rect;
                if (!original.Intersects(rect)) continue;
                Pieces.RemoveAt(i);
                removePiece?.Invoke(piece);
                foreach (var part in Rect2.Minus(original, new[] { rect }))
                {
                    if (Math.Min(part.Size.X, part.Size.Y) < 0.001f) continue;
                    var handle = createPart != null ? createPart(piece, part) : null;
                    Track(part, handle, piece.HasShape);
                }
            }
            return true;
        }
    }
}
