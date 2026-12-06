using EntropyReductionServices.Singletons.Editor;
using NUnit.Framework;
using UnityEditor;
using Object = UnityEngine.Object;

namespace EntropyReductionServices.Singletons.Tests
{
    /// <summary>
    /// Leaving play mode fires Application.quitting but reloads no domain, so without a reset the
    /// editor returns to edit mode with IsQuitting still true and every Instance read treated as
    /// teardown. These drive the quit and the return by hand — a test cannot leave play mode.
    /// </summary>
    public class SingletonEditModeReturnTests
    {
        [TearDown]
        public void TearDown()
        {
            // Never leave the shared domain quitting, whatever an assertion did.
            if (SingletonRuntime.IsQuitting)
                SingletonPlayModeExit.OnPlayModeStateChanged(PlayModeStateChange.EnteredEditMode);
            Fixtures.PurgeAll();
        }

        [Test]
        public void EnteredEditMode_AfterQuitting_InstanceIsLiveAgain()
        {
            var played = EditModeReturnProbe.Instance;
            var session = SingletonRuntime.SessionId;

            SingletonRuntime.OnQuitting();
            Object.DestroyImmediate(played.gameObject);
            Assume.That(SingletonRuntime.IsTearingDown, "precondition: the quit was simulated");

            SingletonPlayModeExit.OnPlayModeStateChanged(PlayModeStateChange.EnteredEditMode);

            Assert.IsFalse(SingletonRuntime.IsQuitting);
            Assert.AreNotEqual(session, SingletonRuntime.SessionId, "the play session should be closed");
            var resolved = EditModeReturnProbe.Instance;
            Assert.IsTrue(resolved != null, "Instance should be live, not the play session's tombstone");
            Assert.IsFalse(ReferenceEquals(played, resolved));
        }

        [Test]
        public void ExitingPlayMode_DoesNotClearQuitting()
        {
            // Application.quitting fires during the exit; clearing before EnteredEditMode would
            // let teardown code recreate singletons into the dying play scene.
            SingletonRuntime.OnQuitting();

            SingletonPlayModeExit.OnPlayModeStateChanged(PlayModeStateChange.ExitingPlayMode);

            Assert.IsTrue(SingletonRuntime.IsQuitting);
        }
    }
}
