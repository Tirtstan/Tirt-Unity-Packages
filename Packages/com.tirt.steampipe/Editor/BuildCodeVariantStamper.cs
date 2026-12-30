using System;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEngine;

namespace Tirt.SteamPipe
{
    /// <summary>
    /// Temporarily sets the Managed Code Variant to Checked for Development build profiles and Release for shipping
    /// profiles, restoring Project Settings cleanly after the build or on reload. Keys are namespaced per project GUID.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class BuildCodeVariantStamper
    {
        private static int sessionDepth;

        private static string SavedVariantPrefKey =>
            $"Tirt.SteamPipe.{PlayerSettings.productGUID}.BuildCodeVariantStamper.SavedVariant";

        public static void BeginSession()
        {
            if (sessionDepth++ > 0)
                return;

            BuildProfile profile = BuildProfile.GetActiveBuildProfile();
            if (profile == null)
            {
                Debug.LogWarning(
                    "[BuildCodeVariantStamper] No Unity Build Profile is active; keeping Project Settings managed code variant."
                );
                return;
            }

            BuildTargetGroup group = BuildPipeline.GetBuildTargetGroup(
                BuildProfileEditorUtility.GetBuildTarget(profile)
            );
            NamedBuildTarget target = NamedBuildTarget.FromBuildTargetGroup(group);
            ManagedCodeVariant projectVariant = PlayerSettings.GetManagedCodeVariant(target);
            ManagedCodeVariant buildVariant = BuildProfileEditorUtility.IsDevelopmentBuild(profile)
                ? ManagedCodeVariant.Checked
                : ManagedCodeVariant.Release;

            if (projectVariant != buildVariant)
            {
                EditorPrefs.SetString(SavedVariantPrefKey, $"{(int)group}|{projectVariant}");
                PlayerSettings.SetManagedCodeVariant(target, buildVariant);
            }

            Debug.Log(
                $"[BuildCodeVariantStamper] Building \"{profile.name}\" with the {buildVariant} managed code variant."
            );
        }

        public static void EndSession()
        {
            if (sessionDepth <= 0)
                return;

            sessionDepth--;
            if (sessionDepth == 0)
                RestoreProjectVariant();
        }

        public static void ForceRestore()
        {
            sessionDepth = 0;
            RestoreProjectVariant();
        }

        public static void RestoreLeftoverVariant()
        {
            if (sessionDepth == 0)
                RestoreProjectVariant();
        }

        private static void RestoreProjectVariant()
        {
            if (!EditorPrefs.HasKey(SavedVariantPrefKey))
                return;

            string saved = EditorPrefs.GetString(SavedVariantPrefKey);
            EditorPrefs.DeleteKey(SavedVariantPrefKey);

            string[] parts = saved.Split('|');
            if (
                parts.Length != 2
                || !int.TryParse(parts[0], out int group)
                || !Enum.TryParse(parts[1], out ManagedCodeVariant projectVariant)
            )
            {
                Debug.LogError(
                    $"[BuildCodeVariantStamper] Expected \"<BuildTargetGroup>|<ManagedCodeVariant>\"; actual \"{saved}\"."
                );
                return;
            }

            NamedBuildTarget target = NamedBuildTarget.FromBuildTargetGroup((BuildTargetGroup)group);
            if (PlayerSettings.GetManagedCodeVariant(target) == projectVariant)
                return;

            PlayerSettings.SetManagedCodeVariant(target, projectVariant);
            AssetDatabase.SaveAssets();
            Debug.Log(
                $"[BuildCodeVariantStamper] Restored the {target.TargetName} managed code variant to {projectVariant}."
            );
        }
    }

    [InitializeOnLoad]
    internal static class BuildCodeVariantSessionCleanup
    {
        static BuildCodeVariantSessionCleanup()
        {
            AssemblyReloadEvents.beforeAssemblyReload += BuildCodeVariantStamper.ForceRestore;
            EditorApplication.delayCall += BuildCodeVariantStamper.RestoreLeftoverVariant;
        }
    }
}
