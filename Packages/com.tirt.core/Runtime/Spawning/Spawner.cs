using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Pool;

namespace Tirt.Core
{
    /// <summary>Base local object-pooling spawner for <see cref="ISpawnable{T}"/> components.</summary>
    public abstract class Spawner<T> : MonoBehaviour, ISpawner<T>
        where T : Component, ISpawnable<T>
    {
        public virtual event Action<T> OnSpawned;
        public virtual event Action<T> OnReleased;

        [Header("Pool Settings")]
        [SerializeField]
        private int initialPoolSize = 10;

        [SerializeField]
        private int maxPoolSize = 100;

        protected ObjectPool<T> Pool { get; private set; }
        protected readonly HashSet<T> activeItems = new();

        protected virtual void Awake()
        {
            Pool = new ObjectPool<T>(
                createFunc: CreateItem,
                actionOnGet: OnGetFromPool,
                actionOnRelease: OnReturnToPool,
                actionOnDestroy: OnDestroyPooledItem,
                collectionCheck: true,
                initialPoolSize,
                maxPoolSize
            );
        }

        protected abstract T CreateItem();

        protected virtual void OnGetFromPool(T item)
        {
            item.gameObject.SetActive(true);
            item.SetSpawner(this);
            activeItems.Add(item);
        }

        protected virtual void OnReturnToPool(T item)
        {
            item.gameObject.SetActive(false);
            activeItems.Remove(item);
        }

        protected virtual void OnDestroyPooledItem(T item)
        {
            if (item == null)
                return;

            Destroy(item.gameObject);
        }

        public virtual T Spawn(Vector3 position, Quaternion rotation)
        {
            T item = Pool.Get();
            item.transform.SetPositionAndRotation(position, rotation);
            OnSpawned?.Invoke(item);
            return item;
        }

        public virtual void ReturnToPool(T item)
        {
            OnReleased?.Invoke(item);
            Pool.Release(item);
        }

        public abstract void ClearAll();
    }
}
