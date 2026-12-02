using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EntropyReductionServices.Singletons.Tests
{
    /// <summary>
    /// Probe types for the contract tests.
    ///
    /// Every type is used by exactly one test, because the singleton cache is a static on the
    /// closed generic type and EditMode tests share one domain: two tests over one probe type
    /// would see each other's state. A test that needs a type whose cache has never been touched
    /// ("virgin") is the reason several of these look interchangeable but are not.
    ///
    /// [ExecuteAlways] is what makes Awake and OnDestroy run outside play mode. Without it the
    /// AssignInAwake / DestroyDuplicate paths — most of the contract — are unreachable from an
    /// EditMode test.
    /// </summary>
    internal static class Fixtures
    {
        /// <summary>Hoisted out of the sweep below, which runs over every live MonoBehaviour.</summary>
        private static readonly System.Reflection.Assembly OwnAssembly = typeof(Fixtures).Assembly;

        /// <summary>
        /// Destroys every probe left behind by a test, releasing the singleton slots via
        /// OnDestroy — DestroyImmediate rather than Destroy so that happens before the next test
        /// starts rather than at end of frame.
        ///
        /// Sweeps by assembly rather than taking a list of types: a per-type list has to be
        /// restated in every fixture's teardown, and a probe added without its matching line
        /// leaks static state into the next test silently — the exact failure the one-probe-type-
        /// per-test rule exists to prevent. Everything this can reach is a probe declared below.
        ///
        /// FindObjectsOfTypeAll, not FindObjectsByType, because edit-mode transients carry
        /// HideFlags.DontSave and the ordinary find APIs skip them.
        /// </summary>
        public static void PurgeAll()
        {
            foreach (var probe in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
            {
                if (probe == null) continue;
                if (probe.GetType().Assembly != OwnAssembly) continue;
                if (!probe.gameObject.scene.IsValid()) continue;   // a prefab asset, not ours
                Object.DestroyImmediate(probe.gameObject);
            }
        }

        /// <summary>Creates a scene GameObject hosting a probe, named for the calling test.</summary>
        public static T Author<T>(string name) where T : MonoBehaviour
        {
            return new GameObject(name).AddComponent<T>();
        }
    }

    /// <summary>
    /// Redirects Unity's log handler for the duration of a block, so a call that logs by design
    /// can be asserted on without the line reaching the Console or the Editor log.
    ///
    /// LogAssert.Expect is the usual tool and it does keep a test green, but it only suppresses
    /// the failure: Debug.LogError has already written to the native log pipeline by the time the
    /// expectation is matched. Replacing the handler intercepts one level earlier, which both
    /// keeps a green run's log clean and lets the assertion inspect the message text instead of
    /// pattern-matching whatever escaped.
    /// </summary>
    internal sealed class LogCapture : IDisposable, ILogHandler
    {
        private readonly ILogHandler _previous;
        private readonly List<string> _messages = new List<string>();

        public LogCapture()
        {
            _previous = Debug.unityLogger.logHandler;
            Debug.unityLogger.logHandler = this;
        }

        public IReadOnlyList<string> Messages => _messages;

        public void Dispose() => Debug.unityLogger.logHandler = _previous;

        public void LogFormat(LogType logType, Object context, string format, params object[] args)
            => _messages.Add(args == null || args.Length == 0 ? format : string.Format(format, args));

        public void LogException(Exception exception, Object context)
            => _messages.Add(exception.ToString());
    }

    // --- MonoBehaviourSingleton<T>: resolution ------------------------------------------------

    [ExecuteAlways] internal class AutoCreates : MonoBehaviourSingleton<AutoCreates> { }
    [ExecuteAlways] internal class AutoStable : MonoBehaviourSingleton<AutoStable> { }
    [ExecuteAlways] internal class AutoVirgin : MonoBehaviourSingleton<AutoVirgin> { }
    [ExecuteAlways] internal class AutoVirginTryGet : MonoBehaviourSingleton<AutoVirginTryGet> { }
    [ExecuteAlways] internal class AutoAdopts : MonoBehaviourSingleton<AutoAdopts> { }
    [ExecuteAlways] internal class AutoFindsWithoutCreating : MonoBehaviourSingleton<AutoFindsWithoutCreating> { }
    // No [ExecuteAlways]: its Awake would claim the slot and destroy the second instance, and the
    // test needs two authored instances still unclaimed when Instance first searches.
    internal class AutoResolveOrder : MonoBehaviourSingleton<AutoResolveOrder> { }
    // Probes for the editor-side shared-GameObject validator. No [ExecuteAlways]: the validator inspects
    // authored components, and running their Awake would claim slots these tests never use.
    internal class ValidatorStatelessSingleton : MonoBehaviourSingleton<ValidatorStatelessSingleton> { }
    internal class ValidatorSecondSingleton : MonoBehaviourSingleton<ValidatorSecondSingleton> { }

    internal class ValidatorStatefulSingleton : MonoBehaviourSingleton<ValidatorStatefulSingleton>
    {
        [SerializeField] private int _configured;
        public int Configured => _configured;
    }

    // A private [SerializeReference] field is serialized state too, with no [SerializeField] on it.
    internal class ValidatorReferenceSingleton : MonoBehaviourSingleton<ValidatorReferenceSingleton>
    {
        [SerializeReference] private object _payload;
        public object Payload => _payload;
    }

    [ExecuteAlways] internal class AutoTransient : MonoBehaviourSingleton<AutoTransient> { }

    [ExecuteAlways]
    [SingletonEditMode(SingletonEditModePolicy.Disabled)]
    internal class AutoEditModeDisabled : MonoBehaviourSingleton<AutoEditModeDisabled> { }

    // FindOnly needs two probe types: the policy's whole point is that the answer differs
    // between a scene that holds an instance and one that does not, and the cache is a static on
    // the closed generic, so one type cannot be asked both questions in the same run.
    [ExecuteAlways]
    [SingletonEditMode(SingletonEditModePolicy.FindOnly)]
    internal class AutoEditModeFindOnlyPresent : MonoBehaviourSingleton<AutoEditModeFindOnlyPresent> { }

    [ExecuteAlways]
    [SingletonEditMode(SingletonEditModePolicy.FindOnly)]
    internal class AutoEditModeFindOnlyAbsent : MonoBehaviourSingleton<AutoEditModeFindOnlyAbsent> { }

    // No [ExecuteAlways]: an ordinary component's Awake does not run in edit mode, which is what
    // leaves an authored instance unclaimed until something searches.
    [SingletonEditMode(SingletonEditModePolicy.FindOnly)]
    internal class AutoEditModeFindOnlyAvailability : MonoBehaviourSingleton<AutoEditModeFindOnlyAvailability> { }

    [ExecuteAlways]
    [SingletonEditMode(SingletonEditModePolicy.Disabled)]
    internal class AutoEditModeDisabledWithSceneInstance
        : MonoBehaviourSingleton<AutoEditModeDisabledWithSceneInstance> { }

    // [SingletonCreation(FindOnly)] applies in edit mode too, under the default edit-mode policy.
    [ExecuteAlways]
    [SingletonCreation(SingletonCreationPolicy.FindOnly)]
    internal class FindOnlyPresent : MonoBehaviourSingleton<FindOnlyPresent> { }

    [ExecuteAlways]
    [SingletonCreation(SingletonCreationPolicy.FindOnly)]
    internal class FindOnlyAbsent : MonoBehaviourSingleton<FindOnlyAbsent> { }

    [ExecuteAlways]
    [SingletonCreation(SingletonCreationPolicy.FindOnly)]
    internal class FindOnlyAvailability : MonoBehaviourSingleton<FindOnlyAvailability> { }

    // --- MonoBehaviourSingleton<T>: Awake claims the slot and destroys duplicates -------------

    [ExecuteAlways] internal class PersistentClaims : MonoBehaviourSingleton<PersistentClaims> { }
    [ExecuteAlways] internal class PersistentDedupes : MonoBehaviourSingleton<PersistentDedupes> { }
    [ExecuteAlways] internal class PersistentReleases : MonoBehaviourSingleton<PersistentReleases> { }
    [ExecuteAlways] internal class PersistentEditMode : MonoBehaviourSingleton<PersistentEditMode> { }

    /// <summary>Opts out of the whole-GameObject blast radius, so a duplicate loses only itself.</summary>
    [ExecuteAlways]
    internal class PersistentComponentOnly : MonoBehaviourSingleton<PersistentComponentOnly>
    {
        protected override bool DestroyWholeGameObject => false;
    }

    // --- Shutdown tombstone (LastKnown) --------------------------------------------------------

    /// <summary>
    /// Exposes LastKnown, which is protected on the base, and carries a plain C# member so a test
    /// can prove that calling it on the destroyed component is safe. Counter is static because
    /// the point is to observe the call landing on an object whose native peer is gone.
    /// </summary>
    [ExecuteAlways]
    internal class TombstoneReachable : MonoBehaviourSingleton<TombstoneReachable>
    {
        public static int Bumps;
        internal static TombstoneReachable Exposed => LastKnown;
        public void Bump() => Bumps++;
    }

    [ExecuteAlways]
    internal class TombstoneVirgin : MonoBehaviourSingleton<TombstoneVirgin>
    {
        internal static TombstoneVirgin Exposed => LastKnown;
    }

    [ExecuteAlways]
    internal class TombstoneUnityEquality : MonoBehaviourSingleton<TombstoneUnityEquality>
    {
        internal static TombstoneUnityEquality Exposed => LastKnown;
    }

    [ExecuteAlways]
    internal class EditModeReturnProbe : MonoBehaviourSingleton<EditModeReturnProbe>
    {
    }
}
