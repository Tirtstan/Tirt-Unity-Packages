using UnityEngine;

namespace Tirt.Core
{
    /// <summary>Named reference to a Unity scene asset for Inspector configuration.</summary>
    [CreateAssetMenu(fileName = "Scene", menuName = "Tirt/Core/Scene")]
    public class SceneSO : ScriptableObject
    {
        [Header("Scene Properties")]
        [Tooltip("The scene name to load.")]
        public string SceneName;
    }
}
