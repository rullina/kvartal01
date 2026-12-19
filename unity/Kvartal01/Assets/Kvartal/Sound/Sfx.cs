using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Sound
{
    /// <summary>
    /// Расширение общего контракта <see cref="ISfxService"/> для звукового банка (адаптера AudioMixer):
    /// доступ к списку загруженных клипов и к сырому ресурсу клипа (Godot: <c>Sfx.streams</c> и <c>Sfx.get_stream</c>).
    /// Остальные модули игры работают через <see cref="ISfxService"/> и <see cref="Services.Sfx"/>;
    /// дубли <c>V3</c>, <c>ISoundHandle</c>, <c>ISoundAnchor</c> и <c>ISfx</c> удалены в пользу <c>Kvartal.Contracts</c>.
    /// </summary>
    public interface ISfxClipBank : ISfxService
    {
        IEnumerable<string> ClipNames { get; }
        object GetClip(string name);
    }
}
