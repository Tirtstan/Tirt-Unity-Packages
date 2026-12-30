using UnityEngine;

namespace Tirt.Core
{
    /// <summary>Spawnable component that can release itself back to its owning <see cref="ISpawner{T}"/>.</summary>
    public interface ISpawnable<T>
        where T : Component
    {
        void SetSpawner(ISpawner<T> spawner);
    }
}
