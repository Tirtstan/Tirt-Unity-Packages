namespace Tirt.Core
{
    /// <summary>Spawner that can return a spawned item to its pool.</summary>
    public interface ISpawner<T>
        where T : class
    {
        void ReturnToPool(T item);
    }
}
