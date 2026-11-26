// B4.3 test: each social gesture trigger of the gnome controller enters its state and comes back out, stepping the Animator
// by hand. Giddyup only plays on top of a tower and returns to TorreArriba. Regenerate with GnoMore/V2/Animaciones del gnomo.
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace BetterTogether.Tests
{
    public class GnomeGestureAnimatorTests
    {
        private const string ModelPath = "Assets/_Project/Models/gnomo1.fbx";
        private const string ControllerPath = "Assets/_Project/Models/GnomoAnimation/GnomeController.controller";
        private const float Step = 1f / 30f;

        private GameObject _gnome;
        private Animator _animator;

        [SetUp]
        public void SetUp()
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            Assert.IsNotNull(model, "Gnome model missing.");
            Assert.IsNotNull(controller, "Gnome controller missing.");
            _gnome = Object.Instantiate(model);
            _gnome.hideFlags = HideFlags.HideAndDontSave;
            if (!_gnome.TryGetComponent(out _animator))
                _animator = _gnome.AddComponent<Animator>();
            _animator.runtimeAnimatorController = controller;
            _animator.Rebind();
            Advance(0.3f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_gnome);

        [TestCase("HighFive", "ChocaCinco")]
        [TestCase("NodPoint", "AsentirSenalar")]
        [TestCase("CoverFace", "TaparseCara")]
        [TestCase("ShakeFist", "AgitarPuno")]
        [TestCase("Stiff", "Tieso")]
        [TestCase("WagFinger", "RenirDedo")]
        [TestCase("Shrug", "EncogerHombros")]
        [TestCase("PullUp", "TirarArriba")]
        [TestCase("PulledUp", "Aupado")]
        public void Gesture_EntersAndReturnsToLocomotion(string trigger, string state)
        {
            Assert.IsTrue(InState("Locomotion"), "Does not start in Locomotion.");
            _animator.SetTrigger(trigger);
            Advance(0.15f);
            Assert.IsTrue(InState(state), $"{trigger} did not enter {state}.");
            Assert.IsTrue(WaitFor("Locomotion", 3f), $"{state} never went back to Locomotion.");
            Advance(0.5f);
            Assert.IsTrue(InState("Locomotion"), $"{state} replayed: the trigger was not consumed once.");
        }

        [Test]
        public void Gesture_IsCutShortByMoving()
        {
            _animator.SetTrigger("Shrug");
            Advance(0.15f);
            Assert.IsTrue(InState("EncogerHombros"));
            _animator.SetFloat("Movement", 0.3f);
            Assert.IsTrue(WaitFor("Locomotion", 0.3f), "Moving did not cancel the gesture.");
        }

        [Test]
        public void PulledUp_IsNotCutShortByMoving()
        {
            _animator.SetTrigger("PulledUp");
            Advance(0.15f);
            _animator.SetFloat("Movement", 0.3f);
            Advance(0.5f);
            Assert.IsTrue(InState("Aupado"), "Being moved by the pull cut the gesture short.");
        }

        [Test]
        public void Giddyup_PlaysOnTopAndReturnsToTowerTop()
        {
            _animator.SetBool("TowerTop", true);
            Assert.IsTrue(WaitFor("TorreArriba", 1f), "Did not reach TorreArriba.");
            _animator.SetTrigger("Giddyup");
            Advance(0.15f);
            Assert.IsTrue(InState("Arre"), "Giddyup did not enter Arre.");
            Assert.IsTrue(WaitFor("TorreArriba", 3f), "Arre never went back to TorreArriba.");
            Advance(0.5f);
            Assert.IsTrue(InState("TorreArriba"), "Arre replayed.");
        }

        [Test]
        public void Giddyup_LeavesToLocomotionWhenDismounted()
        {
            _animator.SetBool("TowerTop", true);
            WaitFor("TorreArriba", 1f);
            _animator.SetTrigger("Giddyup");
            Advance(0.15f);
            Assert.IsTrue(InState("Arre"));
            _animator.SetBool("TowerTop", false);
            Assert.IsTrue(WaitFor("Locomotion", 0.5f), "Arre stayed after getting off.");
        }

        [Test]
        public void Giddyup_DoesNothingOnTheGround()
        {
            _animator.SetTrigger("Giddyup");
            Advance(0.3f);
            Assert.IsTrue(InState("Locomotion"), "Giddyup played on the ground.");
            _animator.ResetTrigger("Giddyup");
        }

        private void Advance(float seconds)
        {
            for (var t = 0f; t < seconds; t += Step)
                _animator.Update(Step);
        }

        private bool InState(string name) => _animator.GetCurrentAnimatorStateInfo(0).IsName(name) && !_animator.IsInTransition(0);

        private bool WaitFor(string name, float seconds)
        {
            for (var t = 0f; t < seconds; t += Step)
            {
                _animator.Update(Step);
                if (InState(name))
                    return true;
            }

            return false;
        }
    }
}
