using ImGuiNET;

namespace Tirt.DebugPanel
{
    /// <summary>Shared Dear ImGui styling helpers for runtime debug drawers.</summary>
    public static class DebugPanelUi
    {
        public static readonly System.Numerics.Vector4 Accent = new(0.2f, 0.8f, 1f, 1f);
        public static readonly System.Numerics.Vector4 Success = new(0.35f, 0.9f, 0.45f, 1f);
        public static readonly System.Numerics.Vector4 Warning = new(1f, 0.75f, 0.2f, 1f);
        public static readonly System.Numerics.Vector4 Error = new(1f, 0.35f, 0.35f, 1f);

        private static readonly System.Numerics.Vector4 Surface = new(0.08f, 0.1f, 0.14f, 1f);
        private static readonly System.Numerics.Vector4 SurfaceRaised = new(0.12f, 0.15f, 0.2f, 1f);
        private static readonly System.Numerics.Vector4 SurfaceHovered = new(0.18f, 0.23f, 0.3f, 1f);
        private static readonly System.Numerics.Vector4 SurfaceActive = new(0.2f, 0.38f, 0.52f, 1f);
        private static readonly System.Numerics.Vector4 BorderStrong = new(0.25f, 0.32f, 0.42f, 1f);
        private static readonly System.Numerics.Vector4 CheckMark = new(0.9f, 0.94f, 1f, 1f);

        public static void Section(string title, string description = null)
        {
            ImGui.Spacing();
            ImGui.TextColored(Accent, title);
            if (!string.IsNullOrWhiteSpace(description))
                ImGui.TextDisabled(description);
            ImGui.Separator();
        }

        public static void SuccessText(string message) => ImGui.TextColored(Success, message);

        public static void WarningText(string message) => ImGui.TextColored(Warning, message);

        public static void ErrorText(string message) => ImGui.TextColored(Error, message);

        public static void PushActiveColor()
        {
            ImGui.PushStyleColor(ImGuiCol.Button, new System.Numerics.Vector4(0.15f, 0.55f, 0.25f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new System.Numerics.Vector4(0.2f, 0.7f, 0.35f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, new System.Numerics.Vector4(0.1f, 0.45f, 0.2f, 1f));
        }

        public static void PushDestructiveColor()
        {
            ImGui.PushStyleColor(ImGuiCol.Button, new System.Numerics.Vector4(0.7f, 0.15f, 0.15f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonHovered, new System.Numerics.Vector4(0.9f, 0.2f, 0.2f, 1f));
            ImGui.PushStyleColor(ImGuiCol.ButtonActive, new System.Numerics.Vector4(0.6f, 0.1f, 0.1f, 1f));
        }

        public static void PopStyleColor(int count = 3) => ImGui.PopStyleColor(count);

        public static bool PrimaryButton(string label, bool enabled = true)
        {
            ImGui.BeginDisabled(!enabled);
            PushActiveColor();
            bool pressed = ImGui.Button(label);
            PopStyleColor();
            ImGui.EndDisabled();
            return pressed && enabled;
        }

        public static bool DestructiveButton(string label, bool enabled = true)
        {
            ImGui.BeginDisabled(!enabled);
            PushDestructiveColor();
            bool pressed = ImGui.Button(label);
            PopStyleColor();
            ImGui.EndDisabled();
            return pressed && enabled;
        }

        public static void PushTableStyle()
        {
            ImGui.PushStyleColor(ImGuiCol.TableHeaderBg, SurfaceRaised);
            ImGui.PushStyleColor(ImGuiCol.TableRowBg, Surface);
            ImGui.PushStyleColor(ImGuiCol.TableRowBgAlt, SurfaceRaised);
            ImGui.PushStyleColor(ImGuiCol.TableBorderStrong, BorderStrong);
            ImGui.PushStyleColor(ImGuiCol.TableBorderLight, SurfaceHovered);
        }

        public static void PopTableStyle() => ImGui.PopStyleColor(5);

        public static void PushHeaderStyle()
        {
            ImGui.PushStyleColor(ImGuiCol.Header, SurfaceRaised);
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, SurfaceHovered);
            ImGui.PushStyleColor(ImGuiCol.HeaderActive, SurfaceActive);
        }

        public static void PopHeaderStyle() => ImGui.PopStyleColor(3);

        public static bool Checkbox(string label, ref bool value)
        {
            PushInputStyle();
            bool changed = ImGui.Checkbox(label, ref value);
            PopInputStyle();
            return changed;
        }

        public static bool Combo(string label, ref int selectedIndex, string[] items)
        {
            PushInputStyle();
            bool changed = ImGui.Combo(label, ref selectedIndex, items, items.Length);
            PopInputStyle();
            return changed;
        }

        public static string FriendlyAssetName(string name, string prefix)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "<missing>";

            return name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase) ? name[prefix.Length..] : name;
        }

        private static void PushInputStyle()
        {
            ImGui.PushStyleColor(ImGuiCol.FrameBg, SurfaceRaised);
            ImGui.PushStyleColor(ImGuiCol.FrameBgHovered, SurfaceHovered);
            ImGui.PushStyleColor(ImGuiCol.FrameBgActive, SurfaceActive);
            ImGui.PushStyleColor(ImGuiCol.CheckMark, CheckMark);
            ImGui.PushStyleColor(ImGuiCol.Header, SurfaceRaised);
            ImGui.PushStyleColor(ImGuiCol.HeaderHovered, SurfaceHovered);
            ImGui.PushStyleColor(ImGuiCol.HeaderActive, SurfaceActive);
        }

        private static void PopInputStyle() => ImGui.PopStyleColor(7);
    }
}
