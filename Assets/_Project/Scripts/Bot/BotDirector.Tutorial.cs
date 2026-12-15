using BetterTogether.Environment;
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Tutorial of the mushroom house (scene AlturasTutorial, <see cref="TutorialBurrow"/>), free with demonstrations (decision of Bryan,
    /// 2026-11-30). While the match clock is held (<see cref="MatchManager.TutorialHeld"/>) and the human is inside:
    /// - every few seconds the bots show the next practice station: one jumps onto the log ("¡Mira cómo salto!"), two climb the stool with a
    ///   tower of two or the stump with a boost ("¡Mirad, así se sube!"), each with a ping on the station;
    /// - a human standing at the foot of a two-gnome link (a station, the bracket or the pillar) is offered a hand by a bot ("¿Te aúpo?");
    /// - once the human goes for the way out, the bots stop showing, Tina pings the bracket ("¡Se sale por arriba!") and they stay free for
    ///   the offers and the tower of three of the coordinator.
    /// With the human out, the normal flow takes over (the circle around the human, so the bots climb out after them); the last bot left
    /// on the pillar asks to be pulled up from above ("¡Tira de mí desde arriba!"), which the hatch's <see cref="PullReachZone"/> allows.
    /// When the clock starts, Tina shouts "¡Fuera todos!". Master only, plain C#, nothing networked, no allocation. New master: starts
    /// again from the replicated hold. Late joiner: the bots carry on, the joiner's gnome spawns inside like the others.
    /// </summary>
    public sealed partial class BotDirector
    {
        private bool _tutHeld;
        private int _tutNext;
        private float _tutNextDemo;
        private float _tutNextOffer;
        private float _tutNextExitPing;
        private float _tutNextPullAsk;

        // True when the tutorial decided the plan of this second.
        private bool TryTutorial(MatchManager match, PlayerCharacter focus, float now)
        {
            var burrow = TutorialBurrow.Current;
            if (burrow == null || !match.TutorialHeld)
            {
                if (_tutHeld)
                {
                    _tutHeld = false;
                    ReleaseShows();
                    ReleaseFollows();
                    PingBy(SeatTina, focus.transform.position, BotBark.Fuera, now, false);
                }

                return false;
            }

            if (!_tutHeld)
            {
                _tutHeld = true;
                ReleaseAll("tutorial");
                _tutNext = 0;
                _tutNextDemo = now + B.tutorialFirstDemo;
                _tutNextOffer = now;
                _tutNextExitPing = now;
                _tutNextPullAsk = now;
            }

            var human = focus.transform.position;
            if (!burrow.IsInside(human))
            {
                // The human is out: the usual flow (the circle) brings the bots after them; the one left on the pillar asks for a pull.
                ReleaseShows();
                ReleaseFollows();
                AskForPull(burrow, now);
                return false;
            }

            CancelOrders(now);
            SetPlan(DirectorMode.Start, DirectorStrategy.Tutorial, "tutorial");
            // Door layout (BurrowKeySlot): the way out is the key's tower, which TryKey runs; the climb-out below is the hatch layout's.
            var goingOut = BurrowKeySlot.Current == null
                && (human.y - burrow.Centre.y > 0.5f || (TryExit(burrow, 0, out var bracket) && Flat(bracket.foot - human) <= B.tutorialExitNear));
            if (goingOut)
            {
                ReleaseShows();
                FollowUp(focus, now);
                if (now >= _tutNextExitPing && TryExit(burrow, 0, out var first) && PingBy(SeatTina, first.top, BotBark.PorArriba, now))
                    _tutNextExitPing = now + B.tutorialExitPingSeconds;
            }

            // A hand for the human at the foot of a station or of a step of the way out.
            // Not while a teammate is still stuck below: the bots up here help it first (everyone is needed further up).
            if (now >= _tutNextOffer && !AnyBotBelow(human.y) && _c.TryTutorialOffer(focus, B.tutorialFootRadius, B.tutorialDemoDwell))
            {
                _tutNextOffer = now + B.tutorialOfferCooldown;
                return true;
            }

            if (!goingOut)
                ReleaseFollows();

            if (goingOut || now < _tutNextDemo || _c.ActiveJobs > 0 || AnyShow())
                return true;

            _tutNextDemo = now + (StartDemo(burrow, focus, now) ? B.tutorialDemoEvery : 2f);
            return true;
        }

        // The next practice station (the way out is never shown: it is the human's to find, with help).
        private bool StartDemo(TutorialBurrow burrow, PlayerCharacter focus, float now)
        {
            var stations = burrow.Stations;
            for (var tries = 0; tries < stations.Length; tries++)
            {
                var station = stations[_tutNext % stations.Length];
                _tutNext++;
                switch (station.kind)
                {
                    case TutorialStationKind.Jump:
                        if (StartJumpShow(station, focus, now))
                            return true;
                        break;
                    case TutorialStationKind.Tower2:
                    case TutorialStationKind.Boost:
                        var kind = station.kind == TutorialStationKind.Tower2 ? HeightLinkKind.Tower2 : HeightLinkKind.Boost;
                        if (_c.TryTutorialDemo(station.top, kind, B.tutorialDemoDwell, out var helper))
                        {
                            helper.Say(BotBark.AsiSeSube, _focusRaw);
                            Ping(helper, station.top);
                            return true;
                        }

                        break;
                }
            }

            return false;
        }

        // Ramon (or the first free bot) walks onto the log by himself, waits up there a moment and comes back.
        private bool StartJumpShow(TutorialBurrow.Station station, PlayerCharacter focus, float now)
        {
            for (var i = 0; i < 3; i++)
            {
                var seat = i == 0 ? SeatRamon : i == 1 ? SeatPipo : SeatTina;
                if (seat >= _slots.Length || _slots[seat].task != Task.None)
                    continue;

                Own(seat, Task.Show, station.top, now);
                if (_slots[seat].task != Task.Show)
                    continue;

                _slots[seat].goal = station.top;
                _slots[seat].nextBark = now + B.tutorialShowTimeout; // Deadline of the walk.
                _brains[seat].Say(BotBark.MiraSalto, _focusRaw);
                Ping(_brains[seat], station.top);
                return true;
            }

            return false;
        }

        // Show: walk to the top of the station, look at the human for a moment, give the place back.
        private void UpkeepShow(int seat, GnomeBotBrain brain, ref Slot slot, PlayerCharacter human, float now)
        {
            if (now > slot.nextBark && !slot.arrived)
            {
                Release(seat, "show_timeout");
                return;
            }

            if (!slot.walking)
            {
                slot.walking = true;
                brain.MischiefWalk(slot.goal, false, 1f, 0.3f);
                return;
            }

            if (!slot.arrived)
            {
                if (brain.MischiefFailed)
                {
                    Release(seat, "show_failed");
                    return;
                }

                if (!brain.MischiefArrived)
                    return;

                slot.arrived = true;
                slot.holdUntil = now + B.tutorialDemoDwell;
                brain.MischiefFace(human.transform.position);
                var movement = brain.MischiefMovement;
                if (movement != null)
                    movement.PlayCoopGesture(PlayerMovement.CoopGesture.NodPoint);

                return;
            }

            if (now >= slot.holdUntil)
                Release(seat, "shown");
        }

        // The human climbs the way out: every bot lower than them goes after them (Follow). The navigator finds the link it cannot climb
        // alone and the coordinator pairs it with another bot (a tower, a boost, or a pull from one already up); with only the human up
        // there, the bot stands at the foot of the link and asks the human to pull it up.
        private void FollowUp(PlayerCharacter focus, float now)
        {
            var humanY = focus.transform.position.y;
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated || _slots[seat].task != Task.None || brain.InJob)
                    continue;

                // Every free bot: the ones below climb after the human, the ones already at their height stay beside them (on a narrow
                // ledge the usual escort walked them off it).
                if (brain.Character.transform.position.y - humanY > B.tutorialFollowBelow)
                    continue;

                Own(seat, Task.Follow, focus.transform.position, now);
                if (_slots[seat].task == Task.Follow)
                {
                    _slots[seat].holdUntil = -1f; // Time the bot first needed a partner (-1: not yet).
                    _slots[seat].nextFace = now;
                }
            }
        }

        // Follow: walk to the human; when stuck below a link that needs a partner and no bot came, ask the human up there for a pull.
        private void UpkeepFollow(int seat, GnomeBotBrain brain, ref Slot slot, PlayerCharacter human, float now)
        {
            var me = brain.Character.transform.position;
            var target = human.transform.position;
            if (Mathf.Abs(target.y - me.y) < B.tutorialFollowBelow && Flat(target - me) < 3f)
            {
                // Up with the human: stand still facing them, ready for the next step (a job of the coordinator takes the bot from here).
                slot.phase = 0;
                slot.linkPlusOne = 0;
                slot.holdUntil = -1f;
                if (slot.walking || now >= slot.nextFace)
                {
                    slot.walking = false;
                    slot.nextFace = now + 1f;
                    brain.MischiefFace(target);
                }

                return;
            }

            if (slot.phase == 1)
            {
                // Asking: stay at the foot, face the human, repeat the request now and then.
                if (now >= slot.nextBark)
                {
                    // The ping marks the edge above, where the human stands to pull.
                    slot.nextBark = now + B.tutorialPullAskSeconds;
                    brain.Say(BotBark.TiraDeMi, _focusRaw);
                    if (slot.linkPlusOne > 0 && BotHeightGraph.Current != null && slot.linkPlusOne <= BotHeightGraph.Current.Links.Length)
                        Ping(brain, BotHeightGraph.Current.Links[slot.linkPlusOne - 1].destination);
                    else
                        Ping(brain, me);
                }

                if (now >= slot.nextFace)
                {
                    slot.nextFace = now + 1f;
                    if (brain.MischiefArrived || brain.MischiefFailed)
                        brain.MischiefFace(target);

                    // The human went somewhere else: follow again.
                    if (Flat(target - slot.goal) > 1.6f || target.y < slot.goal.y - 0.3f)
                    {
                        slot.phase = 0;
                        slot.walking = false;
                        slot.holdUntil = -1f;
                    }
                }

                return;
            }

            // Another bot is asking the human for a pull: wait for your turn looking at the human, without taking its place.
            if (AnyAsking())
            {
                if (now >= slot.nextFace)
                {
                    slot.nextFace = now + 1f;
                    slot.walking = false;
                    brain.MischiefFace(target);
                }

                return;
            }

            if (!slot.walking || Flat(target - slot.goal) > 0.8f)
            {
                slot.goal = target;
                slot.walking = true;
                brain.MischiefWalk(target, false, 1f, 0.6f);
            }

            if (now < slot.nextFace)
                return;

            slot.nextFace = now + 1f;
            var graph = BotHeightGraph.Current;
            if (graph != null && brain.Navigator.TryGetNeededLink(now, out _, out var needed))
            {
                // The navigator forgets the link a few seconds after its route failed: the director remembers it.
                slot.linkPlusOne = needed + 1;
                if (slot.holdUntil < 0f)
                    slot.holdUntil = now;
            }
            else if (slot.linkPlusOne == 0 || graph == null || slot.linkPlusOne > graph.Links.Length)
            {
                slot.holdUntil = -1f;
                // A walk that ended (arrived or blocked) is asked again, so the navigator looks for the route once more.
                if (brain.MischiefArrived || brain.MischiefFailed)
                    slot.walking = false;

                return;
            }

            var link = graph.Links[slot.linkPlusOne - 1];
            if (Mathf.Abs(me.y - link.origin.y) > 0.3f)
            {
                // Already past that link (another bot helped): look again.
                slot.linkPlusOne = 0;
                slot.holdUntil = -1f;
                slot.walking = false;
                return;
            }

            // Ask the human when they stand where the link leads (near its upper end). Right away: a bot of the team would not land on
            // the human anyway (the coordinator keeps a human's spot free), so only the human can help from there.
            if (Flat(target - link.destination) > 1.5f || Mathf.Abs(target.y - link.destination.y) > 0.3f)
                return; // Elsewhere: the coordinator pairs the bot with another bot.

            // The foot: the link origin moved a little towards the edge, so the human on the edge reaches it (pull reach 1 m).
            var toEdge = link.destination - link.origin;
            toEdge.y = 0f;
            var foot = link.origin + (toEdge.sqrMagnitude > 0.04f ? toEdge.normalized * 0.15f : Vector3.zero);
            slot.phase = 1;
            slot.goal = target;
            slot.nextBark = now;
            brain.MischiefWalk(foot, false, 1f, 0.2f);
        }

        // A bot of the team lower than the human (still to come up), whatever it is doing right now (a job of the coordinator included).
        private bool AnyBotBelow(float humanY)
        {
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain != null && brain.Character != null && brain.Character.IsBotSimulated
                    && humanY - brain.Character.transform.position.y >= B.tutorialFollowBelow)
                    return true;
            }

            return false;
        }

        private bool AnyAsking()
        {
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task == Task.Follow && _slots[seat].phase == 1)
                    return true;
            }

            return false;
        }

        // The human is out and a bot stands alone on the pillar: it asks to be pulled up from the hatch.
        private void AskForPull(TutorialBurrow burrow, float now)
        {
            if (now < _tutNextPullAsk || !TryExit(burrow, 2, out var hatch))
                return;

            var pillar = hatch.foot;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated || brain.InJob)
                    continue;

                var p = brain.Character.transform.position;
                if (Mathf.Abs(p.y - pillar.y) > 0.35f || Flat(p - pillar) > 1f)
                    continue;

                brain.Say(BotBark.TiraDeMi, _focusRaw);
                Ping(brain, p);
                _tutNextPullAsk = now + B.tutorialPullAskSeconds;
                return;
            }
        }

        // The n-th step of the way out (0 bracket, 1 pillar, 2 hatch).
        private static bool TryExit(TutorialBurrow burrow, int step, out TutorialBurrow.Station station)
        {
            var stations = burrow.Stations;
            var found = 0;
            for (var i = 0; i < stations.Length; i++)
            {
                if (stations[i].kind != TutorialStationKind.Exit)
                    continue;

                if (found == step)
                {
                    station = stations[i];
                    return true;
                }

                found++;
            }

            station = default;
            return false;
        }

        private bool AnyShow()
        {
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task == Task.Show)
                    return true;
            }

            return false;
        }

        private void ReleaseFollows()
        {
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task == Task.Follow)
                    Release(seat, "tutorial");
            }
        }

        private void ReleaseShows()
        {
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task == Task.Show)
                    Release(seat, "tutorial");
            }
        }
    }
}
