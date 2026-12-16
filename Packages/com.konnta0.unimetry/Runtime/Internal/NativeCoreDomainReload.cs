using UnityEngine;

namespace Unimetry.Internal
{
    /// <summary>
    /// Ensures the optional native core is shut down across domain reloads and player quits.
    /// Without this, a reloaded Editor domain can leave the process-wide native engine running
    /// while managed statics are cleared.
    /// </summary>
    internal static class NativeCoreDomainReload
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void OnSubsystemRegistration()
        {
            // Domain reload / player subsystem reset: drop any prior native process state.
            NativeCoreHost.Shutdown();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void OnBeforeSceneLoad()
        {
            Application.quitting -= OnQuitting;
            Application.quitting += OnQuitting;
        }

        private static void OnQuitting()
        {
            NativeCoreHost.Shutdown();
        }
    }
}
