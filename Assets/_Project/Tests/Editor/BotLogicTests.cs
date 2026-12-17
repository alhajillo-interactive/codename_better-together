using BetterTogether.Bot.Logic;
using NUnit.Framework;

namespace BetterTogether.Tests
{
    /// <summary>Plain logic of the bots (BetterTogether.BotLogic): the camper's rage, his one-shot annoyances, grab, photo or kick, the escape minigames, the stuck watch, the route steering and the gnome carrier.</summary>
    public sealed class BotLogicTests
    {
        [Test]
        public void Rage_IsCappedAt35_BeforeTheFirstDisaster()
        {
            var rage = new CamperRage();
            for (var i = 0; i < 10; i++)
                rage.Add(10f);

            Assert.AreEqual(35f, rage.Value, 0.001f);
            Assert.AreEqual(1, rage.Tier);
        }

        [Test]
        public void Rage_ReachingAStageEdgeByAnnoyance_IsAMilestoneOnce()
        {
            var rage = new CamperRage();
            Assert.AreEqual(0, rage.Add(30f));
            Assert.AreEqual(1, rage.Add(10f));
            Assert.AreEqual(0, rage.Add(10f), "the same milestone never fires twice");
        }

        [Test]
        public void Rage_FirstDisaster_OpensTheSecondStage()
        {
            var rage = new CamperRage();
            rage.Add(10f);
            rage.OnDisaster(1);
            Assert.AreEqual(35f, rage.Value, 0.001f, "a disaster never leaves the meter under 35 x disasters");
            Assert.AreEqual(70f, rage.Cap, 0.001f);

            Assert.AreEqual(2, rage.Add(100f));
            Assert.AreEqual(70f, rage.Value, 0.001f);
        }

        [Test]
        public void Rage_DisasterAddsItsBonus()
        {
            var rage = new CamperRage();
            rage.Add(35f);
            rage.OnDisaster(1);
            Assert.AreEqual(55f, rage.Value, 0.001f);
        }

        [Test]
        public void Rage_BothDisasters_MaxOut()
        {
            var rage = new CamperRage();
            rage.OnDisaster(1);
            rage.OnDisaster(2);
            Assert.AreEqual(100f, rage.Value, 0.001f);
            Assert.AreEqual(7, rage.MilestoneMask);
            Assert.AreEqual(2, rage.Tier);
        }

        [Test]
        public void Rage_DisasterCountThatDidNotGrow_ChangesNothing()
        {
            var rage = new CamperRage();
            rage.OnDisaster(1);
            var before = rage.Value;
            Assert.AreEqual(0, rage.OnDisaster(1));
            Assert.AreEqual(before, rage.Value, 0.001f);
        }

        [Test]
        public void Rage_Restore_ClampsToTheStageOfTheDisasters()
        {
            var rage = new CamperRage();
            rage.Restore(90f, 0, 1);
            Assert.AreEqual(35f, rage.Value, 0.001f);
            Assert.AreEqual(1, rage.MilestoneMask);
        }

        [Test]
        public void Rage_WithAnAnnoyanceCeiling_AnnoyancesFillPastTheStage()
        {
            var rage = new CamperRage(35f, 20f, 2, 90f);
            for (var i = 0; i < 12; i++)
                rage.Add(4f);
            Assert.AreEqual(48f, rage.Value, 0.001f, "every small annoyance shows, past the first stage");
            rage.Add(500f);
            Assert.AreEqual(90f, rage.Value, 0.001f, "only the disasters that win reach 100");
            rage.OnDisaster(2);
            Assert.AreEqual(100f, rage.Value, 0.001f);
        }

        [Test]
        public void Rage_Calm_NeverGoesUnderWhatTheDisastersLeft()
        {
            var rage = new CamperRage(35f, 20f, 2, 90f);
            rage.Add(30f);
            rage.Calm(10f);
            Assert.AreEqual(20f, rage.Value, 0.001f);
            rage.Calm(100f);
            Assert.AreEqual(0f, rage.Value, 0.001f);

            rage.Add(20f);
            rage.OnDisaster(1);
            Assert.AreEqual(40f, rage.Value, 0.001f);
            rage.Calm(100f);
            Assert.AreEqual(35f, rage.Value, 0.001f, "the floor of one disaster");
            Assert.AreEqual(1, rage.MilestoneMask & 1, "a milestone reached stays reached");
        }

        [Test]
        public void Rage_WithBarriers_EachOneOnlyOpensWithItsPrank()
        {
            // Given out of order on purpose: the meter sorts them (40 = the stolen honey, 70 = the honey on the engine).
            var rage = new CamperRage(35f, 20f, 2, 90f, new[] { 70f, 40f });
            Assert.AreEqual(2, rage.BarrierCount);
            Assert.AreEqual(40f, rage.BarrierAt(0), 0.001f);
            for (var i = 0; i < 30; i++)
                rage.Add(4f);
            Assert.AreEqual(40f, rage.Value, 0.001f, "throws, cans and dances stop at the first barrier");
            Assert.AreEqual(0, rage.HoldingIndex);
            Assert.AreEqual(0, rage.Add(4f), "nothing more while it holds");

            rage.Break(0);
            rage.Add(10f);
            Assert.AreEqual(50f, rage.Value, 0.001f, "the stolen honey opens the first one and its points land past it");
            rage.Add(500f);
            Assert.AreEqual(70f, rage.Value, 0.001f, "then the annoyances stop at the second one");

            rage.Break(1);
            rage.OnDisaster(1);
            Assert.IsFalse(rage.BarrierHolds);
            Assert.AreEqual(90f, rage.Value, 0.001f, "the honey on the engine opens the second one, plus the big prank's bonus");
            rage.OnDisaster(2);
            Assert.AreEqual(100f, rage.Value, 0.001f);
        }

        [Test]
        public void Rage_WithBarriers_BreakingOneBreaksTheOnesUnderIt()
        {
            var rage = new CamperRage(35f, 20f, 2, 90f, new[] { 40f, 70f });
            rage.Add(8f);
            rage.Break(1);
            Assert.IsTrue(rage.IsBroken(0), "the engine before the honey still opens the honey's barrier");
            Assert.AreEqual(70f, rage.Value, 0.001f, "the rage goes up to the barrier it broke");
            rage.Calm(100f);
            Assert.AreEqual(70f, rage.Value, 0.001f, "calming (when on) never brings him back under a broken barrier");
            Assert.AreEqual(0, rage.Break(1), "breaking it again does nothing");

            var restored = new CamperRage(35f, 20f, 2, 90f, new[] { 40f, 70f });
            restored.Restore(80f, 0, 1, 1);
            Assert.AreEqual(70f, restored.Value, 0.001f, "a new master keeps the barriers that still stand");
            restored.Restore(80f, 0, 1);
            Assert.AreEqual(40f, restored.Value, 0.001f);

            var none = new CamperRage(35f, 20f, 2, 90f, new[] { 0f });
            Assert.AreEqual(0, none.BarrierCount, "a barrier at 0 is skipped");
        }

        [Test]
        public void Rage_Effects_GrowWithRage()
        {
            Assert.AreEqual(1f, RageEffects.SpeedFactor(0f), 0.001f);
            Assert.Greater(RageEffects.SpeedFactor(1f), RageEffects.SpeedFactor(0.5f));
            Assert.AreEqual(1.5f, RageEffects.KickFactor(2f), 0.001f, "rage is clamped to 1");
        }

        [Test]
        public void Annoyances_AreWorthRageOnlyOnce()
        {
            var annoyances = new CamperAnnoyances();
            Assert.IsTrue(annoyances.IsAvailable(CamperAnnoyance.Horn));
            Assert.AreEqual(10f, annoyances.Use(CamperAnnoyance.Horn), 0.001f);
            Assert.AreEqual(0f, annoyances.Use(CamperAnnoyance.Horn), 0.001f);
            Assert.IsFalse(annoyances.IsAvailable(CamperAnnoyance.Horn));
            Assert.IsTrue(annoyances.IsAvailable(CamperAnnoyance.Campfire));
            Assert.AreEqual(8f, annoyances.Use(CamperAnnoyance.Campfire), 0.001f);
            Assert.AreEqual((byte)3, annoyances.UsedMask);
        }

        [Test]
        public void Annoyances_DanceCountsAtMostTwoGnomes()
        {
            var annoyances = new CamperAnnoyances();
            Assert.AreEqual(3f, annoyances.Dance(1, 1f), 0.001f);
            Assert.AreEqual(6f, annoyances.Dance(5, 1f), 0.001f);
            Assert.AreEqual(0f, annoyances.Dance(0, 1f), 0.001f);
        }

        [Test]
        public void Strike_PhotoFirst_ThenKick()
        {
            Assert.AreEqual(StrikeChoice.Photo, CamperStrike.Choose(true, true, 1f, 5.5f, true, 1.4f), "photo first, even at kick range");
            Assert.AreEqual(StrikeChoice.Kick, CamperStrike.Choose(false, true, 1f, 5.5f, true, 1.4f));
            Assert.AreEqual(StrikeChoice.Approach, CamperStrike.Choose(false, true, 3f, 5.5f, true, 1.4f));
            Assert.AreEqual(StrikeChoice.Kick, CamperStrike.Choose(true, false, 1f, 5.5f, true, 1.4f), "a gaze immune gnome gets the kick");
            Assert.AreEqual(StrikeChoice.Approach, CamperStrike.Choose(true, true, 8f, 5.5f, true, 1.4f));
        }

        [Test]
        public void Routine_WaitsForTheBurrowDoor()
        {
            Assert.IsFalse(CamperRoutineGate.CanWork(true, false, true, false));
            Assert.IsTrue(CamperRoutineGate.CanWork(true, false, true, true));
            Assert.IsTrue(CamperRoutineGate.CanWork(true, false, false, false), "a level without a door does not wait");
            Assert.IsFalse(CamperRoutineGate.CanWork(false, false, true, true));
            Assert.IsFalse(CamperRoutineGate.CanWork(true, true, true, true));
        }

        [Test]
        public void Mission_ComesBeforeAGnomeFarAway()
        {
            Assert.IsFalse(MissionPriority.ChaseAllowed(false, 8f, 3f, false, 2f), "a gnome far away does not pull him off the job");
            Assert.IsTrue(MissionPriority.ChaseAllowed(false, 2f, 3f, false, 2f), "a gnome in his face does");
            Assert.IsTrue(MissionPriority.ChaseAllowed(true, 20f, 3f, false, 2f), "a gnome messing with the job does, wherever he is");
            Assert.IsTrue(MissionPriority.ChaseAllowed(false, 5f, 3f, true, 2f), "a running chase goes on a little farther");
            Assert.IsFalse(MissionPriority.ChaseAllowed(false, 7f, 3f, true, 2f), "but not forever");
            Assert.IsFalse(MissionPriority.ChaseAllowed(false, float.MaxValue, 3f, true, 2f), "no gnome: nothing to chase");

            Assert.Less(MissionPriority.Cap(1.25f, 0.45f, false, 0.05f), 0.45f, "a held chase stays under the job");
            Assert.AreEqual(0.4f, MissionPriority.Cap(1.25f, 0.45f, false, 0.05f), 1e-5f);
            Assert.AreEqual(1.25f, MissionPriority.Cap(1.25f, 0.45f, true, 0.05f), 1e-5f, "an allowed chase keeps its score");
            Assert.AreEqual(0.2f, MissionPriority.Cap(0.2f, 0.45f, false, 0.05f), 1e-5f, "a weak distraction is left as it is");
            Assert.AreEqual(0f, MissionPriority.Cap(0.3f, 0.02f, false, 0.05f), 1e-5f, "never below zero");
        }

        [Test]
        public void Flashlight_BeamStopsAtTheGroundAndLeavesAPool()
        {
            Assert.AreEqual(1f, FlashlightShape.BeamScale(false, 0f, 7f, 0.15f), 1e-5f, "nothing hit: full length");
            Assert.AreEqual(0.5f, FlashlightShape.BeamScale(true, 3.5f, 7f, 0.15f), 1e-5f);
            Assert.AreEqual(1f, FlashlightShape.BeamScale(true, 10f, 7f, 0.15f), 1e-5f, "never longer than the beam");
            Assert.AreEqual(0.15f, FlashlightShape.BeamScale(true, 0.1f, 7f, 0.15f), 1e-5f, "never vanishes against a wall");

            Assert.AreEqual(0.2f, FlashlightShape.PoolWidth(0f, 15f, 0.2f), 1e-5f);
            Assert.Greater(FlashlightShape.PoolWidth(6f, 15f, 0.2f), FlashlightShape.PoolWidth(3f, 15f, 0.2f), "farther, wider");
            Assert.AreEqual(2f * 3f + 0.2f, FlashlightShape.PoolWidth(3f, 45f, 0.2f), 1e-4f);

            Assert.AreEqual(1f, FlashlightShape.Stretch(1f, 3f), 1e-5f, "head on: round");
            Assert.AreEqual(2f, FlashlightShape.Stretch(-0.5f, 3f), 1e-5f, "on a slant: longer");
            Assert.AreEqual(3f, FlashlightShape.Stretch(0.05f, 3f), 1e-5f, "grazing: capped");

            Assert.AreEqual(1f, FlashlightShape.PoolFade(2f, 10f), 1e-5f);
            Assert.AreEqual(0.5f, FlashlightShape.PoolFade(8.5f, 10f), 1e-4f);
            Assert.AreEqual(0f, FlashlightShape.PoolFade(10f, 10f), 1e-5f);

            Assert.AreEqual(1f, FlashlightShape.RagePulse(0f, 0.25f, 1f), 1e-5f, "calm: steady");
            Assert.AreEqual(1.25f, FlashlightShape.RagePulse(1f, 0.25f, 1f), 1e-5f);
            Assert.AreEqual(0.75f, FlashlightShape.RagePulse(1f, 0.25f, -1f), 1e-5f);
        }

        [Test]
        public void Routine_CamperWaitsWhileTheDoorIsShut()
        {
            Assert.IsTrue(CamperRoutineGate.Waits(true, false, true, false), "playing with the door shut: he waits");
            Assert.IsFalse(CamperRoutineGate.Waits(true, false, true, true), "the gnomes opened it: he goes");
            Assert.IsFalse(CamperRoutineGate.Waits(true, false, false, false), "a level without a door never holds him");
            Assert.IsTrue(CamperRoutineGate.Waits(true, true, false, false), "the tutorial still holds him");
            Assert.IsFalse(CamperRoutineGate.Waits(false, false, true, false), "before the match plays the phase holds everybody");
            for (var mask = 0; mask < 8; mask++)
            {
                bool held = (mask & 1) != 0, door = (mask & 2) != 0, open = (mask & 4) != 0;
                Assert.AreNotEqual(CamperRoutineGate.CanWork(true, held, door, open), CamperRoutineGate.Waits(true, held, door, open),
                    "while playing he either works or waits");
            }
        }

        [Test]
        public void Carrier_HumanGetsAGrace_ThenABotTakesIt()
        {
            var handoff = new CarrierHandoff { HumanGraceSeconds = 10f };
            Assert.AreEqual(CarrierVerdict.WaitForHuman, handoff.Tick(0f, true, false, false, true));
            Assert.AreEqual(CarrierVerdict.WaitForHuman, handoff.Tick(9f, true, false, false, true));
            Assert.AreEqual(CarrierVerdict.BotTakes, handoff.Tick(10f, true, false, false, true));
        }

        [Test]
        public void Carrier_AHumanCarrying_ResetsTheClock()
        {
            var handoff = new CarrierHandoff { HumanGraceSeconds = 10f };
            handoff.Tick(0f, true, false, false, true);
            Assert.AreEqual(CarrierVerdict.HumanCarries, handoff.Tick(8f, true, true, false, true));
            Assert.AreEqual(CarrierVerdict.WaitForHuman, handoff.Tick(9f, true, false, false, true), "dropped again: a new grace");
            Assert.AreEqual(CarrierVerdict.WaitForHuman, handoff.Tick(18f, true, false, false, true));
            Assert.AreEqual(CarrierVerdict.BotTakes, handoff.Tick(19f, true, false, false, true));
        }

        [Test]
        public void Carrier_NoHumans_BotTakesAtOnce_AndUnavailableIsIdle()
        {
            var handoff = new CarrierHandoff();
            Assert.AreEqual(CarrierVerdict.BotTakes, handoff.Tick(0f, true, false, false, false));
            Assert.AreEqual(CarrierVerdict.BotCarries, handoff.Tick(1f, true, false, true, false));
            Assert.AreEqual(CarrierVerdict.Idle, handoff.Tick(2f, false, false, false, true));
        }

        [Test]
        public void Approach_WaitsWhileTheCamperIsByTheSpot()
        {
            Assert.IsTrue(ApproachGate.MayApproach(false, 1f, 7f, false), "camper unknown");
            Assert.IsTrue(ApproachGate.MayApproach(true, 9f, 7f, false));
            Assert.IsFalse(ApproachGate.MayApproach(true, 5f, 7f, false));
            Assert.IsTrue(ApproachGate.MayApproach(true, 5f, 7f, true), "a bait keeps him busy");
            Assert.IsFalse(ApproachGate.MayApproach(true, 2f, 7f, true), "too close even with a bait");
        }

        [Test]
        public void Strike_GrabsWithinReach_BeforeThePhotoAndTheKick()
        {
            Assert.AreEqual(StrikeChoice.Grab, CamperStrike.Choose(true, true, 1.2f, 5.5f, true, 1.6f, true, 1.4f), "in reach: straight to the cage");
            Assert.AreEqual(StrikeChoice.Photo, CamperStrike.Choose(true, true, 3f, 5.5f, true, 1.6f, true, 1.4f), "out of reach: the photo");
            Assert.AreEqual(StrikeChoice.Kick, CamperStrike.Choose(false, true, 1.2f, 5.5f, false, 1.6f, true, 1.4f), "cage full or just freed: the kick");
            Assert.AreEqual(StrikeChoice.Approach, CamperStrike.Choose(false, true, 3f, 5.5f, true, 1.6f, true, 1.4f));
        }

        [Test]
        public void Needle_HitInTheGreen_MovesTheGreenAway_MissSpeedsUp()
        {
            var gauge = new NeedleGauge();
            gauge.Reset(0.5f);
            gauge.Tick(0.5f, 1f, 0.2f); // Half a sweep: the needle is in the middle, on the green.
            Assert.AreEqual(0.5f, gauge.Needle, 0.001f);
            Assert.IsTrue(gauge.Press(0.2f, 0f));
            Assert.AreEqual(1, gauge.Hits);
            Assert.IsFalse(gauge.InGreen(0.2f), "the green never stays under the needle");
            Assert.IsTrue(gauge.GreenCenter >= 0.1f && gauge.GreenCenter <= 0.9f, "the green stays whole on the bar");

            Assert.IsFalse(gauge.Press(0.2f, 0f));
            Assert.AreEqual(1, gauge.Misses);
            var before = gauge.Needle;
            gauge.Tick(0.1f, 1f, 0.5f);
            Assert.AreEqual(0.15f, gauge.Needle - before, 0.001f, "one miss: 50 % faster");
        }

        [Test]
        public void Needle_SpeedUpIsCapped_AndAHitClearsIt()
        {
            var gauge = new NeedleGauge();
            gauge.Reset(0.9f);
            for (var i = 0; i < 6; i++)
                Assert.IsFalse(gauge.Press(0.1f, 0f)); // The needle sits at 0, far from the green.

            var before = gauge.Needle;
            gauge.Tick(0.1f, 1f, 0.2f, 0.5f);
            Assert.AreEqual(0.15f, gauge.Needle - before, 0.001f, "six misses, but never more than 50 % faster");

            gauge.Reset(0.5f);
            gauge.Press(0.1f, 0f);
            gauge.Press(0.1f, 0f);
            gauge.Tick(0.5f / 1.4f, 1f, 0.2f); // Two misses: 40 % faster, so this lands on the middle.
            Assert.IsTrue(gauge.Press(0.1f, 0f));
            Assert.AreEqual(0, gauge.MissStreak);
            Assert.AreEqual(2, gauge.Misses);
            before = gauge.Needle;
            gauge.Tick(0.1f, 1f, 0.2f);
            Assert.AreEqual(0.1f, gauge.Needle - before, 0.001f, "after a hit: back to the base speed");
        }

        [Test]
        public void Needle_CrossingTheGreenBetweenTwoFrames_CountsAsInTheGreen()
        {
            var gauge = new NeedleGauge();
            gauge.Reset(0.5f);
            gauge.Tick(0.4f, 1f, 0f);
            gauge.Tick(0.2f, 1f, 0f); // 0.4 to 0.6 in one frame: it went over the whole green (0.45-0.55).
            Assert.IsTrue(gauge.InGreen(0.1f));

            gauge.Reset(0.5f);
            gauge.Tick(0.38f, 1f, 0f);
            Assert.IsFalse(gauge.InGreen(0.2f), "0.38 is short of the green (0.40-0.60)");
            Assert.IsTrue(gauge.InGreen(0.2f, 0.03f), "but inside the grace");
        }

        [Test]
        public void Needle_BouncesAtTheEnds()
        {
            var gauge = new NeedleGauge();
            gauge.Reset();
            gauge.Tick(1.2f, 1f, 0f);
            Assert.AreEqual(1f, gauge.Needle, 0.001f);
            gauge.Tick(0.3f, 1f, 0f);
            Assert.AreEqual(0.7f, gauge.Needle, 0.001f);
        }

        [Test]
        public void Struggle_FillsOnlyWithQuickMashing()
        {
            var meter = new StruggleMeter();
            for (var i = 0; i < 20; i++)
            {
                meter.Tick(1f, 0.3f); // One press a second does not beat the drain.
                Assert.IsFalse(meter.Press(0.1f));
            }

            meter.Reset();
            var free = false;
            for (var i = 0; i < 20 && !free; i++)
            {
                meter.Tick(0.1f, 0.3f); // Ten presses a second.
                free = meter.Press(0.1f);
            }

            Assert.IsTrue(free);
            Assert.AreEqual(1f, meter.Progress, 0.001f);
        }

        [Test]
        public void Annoyance_CanNeverRunsOut()
        {
            var annoyances = new CamperAnnoyances();
            Assert.AreEqual(2f, annoyances.Can());
            Assert.AreEqual(2f, annoyances.Can());
            Assert.AreEqual(0, annoyances.UsedMask);
        }

        [Test]
        public void Route_WalksOnPastTheEndOfAPartialRoute()
        {
            // On top of a prop the route stops at the island's edge: he keeps walking at the destination, off the edge.
            Assert.AreEqual(SteerTarget.Destination, RouteSteer.Choose(3, 2, true, true, false));
            // A full route ends at the destination: standing on its last corner he has arrived.
            Assert.AreEqual(SteerTarget.None, RouteSteer.Choose(3, 2, true, false, false));
        }

        [Test]
        public void Route_FollowsCornersAndWalksStraightWithoutRoute()
        {
            Assert.AreEqual(SteerTarget.Corner, RouteSteer.Choose(3, 0, false, false, false));
            Assert.AreEqual(SteerTarget.Corner, RouteSteer.Choose(3, 2, false, true, false)); // Not at the last corner yet.
            Assert.AreEqual(SteerTarget.Destination, RouteSteer.Choose(0, 0, false, true, false)); // No route yet: straight on.
            Assert.AreEqual(SteerTarget.None, RouteSteer.Choose(3, 1, false, true, true)); // Arrived.
        }

        [Test]
        public void Route_OnAPropOnlyAboveAStep()
        {
            Assert.IsTrue(RouteSteer.AboveGround(1.2f, 0f, 0.35f)); // On a mushroom 1.2 m up.
            Assert.IsFalse(RouteSteer.AboveGround(0.2f, 0f, 0.35f)); // A low step or a slope: still on the ground.
            Assert.IsFalse(RouteSteer.AboveGround(0f, 0.8f, 0.35f)); // The mesh found is above him (a table): not his ground.
        }

        [Test]
        public void Stuck_ReportsAfterStandingStillWhileWalking()
        {
            var watch = new StuckWatch();
            var reported = 0;
            for (var t = 0f; t < 3.1f; t += 0.1f)
            {
                if (watch.Sample(t, 0f, 0f, true, 0.5f, 0.15f, 2.5f))
                    reported++;
            }

            Assert.AreEqual(1, reported);
            Assert.AreEqual(1, watch.Strikes);
        }

        [Test]
        public void Stuck_NeverWhileMovingOrStoppedOnPurpose()
        {
            var watch = new StuckWatch();
            for (var t = 0f; t < 10f; t += 0.1f)
            {
                Assert.IsFalse(watch.Sample(t, t * 3f, 0f, true, 0.5f, 0.15f, 2.5f)); // Walking at 3 m/s.
                Assert.IsFalse(watch.Sample(t, 0f, 0f, false, 0.5f, 0.15f, 2.5f)); // Standing on purpose.
            }

            Assert.AreEqual(0, watch.Strikes);
            watch.Reset();
            Assert.AreEqual(0, watch.Strikes);
        }
    }
}
