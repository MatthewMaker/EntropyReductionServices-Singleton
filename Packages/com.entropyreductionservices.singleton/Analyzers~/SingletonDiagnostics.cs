using Microsoft.CodeAnalysis;

namespace EntropyReductionServices.Analyzers
{
    /// <summary>
    /// Descriptors for the rules that enforce the MonoBehaviourSingleton contract.
    ///
    /// Severity rationale: every rule ships as a Warning. ERS0001 and ERS0004 describe hard
    /// breakage and would justify Error, but these rules arrive with a consumer's first reference
    /// to the package rather than by opt-in, so a false positive would be a broken build for
    /// someone who never asked for linting. Escalate locally with a Default.ruleset — see
    /// Documentation~/analyzers.md — and revisit the defaults once there is field evidence.
    /// </summary>
    internal static class SingletonDiagnostics
    {
        private const string Category = "Singleton";

        // Baked into the shipped DLL and surfaced as the "learn more" link in Rider, Visual
        // Studio and the Unity Console. Changing the repository name or the docs path means
        // rebuilding and recommitting the analyzer, not just editing markdown.
        private const string HelpBase =
            "https://github.com/MatthewMaker/EntropyReductionServices-Singleton/blob/main/" +
            "Packages/com.entropyreductionservices.singleton/Documentation~/analyzers.md#";

        /// <summary>
        /// Builds a descriptor with the uniform parts filled in. The help anchor is derived from
        /// the id rather than typed alongside it, so the two cannot drift apart, and the
        /// "every rule ships as a Warning" policy above has exactly one line of code behind it.
        /// </summary>
        private static DiagnosticDescriptor Rule(
            string id, string title, string messageFormat, string description) =>
            new DiagnosticDescriptor(
                id: id,
                title: title,
                messageFormat: messageFormat,
                category: Category,
                defaultSeverity: DiagnosticSeverity.Warning,
                isEnabledByDefault: true,
                description: description,
                helpLinkUri: HelpBase + id.ToLowerInvariant());

        /// <summary>
        /// ERS0001 — an Awake or OnDestroy override that never calls its base implementation.
        /// The base Awake claims the singleton slot and destroys duplicates; the base OnDestroy
        /// releases it. Skipping either leaves a singleton that is never registered, or a stale
        /// static reference to a destroyed object.
        /// </summary>
        public static readonly DiagnosticDescriptor MissingBaseCall = Rule(
            id: "ERS0001",
            title: "Singleton message override must call its base implementation",
            messageFormat: "'{0}.{1}' overrides the singleton's '{1}' but never calls base.{1}(); " +
                           "the slot will not be claimed or released",
            description: "MonoBehaviourSingleton<T> does its registration, deduplication and " +
                         "teardown work inside Awake and OnDestroy. An override that does not " +
                         "chain to base leaves the singleton non-functional in a way that only " +
                         "shows up at runtime.");

        /// <summary>
        /// ERS0002 — storing Instance in a field that can outlive the singleton. Bypasses the
        /// session guard and the fake-null collapse, which are the two mechanisms that make the
        /// accessor safe. A private, non-serialized field on a Component holding a singleton with
        /// the default Application lifetime cannot outlive it, and is not reported.
        /// </summary>
        public static readonly DiagnosticDescriptor CachedInstance = Rule(
            id: "ERS0002",
            title: "Do not cache a singleton Instance in a field",
            messageFormat: "'{0}' stores '{1}.Instance', and {2}; read the property at the point " +
                           "of use instead",
            description: "The Instance accessor discards references captured in a previous play " +
                         "session and collapses Unity's destroyed-object wrapper into a real null. " +
                         "A field copy does neither, so once the singleton is replaced it points " +
                         "at an object that no longer exists. Reported for static fields, fields on " +
                         "anything that is not a Component, serialized fields, and fields holding " +
                         "a singleton with a Scene lifetime. A private, non-serialized field on a " +
                         "Component holding a singleton with the default Application lifetime " +
                         "cannot outlive it and is not reported, and neither is a local variable or a " +
                         "value computed from the instance, such as one of its members or a comparison.");

        /// <summary>
        /// ERS0003 — dereferencing Instance during teardown, where it returns the destroyed component.
        /// </summary>
        public static readonly DiagnosticDescriptor UnguardedTeardownAccess = Rule(
            id: "ERS0003",
            title: "Guard teardown access to a singleton's Unity members",
            messageFormat: "'{0}' reads '{1}.Instance.{2}' inside '{3}'; '{2}' is declared by " +
                           "UnityEngine, so it reaches a native object that may already be " +
                           "destroyed. Test IsAvailable or use TryGetInstance",
            description: "During teardown Instance returns the component that held the slot, " +
                         "still a live C# object after its native peer is gone. Calling your own " +
                         "members on it is therefore safe, and is not reported: an OnDestroy that " +
                         "unregisters itself from a manager needs no guard. Members declared by " +
                         "UnityEngine are the exception — transform, gameObject, enabled, " +
                         "StartCoroutine and the rest reach the native object and raise " +
                         "MissingReferenceException. Note that '?.' is not a guard: it tests the " +
                         "reference, and the destroyed component is a live C# object, so it " +
                         "proceeds. Use IsAvailable or TryGetInstance, which consult Unity's == " +
                         "overload. The rule reads only the member named directly on Instance; a " +
                         "method of your own that itself touches the native peer is invisible to it.");

        /// <summary>
        /// ERS0004 — touching Instance from an instance field initializer or a constructor of a
        /// MonoBehaviour. Unity throws on Find and GameObject construction in both contexts.
        /// </summary>
        public static readonly DiagnosticDescriptor ConstructionTimeAccess = Rule(
            id: "ERS0004",
            title: "Do not access a singleton during MonoBehaviour construction",
            messageFormat: "'{0}' reads '{1}.Instance' from {2}; Unity does not permit object " +
                           "lookup or creation before Awake",
            description: "Field initializers and constructors on a MonoBehaviour run on Unity's " +
                         "deserialization path, where FindObjectsByType and new GameObject throw. " +
                         "Move the access to Awake, OnEnable or Start.");

        /// <summary>
        /// ERS0007 — the base call is present but in the wrong position.
        ///
        /// ERS0001 only asks whether base.Awake() / base.OnDestroy() is called at all, so both of
        /// these pass it and are still wrong:
        ///
        ///   Awake:     work happens before base.Awake() claims the slot, so a duplicate that is
        ///              about to destroy itself runs that work first, side effects included.
        ///   OnDestroy: cleanup happens after base.OnDestroy() releases the slot, so Instance is
        ///              gone and IsCurrentInstance has already turned false.
        ///
        /// Order-dependent, silent, and invisible to every other rule.
        /// </summary>
        public static readonly DiagnosticDescriptor BaseCallOutOfOrder = Rule(
            id: "ERS0007",
            title: "Singleton base call is in the wrong position",
            messageFormat: "'{0}.{1}' must call base.{1}() {2}",
            description: "The base Awake claims the singleton slot and destroys duplicates, so it " +
                         "belongs before anything else: work placed ahead of it runs even on an " +
                         "instance that is about to destroy itself. The base OnDestroy releases " +
                         "the slot, so it belongs after everything else: code placed behind it " +
                         "sees no live instance and an IsCurrentInstance that has already gone " +
                         "false. Calling the base at all satisfies ERS0001; calling it in the " +
                         "right place is a separate question.");

        /// <summary>
        /// ERS0006 — '?.' on a singleton's Instance outside teardown. The accessor cannot return
        /// null there, so the operator is dead; and inside teardown it does not protect anything,
        /// which ERS0003 covers. Either way it tells a reader the value may be null, which for a
        /// singleton is never the useful thing to believe.
        /// </summary>
        public static readonly DiagnosticDescriptor RedundantNullConditional = Rule(
            id: "ERS0006",
            title: "Null-conditional access on a singleton's Instance is misleading",
            messageFormat: "'{0}.Instance' cannot be null here, so '?.' is dead; it also does not " +
                           "guard teardown. Dereference it directly",
            description: "A singleton's Instance resolves, creates, or throws — it does not " +
                         "return null while the application is running, and during teardown it " +
                         "returns the destroyed component, which '?.' does not stop because the " +
                         "operator tests the reference rather than Unity's == overload. The " +
                         "operator therefore never does what it appears to do on a singleton.");

        /// <summary>
        /// ERS0008 — a singleton's Instance read from OnValidate or a serialization callback.
        /// A first read may search the scene and create a GameObject, and Unity does not support
        /// either while it is (de)serializing.
        /// </summary>
        public static readonly DiagnosticDescriptor SerializationCallbackAccess = Rule(
            id: "ERS0008",
            title: "Do not read a singleton's Instance from a serialization callback",
            messageFormat: "'{0}.{1}' reads '{2}.Instance', which may search the scene or create a " +
                           "GameObject; Unity does not support that during '{1}'",
            description: "OnValidate, OnBeforeSerialize and OnAfterDeserialize run on Unity's " +
                         "serialization path, where object lookup and creation are unsupported " +
                         "and can throw. A singleton's Instance does both on first read. " +
                         "Defer the access — for example to EditorApplication.delayCall inside " +
                         "OnValidate — or read it from Awake, OnEnable or Start. Access inside a " +
                         "lambda or local function is not reported, since that is how the " +
                         "deferral is usually written.");

        /// <summary>
        /// ERS0009 — assigning hideFlags on a singleton or on its GameObject. The scene lookup
        /// skips DontSave objects, and edit-mode transients rely on DontSave to stay out of the
        /// saved scene, so the package owns these flags.
        /// </summary>
        public static readonly DiagnosticDescriptor HideFlagsAssignment = Rule(
            id: "ERS0009",
            title: "Do not set hideFlags on a singleton",
            messageFormat: "'{0}' sets hideFlags on {1}; the singleton's scene lookup and edit-mode " +
                           "cleanup depend on them",
            description: "Unity's find APIs skip objects flagged DontSave, so setting it on a " +
                         "scene-authored singleton hides it from Instance, which then creates a " +
                         "second one. Clearing it on an edit-mode transient lets that transient " +
                         "be saved into the open scene or prefab. The rule reports writes to " +
                         "hideFlags on the singleton component and on its gameObject, spelled " +
                         "directly; a GameObject reached through a local variable is not tracked.");

        /// <summary>
        /// ERS0011 — a singleton whose type argument is not itself or one of its base classes, as
        /// in 'class Foo : MonoBehaviourSingleton&lt;Bar&gt;'. The generic constraint admits that
        /// whenever Bar is a valid singleton of its own, so only an analyzer can reject it.
        /// </summary>
        public static readonly DiagnosticDescriptor MismatchedTypeArgument = Rule(
            id: "ERS0011",
            title: "A singleton's type argument must be the type itself",
            messageFormat: "'{0}' derives from MonoBehaviourSingleton<{1}> but is not a '{1}'; " +
                           "the type argument must be '{0}'",
            description: "MonoBehaviourSingleton<T> stores and returns the instance as a T. The " +
                         "constraint 'where T : MonoBehaviourSingleton<T>' only requires T to be " +
                         "some singleton, so 'class Foo : MonoBehaviourSingleton<Bar>' compiles " +
                         "whenever Bar is one. At runtime Foo's Awake either fails to cast itself " +
                         "to Bar or destroys itself as a duplicate of Bar, and Foo.Instance returns " +
                         "a Bar. Reported wherever the type argument reaches the singleton base, " +
                         "including through an intermediate generic base class.");

        /// <summary>
        /// ERS0012 — comparing a singleton's Instance to null. Outside teardown the accessor
        /// resolves, creates, or throws, so the comparison is constant; and because it is a read,
        /// it creates the singleton it appears to be asking about. IsAvailable gives the answer
        /// the comparison was written to get, without the side effect.
        /// </summary>
        public static readonly DiagnosticDescriptor NullComparison = Rule(
            id: "ERS0012",
            title: "Do not compare a singleton's Instance to null",
            messageFormat: "'{0}.Instance' is never null outside teardown, and reading it resolves " +
                           "or creates the singleton; test '{1}' instead",
            description: "A singleton's Instance returns a live singleton or throws while the " +
                         "application is running, so 'Instance == null' is never true there and " +
                         "'Instance != null' never false. The read is not free either: it searches " +
                         "the scene and may create a GameObject, so a check written to ask whether " +
                         "the singleton exists brings it into existence. IsAvailable answers whether " +
                         "Instance would succeed, matching '!= null' in teardown as well, without " +
                         "resolving anything; Exists and TryGetInstance answer whether one exists " +
                         "right now. Reported for '==' and '!=' against a null literal and for " +
                         "'is null' and 'is not null', which test the reference rather than Unity's " +
                         "== overload and so are wrong in teardown too.");

        /// <summary>
        /// ERS0013 — reaching the package's hidden members, or its types by name, through
        /// reflection. The package changes those freely between versions, and a reflection lookup
        /// that stops matching fails at run time, in whichever test happened to depend on it.
        /// </summary>
        public static readonly DiagnosticDescriptor ReflectionIntoInternals = Rule(
            id: "ERS0013",
            title: "Do not reach the singleton's internals through reflection",
            messageFormat: "'{0}' reaches into the singleton package by reflection; use its public " +
                           "members instead, or ask the package for one that covers this case",
            description: "MonoBehaviourSingleton and SingletonRuntime are a black box: their private " +
                         "and internal members can be renamed, retyped or removed in any release, " +
                         "and a reflection lookup that stops matching compiles cleanly and fails " +
                         "at run time. Reported when a Type or TypeInfo member lookup names a hidden " +
                         "member of either type with a constant, and when Type.GetType or " +
                         "Assembly.GetType names either type. Where the receiver cannot be traced " +
                         "to a package type, only the s_-prefixed statics and backing fields are " +
                         "reported, since other types may declare the generic names.");

        /// <summary>
        /// ERS0005 — declaring Awake/OnDestroy without 'override' in a singleton subclass, which
        /// hides the base method. Unity invokes the most-derived declaration, so the base logic
        /// silently never runs — the same end state as ERS0001, reached by a different mistake.
        /// </summary>
        public static readonly DiagnosticDescriptor HidesBaseMessage = Rule(
            id: "ERS0005",
            title: "Singleton message must be declared with 'override'",
            messageFormat: "'{0}.{1}' hides the singleton's virtual '{1}'; declare it as " +
                           "'protected override void {1}()' and call base",
            description: "Unity calls the most-derived declaration of a magic method by name. A " +
                         "non-override declaration compiles with only a hiding warning, but the " +
                         "base registration and teardown never run.");
    }
}
