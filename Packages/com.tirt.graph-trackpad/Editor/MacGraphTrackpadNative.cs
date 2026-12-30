using System;
using System.Runtime.InteropServices;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace Tirt.GraphTrackpad
{
    /// <summary>Input device inferred from the most recent native macOS scroll event.</summary>
    public enum GraphTrackpadScrollDevice
    {
        Unknown = -1,
        MouseWheel = 0,
        Trackpad = 1,
    }

    /// <summary>Snapshot polled from the native macOS AppKit event monitor.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct MacGraphTrackpadState
    {
        public float PendingMagnification;
        public float PointerScreenX;
        public float PointerScreenY;
        public float PrimaryScreenHeight;
        public int HasMagnify;
        public int LastScrollPrecise;
        public double LastScrollTimestamp;
        public double CurrentTimestamp;
    }

    /// <summary>
    /// Polling bridge to <c>libMacGraphTrackpad.dylib</c> for macOS trackpad pinch magnification and precise-scroll
    /// detection. Consumes <c>NSEventTypeMagnify</c> only while the pointer is over an active GraphView so Unity's
    /// default tab maximize/minimize gesture never intercepts graph pinch-zooming.
    /// </summary>
    [NoAutoStaticsCleanup]
    public static class MacGraphTrackpadNative
    {
#if UNITY_EDITOR_OSX
        private const string LibraryName = "MacGraphTrackpad";

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int MacGraphTrackpad_Install();

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void MacGraphTrackpad_Uninstall();

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void MacGraphTrackpad_SetConsumeMagnify(int consume);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern void MacGraphTrackpad_Poll(out MacGraphTrackpadState outState);

        [DllImport(LibraryName, CallingConvention = CallingConvention.Cdecl)]
        private static extern int MacGraphTrackpad_IsLastScrollPrecise(double maxAgeSeconds);
#endif

        private static bool isInstalled;
        private static bool loadFailed;
        private static string loadError;
        private static bool lastConsumeMagnify;

        public static bool IsInstalled => isInstalled;

        public static bool IsSupportedOnPlatform
        {
            get
            {
#if UNITY_EDITOR_OSX
                return true;
#else
                return false;
#endif
            }
        }

        public static string LoadError => loadError;

        public static bool EnsureInstalled()
        {
#if UNITY_EDITOR_OSX
            if (isInstalled)
                return true;

            if (loadFailed)
                return false;

            try
            {
                int installed = MacGraphTrackpad_Install();
                isInstalled = installed != 0;
                lastConsumeMagnify = false;
                if (!isInstalled)
                {
                    loadFailed = true;
                    loadError = "AppKit local event monitor returned null.";
                    Debug.LogError($"[GraphTrackpad] Failed to install macOS trackpad monitor: {loadError}");
                }

                return isInstalled;
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                loadFailed = true;
                loadError = ex.Message;
                Debug.LogError(
                    $"[GraphTrackpad] Native plugin '{LibraryName}' could not be loaded ({ex.Message}). "
                        + "Two-finger pan and Cmd+scroll zoom still work; rebuild via Native~/build.sh for native pinch-to-zoom."
                );
                return false;
            }
#else
            return false;
#endif
        }

        public static void Uninstall()
        {
#if UNITY_EDITOR_OSX
            if (!isInstalled)
                return;

            try
            {
                MacGraphTrackpad_SetConsumeMagnify(0);
                MacGraphTrackpad_Uninstall();
            }
            catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
            {
                // Ignore unload failures during shutdown or missing plugin state.
            }
            finally
            {
                isInstalled = false;
                lastConsumeMagnify = false;
            }
#endif
        }

        /// <summary>
        /// Controls whether AppKit magnify events are swallowed before reaching Unity's Editor window.
        /// Enable only while the pointer is hovering an eligible non-overlay GraphView.
        /// </summary>
        public static void SetConsumeMagnify(bool consume)
        {
#if UNITY_EDITOR_OSX
            if (!isInstalled || lastConsumeMagnify == consume)
                return;

            lastConsumeMagnify = consume;
            MacGraphTrackpad_SetConsumeMagnify(consume ? 1 : 0);
#endif
        }

        public static bool TryPoll(out MacGraphTrackpadState state)
        {
#if UNITY_EDITOR_OSX
            if (!isInstalled)
            {
                state = default;
                return false;
            }

            MacGraphTrackpad_Poll(out state);
            return true;
#else
            state = default;
            return false;
#endif
        }

        public static GraphTrackpadScrollDevice GetRecentScrollDevice(double maxAgeSeconds)
        {
#if UNITY_EDITOR_OSX
            if (!isInstalled)
                return GraphTrackpadScrollDevice.Unknown;

            int result = MacGraphTrackpad_IsLastScrollPrecise(maxAgeSeconds);
            return result switch
            {
                1 => GraphTrackpadScrollDevice.Trackpad,
                0 => GraphTrackpadScrollDevice.MouseWheel,
                _ => GraphTrackpadScrollDevice.Unknown,
            };
#else
            return GraphTrackpadScrollDevice.Unknown;
#endif
        }
    }
}
