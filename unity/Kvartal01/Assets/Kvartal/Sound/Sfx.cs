using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Sound
{
    /// <summary>
    /// Extend <see cref="ISfxService"/> for the sound bank (AudioMixer adapter) to expose
    /// loaded clips and raw clip assets (Godot <c>Sfx.streams</c> and <c>Sfx.get_stream</c>).
    /// Other game modules use <see cref="ISfxService"/> and <see cref="Services.Sfx"/>.
    /// <c>Kvartal.Contracts</c> replaces duplicate <c>V3</c>, <c>ISoundHandle</c>, <c>ISoundAnchor</c> and <c>ISfx</c> types.
    /// </summary>
    public interface ISfxClipBank : ISfxService
    {
        IEnumerable<string> ClipNames { get; }
        object GetClip(string name);
    }
}
