using System.Threading.Tasks;
using NUnit.Framework;

namespace ERS.Singleton.Analyzers.Tests
{
    /// <summary>
    /// One fixture per rule: at least one snippet that must report, and at least one neighbouring
    /// snippet that must stay silent. The negative cases carry as much weight as the positive
    /// ones — these rules ship as warnings to every consumer on first reference, so a false
    /// positive lands in the build of someone who never opted in.
    /// </summary>
    public class SingletonAnalyzerTests
    {
        // -- ERS0001: an override that never chains to base ------------------------------------

        [Test]
        public Task ERS0001_AwakeOverrideWithoutBaseCall_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Radio : Bus
    {
        protected override void {|ERS0001:Awake|}() { }
    }
}");

        [Test]
        public Task ERS0001_OnDestroyOverrideWithoutBaseCall_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Radio : Bus
    {
        protected override void {|ERS0001:OnDestroy|}() { }
    }
}");

        [Test]
        public Task ERS0001_OverrideThatCallsBase_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Radio : Bus
    {
        protected override void Awake() { base.Awake(); }
        protected override void OnDestroy() { base.OnDestroy(); }
    }
}");

        [Test]
        public Task ERS0001_BaseCallInsideABranch_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Radio : Bus
    {
        // The check is deliberately flow-insensitive: a base call anywhere counts.
        protected override void Awake() { if (true) { base.Awake(); } }
    }
}");

        // -- ERS0005: a declaration that hides the virtual instead of overriding it -------------

        [Test]
        public Task ERS0005_AwakeDeclaredWithoutOverride_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Radio : Bus
    {
        protected void {|ERS0005:Awake|}() { }
    }
}");

        [Test]
        public Task ERS0005_UnrelatedMonoBehaviourDeclaringAwake_IsClean() => Harness.Verify(@"
namespace Client
{
    public class Plain : UnityEngine.MonoBehaviour
    {
        // Not a singleton subclass, so its Awake is none of the analyzer's business.
        private void Awake() { }
    }
}");

        // -- ERS0002: storing Instance in a field ----------------------------------------------

        [Test]
        public Task ERS0002_PrivateFieldHoldingASceneLifetimeSingleton_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private Ticker _ticker;
        private void Start() { _ticker = {|ERS0002:Ticker.Instance|}; }
    }
}");

        [Test]
        public Task ERS0002_PrivateFieldHoldingAnApplicationLifetimeSingleton_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        // The holder dies with its scene; an Application-lifetime singleton outlives it.
        private Bus _bus;
        [System.NonSerialized] public Bus Exposed;
        private void Start() { _bus = Bus.Instance; Exposed = Bus.Instance; }
    }
}");

        [Test]
        public Task ERS0002_InheritedAndExplicitLifetimes_AreRead() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    using EntropyReductionServices.Singletons;

    // A shared base carrying the attribute: Level inherits its Scene lifetime.
    [SingletonLifetime(SingletonLifetimePolicy.Scene)]
    public abstract class SceneScoped<T> : MonoBehaviourSingleton<T> where T : SceneScoped<T> { }
    public class Level : SceneScoped<Level> { }

    [SingletonLifetime(SingletonLifetimePolicy.Application)]
    public class Explicit : MonoBehaviourSingleton<Explicit> { }

    public class Holder : UnityEngine.MonoBehaviour
    {
        private Level _level;
        private Explicit _explicit;
        private void Start() { _level = {|ERS0002:Level.Instance|}; _explicit = Explicit.Instance; }
    }
}");

        [Test]
        public Task ERS0002_StaticField_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private static Bus s_bus;
        private void Start() { s_bus = {|ERS0002:Bus.Instance|}; }
    }
}");

        [Test]
        public Task ERS0002_SerializedField_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        [UnityEngine.SerializeField] private Bus _bus;
        public Bus Bus;
        private void Start() { _bus = {|ERS0002:Consuming.Bus.Instance|}; Bus = {|ERS0002:Consuming.Bus.Instance|}; }
    }
}");

        [Test]
        public Task ERS0002_FieldOnAScriptableObject_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Settings : UnityEngine.ScriptableObject
    {
        // An asset is not scene-bound; in the editor it can outlive a play session.
        private Bus _bus;
        private void OnEnable() { _bus = {|ERS0002:Bus.Instance|}; }
    }
}");

        [Test]
        public Task ERS0002_FieldInitializerOffAMonoBehaviour_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder
    {
        // Not a MonoBehaviour, so this is a stale-cache problem rather than a
        // construction-time one, and ERS0002 is the rule that applies.
        private Bus _bus = {|ERS0002:Bus.Instance|};
    }
}");

        [Test]
        public Task ERS0002_LocalVariable_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        // A value used within one method call is exactly the intended usage.
        private void Start() { var bus = Bus.Instance; bus.Stop(); }
    }
}");

        /// <summary>
        /// The instance still reaches the field through expressions that hand the same object on.
        /// </summary>
        [Test]
        public Task ERS0002_ThroughValuePreservingExpressions_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private static Bus s_bus;
        private static UnityEngine.Component s_component;
        private void Run(bool flag)
        {
            s_bus = ({|ERS0002:Bus.Instance|});
            s_bus = flag ? {|ERS0002:Bus.Instance|} : null;
            s_bus = s_bus ?? {|ERS0002:Bus.Instance|};
            s_bus ??= {|ERS0002:Bus.Instance|};
            s_component = (UnityEngine.Component){|ERS0002:Bus.Instance|};
            s_component = {|ERS0002:Bus.Instance|} as UnityEngine.Component;
        }
    }
}");

        /// <summary>
        /// A value computed from the instance is not the instance. A static bool set from a
        /// comparison used to be reported as caching the singleton; the comparison is ERS0012's.
        /// </summary>
        [Test]
        public Task ERS0002_ValueComputedFromInstance_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private static bool s_live;
        private static string s_name;
        private static UnityEngine.Transform s_transform;
        private void Run(bool flag)
        {
            s_live = {|ERS0012:Bus.Instance != null|};
            s_name = Bus.Instance.name;
            s_transform = Bus.Instance.transform;
            s_name = flag ? Bus.Instance.name : null;
        }
    }
}");

        // -- ERS0004: access during MonoBehaviour construction ---------------------------------

        [Test]
        public Task ERS0004_InstanceFieldInitializerOnAMonoBehaviour_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private Bus _bus = {|ERS0004:Bus.Instance|};
    }
}");

        [Test]
        public Task ERS0004_ConstructorOnAMonoBehaviour_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        public Holder() { var bus = {|ERS0004:Bus.Instance|}; }
    }
}");

        [Test]
        public Task ERS0004_StaticFieldInitializer_FallsThroughToERS0002() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        // Static initializers do not run on Unity's deserialization path, so ERS0004 does not
        // apply. The contract forbids caching Instance in a static field just as firmly though,
        // and ERS0002 is the rule that says so — the two rules partition this case rather than
        // leaving it uncovered.
        private static Bus s_bus = {|ERS0002:Bus.Instance|};
    }
}");

        // -- ERS0003: unguarded dereference in a teardown callback ------------------------------

        [Test]
        public Task ERS0003_DereferenceInOnDestroy_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDestroy() { {|ERS0003:Bus.Instance|}.StartCoroutine(null); }
    }
}");

        [Test]
        public Task ERS0003_DereferenceInOnApplicationQuit_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnApplicationQuit() { var t = {|ERS0003:Bus.Instance|}.transform; }
    }
}");

        /// <summary>
        /// OnDisable is not a teardown callback for this rule's purposes: it also runs during
        /// ordinary play, where Instance is guaranteed non-null.
        /// </summary>
        [Test]
        public Task ERS0003_DereferenceInOnDisable_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDisable() { Bus.Instance.Stop(); }
    }
}");

        /// <summary>
        /// '?.' reads as a guard and is not one. It tests the reference, and during teardown
        /// Instance hands back the destroyed component — a live C# object — so the call proceeds.
        /// This was exempt until the teardown semantics changed; it is now the spelling most
        /// likely to be wrong, so it must be reported.
        /// </summary>
        [Test]
        public Task ERS0003_NullConditionalAccess_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDestroy() { {|ERS0003:Bus.Instance|}?.StartCoroutine(null); }
    }
}");

        /// <summary>
        /// The shape this rule exists to stop nagging about. Instance hands back the destroyed
        /// component during teardown, so a call to the singleton's own method runs against live
        /// managed state — which is what an OnDestroy that unregisters itself actually does.
        /// </summary>
        [Test]
        public Task ERS0003_ManagedMemberInTeardown_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDestroy() { Bus.Instance.Stop(); }
    }
}");

        /// <summary>Inherited UnityEngine members count, though the receiver is the subclass.</summary>
        [Test]
        public Task ERS0003_InheritedUnityMemberInTeardown_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDestroy() { var n = {|ERS0003:Bus.Instance|}.name; }
    }
}");

        // -- ERS0007: base call present but misordered -------------------------------------------

        /// <summary>
        /// base.Awake() claims the slot and destroys duplicates, so work ahead of it runs even on
        /// an instance that is about to destroy itself.
        /// </summary>
        [Test]
        public Task ERS0007_AwakeCallsBaseLate_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Late : Bus
    {
        private int _x;
        protected override void Awake() { _x = 1; {|ERS0007:base.Awake();|} }
    }
}");

        /// <summary>base.OnDestroy() releases the slot, so anything after it sees no instance.</summary>
        [Test]
        public Task ERS0007_OnDestroyCallsBaseEarly_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Early : Bus
    {
        private int _x;
        protected override void OnDestroy() { {|ERS0007:base.OnDestroy();|} _x = 1; }
    }
}");

        [Test]
        public Task ERS0007_CorrectOrdering_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Right : Bus
    {
        private int _x;
        protected override void Awake() { base.Awake(); _x = 1; }
        protected override void OnDestroy() { _x = 0; base.OnDestroy(); }
    }
}");

        /// <summary>A single statement cannot be out of order with anything.</summary>
        [Test]
        public Task ERS0007_BaseCallAlone_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Only : Bus
    {
        protected override void Awake() { base.Awake(); }
        protected override void OnDestroy() { base.OnDestroy(); }
    }
}");

        /// <summary>
        /// Expression-bodied members are trivially first and last at once, so the rule has
        /// nothing to say about them.
        /// </summary>
        [Test]
        public Task ERS0007_ExpressionBodied_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Arrow : Bus
    {
        protected override void Awake() => base.Awake();
    }
}");

        /// <summary>
        /// A base call nested in a conditional is left alone. CallsBase deliberately accepts it
        /// for ERS0001, and its position is not a simple ordering question — guessing would turn
        /// a permissive rule into a confusing one.
        /// </summary>
        [Test]
        public Task ERS0007_BaseCallInsideConditional_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Guarded : Bus
    {
        private int _x;
        protected override void Awake() { if (_x == 0) { base.Awake(); } _x = 1; }
    }
}");

        // -- ERS0006: '?.' on a singleton's Instance --------------------------------------------

        /// <summary>
        /// Outside teardown Instance cannot be null, so '?.' is dead rather than dangerous.
        /// ERS0006 rather than ERS0003, and exactly one of them.
        /// </summary>
        [Test]
        public Task ERS0006_NullConditionalOutsideTeardown_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void Update() { {|ERS0006:Bus.Instance|}?.Stop(); }
    }
}");

        /// <summary>
        /// Inside teardown the same expression is reported once, as ERS0003 — the more serious
        /// reading, since there '?.' looks like protection and provides none.
        /// </summary>
        [Test]
        public Task ERS0006_InsideTeardown_DefersToErs0003() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDestroy() { {|ERS0003:Bus.Instance|}?.StartCoroutine(null); }
    }
}");

        /// <summary>
        /// The interaction the narrowing creates: in teardown on a managed member ERS0003 now
        /// declines, and ERS0006 picks it up instead. Still exactly one diagnostic, and the right
        /// one — the call is safe, but the '?.' is as misleading there as anywhere.
        /// </summary>
        [Test]
        public Task ERS0006_InTeardownOnManagedMember_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDestroy() { {|ERS0006:Bus.Instance|}?.Stop(); }
    }
}");

        /// <summary>A plain dereference outside teardown is the intended usage.</summary>
        [Test]
        public Task ERS0006_PlainDereference_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void Update() { Bus.Instance.Stop(); }
    }
}");

        [Test]
        public Task ERS0003_TryGetInstanceGuard_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDestroy()
        {
            Bus bus;
            if (Bus.TryGetInstance(out bus)) bus.Stop();
        }
    }
}");

        [Test]
        public Task ERS0003_IsAvailableGuard_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDestroy() { if (Bus.IsAvailable) Bus.Instance.Stop(); }
    }
}");

        [Test]
        public Task ERS0003_DereferenceOutsideTeardown_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        // Normal operation: the contract says dereference directly, no guard required.
        private void Start() { Bus.Instance.Stop(); }
    }
}");


        // -- ERS0008: an Instance read from a serialization callback ----------------------------

        [Test]
        public Task ERS0008_OnValidate_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnValidate() { {|ERS0008:Bus.Instance|}.Stop(); }
    }
}");

        [Test]
        public Task ERS0008_OnValidateOnAScriptableObject_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Settings : UnityEngine.ScriptableObject
    {
        private void OnValidate() { {|ERS0008:Bus.Instance|}.Stop(); }
    }
}");

        [Test]
        public Task ERS0008_SerializationCallbacks_AreReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour, UnityEngine.ISerializationCallbackReceiver
    {
        public void OnBeforeSerialize() { {|ERS0008:Bus.Instance|}.Stop(); }
        void UnityEngine.ISerializationCallbackReceiver.OnAfterDeserialize() { {|ERS0008:Bus.Instance|}.Stop(); }
    }
}");

        [Test]
        public Task ERS0008_FieldAssignmentInOnValidate_IsReportedOnceAsERS0008() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private Bus _bus;
        private void OnValidate() { _bus = {|ERS0008:Bus.Instance|}; }
    }
}");

        [Test]
        public Task ERS0008_DeferredInsideALambda_IsClean() => Harness.Verify(@"
namespace Client
{
    using System;
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        public static Action DelayCall;
        // The recommended fix: defer the work out of the callback.
        private void OnValidate() { DelayCall += () => Bus.Instance.Stop(); }
    }
}");

        [Test]
        public Task ERS0008_SameNameOnANonUnityType_IsClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Validator
    {
        // Not a UnityEngine.Object and not a serialization receiver, so Unity never calls these.
        public void OnValidate() { Bus.Instance.Stop(); }
        public void OnAfterDeserialize() { Bus.Instance.Stop(); }
    }
}");

        // -- ERS0009: writes to hideFlags on a singleton ---------------------------------------

        [Test]
        public Task ERS0009_InsideTheSingleton_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    using UnityEngine;
    public class Radio : Bus
    {
        public void Hide()
        {
            {|ERS0009:hideFlags = HideFlags.DontSave|};
            {|ERS0009:this.hideFlags |= HideFlags.DontSave|};
            {|ERS0009:gameObject.hideFlags = HideFlags.DontSave|};
            {|ERS0009:this.gameObject.hideFlags &= HideFlags.None|};
        }
    }
}");

        [Test]
        public Task ERS0009_ThroughInstance_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    using UnityEngine;
    public class Holder : MonoBehaviour
    {
        private void Start()
        {
            {|ERS0009:Bus.Instance.hideFlags = HideFlags.None|};
            {|ERS0009:Ticker.Instance.gameObject.hideFlags ^= HideFlags.DontSave|};
        }
    }
}");

        [Test]
        public Task ERS0009_NonSingletonObjects_AreClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    using UnityEngine;
    public class Holder : MonoBehaviour
    {
        private void Start()
        {
            hideFlags = HideFlags.DontSave;
            gameObject.hideFlags = HideFlags.DontSave;
            Bus.Instance.transform.hideFlags = HideFlags.DontSave;
            var flags = Bus.Instance.hideFlags;
        }
    }
}");

        // -- ERS0011: a singleton whose type argument is not itself ---------------------------

        [Test]
        public Task ERS0011_AnotherSingletonAsTheArgument_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    using EntropyReductionServices.Singletons;
    public class Radio : {|ERS0011:MonoBehaviourSingleton<Bus>|} { }
}");

        [Test]
        public Task ERS0011_ThroughAnIntermediateGenericBase_IsReported() => Harness.Verify(@"
namespace Client
{
    using EntropyReductionServices.Singletons;
    public abstract class Manager<T> : MonoBehaviourSingleton<T> where T : Manager<T> { }
    public class Audio : Manager<Audio> { }
    public class Video : {|ERS0011:Manager<Audio>|} { }
}");

        [Test]
        public Task ERS0011_OnAPartialClass_IsReportedOnceOnTheBaseClass() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    using EntropyReductionServices.Singletons;
    public partial class Radio : {|ERS0011:MonoBehaviourSingleton<Bus>|} { }
    public partial class Radio : System.IDisposable { public void Dispose() { } }
}");

        [Test]
        public Task ERS0011_WellFormedSingletons_AreClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    using EntropyReductionServices.Singletons;
    public class Radio : MonoBehaviourSingleton<Radio> { }
    public class LoudBus : Bus { }                              // subclass of a concrete singleton
    public abstract class Manager<T> : MonoBehaviourSingleton<T> where T : Manager<T> { }
    public class Audio : Manager<Audio> { }
    public class Pool<TItem> : MonoBehaviourSingleton<Pool<TItem>> { }
    public class IntPool : Pool<int> { }
}");

        // -- ERS0012: Instance compared to null --------------------------------------------------

        /// <summary>
        /// The spellings seen in consuming code: a guard that can never fire, and an existence
        /// check that creates what it is checking for.
        /// </summary>
        [Test]
        public Task ERS0012_EqualityAgainstNull_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnEnable()
        {
            if ({|ERS0012:Bus.Instance == null|}) return;
            Bus.Instance.Stop();
        }

        private bool Exists() => {|ERS0012:Bus.Instance != null|};
    }
}");

        [Test]
        public Task ERS0012_ReversedAndParenthesized_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private bool A() => {|ERS0012:null == Bus.Instance|};
        private bool B() => {|ERS0012:(Bus.Instance) != (null)|};
    }
}");

        /// <summary>
        /// 'is null' tests the reference, so it is wrong in teardown as well: the destroyed
        /// component is a live C# object.
        /// </summary>
        [Test]
        public Task ERS0012_IsNullPatterns_AreReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private bool A() => {|ERS0012:Bus.Instance is null|};
        private bool B() => {|ERS0012:Bus.Instance is not null|};
    }
}");

        /// <summary>
        /// Teardown callbacks are not exempt: IsAvailable gives the same answer there, and the same
        /// callback also runs mid-session, where the read creates a replacement.
        /// </summary>
        [Test]
        public Task ERS0012_InTeardownCallbacks_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private void OnDisable() { if ({|ERS0012:Bus.Instance != null|}) Bus.Instance.Stop(); }
        private void OnDestroy() { if ({|ERS0012:Bus.Instance == null|}) return; }
    }
}");

        /// <summary>Reported through a subclass of a concrete singleton, as for every Instance rule.</summary>
        [Test]
        public Task ERS0012_ThroughSubclass_IsReported() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class LoudBus : Bus { }
    public class Holder : UnityEngine.MonoBehaviour
    {
        private bool A() => {|ERS0012:LoudBus.Instance == null|};
    }
}");

        /// <summary>
        /// The replacements, a member of the instance compared to null, a comparison against
        /// something other than null, and a local — which is the author's own value to test.
        /// </summary>
        [Test]
        public Task ERS0012_NeighbouringShapes_AreClean() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private Bus _other;
        private bool A() => Bus.IsAvailable;
        private bool B() => Bus.TryGetInstance(out _);
        private bool C() => Bus.Instance.name == null;
        private bool D() => Bus.Instance == _other;
        private bool E() { var bus = Bus.Instance; return bus == null; }
        private bool F() => Bus.Instance is Bus;
    }
}");

        /// <summary>
        /// A more serious rule claims the read first, so a comparison in a field initializer is
        /// reported once, as ERS0004.
        /// </summary>
        [Test]
        public Task ERS0012_InFieldInitializer_DefersToErs0004() => Harness.Verify(@"
namespace Client
{
    using Consuming;
    public class Holder : UnityEngine.MonoBehaviour
    {
        private bool _missing = {|ERS0004:Bus.Instance|} == null;
    }
}");

        // -- ERS0013: reflection into the singleton's internals ----------------------------------

        /// <summary>
        /// The lookups a consuming test suite used to swap the slot and fake a quit: the cached
        /// instance and its session stamp, the edit-mode policy, and IsQuitting's backing field.
        /// </summary>
        [Test]
        public Task ERS0013_LookupsOnThePackageTypes_AreReported() => Harness.Verify(@"
namespace Client
{
    using System.Reflection;
    using Consuming;
    using EntropyReductionServices.Singletons;
    public static class Spy
    {
        private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
        public static object A() => typeof(MonoBehaviourSingleton<Bus>).GetField({|ERS0013:""s_instance""|}, Flags);
        public static object B() => typeof(MonoBehaviourSingleton<>).GetField({|ERS0013:""s_editModePolicy""|}, Flags);
        public static object C() => typeof(SingletonRuntime).GetField({|ERS0013:""<IsQuitting>k__BackingField""|}, Flags);
        public static object D() => typeof(SingletonRuntime).GetMethod({|ERS0013:""OpenSession""|}, Flags);
    }
}");

        /// <summary>
        /// The receiver is followed through the usual ways of reaching the closed base: BaseType,
        /// MakeGenericType, GetTypeInfo, GetType() on a singleton, and a local holding any of them.
        /// Once the receiver is known to be the package's, generic names such as Current count.
        /// </summary>
        [Test]
        public Task ERS0013_ReceiverFollowedThroughTypeOperations_IsReported() => Harness.Verify(@"
namespace Client
{
    using System;
    using System.Reflection;
    using Consuming;
    using EntropyReductionServices.Singletons;
    public static class Spy
    {
        private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
        public static object A() => typeof(Bus).BaseType.GetProperty({|ERS0013:""Current""|}, Flags);
        public static object B(Type t)
        {
            var closed = typeof(MonoBehaviourSingleton<>).MakeGenericType(t);
            return closed.GetMethod({|ERS0013:""EnsureSession""|}, Flags);
        }
        public static object C(Bus bus) => bus.GetType().GetMethod({|ERS0013:""MaybeFindInScene""|}, Flags);
        public static object D() => typeof(MonoBehaviourSingleton<Bus>).GetTypeInfo().GetDeclaredProperty({|ERS0013:""Current""|});
    }
}");

        /// <summary>A constant is as good as a literal; the name is what matters.</summary>
        [Test]
        public Task ERS0013_ConstantName_IsReported() => Harness.Verify(@"
namespace Client
{
    using System.Reflection;
    using Consuming;
    using EntropyReductionServices.Singletons;
    public static class Spy
    {
        private const string Field = ""s_instanceSession"";
        public static object A() =>
            typeof(MonoBehaviourSingleton<Bus>).GetField({|ERS0013:Field|}, BindingFlags.Static | BindingFlags.NonPublic);
    }
}");

        /// <summary>
        /// When the receiver cannot be followed, only names nothing else plausibly declares are
        /// reported: the s_-prefixed statics and compiler-generated backing fields. A bare
        /// 'Current' on an unknown type is somebody else's business.
        /// </summary>
        [Test]
        public Task ERS0013_UnknownReceiver_ReportsOnlyDistinctiveNames() => Harness.Verify(@"
namespace Client
{
    using System;
    using System.Reflection;
    public static class Spy
    {
        private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
        public static object A(Type t) => t.GetField({|ERS0013:""s_instanceSession""|}, Flags);
        public static object B(Type t) => t.GetField({|ERS0013:""<IsQuitting>k__BackingField""|}, Flags);
        public static object C(Type t) => t.GetProperty(""Current"", Flags);
    }
}");

        /// <summary>
        /// Resolving the package's types by name is how an assembly reflects in without
        /// referencing them, and in one that does reference them it serves no other purpose.
        /// </summary>
        [Test]
        public Task ERS0013_PackageTypeByName_IsReported() => Harness.Verify(@"
namespace Client
{
    using System;
    using System.Reflection;
    public static class Spy
    {
        public static Type A() => Type.GetType({|ERS0013:""EntropyReductionServices.Singletons.SingletonRuntime""|});
        public static Type B(Assembly a) => a.GetType({|ERS0013:""EntropyReductionServices.Singletons.SingletonRuntime, EntropyReductionServices.Singletons""|});
        public static Type C() => Type.GetType({|ERS0013:""EntropyReductionServices.Singletons.MonoBehaviourSingleton`1""|});
    }
}");

        /// <summary>
        /// Public members, protected members a subclass may call, another type's own s_instance,
        /// a name only known at run time, and unrelated type names all stay silent.
        /// </summary>
        [Test]
        public Task ERS0013_NeighbouringShapes_AreClean() => Harness.Verify(@"
namespace Client
{
    using System;
    using System.Reflection;
    using Consuming;
    using EntropyReductionServices.Singletons;
    public class Other { private static Other s_instance; }
    public static class Spy
    {
        private const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
        public static object A() => typeof(Bus).GetProperty(""Instance"");
        public static object B() => typeof(SingletonRuntime).GetProperty(""SessionId"");
        public static object C() => typeof(Other).GetField(""s_instance"", Flags);
        public static object D(string name) => typeof(MonoBehaviourSingleton<Bus>).GetField(name, Flags);
        public static object E() => typeof(Bus).GetMethod(""Awake"", BindingFlags.Instance | BindingFlags.NonPublic);
        public static Type F() => Type.GetType(""Client.Other"");
        public static object G() => typeof(Bus).GetMethod(nameof(Bus.Stop));
    }
}");
    }
}
