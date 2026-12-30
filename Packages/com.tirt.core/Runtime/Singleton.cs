using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Tirt.Core
{
    /// <summary>
    /// A static instance overrides the current <see cref="Instance"/> whenever a new instance awakes.
    /// Subclasses overriding <see cref="OnDestroy"/> must call <c>base.OnDestroy()</c>.
    /// </summary>
    public abstract partial class StaticInstance<T> : MonoBehaviour
        where T : MonoBehaviour
    {
        [AutoStaticsCleanup]
        public static T Instance { get; protected set; }

        protected virtual void Awake() => Instance = this as T;

        protected virtual void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }
    }

    /// <summary>
    /// Basic singleton that preserves the first instance and destroys duplicates on <see cref="Awake"/>.
    /// </summary>
    public abstract partial class Singleton<T> : StaticInstance<T>
        where T : MonoBehaviour
    {
        protected override void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            base.Awake();
        }
    }

    /// <summary>
    /// Persistent singleton that survives scene loads. Rejected duplicates are destroyed without being moved
    /// to <c>DontDestroyOnLoad</c>.
    /// </summary>
    public abstract partial class PersistentSingleton<T> : Singleton<T>
        where T : MonoBehaviour
    {
        protected override void Awake()
        {
            base.Awake();

            if (Instance == this)
                DontDestroyOnLoad(gameObject);
        }
    }
}
