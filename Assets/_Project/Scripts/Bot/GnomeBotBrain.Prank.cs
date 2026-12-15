using System.Collections.Generic;
using BetterTogether.Diagnostics;
using BetterTogether.Environment;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The joker (B3.2): "bait and switch" and "carousel" played on a human, always with the human's own key (Docs/v2/bots-gnomo.md 7.2).
    /// The bot walks to the escorted human, mocks him and offers hands (BotOffer 1, "¿Te aúpo?"); if the human presses R the usual
    /// RPC_RequestBoost serves him, and with probability <c>prankChance</c> the boost points to the nearest SafeLanding in front of the
    /// human instead of where he looks (force and validation untouched: only the direction changes). Or it offers a ride (BotOffer 3,
    /// "¡Súbete!") and, once the human climbs with his click, runs a circle for 3 s. Space always dismounts (existing code).
    /// Master-local plain state; a new master starts with none and the replicated offer falls back to 0.
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private enum PrankPhase : byte { None, Approach, Offer, Carousel, HatWait, HatApproach, HatRide }

        private const byte OfferHands = 1;
        private const byte OfferRide = 3;

        private const float PrankCheckInterval = 0.2f;
        private const float PrankCarouselLead = 50f;       // Degrees ahead on the circle the bot aims at.
        private const int PrankRingPoints = 8;
        private const float PrankFrontCos = 0.5f;          // The landing lies within about 60 degrees of where the human looks.

        private static TravesuraPoint[] _prPoints = System.Array.Empty<TravesuraPoint>();
        private static TravesuraLayout _prPointsOwner;
        private static readonly Dictionary<int, float> PrankLastByHuman = new();

        private PrankPhase _prPhase;
        private float _prNext = -1f;
        private float _prNextCheck;
        private float _prStillUntil;
        private bool _hatGiddyupDone;
        private float _prNextThreat;
        private float _prThreat;
        private float _prDeadline;
        private float _prUntil;
        private float _prNextGoal;
        private byte _prKind;
        private bool _prOfferUp;
        private bool _prRiderFreeAtOffer;
        private bool _prCanSwitch;
        private bool _prPranked;
        private int _prServedBase;
        private PlayerCharacter _prHuman;
        private Vector3 _prCenter;
        private float _prSpin = 1f;
        private System.Func<GnomeAssist, Vector3, Vector3> _prDir;

        // Live hat (B4.1): the one prank done without asking. Master-local plain state, like the rest.
        private static readonly float[] HatExitYaws = { 90f, -90f, 180f, 0f };
        private float _hatNext = -1f;
        private float _hatWaitUntil;
        private float _hatNextTry;
        private float _hatMountedAt;
        private bool _hatRode;
        private GnomeStack _hatTarget;
        private PlayerMovement _hatMovement;
        private PlayerInteractor _hatInteractor;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetPrankStatics()
        {
            PrankLastByHuman.Clear();
            _prPoints = System.Array.Empty<TravesuraPoint>();
            _prPointsOwner = null;
        }

        /// <summary>The bot is on a prank (the coordinator does not give it jobs meanwhile).</summary>
        public bool InPrank => _prPhase != PrankPhase.None;

        // Anything with priority takes the bot: the prank is dropped without a trace (the offer goes back to 0).
        private void PrankPreTick()
        {
            if (_prPhase == PrankPhase.None)
                return;

            var busy = _job != null || _carry != null || _orderActive || _hiding || _rescue != RescueKind.None || _miMode != MischiefMode.None
                || (_stone != null && _stone.IsStone) || (_capture != null && _capture.IsCaptured) || HumanOnTopEndsPrank()
                || _prHuman == null || _prHuman.Object == null || !_prHuman.Object.IsValid;
            if (busy)
                EndPrank(_nowSeen, false, _persona.prankFailCooldown);
        }

        // A human on top ends the prank, except the one who climbed after a ride offer made with nobody on top (the carousel).
        private bool HumanOnTopEndsPrank()
        {
            if (_prPhase == PrankPhase.Carousel || !HasHumanRider())
                return false;

            return !(_prPhase == PrankPhase.Offer && _prKind == OfferRide && _prRiderFreeAtOffer && HumanRiderIs(_prHuman));
        }

        // True while the prank drives the bot this tick (the base behaviour and the human-rider rule are skipped).
        private bool TickPrank(float now, float dt)
        {
            if (_prPhase == PrankPhase.None)
            {
                if (now < _prNextCheck)
                    return false;

                _prNextCheck = now + PrankCheckInterval;
                TryBeginPrank(now);
                if (_prPhase == PrankPhase.None)
                    TryBeginHat(now);

                if (_prPhase == PrankPhase.None)
                    return false;
            }

            if (now >= _prNextThreat)
            {
                _prNextThreat = now + PrankCheckInterval;
                _prThreat = _team != null ? _team.ThreatFor(_character, _stone) : 0f;
                if (!NoMateInTrouble())
                {
                    EndPrank(now, _prPhase == PrankPhase.Carousel, _persona.prankFailCooldown);
                    return false;
                }
            }

            var toHuman = Flat(_prHuman.transform.position - _character.transform.position);
            var distance = toHuman.magnitude;
            if (_prThreat >= _persona.prankMaxThreat && _prPhase != PrankPhase.Carousel)
            {
                EndPrank(now, false, _persona.prankFailCooldown);
                return false;
            }

            if (_prPhase >= PrankPhase.HatWait)
            {
                TickHat(now, dt, toHuman, distance);
                return _prPhase != PrankPhase.None;
            }

            switch (_prPhase)
            {
                case PrankPhase.Approach:
                    TickPrankApproach(now, dt, toHuman, distance);
                    break;
                case PrankPhase.Offer:
                    TickPrankOffer(now, dt, toHuman, distance);
                    break;
                case PrankPhase.Carousel:
                    TickPrankCarousel(now, dt);
                    break;
            }

            return _prPhase != PrankPhase.None;
        }

        private void TryBeginPrank(float now)
        {
            if (_persona.prankChance <= 0f || !MatchManager.AllowsInteraction)
                return;

            if (_prNext < 0f)
            {
                var cooldown = _persona.prankCooldownRange;
                _prNext = now + Mathf.Lerp(cooldown.x, cooldown.y, (float)_rng.NextDouble()) / BotDifficulty.Current.mischiefFrequencyMultiplier;
            }

            if (now < _prNext || _state != State.Escort || _escorted == null || _socialPhase != SocialPhase.None || _lastThreat >= _persona.prankMaxThreat)
                return;

            if (_orderActive || _hiding || _rescue != RescueKind.None || _miMode != MischiefMode.None || !IsFreeForJob(now) || !CanAct() || HasHumanRider())
                return;

            var human = _escorted;
            if (PrankLastByHuman.TryGetValue(human.GetInstanceID(), out var last) && now - last < _persona.prankPerHumanCooldown)
                return;

            if (!IsHumanFreeForPrank(human) || (_team != null && _team.HumanInJob()) || !NoMateInTrouble() || !CamperFarAndUnknown(now) || HumanNearActivePoint(human))
                return;

            // The kind: a carousel needs a free ring of NavMesh around the bot, otherwise it is the bait.
            _prKind = _rng.NextDouble() < _persona.prankRideChance && TryFindCarouselCenter() ? OfferRide : OfferHands;
            _prHuman = human;
            _prPhase = PrankPhase.Approach;
            _prDeadline = now + _persona.prankApproachTimeout;
            _prNextGoal = 0f;
            _prPranked = false;
            _hasGoal = false;
            _navigator.Stop();
        }

        // The human stands on his own feet, with nothing in his hands: not on a job, a tower, in the air or stunned.
        private static bool IsHumanFreeForPrank(PlayerCharacter human)
        {
            if (human.TryGetComponent<GnomeStack>(out var stack) && (stack.IsRiding || stack.Rider != null))
                return false;

            if (human.TryGetComponent<PlayerMovement>(out var movement) && (movement.IsAirborne || movement.IsStunned || movement.IsFrozen || movement.IsCaptured))
                return false;

            return !human.TryGetComponent<PlayerInteractor>(out var interactor) || interactor.Carried == null;
        }

        // The human is within the persona's distance of a point of the active prank (replicated match state).
        private bool HumanNearActivePoint(PlayerCharacter human)
        {
            var match = MatchManager.Instance;
            var layout = TravesuraLayout.Current;
            if (match == null || layout == null || !match.TravesurasRunning)
                return false;

            if (_prPointsOwner != layout)
            {
                _prPoints = layout.GetComponentsInChildren<TravesuraPoint>(true); // Once per layout, not per tick.
                _prPointsOwner = layout;
            }

            var active = match.ActiveTravesura;
            var range = _persona.prankPointDistance;
            for (var i = 0; i < _prPoints.Length; i++)
            {
                var point = _prPoints[i];
                if (point != null && point.Travesura == active && match.IsPointNeeded(active, point.Point)
                    && Flat(point.Position - human.transform.position).sqrMagnitude < range * range)
                    return true;
            }

            return false;
        }

        // No gnome of the match is stone or caged.
        private bool NoMateInTrouble()
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var other = all[i];
                if (other == null || other.Role != PlayerRole.Gnome || other.Runner != _character.Runner)
                    continue;

                if ((other.TryGetComponent<Petrifiable>(out var stone) && stone.IsStone) || (other.TryGetComponent<GnomeCapture>(out var cage) && cage.IsCaptured))
                    return false;
            }

            return true;
        }

        // The camper is at least 12 m away and was not noticed in the last 5 s.
        private bool CamperFarAndUnknown(float now)
        {
            var camper = FindCamper();
            if (camper != null && Flat(camper.transform.position - _character.transform.position).sqrMagnitude < _persona.prankCamperDistance * _persona.prankCamperDistance)
                return false;

            return _team == null || !_team.CamperKnown || _team.SecondsSinceStimulus(now) >= _persona.prankCamperKnownSeconds;
        }

        // Picks the centre of the circle (1.5 m from the bot, in one of four directions) whose ring lies entirely on the Gnomo NavMesh.
        private bool TryFindCarouselCenter()
        {
            var origin = _character.transform.position;
            for (var d = 0; d < 4; d++)
            {
                var dir = Quaternion.Euler(0f, _navigator.Yaw + 90f * d, 0f) * Vector3.forward;
                var center = origin + dir * _persona.prankCarouselRadius;
                var ok = true;
                for (var i = 0; i < PrankRingPoints && ok; i++)
                {
                    var a = i * (360f / PrankRingPoints) * Mathf.Deg2Rad;
                    var p = center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * _persona.prankCarouselRadius;
                    ok = _navigator.TrySample(p, 0.3f, out var s) && Flat(s - p).sqrMagnitude < 0.3f * 0.3f;
                }

                if (ok)
                {
                    _prCenter = center;
                    _prSpin = (_seat & 1) == 0 ? 1f : -1f;
                    return true;
                }
            }

            return false;
        }

        private void TickPrankApproach(float now, float dt, Vector3 toHuman, float distance)
        {
            if (distance <= _persona.prankArriveDistance)
            {
                BeginPrankOffer(now);
                return;
            }

            if (now >= _prDeadline)
            {
                EndPrank(now, false, _persona.prankFailCooldown);
                return;
            }

            var humanPos = _prHuman.transform.position;
            if (now >= _prNextGoal)
            {
                _prNextGoal = now + 0.5f;
                var side = distance > 0.01f ? -toHuman / distance : -_character.transform.forward;
                if (_navigator.TrySample(humanPos + side * _persona.prankStandDistance, 1.2f, out var goal))
                {
                    _goal = goal;
                    _hasGoal = true;
                }
            }

            if (!_hasGoal)
            {
                _navigator.Face(Mathf.Atan2(toHuman.x, toHuman.z) * Mathf.Rad2Deg, dt);
                return;
            }

            _navigator.SetDestination(_goal, false);
            var status = _navigator.Tick(now, dt);
            if (status == BotNavigator.Status.Unreachable || status == BotNavigator.Status.GaveUp)
                EndPrank(now, false, _persona.prankFailCooldown);
        }

        private void BeginPrankOffer(float now)
        {
            // The switch is only planned when a SafeLanding is within the real boost reach in front of the human where he stands now.
            _prCanSwitch = _prKind == OfferHands && TryFindLanding(_prHuman.transform.position, _prHuman.transform.forward, Assist.BoostHorizontalReach + _persona.prankLandingSlack, out _);
            _prRiderFreeAtOffer = !HasHumanRider();
            if (!_prRiderFreeAtOffer)
            {
                EndPrank(now, false, _persona.prankFailCooldown);
                return;
            }

            _navigator.Stop();
            _hasGoal = false;
            _prPhase = PrankPhase.Offer;
            _prUntil = now + _persona.prankOfferSeconds;
            _prOfferUp = true;
            _prPranked = false;
            PrankLastByHuman[_prHuman.GetInstanceID()] = now;
            _character.SetBotOffer(_prKind);
            if (_prKind == OfferHands)
            {
                _prDir ??= PrankDirection;
                Assist.BoostRequestDirection = _prDir;
                _prServedBase = Assist.RequestedBoostsServed;
                Assist.TryTaunt();
                Say(BotBark.Aupo);
            }
            else
            {
                Say(BotBark.Subete);
            }
        }

        private void TickPrankOffer(float now, float dt, Vector3 toHuman, float distance)
        {
            _navigator.ZeroIntent();
            _navigator.Face(Mathf.Atan2(toHuman.x, toHuman.z) * Mathf.Rad2Deg, dt);
            var mounted = HumanRiderIs(_prHuman);
            if (_prKind == OfferRide)
            {
                if (mounted)
                {
                    // Accepted with the human's own click: the carousel starts (BotOffer stays 3 until it ends).
                    _prPhase = PrankPhase.Carousel;
                    _prUntil = now + _persona.prankCarouselSeconds;
                    return;
                }
            }
            else if (!mounted && Assist.RequestedBoostsServed != _prServedBase && Assist.LastServedRequester != null
                && Assist.LastServedRequester.gameObject == _prHuman.gameObject)
            {
                if (_prPranked)
                    Say(BotBark.Jajaja);

                EndPrank(now, true, 0f);
                return;
            }

            // Not taken: a human who climbed on the hands anyway is left alone, otherwise the bot shrugs after 4 s (or when he walks off).
            if (mounted || now >= _prUntil || distance > _persona.prankLeaveDistance)
            {
                var shrug = !mounted && _prKind == OfferHands;
                EndPrank(now, false, 0f);
                if (shrug)
                {
                    _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Shrug); // Once: EndPrank leaves the offer phase for good.
                    _prStillUntil = now + _persona.gestureStillSeconds;
                }
            }
        }

        // The only exception to "a bot does not move with a human on top" (B2.3): a carousel the human accepted by climbing on a bot that
        // offered a ride (BotOffer 3). The bot runs a circle of 1.5 m for 3 s on free NavMesh; Space (the existing dismount) always works and
        // ends it at once. The rider slows the bot (GnomeStack.LoadMultiplier), so it sprints to make up: intent only, no physics touched.
        private void TickPrankCarousel(float now, float dt)
        {
            if (!HumanRiderIs(_prHuman) || now >= _prUntil || _prThreat >= _persona.prankMaxThreat)
            {
                EndPrank(now, true, 0f);
                return;
            }

            var offset = Flat(_character.transform.position - _prCenter);
            var angle = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg + PrankCarouselLead * _prSpin;
            var a = angle * Mathf.Deg2Rad;
            var target = _prCenter + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * _persona.prankCarouselRadius;
            if (!_navigator.TrySample(target, 0.3f, out var sampled) || Flat(sampled - target).sqrMagnitude > 0.3f * 0.3f)
            {
                EndPrank(now, true, 0f);
                return;
            }

            _navigator.Nudge(target, 0.05f, dt, true);
            _intent.Sprint = true;
        }

        private bool HumanRiderIs(PlayerCharacter human)
        {
            var rider = _stack != null ? _stack.Rider : null;
            return rider != null && human != null && rider.gameObject == human.gameObject;
        }

        // Runs on the bot's authority when the human pressed R on the offered hands (GnomeAssist.RPC_RequestBoost, already validated).
        private Vector3 PrankDirection(GnomeAssist requester, Vector3 direction)
        {
            _prPranked = false;
            if (_prPhase != PrankPhase.Offer || _prKind != OfferHands || requester == null || _prHuman == null || requester.gameObject != _prHuman.gameObject)
                return direction;

            if (!_prCanSwitch || _rng.NextDouble() >= _persona.prankChance)
                return direction;

            if (!TryFindLanding(requester.transform.position, direction, requester.BoostHorizontalReach + _persona.prankLandingSlack, out var landing))
                return direction;

            _prPranked = true;
            return Flat(landing - requester.transform.position).normalized;
        }

        // Nearest SafeLanding within reach (m) and within about 60 degrees of the given facing, seen from origin.
        private static bool TryFindLanding(Vector3 origin, Vector3 facing, float maxReach, out Vector3 landing)
        {
            landing = default;
            var forward = Flat(facing);
            if (forward.sqrMagnitude < 0.0001f)
                return false;

            forward.Normalize();
            var spots = CoopSpot.All;
            var bestDistance = float.MaxValue;
            var found = false;
            for (var i = 0; i < spots.Count; i++)
            {
                var spot = spots[i];
                if (spot == null || spot.Kind != CoopSpotKind.SafeLanding)
                    continue;

                var to = Flat(spot.transform.position - origin);
                var d = to.magnitude;
                if (d < 0.5f || d > maxReach || Vector3.Dot(to / d, forward) < PrankFrontCos || d >= bestDistance)
                    continue;

                bestDistance = d;
                landing = spot.transform.position;
                found = true;
            }

            return found;
        }

        // Ends the prank: offer down, hook off, telemetry, cooldown (the persona's range after an offer was made, short after an abort).
        private void EndPrank(float now, bool accepted, float shortCooldown)
        {
            var kind = _prKind;
            if (_prPhase >= PrankPhase.HatWait)
                EndHat(now);

            var wasOffer = _prPhase == PrankPhase.Offer || _prPhase == PrankPhase.Carousel;
            if (_prOfferUp)
                _character.SetBotOffer(0);

            if (Assist != null && Assist.BoostRequestDirection == _prDir)
                Assist.BoostRequestDirection = null;

            if (wasOffer && Telemetry.Enabled)
                Telemetry.Begin("bot_prank", _character).Str("type", kind == OfferRide ? "carousel" : "bait").Int("accepted", accepted ? 1 : 0).Int("switched", _prPranked ? 1 : 0).Send();

            var cooldown = _persona.prankCooldownRange;
            _prNext = now + (wasOffer ? Mathf.Lerp(cooldown.x, cooldown.y, (float)_rng.NextDouble()) / BotDifficulty.Current.mischiefFrequencyMultiplier : shortCooldown > 0f ? shortCooldown : 5f);
            _prPhase = PrankPhase.None;
            _prOfferUp = false;
            _prHuman = null;
            _hasGoal = false;
            _nextDecision = 0f;
            _navigator.Stop();
        }

        // ---- Live hat (B4.1, Docs/v2/bots-gnomo.md 8.0): the joker climbs onto a free human's head without asking ----

        // Same conditions as the bait, plus the human's own: on the ground, standing, hands empty, nobody on top and not riding.
        private void TryBeginHat(float now)
        {
            if (_persona.hatChance <= 0f || !MatchManager.AllowsInteraction)
                return;

            if (_hatNext < 0f)
            {
                var cooldown = _persona.hatCooldownRange;
                _hatNext = now + Mathf.Lerp(cooldown.x, cooldown.y, (float)_rng.NextDouble());
            }

            if (now < _hatNext || _stack == null || _state != State.Escort || _escorted == null || _socialPhase != SocialPhase.None || _lastThreat >= _persona.prankMaxThreat)
                return;

            if (_orderActive || _hiding || _rescue != RescueKind.None || _miMode != MischiefMode.None || !IsFreeForJob(now) || !CanAct() || HasHumanRider())
                return;

            var human = _escorted;
            if (PrankLastByHuman.TryGetValue(human.GetInstanceID(), out var last) && now - last < _persona.prankPerHumanCooldown)
                return;

            if (!human.TryGetComponent(out _hatTarget) || !human.TryGetComponent(out _hatMovement))
                return;

            human.TryGetComponent(out _hatInteractor);
            if (!IsHumanFreeForHat(false) || (_team != null && _team.HumanInJob()) || !NoMateInTrouble() || !CamperFarAndUnknown(now) || HumanNearActivePoint(human))
                return;

            if (_rng.NextDouble() >= _persona.hatChance)
            {
                _hatNext = now + _persona.hatRetrySeconds;
                return;
            }

            _prHuman = human;
            _prPhase = PrankPhase.HatWait;
            _hatWaitUntil = now + _persona.hatAnticipationSeconds;
            _hatRode = false;
            _prNextCheck = 0f;
            _hasGoal = false;
            _navigator.Stop();
            PrankLastByHuman[human.GetInstanceID()] = now;
            Say(BotBark.Jeje);
        }

        // The human stands on his own feet with nothing in his hands. A rider above is allowed only for the one that is the bot itself.
        private bool IsHumanFreeForHat(bool ownRiderAllowed)
        {
            if (_hatTarget == null || _hatMovement == null || _hatTarget.IsRiding || (!ownRiderAllowed && _hatTarget.Rider != null))
                return false;

            if (_hatMovement.IsAirborne || _hatMovement.IsCrouching || _hatMovement.IsStunned || _hatMovement.IsFrozen || _hatMovement.IsCaptured)
                return false;

            return _hatInteractor == null || _hatInteractor.Carried == null;
        }

        private void TickHat(float now, float dt, Vector3 toHuman, float distance)
        {
            if (_prPhase == PrankPhase.HatRide)
            {
                TickHatRide(now);
                return;
            }

            // Anticipation and approach: the human must stay free (an object in his hands, a jump or a crouch cancels it).
            if (!IsHumanFreeForHat(false) || (_prPhase == PrankPhase.HatApproach && now >= _prDeadline))
            {
                EndPrank(now, false, _persona.prankFailCooldown);
                return;
            }

            if (_prPhase == PrankPhase.HatWait)
            {
                _navigator.ZeroIntent();
                _navigator.Face(Mathf.Atan2(toHuman.x, toHuman.z) * Mathf.Rad2Deg, dt);
                if (now >= _hatWaitUntil)
                {
                    _prPhase = PrankPhase.HatApproach;
                    _prDeadline = now + _persona.hatApproachTimeout;
                    _prNextGoal = 0f;
                    _hatNextTry = 0f;
                }

                return;
            }

            if (now >= _prNextGoal)
            {
                _prNextGoal = now + 0.4f;
                var back = -Flat(_prHuman.transform.forward);
                back = back.sqrMagnitude > 0.0001f ? back.normalized : -_character.transform.forward;
                if (_navigator.TrySample(_prHuman.transform.position + back * _persona.hatBehindDistance, 1.2f, out var goal))
                {
                    _goal = goal;
                    _hasGoal = true;
                }
            }

            if (distance <= _persona.hatClimbDistance && now >= _hatNextTry)
            {
                _hatNextTry = now + _persona.hatClimbRetrySeconds;
                if (_stack.TryClimbOnto(_hatTarget))
                {
                    _prPhase = PrankPhase.HatRide;
                    _hatRode = true;
                    _hatMountedAt = now;
                    _hatGiddyupDone = false;
                    _prUntil = now + Mathf.Lerp(_persona.hatDurationRange.x, _persona.hatDurationRange.y, (float)_rng.NextDouble());
                    _prNextCheck = 0f;
                    _hasGoal = false;
                    _navigator.Stop();
                    Say(BotBark.Arre);
                    return;
                }
            }

            if (!_hasGoal)
            {
                _navigator.Face(Mathf.Atan2(toHuman.x, toHuman.z) * Mathf.Rad2Deg, dt);
                return;
            }

            _navigator.SetDestination(_goal, distance > 4f);
            var status = _navigator.Tick(now, dt);
            if (status == BotNavigator.Status.Unreachable || status == BotNavigator.Status.GaveUp)
                EndPrank(now, false, _persona.prankFailCooldown);
        }

        // On the head the bot does nothing else. The human decides: anything he does that is not walking ends it within a tick or 0.2 s.
        private void TickHatRide(float now)
        {
            _navigator.ZeroIntent();
            var mount = _stack != null ? _stack.Mount : null;
            if (mount == null || mount != _hatTarget)
            {
                // Toppled, crouched off or teleported: nothing to dismount from.
                EndPrank(now, false, _persona.prankFailCooldown);
                return;
            }

            if (now >= _prUntil || !IsHumanFreeForHat(true))
            {
                EndPrank(now, true, _persona.prankFailCooldown);
                return;
            }

            // Once per ride, a beat after mounting so every peer already sees the bot riding (the gesture is dropped otherwise).
            if (!_hatGiddyupDone && now - _hatMountedAt >= 0.5f)
            {
                _hatGiddyupDone = true;
                _movement.PlayCoopGesture(PlayerMovement.CoopGesture.Giddyup);
            }

            if (now < _prNextCheck)
                return;

            _prNextCheck = now + PrankCheckInterval;
            if ((_team != null && _team.HumanInJob()) || HumanNearActivePoint(_prHuman))
                EndPrank(now, true, _persona.prankFailCooldown);
        }

        // Hop off towards a free side of the human (right, left, back, front), then telemetry and the long cooldown.
        private void EndHat(float now)
        {
            if (_stack != null && _stack.IsRiding && _stack.RidersAbove == 0)
            {
                var exit = _prHuman != null ? HatExitDirection() : _character.transform.forward;
                if (exit == Vector3.zero || !_stack.RequestDismount(true, exit))
                    _stack.RequestDismount(false, Vector3.zero);
            }

            if (_hatRode && Telemetry.Enabled)
                Telemetry.Begin("bot_prank", _character).Str("type", "hat").Float("seconds", now - _hatMountedAt).Send();

            var cooldown = _persona.hatCooldownRange;
            _hatNext = now + (_hatRode ? Mathf.Lerp(cooldown.x, cooldown.y, (float)_rng.NextDouble()) : _persona.hatRetrySeconds);
            _hatRode = false;
            _hatTarget = null;
            _hatMovement = null;
            _hatInteractor = null;
        }

        private Vector3 HatExitDirection()
        {
            var human = _prHuman.transform;
            var flip = (_seat & 1) == 0 ? 1f : -1f;
            for (var i = 0; i < HatExitYaws.Length; i++)
            {
                var yaw = HatExitYaws[i] * (i < 2 ? flip : 1f);
                var dir = Quaternion.Euler(0f, yaw, 0f) * Flat(human.forward).normalized;
                var point = human.position + dir * 1.4f;
                if (_navigator.TrySample(point, 0.5f, out var sampled) && Flat(sampled - point).sqrMagnitude < 0.5f * 0.5f &&
                    !IsCharacterNear(sampled, 0.7f))
                    return dir;
            }

            // No free side: EndHat then just steps off without a jump.
            return Vector3.zero;
        }

        // True when any other character (human or bot) stands within radius of the point: never land a hop on someone.
        private bool IsCharacterNear(Vector3 point, float radius)
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var other = all[i];
                if (other == null || other == _character || other.Runner != _character.Runner)
                    continue;

                if (Flat(other.transform.position - point).sqrMagnitude < radius * radius)
                    return true;
            }

            return false;
        }

        private void ResetPrank()
        {
            _prStillUntil = 0f;
            if (_prPhase != PrankPhase.None)
                EndPrank(_nowSeen, false, _persona.prankFailCooldown);
        }
    }
}
