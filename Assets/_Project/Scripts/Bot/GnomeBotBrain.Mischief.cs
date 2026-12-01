using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>What the brain does on the orders of <see cref="BotMischief"/> (B3.3).</summary>
    public enum MischiefMode : byte { None, Walk, FaceAt, Hold }

    /// <summary>
    /// Brain side of the mischief between bots (B3.3): a few dumb primitives (walk, look at, hold still, dance) that
    /// <see cref="BotMischief"/> sequences at 5 Hz. Like the stone or a job, it sits above the base behaviour and below the other
    /// interruptions: anything that calls <c>CancelInterrupts</c> (job, order, stone, threat) clears it and <see cref="BotMischief"/>
    /// notices and ends the gag. Master-local plain state; a new master starts with none (the gag is lost and nobody is left mounted).
    /// </summary>
    public sealed partial class GnomeBotBrain
    {
        private MischiefMode _miMode;
        private Vector3 _miPoint;
        private bool _miRun;
        private float _miSpeed = 1f;
        private float _miStop = 0.5f;
        private bool _miCrouch;
        private bool _miDance;
        private float _miSpin;
        private bool _miArrived;
        private bool _miFailed;

        /// <summary>The brain obeys <see cref="BotMischief"/> right now.</summary>
        public bool InMischief => _miMode != MischiefMode.None;

        /// <summary>The last <see cref="MischiefWalk"/> reached its point (flat distance within the stop radius).</summary>
        public bool MischiefArrived => _miArrived;

        /// <summary>The route of the last <see cref="MischiefWalk"/> is blocked or gave up.</summary>
        public bool MischiefFailed => _miFailed;

        /// <summary>This bot may take a gag now: free, calm, on its feet, nothing in its hands, no human on it.</summary>
        public bool CanStartMischief(float now) =>
            _miMode == MischiefMode.None && !_orderActive && !_hiding && _rescue == RescueKind.None && IsFreeForJob(now) && CanAct() && !HasHumanRider();

        /// <summary>Stone or caged: the gag must end.</summary>
        public bool IsStoneOrCaptured => (_stone != null && _stone.IsStone) || (_capture != null && _capture.IsCaptured);

        /// <summary>A human stands on this bot (the gag must end).</summary>
        public bool MischiefHumanRider => HasHumanRider();

        /// <summary>Threat on this bot as the team sense reckons it (0 without a sense).</summary>
        public float MischiefThreat(BotTeamSense team) => team != null ? team.ThreatFor(_character, _stone) : 0f;

        public GnomeStack MischiefStack => _stack;

        public GnomeAssist MischiefAssist => Assist;

        public PlayerMovement MischiefMovement => _movement;

        public bool MischiefDisguised => _character != null && _character.TryGetComponent<GardenDisguise>(out var disguise) && disguise.IsDisguised;

        public bool MischiefTrySample(Vector3 point, float radius, out Vector3 sampled) => _navigator.TrySample(point, radius, out sampled);

        /// <summary>Takes the bot for a gag: it stands still until told otherwise.</summary>
        public void MischiefBegin()
        {
            CancelSocial();
            _hasGoal = false;
            _arrivedPause = false;
            _navigator.Stop();
            _miMode = MischiefMode.Hold;
            _miCrouch = false;
            _miDance = false;
            _miSpin = 0f;
            _miArrived = false;
            _miFailed = false;
        }

        /// <summary>Walks to <paramref name="point"/> (never faster than a walk unless <paramref name="run"/>), scaled by <paramref name="speed"/> (0-1).</summary>
        public void MischiefWalk(Vector3 point, bool run, float speed, float stopRadius)
        {
            if (_miMode == MischiefMode.None)
                return;

            if (_miMode != MischiefMode.Walk)
            {
                _miFailed = false;
                _miArrived = false;
            }

            _miMode = MischiefMode.Walk;
            _miPoint = point;
            _miRun = run;
            _miSpeed = Mathf.Clamp01(speed);
            _miStop = Mathf.Max(0.1f, stopRadius);
            _miCrouch = false;
            _miDance = false;
        }

        /// <summary>Stands and turns to look at <paramref name="point"/>.</summary>
        public void MischiefFace(Vector3 point)
        {
            if (_miMode == MischiefMode.None)
                return;

            _miMode = MischiefMode.FaceAt;
            _miPoint = point;
            _miCrouch = false;
            _miDance = false;
            _miArrived = false;
            _miFailed = false;
        }

        /// <summary>Stands still keeping its heading (optionally spinning on the spot, crouching or dancing).</summary>
        public void MischiefHold(float spinDegreesPerSecond = 0f, bool crouch = false, bool dance = false)
        {
            if (_miMode == MischiefMode.None)
                return;

            _miMode = MischiefMode.Hold;
            _miSpin = spinDegreesPerSecond;
            _miCrouch = crouch;
            _miDance = dance;
            _miArrived = false;
            _miFailed = false;
        }

        /// <summary>The gag is over: the bot goes back to its normal behaviour at once.</summary>
        public void MischiefEnd()
        {
            if (_miMode == MischiefMode.None)
                return;

            ClearMischiefLocal();
            _navigator.Stop();
            ResumeNormal();
        }

        // Silent: forgets the gag without choosing the next behaviour (a job, an order, the stone or a threat takes the bot).
        private void ClearMischiefLocal()
        {
            if (_miMode == MischiefMode.None)
                return;

            _miMode = MischiefMode.None;
            _miArrived = false;
            _miFailed = false;
            _miSpin = 0f;
            if (_intent != null)
            {
                _intent.Dance = false;
                _intent.Crouch = false;
            }
        }

        private const float PreciseStop = 0.4f; // A MischiefWalk with a smaller stop radius than this is finished with Nudge.

        // Every tick while the mischief has the bot.
        private void TickMischief(float now, float dt)
        {
            if (_capture != null && _capture.IsCaptured)
            {
                _navigator.ZeroIntent();
                return;
            }

            _intent.Crouch = _miCrouch;
            _intent.Dance = _miDance;
            var here = _character.transform.position;
            switch (_miMode)
            {
                case MischiefMode.Walk:
                {
                    var toPoint = Flat(_miPoint - here);
                    if (toPoint.sqrMagnitude <= _miStop * _miStop)
                    {
                        _miArrived = true;
                        _navigator.Stop();
                        break;
                    }

                    _miArrived = false;
                    _navigator.TrySample(_miPoint, 2.5f, out var sampled);
                    _navigator.SetDestination(sampled, _miRun);
                    var status = _navigator.Tick(now, dt);
                    if (status == BotNavigator.Status.Arrived && _miStop < PreciseStop)
                    {
                        // The navigator stops within its arrive radius (0.8 m): a precise walk (a station, the foot of a pull) closes in.
                        _miArrived = _navigator.Nudge(_miPoint, _miStop, dt, false);
                    }
                    else if (status == BotNavigator.Status.Arrived)
                        _miArrived = true;
                    else if (status == BotNavigator.Status.Unreachable || status == BotNavigator.Status.GaveUp)
                        _miFailed = true;
                    else if (_miSpeed < 0.99f)
                        _intent.Move *= _miSpeed;

                    break;
                }

                case MischiefMode.FaceAt:
                {
                    var to = Flat(_miPoint - here);
                    _navigator.Face(to.sqrMagnitude > 0.04f ? YawOf(to) : _navigator.Yaw, dt);
                    break;
                }

                default:
                    _navigator.Face(_navigator.Yaw + _miSpin * dt, dt);
                    break;
            }
        }
    }
}
