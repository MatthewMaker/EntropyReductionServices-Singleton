using System.Runtime.CompilerServices;
using UnityEditor;

[assembly: InternalsVisibleTo("EntropyReductionServices.Singletons.Tests")]

namespace EntropyReductionServices.Singletons.Editor
{
    /// <summary>
    /// Reopens the singleton session when the editor returns to edit mode.
    ///
    /// Leaving play mode fires Application.quitting, which sets SingletonRuntime.IsQuitting, but
    /// it never reloads the domain, and the runtime only clears that flag on the next entry to play
    /// mode. Until then every edit-mode Instance read is treated as teardown and hands back the
    /// destroyed play-session component. This closes that gap.
    ///
    /// Lives here rather than in the runtime so the runtime keeps the "no UnityEditor dependency"
    /// goal in Documentation~/contract.md.
    /// </summary>
    internal static class SingletonPlayModeExit
    {
        /// <summary>
        /// Subscribes once per domain load. The unsubscribe-then-subscribe pair keeps the delegate
        /// list at one entry however many times this runs.
        /// </summary>
        [InitializeOnLoadMethod]
        private static void Hook()
        {
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        /// <summary>
        /// Opens a new session on EnteredEditMode only. Earlier states are still inside the exit,
        /// where teardown code must keep seeing IsQuitting. Internal for the EditMode suite.
        /// </summary>
        internal static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.EnteredEditMode) SingletonRuntime.OpenSession();
        }
    }
}
