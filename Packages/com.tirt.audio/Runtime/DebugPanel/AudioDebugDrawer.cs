using System.Collections.Generic;
using ImGuiNET;
using Tirt.DebugPanel;
using UnityEngine;

namespace Tirt.Audio
{
    /// <summary>Live AudioPoolService and MusicDirector inspector tab for <see cref="DebugPanelHost"/>.</summary>
    [DebugDrawer("Presentation", Order = 20, Description = "Live audio pool usage and music playback controls.")]
    public sealed class AudioDebugDrawer : IDebugDrawer
    {
        private readonly List<AudioPoolStats> statsBuffer = new();
        private readonly MusicDirector musicDirector;

        public string DebugTabName => "Audio Service";

        public AudioDebugDrawer(MusicDirector musicDirector = null)
        {
            this.musicDirector = musicDirector;
        }

        public void DrawDebugImGui()
        {
            MusicDirector music = musicDirector
                ?? (AudioServiceHost.Instance != null ? AudioServiceHost.Instance.Music : null);
            if (music != null)
            {
                DebugPanelUi.Section("Music Director");
                AudioSource active = music.ActiveSource;
                if (active != null)
                {
                    ImGui.Text($"Clip: {(active.clip != null ? active.clip.name : "None")}");
                    ImGui.Text($"Playing: {active.isPlaying}   Volume: {active.volume:F2}");
                }

                if (ImGui.Button("Pause"))
                    music.Pause();
                ImGui.SameLine();
                if (ImGui.Button("Resume"))
                    music.Resume();
                ImGui.SameLine();
                if (ImGui.Button("Stop"))
                    music.Stop();
            }

            AudioPoolService pools = AudioPoolService.Active;
            DebugPanelUi.Section("Audio Pools");
            if (pools == null)
            {
                ImGui.TextDisabled("No active AudioPoolService.");
                return;
            }

            pools.GetPoolStats(statsBuffer);
            ImGui.Text($"Total Active Voices: {pools.TotalActiveCount}");
            for (int i = 0; i < statsBuffer.Count; i++)
            {
                AudioPoolStats s = statsBuffer[i];
                ImGui.Text($"  {s.GroupName}: Active={s.Active}, Inactive={s.Inactive}, Max={s.MaxSize}");
            }
        }
    }
}
