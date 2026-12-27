using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>A game object that bullets damage. Range sessions dispatch to these besides their own plate.</summary>
    public interface IDurableTarget : IBulletTarget { }
}
