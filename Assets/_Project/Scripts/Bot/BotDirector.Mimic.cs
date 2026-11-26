using BetterTogether.Diagnostics;
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Imitate and react (B5.5), part of the <see cref="BotDirector"/>. When the focused human taunts or dances, the bots within range and
    /// in line of sight join after 0.3-0.8 s, at most one round every 20 s: Ramon always (taunt back or dance, then a high five), Pipo
    /// with embarrassment (covers his face, then a short dance) and Tina by her arc (holds out, pulls towards the mission with a ping,
    /// and if the human carries on gives up with "Bueno..." and joins). Pipo laughs when the human fell for a long time (a failed
    /// jump). Signals: <see cref="PlayerMovement.GestureSeen"/> through the intent reader and the replicated <c>IsDancing</c>. Reactions
    /// are director roles (<see cref="Task.Mimic"/>) made with the brain's mischief primitives, so a threat, a job or an order ends
    /// them at once. Master only, nothing networked; a new master starts with none.
    /// </summary>
    public sealed partial class BotDirector
    {
        private const byte ActTaunt = 0;
        private const byte ActDance = 1;
        private const byte ActLaugh = 2;

        private float _nextRound;
        private float _lastTauntSeen = float.NegativeInfinity;
        private bool _focusDancing;
        private float _airSince = -1f;
        private float _nextLaugh;
        private byte _arcStage; // 0 none, 1 holding out, 2 pulling towards the mission, 3 joined.
        private float _arcStart;
        private float _arcSeen;

        private void ResetMimic()
        {
            _nextRound = 0f;
            _lastTauntSeen = float.NegativeInfinity;
            _focusDancing = false;
            _airSince = -1f;
            _arcStage = 0;
        }

        // 5 Hz: look for the human's joke and run the arc of Tina.
        private void TickMimic(float now)
        {
            var intent = MatchManager.Instance != null ? MatchManager.Instance.BotIntent : null;
            var focus = _focus;
            if (_mode != DirectorMode.GoWithFlow || focus == null || intent == null || !intent.TryGet(focus, out var reading))
            {
                _arcStage = 0;
                _focusDancing = false;
                _airSince = -1f;
                return;
            }

            var timeNow = Time.time;
            var movement = focus.TryGetComponent<PlayerMovement>(out var m) ? m : null;
            var dancing = movement != null && movement.IsDancing;
            var danceEdge = dancing && !_focusDancing;
            _focusDancing = dancing;
            var taunt = reading.lastGesture == PlayerMovement.CoopGesture.Taunt && reading.lastGestureTime > _lastTauntSeen && reading.lastGestureTime > 0f;
            if (taunt)
                _lastTauntSeen = reading.lastGestureTime;

            if ((taunt || danceEdge) && timeNow >= _nextRound)
            {
                _nextRound = timeNow + B.mimicRoundCooldown;
                StartRound(taunt ? ActTaunt : ActDance, focus, now);
                if (_arcStage == 0)
                {
                    _arcStage = 1;
                    _arcStart = timeNow;
                }

                _arcSeen = timeNow;
            }

            // A long fall (airborne for a while, now on the ground): Pipo laughs.
            var air = movement != null && movement.IsAirborne;
            if (air && _airSince < 0f)
                _airSince = timeNow;
            else if (!air && _airSince >= 0f)
            {
                var fell = timeNow - _airSince >= 0.9f;
                _airSince = -1f;
                if (fell && timeNow >= _nextLaugh && InSight(SeatPipo, focus))
                {
                    _nextLaugh = timeNow + B.mimicLaughCooldown;
                    OwnMimic(SeatPipo, ActLaugh, focus, now, 0.5f);
                }
            }

            UpdateArc(reading.state == HumanIntent.Clowning || taunt || dancing, focus, now, timeNow);
        }

        private void StartRound(byte action, PlayerCharacter focus, float now)
        {
            for (var seat = SeatRamon; seat <= SeatPipo; seat += 2)
            {
                if (seat >= _brains.Length || !InSight(seat, focus))
                    continue;

                var delay = Mathf.Lerp(B.mimicDelayMin, Mathf.Max(B.mimicDelayMin, B.mimicDelayMax), (float)_rng.NextDouble());
                OwnMimic(seat, action, focus, now, seat == SeatPipo ? delay + 0.8f : delay);
            }
        }

        // Tina holds out, pulls towards the mission, and gives in when the human does not stop.
        private void UpdateArc(bool clowning, PlayerCharacter focus, float now, float timeNow)
        {
            if (_arcStage == 0)
                return;

            if (clowning)
                _arcSeen = timeNow;
            else if (timeNow - _arcSeen > 6f)
            {
                _arcStage = 0;
                return;
            }

            var elapsed = timeNow - _arcStart;
            if (_arcStage == 1 && elapsed >= B.tinaHoldSeconds)
            {
                _arcStage = 2;
                PingBy(SeatTina, _target, BotBark.Venga, now, _hasTarget);
            }
            else if (_arcStage == 2 && elapsed >= B.tinaHoldSeconds + B.tinaGiveUpSeconds)
            {
                _arcStage = 3;
                PingBy(SeatTina, _target, BotBark.Bueno, now, false);
                OwnMimic(SeatTina, _focusDancing ? ActDance : ActTaunt, focus, now, 0.6f);
            }
        }

        // In range and with a clear line (the same blockers as the speech bubbles).
        private bool InSight(int seat, PlayerCharacter focus)
        {
            var brain = seat < _brains.Length ? _brains[seat] : null;
            if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated)
                return false;

            var from = brain.Character.transform.position + Vector3.up;
            var to = focus.transform.position + Vector3.up;
            var offset = to - from;
            if (offset.sqrMagnitude > B.mimicRange * B.mimicRange)
                return false;

            return !Physics.Linecast(from, to, BotBarkTable.Current.bubbleBlockers, QueryTriggerInteraction.Ignore);
        }

        private void OwnMimic(int seat, byte action, PlayerCharacter focus, float now, float delay)
        {
            var brain = seat < _brains.Length ? _brains[seat] : null;
            if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated || !brain.CanStartMischief(now))
                return;

            brain.MischiefBegin();
            brain.MischiefFace(focus.transform.position);
            _slots[seat] = new Slot { task = Task.Mimic, action = action, phase = 0, nextGesture = now + delay, nextFace = now + 0.5f };
            if (Telemetry.Enabled)
                Report("mimic");
        }

        // Phases: 0 waiting for the delay, 1 doing the act, 2 the closing gesture, then released.
        private void UpkeepMimic(int seat, GnomeBotBrain brain, ref Slot slot, PlayerCharacter human, float now)
        {
            if (slot.phase == 0)
            {
                if (now < slot.nextGesture)
                {
                    if (now >= slot.nextFace)
                    {
                        slot.nextFace = now + 0.5f;
                        brain.MischiefFace(human.transform.position);
                    }

                    return;
                }

                slot.phase = 1;
                if (seat == SeatPipo && slot.action != ActLaugh)
                {
                    // Pipo: embarrassed first, then a short dance.
                    var movement = brain.MischiefMovement;
                    if (movement != null)
                        movement.PlayCoopGesture(PlayerMovement.CoopGesture.CoverFace);

                    slot.holdUntil = now + 1.3f;
                    slot.nextBark = 1f; // The dance follows.
                    return;
                }

                if (slot.action == ActDance)
                {
                    brain.MischiefHold(0f, false, true);
                    slot.holdUntil = now + B.mimicDanceSeconds;
                }
                else
                {
                    brain.MischiefAssist?.TryTaunt();
                    slot.holdUntil = now + 2.5f;
                }

                return;
            }

            if (now < slot.holdUntil)
                return;

            if (slot.phase == 1 && slot.nextBark > 0f)
            {
                // Pipo's dance after covering his face.
                slot.nextBark = 0f;
                brain.MischiefHold(0f, false, true);
                slot.holdUntil = now + B.mimicDanceSeconds * 0.6f;
                return;
            }

            if (slot.phase == 1 && seat == SeatRamon && slot.action != ActLaugh)
            {
                // Ramon closes the round with a high five.
                slot.phase = 2;
                brain.MischiefFace(human.transform.position);
                var movement = brain.MischiefMovement;
                if (movement != null)
                    movement.PlayCoopGesture(PlayerMovement.CoopGesture.HighFive);

                slot.holdUntil = now + 1.2f;
                return;
            }

            Release(seat, "mimic_done");
        }
    }
}
