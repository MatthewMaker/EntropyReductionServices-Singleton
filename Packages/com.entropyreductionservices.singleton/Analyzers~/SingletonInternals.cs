using System.Collections.Immutable;

namespace EntropyReductionServices.Analyzers
{
    /// <summary>
    /// The names ERS0013 treats as the singleton package's internals.
    ///
    /// Written out rather than read from the symbols: a consuming compilation imports only the
    /// public surface of a referenced assembly, so the hidden members are not there to read.
    /// InternalMemberListTests compares this list with Runtime/MonoBehaviourSingleton.cs and
    /// fails on any difference, so a rename in the runtime cannot leave it stale.
    /// </summary>
    internal static class SingletonInternals
    {
        /// <summary>
        /// Hidden fields, properties, methods and events of MonoBehaviourSingleton&lt;T&gt; and
        /// SingletonRuntime, plus every auto-property's backing field.
        /// </summary>
        public static readonly ImmutableHashSet<string> MemberNames = ImmutableHashSet.Create(
            // SingletonRuntime
            "s_unloadFrame", "s_unloadingScene", "NotifySceneUnloading", "BeginSession", "OpenSession",
            "OnQuitting", "<SessionId>k__BackingField", "<IsQuitting>k__BackingField",
            // MonoBehaviourSingleton<T>
            "s_instance", "s_lastKnown", "s_instanceSession", "s_resourceProbed", "s_resourcePath",
            "FramePromoted", "<FramePromoted>k__BackingField", "Current", "EnsureSession",
            "DebugSingletonGet", "Log", "Annotate", "s_editModePolicy", "EditModePolicy",
            "s_lifetimePolicy", "LifetimePolicy", "s_creationPolicy", "CreationPolicy", "MayCreate",
            "MayResolve", "MarkTransientIfEditMode", "DestroySafe", "s_warnedUnavailable",
            "WarnUnavailable", "PolicyViolationMessage", "ResourcePath", "MaybeFindInScene",
            "RejectUnloadingScenes", "IsInUnloadingScene", "ResolveDuplicates", "IsInLoadedScene",
            "HierarchyPath", "MaybeCreateNew", "MaybeCreateFromResource", "AssignInAwake",
            "DetachIfNotRoot", "DontDestroy", "s_warnedSharedGameObject", "HasSerializedFields",
            "s_hasSerializedFields", "DestroyDuplicate", "TryRebuildOnOwnGameObject"
        );

        /// <summary>
        /// True for names nothing outside the package plausibly declares, which are the only ones
        /// reported when the lookup's receiver cannot be traced to a package type.
        /// </summary>
        public static bool IsDistinctive(string name) => name.StartsWith("s_") || name.StartsWith("<");
    }
}
