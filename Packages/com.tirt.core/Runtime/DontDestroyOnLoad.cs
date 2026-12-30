namespace Tirt.Core
{
    /// <summary>Marks a root GameObject as persistent across scene loads, destroying duplicate instances.</summary>
    public class DontDestroyOnLoad : PersistentSingleton<DontDestroyOnLoad> { }
}
