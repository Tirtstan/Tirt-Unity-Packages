using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Tirt.SteamPipe
{
    [Serializable]
    public struct SteamDepotTarget
    {
        public BuildTarget Target;
        public uint DepotId;
    }

    /// <summary>
    /// Contract implemented by a game's build recipe or <see cref="SteamPipeTargetConfigSO"/> so
    /// <see cref="SteamPipePublisher"/> can upload without coupling to game-specific build flavor classes.
    /// </summary>
    public interface ISteamPipeTargetConfig
    {
        string DisplayName { get; }
        string ConfigKey { get; }
        uint ResolveSteamAppId();
        uint GetSteamDepotId(BuildTarget target);
        string ComputeDefaultBuildDescription();
    }

    /// <summary>Standalone SteamPipe target asset for projects without a custom flavor pipeline.</summary>
    [CreateAssetMenu(fileName = "SteamPipeTargetConfig", menuName = "Tirt/SteamPipe/Target Config")]
    public sealed class SteamPipeTargetConfigSO : ScriptableObject, ISteamPipeTargetConfig
    {
        [SerializeField]
        private string displayName = "Release";

        [SerializeField]
        private uint steamAppId;

        [SerializeField]
        private SteamDepotTarget[] steamDepots = Array.Empty<SteamDepotTarget>();

        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;

        public string ConfigKey
        {
            get
            {
                string path = AssetDatabase.GetAssetPath(this);
                string guid = string.IsNullOrEmpty(path) ? name : AssetDatabase.AssetPathToGUID(path);
                return string.IsNullOrEmpty(guid) ? name : guid;
            }
        }

        public uint ResolveSteamAppId() => steamAppId;

        public uint GetSteamDepotId(BuildTarget target)
        {
            if (steamDepots == null)
                return 0;

            for (int i = 0; i < steamDepots.Length; i++)
            {
                if (steamDepots[i].Target == target)
                    return steamDepots[i].DepotId;
            }

            return 0;
        }

        public void SetSteamDepotId(BuildTarget target, uint depotId)
        {
            var depots = new List<SteamDepotTarget>(steamDepots ?? Array.Empty<SteamDepotTarget>());
            for (int i = 0; i < depots.Count; i++)
            {
                if (depots[i].Target != target)
                    continue;

                depots[i] = new SteamDepotTarget { Target = target, DepotId = depotId };
                steamDepots = depots.ToArray();
                return;
            }

            depots.Add(new SteamDepotTarget { Target = target, DepotId = depotId });
            steamDepots = depots.ToArray();
        }

        public string ComputeDefaultBuildDescription() => BuildVersionStamper.ComputePreviewVersion();
    }
}
