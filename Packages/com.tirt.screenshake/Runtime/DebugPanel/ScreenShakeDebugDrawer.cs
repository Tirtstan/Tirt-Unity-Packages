using System;
using ImGuiNET;
using Tirt.DebugPanel;

namespace Tirt.ScreenShake
{
    /// <summary>Live screen-shake channel meter and mix tuner for <see cref="DebugPanelHost"/>.</summary>
    [DebugDrawer("Presentation", Order = 25, Description = "Live camera-shake channel levels and mix tuning.")]
    public sealed class ScreenShakeDebugDrawer : IDebugDrawer
    {
        private static readonly ScreenShakeChannel[] Channels = (ScreenShakeChannel[])
            Enum.GetValues(typeof(ScreenShakeChannel));

        public string DebugTabName => "Screen Shake";

        public void DrawDebugImGui()
        {
            ScreenShakeMixTuning tuning = ScreenShakeMixer.Tuning;

            DebugPanelUi.Section("Levels", "Estimated shake level per channel against the shared ceiling.");
            float total = ScreenShakeMixer.TotalLevel();
            ImGui.ProgressBar(
                tuning.Ceiling > 0f ? total / tuning.Ceiling : 0f,
                new System.Numerics.Vector2(-1f, 0f),
                $"Total {total:F2}"
            );

            for (int i = 0; i < Channels.Length; i++)
            {
                ScreenShakeChannel channel = Channels[i];
                ScreenShakeMixer.ChannelStats stats = ScreenShakeMixer.GetStats(channel);
                float ceiling = channel == ScreenShakeChannel.LocalCombat ? tuning.LocalCeiling : tuning.Ceiling;
                ImGui.ProgressBar(
                    ceiling > 0f ? stats.Level / ceiling : 0f,
                    new System.Numerics.Vector2(-1f, 0f),
                    $"{channel} {stats.Level:F2}"
                );

                float kept = stats.LastRequested > 0f ? stats.LastPlayed / stats.LastRequested : 1f;
                ImGui.TextDisabled(
                    $"  last request {stats.LastRequested:F2} -> played {stats.LastPlayed:F2} ({kept * 100f:F0}%)"
                );
            }

            DebugPanelUi.Section("Mix", "Runtime-only session values; bake into a ScreenShakeMixProfileSO.");
            ImGui.SliderFloat("Other combat gain", ref tuning.OtherCombatGain, 0f, 1f);
            ImGui.SliderFloat("World gain", ref tuning.WorldGain, 0f, 1.5f);
            ImGui.SliderFloat("Presentation gain", ref tuning.PresentationGain, 0f, 1.5f);
            ImGui.SliderFloat("Ducked gain", ref tuning.DuckedGain, 0f, 1f);
            ImGui.SliderFloat("Duck threshold", ref tuning.DuckThreshold, 0f, 2f);
            ImGui.SliderFloat("Ceiling", ref tuning.Ceiling, 0.5f, 10f);
            ImGui.SliderFloat("Local ceiling", ref tuning.LocalCeiling, 0.5f, 10f);
            ImGui.SliderFloat("Limited floor", ref tuning.LimitedFloor, 0f, 1f);
        }
    }
}
