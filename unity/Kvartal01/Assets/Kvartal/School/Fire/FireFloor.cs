using System;
using System.Collections.Generic;

namespace Kvartal.School.Fire
{
    /// <summary>Прямоугольный участок плиты или покрытия перекрытия (порт записи в fire_floor.pieces).</summary>
    public sealed class FloorPiece
    {
        public Rect2 Rect;
        /// <summary>true — несущая плита с коллизией; false — только покрытие.</summary>
        public bool HasShape;
        /// <summary>Объект хоста (меш и коллизия), логика его не читает.</summary>
        public object Handle;
    }

    /// <summary>
    /// Провалы перекрытия (порт fire_floor.gd): режем только затронутые прямоугольники.
    /// Лестницы, фундамент и крыша не участвуют. Создание мешей и обломка — на стороне хоста.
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
        /// Пробует прорезать rect. removePiece — убрать меш и коллизию старого участка;
        /// createPart — создать меш (и коллизию, если несущий) остатка и вернуть его handle.
        /// Возвращает false, если лимит, комната уже провалена, рядом провал или нет опоры.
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
