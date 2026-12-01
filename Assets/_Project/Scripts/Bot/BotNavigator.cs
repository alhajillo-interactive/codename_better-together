using BetterTogether.Diagnostics;
using BetterTogether.Player;
using BetterTogether.Interaction;
using UnityEngine;
using UnityEngine.AI;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Walks a gnome bot along the "Gnomo" NavMesh by writing a <see cref="BotMoveIntent"/> (PlayerMovement does the walking, so
    /// the bot moves exactly like a person). Master only, once per tick. Not a MonoBehaviour: one per bot, created by its brain.
    /// Nothing here allocates per tick: the path and the corner buffer are reused.
    /// </summary>
    public sealed class BotNavigator
    {
        public enum Status : byte { Idle, Moving, Arrived, Unreachable, GaveUp }

        // Balance values (kept together; B4 will turn the personality ones into data).
        private static float CornerRadius => BotBalance.Current.cornerRadius;
        private static float ArriveRadius => BotBalance.Current.arriveRadius;
        private static float RepathSeconds => BotBalance.Current.repathSeconds;
        private static float RepathDistance => BotBalance.Current.repathDistance;
        private static float TurnSpeed => BotBalance.Current.turnSpeed;
        private static float TurnInPlaceAngle => BotBalance.Current.turnInPlaceAngle;
        private static float StepMinHeight => BotBalance.Current.stepMinHeight;
        private static float StepMaxHeight => BotBalance.Current.stepMaxHeight;
        private static float JumpCooldown => BotBalance.Current.jumpCooldown;
        private static float StuckWindow => BotBalance.Current.stuckWindow;
        private static float StuckProgress => BotBalance.Current.stuckProgress;
        private static float RecoveryProgress => BotBalance.Current.recoveryProgress;
        private static float GiveUpAfterStuck => BotBalance.Current.giveUpAfterStuck; // after the 2 s window: 4 s stuck in total
        private static float SeparationRadius => BotBalance.Current.separationRadius;
        private static float SeenHalfAngle => BotBalance.Current.seenHalfAngle;
        private static float SeenMaxDistance => BotBalance.Current.seenMaxDistance;
        private static float TeleportSafeDistance => BotBalance.Current.teleportSafeDistance;
        private static float TeleportRadius => BotBalance.Current.teleportRadius;
        private const int TeleportTries = 8;
        private const int MaxCorners = 32;
        private static float TeleportCooldown => BotBalance.Current.teleportCooldown;
        private static float TeleportMaxRise => BotBalance.Current.teleportMaxRise;

        private static bool _agentLooked;
        private static int _agentTypeId;
        private static bool _agentFound;
        private static bool _warned;

        private readonly PlayerCharacter _character;
        private readonly PlayerMovement _movement;
        private readonly BotMoveIntent _intent;
        private System.Random _rng;
        private readonly Transform _body;
        private readonly NavMeshPath _path = new NavMeshPath();
        private readonly Vector3[] _corners = new Vector3[MaxCorners];
        private readonly int _environmentMask;

        private int _cornerCount;
        private int _cornerIndex;
        private bool _hasDestination;
        private Vector3 _destination;
        private Vector3 _pathDestination;
        private float _nextRepath;
        // After the sideways repath of the stuck ladder the route is kept for a while, so it is not replaced by the plain one at once.
        private float _repathLock;
        private bool _wantsSprint;
        private bool _hasPath;
        private HeightLink _needed;
        private int _neededIndex;
        private bool _hasNeeded;
        private bool _pathFailed;
        // B6: the graph link of the last cross-island route, and the pad being used (no steering during its flight).
        private int _routeLink = -1;
        private float[] _linkBlockedUntil;
        private float[] _padWindowStart;
        private byte[] _padAttempts;
        private int _padActive = -1;
        private Vector3 _padOrigin;
        private Vector3 _padDestination;
        private bool _padFlew;
        private float _padLastRoute = -999f;
        private readonly Collider[] _landingHits = new Collider[4];
        private readonly int _playersMask;
        private float _neededAt;
        private float _yaw;
        private bool _yawInitialised;
        private float _nextJump;
        private float _lastNow;

        // Stuck ladder (times in simulation seconds).
        // Progress = how much closer to the goal (best distance) the bot has got; backing off is not progress.
        private float _bestDistance;
        private Vector3 _anchorDestination;
        private float _progressTime;
        private float _lastTeleport = -999f;
        private bool _anchorValid;
        private float _stuckSince = -1f;
        private bool _stepJump;
        private bool _stepRepath;

        public BotNavigator(PlayerCharacter character, PlayerMovement movement, BotMoveIntent intent, System.Random rng)
        {
            _character = character;
            _movement = movement;
            _intent = intent;
            _rng = rng;
            _body = character.transform;
            _environmentMask = LayerMask.GetMask("Environment");
            _playersMask = LayerMask.GetMask("Player", "Gnome");
            FindAgent();
        }

        /// <summary>Yaw (degrees) the bot is facing according to the last intent.</summary>
        public float Yaw => _yaw;

        // ---- Read-only view for the debug overlay ----

        /// <summary>Corners of the current route (0 when there is none).</summary>
        public int CornerCount => _hasPath ? _cornerCount : 0;

        /// <summary>Index of the corner being followed.</summary>
        public int CornerIndex => _cornerIndex;

        /// <summary>Corner <paramref name="index"/> of the route (valid below <see cref="CornerCount"/>).</summary>
        public Vector3 GetCorner(int index) => _corners[index];

        /// <summary>Current destination, when there is one.</summary>
        public bool TryGetDestination(out Vector3 destination)
        {
            destination = _destination;
            return _hasDestination;
        }

        /// <summary>Rung of the anti-stuck ladder: 0 none, 1 jump, 2 back off, 3 sidestep and wiggle, 4 last resort.</summary>
        public int StuckPhase
        {
            get
            {
                if (_stuckSince < 0f)
                    return 0;

                var t = _lastNow - _stuckSince;
                return t < 0.3f ? 1 : t < 0.8f ? 2 : t < 1.8f ? 3 : 4;
            }
        }

        /// <summary>False while the bot carries something with a partner (B2.4): a teleport would break the pair. The brain sets it.</summary>
        public bool AllowTeleport { get; set; } = true;

        /// <summary>Teleports of last resort since <see cref="ResetStats"/>.</summary>
        public int Teleports { get; private set; }

        /// <summary>Times the bot was declared stuck since <see cref="ResetStats"/>.</summary>
        public int StuckEvents { get; private set; }

        /// <summary>New match: counters start over.</summary>
        public void ResetStats()
        {
            Teleports = 0;
            StuckEvents = 0;
        }

        private static void FindAgent()
        {
            if (_agentLooked)
                return;

            _agentLooked = true;
            var count = NavMesh.GetSettingsCount();
            for (var i = 0; i < count; i++)
            {
                var id = NavMesh.GetSettingsByIndex(i).agentTypeID;
                if (NavMesh.GetSettingsNameFromID(id) == "Gnomo")
                {
                    _agentTypeId = id;
                    _agentFound = true;
                    return;
                }
            }
        }

        /// <summary>Replaces the random source (new match seed).</summary>
        public void SetRng(System.Random rng) => _rng = rng;

        /// <summary>Nearest point of the Gnomo NavMesh (any area when the agent is not baked).</summary>
        public bool TrySample(Vector3 point, float radius, out Vector3 sampled)
        {
            var found = _agentFound ? NavMesh.SamplePosition(point, out var hit, radius, Filter) : NavMesh.SamplePosition(point, out hit, radius, NavMesh.AllAreas);
            sampled = found ? hit.position : point;
            return found;
        }

        private NavMeshQueryFilter Filter => new NavMeshQueryFilter { agentTypeID = _agentTypeId, areaMask = NavMesh.AllAreas };

        /// <summary>Clears the destination and zeroes the intent (the bot stands still).</summary>
        public void Stop()
        {
            _padActive = -1;
            _padFlew = false;
            _pathFailed = false;
            _hasDestination = false;
            _hasPath = false;
            _cornerCount = 0;
            ZeroIntent();
        }

        /// <summary>Zeroes the intent, keeping the yaw so the bot does not snap round.</summary>
        public void ZeroIntent()
        {
            // Not walking this tick: the stuck ladder starts over when the bot walks again.
            _anchorValid = false;
            _stuckSince = -1f;
            _intent.Move = Vector2.zero;
            _intent.Sprint = false;
            _intent.JumpRequested = false;
            _intent.HasYaw = false;
        }

        /// <summary>Stands still but turns smoothly to face <paramref name="yaw"/>.</summary>
        public void Face(float yaw, float dt)
        {
            EnsureYaw();
            _anchorValid = false;
            _stuckSince = -1f;
            _yaw = Mathf.MoveTowardsAngle(_yaw, yaw, TurnSpeed * dt);
            _intent.Move = Vector2.zero;
            _intent.Sprint = false;
            _intent.HasYaw = true;
            _intent.Yaw = _yaw;
        }

        /// <summary>
        /// Walks straight (no route) towards <paramref name="target"/>: the last decimetres of a placement, or steering in the air or on a
        /// ledge (B2.2). With <paramref name="alwaysForward"/> it pushes forward while turning (air control). True within
        /// <paramref name="stopRadius"/> (flat distance), where the intent is zeroed and the yaw kept.
        /// </summary>
        public bool Nudge(Vector3 target, float stopRadius, float dt, bool alwaysForward)
        {
            EnsureYaw();
            _anchorValid = false;
            _stuckSince = -1f;
            var to = Flat(target - _body.position);
            var distance = to.magnitude;
            _intent.Sprint = false;
            _intent.JumpRequested = false;
            _intent.HasYaw = true;
            if (distance <= stopRadius)
            {
                _intent.Move = Vector2.zero;
                _intent.Yaw = _yaw;
                return true;
            }

            var desired = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            _yaw = Mathf.MoveTowardsAngle(_yaw, desired, TurnSpeed * dt);
            var aligned = Mathf.Abs(Mathf.DeltaAngle(_yaw, desired)) <= 25f;
            _intent.Move = aligned || alwaysForward ? new Vector2(0f, distance < 0.4f ? 0.5f : 1f) : Vector2.zero;
            _intent.Yaw = _yaw;
            return false;
        }

        public void SetDestination(Vector3 destination, bool sprint)
        {
            _destination = destination;
            _hasDestination = true;
            _wantsSprint = sprint;
        }

        /// <summary>Once per tick. <paramref name="now"/> is Runner.SimulationTime.</summary>
        public Status Tick(float now, float dt)
        {
            _lastNow = now;
            EnsureYaw();
            if (!_hasDestination)
            {
                ZeroIntent();
                return Status.Idle;
            }

            var position = _body.position;
            var flatToGoal = _destination - position;
            flatToGoal.y = 0f;
            if (flatToGoal.sqrMagnitude <= ArriveRadius * ArriveRadius)
            {
                ZeroIntent();
                return Status.Arrived;
            }

            if (_movement != null && (_movement.IsStunned || _movement.IsFrozen))
            {
                // Knocked about or held still: not a stuck bot (ZeroIntent also restarts the stuck timers).
                ZeroIntent();
                return Status.Moving;
            }

            // B6: launched by a pad. In the air it steers with the normal air control (see below); on landing the route is planned again.
            if (_padActive >= 0)
            {
                var airborne = _movement != null && _movement.IsAirborne;
                if (airborne && position.y > _padOrigin.y + BotBalance.Current.padFlightHeight)
                    _padFlew = true;

                if (_padFlew && airborne)
                {
                    // Steers with the normal air control of PlayerMovement (what a human does with the stick) towards where the editor
                    // tool saw the flight land; no speed of its own.
                    Nudge(_padDestination, BotBalance.Current.padSteerStopRadius, dt, true);
                    return Status.Moving;
                }

                if (_padFlew)
                {
                    _padActive = -1;
                    _padFlew = false;
                    _padLastRoute = -999f;
                    _hasPath = false;
                    _nextRepath = 0f;
                }
            }

            // A route that failed is asked again only at the next repath time (or when the goal moved), not every tick.
            if (_pathFailed && now < _nextRepath && (_destination - _pathDestination).sqrMagnitude <= RepathDistance * RepathDistance)
            {
                ZeroIntent();
                return Status.Unreachable;
            }

            if (now >= _repathLock && (!_hasPath || now >= _nextRepath || (_destination - _pathDestination).sqrMagnitude > RepathDistance * RepathDistance))
            {
                _nextRepath = now + RepathSeconds;
                _pathFailed = !Repath(position, _destination);
                if (_pathFailed)
                {
                    ZeroIntent();
                    return Status.Unreachable;
                }
            }

            var status = UpdateStuck(now, position);
            if (status == Status.GaveUp)
                return status;

            Follow(now, dt, position);
            return Status.Moving;
        }

        private void EnsureYaw()
        {
            if (_yawInitialised)
                return;

            _yaw = _body.eulerAngles.y;
            _yawInitialised = true;
        }

        private bool Repath(Vector3 from, Vector3 to)
        {
            _pathDestination = to;
            _hasPath = true;
            if (!_agentFound)
            {
                if (!_warned)
                {
                    _warned = true;
                    Debug.LogWarning("[BotNavigator] NavMesh agent \"Gnomo\" not found: bots walk in a straight line. Bake it with GnoMore/V2/Bots.");
                }

                Straight(to);
                return true;
            }

            var filter = Filter;
            if (!NavMesh.SamplePosition(from, out var start, 1.5f, filter) || !NavMesh.SamplePosition(to, out var end, 1.5f, filter)
                || !NavMesh.CalculatePath(start.position, end.position, filter, _path) || _path.status == NavMeshPathStatus.PathInvalid)
            {
                _hasPath = false;
                return false;
            }

            _cornerCount = _path.GetCornersNonAlloc(_corners);
            _cornerIndex = 0;
            if (_cornerCount == 0)
            {
                _hasPath = false;
                return false;
            }

            if (_path.status == NavMeshPathStatus.PathComplete)
            {
                _hasNeeded = false;
                _routeLink = -1;
                if (!_padFlew)
                    _padActive = -1;

                return true;
            }

            return RepathAcrossIslands(start.position, end.position);
        }

        // The goal is on another island (B5.1). The height graph decides first: a drop or a jump is walked by the bot alone (origin, then
        // destination; a drop waits at the edge while another gnome stands on the landing); a link that needs a second gnome is remembered
        // (TryGetNeededLink) for the coordinator and the route fails. Only without a graph route does a bot that is higher than its goal
        // walk blindly off the edge nearest the goal (the end of the partial route). Otherwise the bot keeps the partial route.
        private bool RepathAcrossIslands(Vector3 start, Vector3 end)
        {
            var graph = BotHeightGraph.Current;
            _routeLink = -1;
            if (graph != null && graph.TryRoute(start, end, Filter, out var index, false, BlockedLinks(graph), _lastNow))
            {
                var link = graph.Links[index];
                _routeLink = index;
                if (link.kind == HeightLinkKind.Pad)
                {
                    if (TryPadRoute(index, link, start))
                        return true;

                    _hasPath = false;
                    _nextRepath = 0f;
                    return false;
                }

                if (link.NeedsPartner)
                {
                    _needed = link;
                    _neededIndex = index;
                    _hasNeeded = true;
                    _neededAt = _lastNow;
                    _hasPath = false;
                    return false;
                }

                if (NavMesh.CalculatePath(start, link.origin, Filter, _path) && _path.status == NavMeshPathStatus.PathComplete)
                {
                    _cornerCount = _path.GetCornersNonAlloc(_corners);
                    _cornerIndex = 0;
                    if (_cornerCount > 0)
                    {
                        if (link.kind != HeightLinkKind.Drop || !LandingOccupied(link.destination))
                            PushCorner(link.destination);

                        return true;
                    }
                }
            }

            if (_cornerCount > 0 && start.y > end.y + BotBalance.Current.dropMinHeight)
                PushCorner(end);

            return _cornerCount > 0;
        }

        // Per-link "ignored until" times (failed pads); allocated once per graph.
        private float[] BlockedLinks(BotHeightGraph graph)
        {
            var count = graph.Links.Length;
            if (_linkBlockedUntil == null || _linkBlockedUntil.Length != count)
            {
                _linkBlockedUntil = new float[count];
                _padWindowStart = new float[count];
                _padAttempts = new byte[count];
            }

            return _linkBlockedUntil;
        }

        // B6: a pad link. The bot walks to the edge of the pad and jumps onto it (the next corner is the pad centre; the normal step jump
        // does it, a pad is at most 0.45 m high); PlayerMovement launches it. At most padMaxAttempts approaches per padAttemptWindow; after
        // that the link is ignored for padBlockSeconds (the route search skips it) and the bot plans without it.
        private bool TryPadRoute(int index, in HeightLink link, Vector3 start)
        {
            var b = BotBalance.Current;
            BlockedLinks(BotHeightGraph.Current);
            var fresh = _padActive != index || _lastNow - _padLastRoute > b.padFreshSeconds;
            if (fresh)
            {
                if (_lastNow - _padWindowStart[index] > b.padAttemptWindow)
                {
                    _padWindowStart[index] = _lastNow;
                    _padAttempts[index] = 0;
                }

                if (_padAttempts[index] >= b.padMaxAttempts)
                {
                    _linkBlockedUntil[index] = _lastNow + b.padBlockSeconds;
                    _padActive = -1;
                    return false;
                }

                _padAttempts[index]++;
                _padFlew = false;
            }

            if (!NavMesh.SamplePosition(link.origin, out var edge, b.padSampleRadius, Filter) || !NavMesh.CalculatePath(start, edge.position, Filter, _path)
                || _path.status != NavMeshPathStatus.PathComplete)
                return false;

            _cornerCount = _path.GetCornersNonAlloc(_corners);
            _cornerIndex = 0;
            if (_cornerCount == 0)
                return false;

            PushCorner(link.origin);
            _padActive = index;
            _padOrigin = link.origin;
            _padDestination = link.destination;
            _padLastRoute = _lastNow;
            return true;
        }

        /// <summary>The graph link the last cross-island route follows or needs (B6, for the debug view), or false.</summary>
        public bool TryGetRouteLink(out HeightLink link)
        {
            var graph = BotHeightGraph.Current;
            if (graph != null && _routeLink >= 0 && _routeLink < graph.Links.Length && (_hasPath || _hasNeeded))
            {
                link = graph.Links[_routeLink];
                return true;
            }

            link = default;
            return false;
        }

        // Adds a corner at the end of the route (replacing the last one when the buffer is full).
        private void PushCorner(Vector3 point)
        {
            if (_cornerCount < MaxCorners)
                _corners[_cornerCount++] = point;
            else
                _corners[MaxCorners - 1] = point;
        }

        // Another gnome or the camper standing where a drop would land.
        private bool LandingOccupied(Vector3 landing)
        {
            var count = Physics.OverlapSphereNonAlloc(landing + Vector3.up * 0.2f, BotBalance.Current.dropLandingRadius, _landingHits, _playersMask, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var other = _landingHits[i];
                if (other != null && !other.transform.IsChildOf(_body))
                    return true;
            }

            return false;
        }

        /// <summary>
        /// The last link the bot could not cross alone (B5.1), when it was asked recently: the coordinator then looks for a partner.
        /// <paramref name="now"/> is the simulation time.
        /// </summary>
        public bool TryGetNeededLink(float now, out HeightLink link, out int index)
        {
            link = _needed;
            index = _neededIndex;
            return _hasNeeded && now - _neededAt <= BotBalance.Current.linkNeedSeconds;
        }

        /// <summary>Forgets the link the bot needed help with.</summary>
        public void ClearNeededLink() => _hasNeeded = false;

        /// <summary>Agent type of the Gnomo NavMesh (valid when <see cref="AgentFound"/>).</summary>
        internal static int AgentTypeId => _agentTypeId;

        /// <summary>False until the Gnomo agent has been found.</summary>
        internal static bool AgentFound => _agentFound;

        private void Straight(Vector3 to)
        {
            _corners[0] = to;
            _cornerCount = 1;
            _cornerIndex = 0;
        }

        // Writes the intent that follows the route.
        private void Follow(float now, float dt, Vector3 position)
        {
            while (_cornerIndex < _cornerCount - 1 && Flat(_corners[_cornerIndex] - position).sqrMagnitude <= CornerRadius * CornerRadius)
                _cornerIndex++;

            var target = _corners[_cornerIndex];
            var toCorner = Flat(target - position);
            var desiredYaw = toCorner.sqrMagnitude > 0.0004f ? Mathf.Atan2(toCorner.x, toCorner.z) * Mathf.Rad2Deg : _yaw;
            desiredYaw += SeparationBias(position, desiredYaw);

            var move = new Vector2(0f, 1f);
            var recovering = _stuckSince >= 0f;
            var stuckT = recovering ? now - _stuckSince : 0f;
            if (recovering)
            {
                // Step 2: back off 0.5 s. Step 4: wiggle left and right for 1 s (after the sideways repath).
                if (stuckT >= 0.3f && stuckT < 0.8f)
                    move = new Vector2(0f, -1f);
                else if (stuckT >= 0.8f && stuckT < 1.8f)
                    move = new Vector2(Mathf.Sin((stuckT - 0.8f) * 12f) > 0f ? 1f : -1f, 0.6f);
            }

            _yaw = Mathf.MoveTowardsAngle(_yaw, desiredYaw, TurnSpeed * dt);
            // Large turns happen on the spot, so the bot does not slide sideways round corners.
            if (Mathf.Abs(Mathf.DeltaAngle(_yaw, desiredYaw)) > TurnInPlaceAngle && move.y > 0f)
                move = Vector2.zero;

            _intent.Move = move;
            _intent.Sprint = _wantsSprint && move.y > 0f;
            _intent.HasYaw = true;
            _intent.Yaw = _yaw;

            if (move.y > 0f && now >= _nextJump && NeedsStepJump(position, target, toCorner))
                RequestJump(now);
        }

        private void RequestJump(float now)
        {
            _intent.JumpRequested = true;
            _nextJump = now + JumpCooldown;
        }

        // Low furniture: the next corner is a little higher and close, or a short knee-high ray finds a ledge we can hop onto.
        private bool NeedsStepJump(Vector3 position, Vector3 corner, Vector3 flatToCorner)
        {
            var rise = corner.y - position.y;
            if (rise >= StepMinHeight && rise <= StepMaxHeight && flatToCorner.sqrMagnitude < 1f)
                return true;

            var forward = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
            var origin = position + Vector3.up * 0.12f;
            if (Physics.Raycast(origin, forward, out var hit, 0.5f, _environmentMask, QueryTriggerInteraction.Ignore))
            {
                var top = hit.point + forward * 0.05f + Vector3.up * (StepMaxHeight + 0.5f);
                if (Physics.Raycast(top, Vector3.down, out var ledge, StepMaxHeight + 0.5f - StepMinHeight, _environmentMask, QueryTriggerInteraction.Ignore))
                {
                    var height = ledge.point.y - position.y;
                    return height >= StepMinHeight && height <= StepMaxHeight;
                }
            }

            return false;
        }

        // A few degrees away from another gnome that is right in front, so the bot does not shove it.
        private float SeparationBias(Vector3 position, float yaw)
        {
            var forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var other = all[i];
                if (other == null || other == _character || other.Role != PlayerRole.Gnome || other.Runner != _character.Runner)
                    continue;

                var offset = Flat(other.transform.position - position);
                if (offset.sqrMagnitude > SeparationRadius * SeparationRadius || offset.sqrMagnitude < 0.0001f)
                    continue;

                if (Vector3.Dot(offset.normalized, forward) < 0.5f)
                    continue;

                // Turn away from the side the other gnome is on.
                return Vector3.Cross(forward, offset).y > 0f ? -25f : 25f;
            }

            return 0f;
        }

        private Status UpdateStuck(float now, Vector3 position)
        {
            var distance = Flat(_destination - position).magnitude;
            if (!_anchorValid || Flat(_destination - _anchorDestination).sqrMagnitude > RepathDistance * RepathDistance)
            {
                _anchorValid = true;
                _anchorDestination = _destination;
                _bestDistance = distance;
                _progressTime = now;
                _stuckSince = -1f;
                _stepJump = false;
                _stepRepath = false;
                return Status.Moving;
            }

            var gained = _bestDistance - distance;
            var needed = _stuckSince >= 0f ? RecoveryProgress : StuckProgress;
            if (gained >= needed)
            {
                _bestDistance = distance;
                _progressTime = now;
                _stuckSince = -1f;
                _stepJump = false;
                _stepRepath = false;
                return Status.Moving;
            }

            if (now - _progressTime < StuckWindow)
                return Status.Moving;

            if (_stuckSince < 0f)
            {
                _stuckSince = now;
                _stepJump = false;
                _stepRepath = false;
                StuckEvents++;
                if (Telemetry.Enabled)
                    Telemetry.Begin("bot_stuck", _character).Float("goal_dist", distance).Send();
            }

            var t = now - _stuckSince;
            if (!_stepJump)
            {
                // Step 1: jump.
                _stepJump = true;
                RequestJump(now);
            }

            if (!_stepRepath && t >= 0.8f)
            {
                // Step 3: new route to a goal moved 1 m to one side.
                _stepRepath = true;
                var forward = Quaternion.Euler(0f, _yaw, 0f) * Vector3.forward;
                var side = Vector3.Cross(Vector3.up, forward) * (_rng.Next(2) == 0 ? 1f : -1f);
                if (Repath(position, _destination + side))
                    _repathLock = now + 1.2f;
            }

            if (t >= GiveUpAfterStuck)
            {
                var result = now - _lastTeleport >= TeleportCooldown && TryLastResortTeleport(position);
                _anchorValid = false;
                _stuckSince = -1f;
                if (result)
                    _lastTeleport = now;

                return result ? Status.Moving : Status.GaveUp;
            }

            return Status.Moving;
        }

        // ---- Last-resort teleport (all conditions must hold) ----

        private bool TryLastResortTeleport(Vector3 position)
        {
            if (_movement == null || !_agentFound || !AllowTeleport)
                return false;

            if (IsSeenOrNearHuman(position))
                return false;

            var filter = Filter;
            var currentDistance = (_destination - position).magnitude;
            for (var i = 0; i < TeleportTries; i++)
            {
                var angle = (float)(_rng.NextDouble() * Mathf.PI * 2.0);
                var radius = 1f + (float)_rng.NextDouble() * (TeleportRadius - 1f);
                var candidate = position + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                if (!NavMesh.SamplePosition(candidate, out var hit, 1f, filter))
                    continue;

                if ((hit.position - position).magnitude > TeleportRadius)
                    continue;

                if (Mathf.Abs(hit.position.y - position.y) > TeleportMaxRise || (_destination - hit.position).magnitude < currentDistance)
                    continue;

                if (IsSeenOrNearHuman(hit.position))
                    continue;

                _movement.Teleport(hit.position, Quaternion.Euler(0f, _yaw, 0f));
                Teleports++;
                if (Telemetry.Enabled)
                    Telemetry.Begin("bot_teleport", _character).Float("dx", hit.position.x - position.x).Float("dz", hit.position.z - position.z).Send();

                _hasPath = false;
                return true;
            }

            return false;
        }

        // True when any human could see the point (inside the view cone and within 40 m) or is within 8 m of it.
        private bool IsSeenOrNearHuman(Vector3 point)
        {
            var all = PlayerCharacter.All;
            for (var i = 0; i < all.Count; i++)
            {
                var human = all[i];
                if (human == null || human == _character || human.IsBot || human.Runner != _character.Runner)
                    continue;

                var eye = human.transform.position + Vector3.up * 1f;
                var offset = point + Vector3.up * 0.3f - eye;
                var distance = offset.magnitude;
                if (distance <= TeleportSafeDistance)
                    return true;

                if (distance > SeenMaxDistance)
                    continue;

                // A frozen (watching a fixed spot) or disguised human may be looking anywhere: no cone for them. Only replicated
                // state counts here: PlayerMovement.IsFrozen is local to its owner and always false on the master's proxy.
                var anywhere = false;
                if (human.TryGetComponent<BetterTogether.Gaze.Petrifiable>(out var stone) && stone.IsStone)
                    anywhere = true;
                else if (human.TryGetComponent<GnomeStack>(out var stack) && stack.IsTowerFrozen)
                    anywhere = true;
                else if (human.TryGetComponent<BetterTogether.Interaction.GnomeCapture>(out var capture) && capture.IsCaptured)
                    anywhere = true;
                else if (human.TryGetComponent<GardenDisguise>(out var disguise) && disguise.IsDisguised)
                    anywhere = true;

                if (anywhere)
                    return true;

                // Horizontal angle only: the replicated pitch is not published for plain walking.
                var flatOffset = Flat(offset);
                var flatView = Flat(human.transform.forward);
                if (flatOffset.sqrMagnitude < 0.0001f || Vector3.Angle(flatView, flatOffset) <= SeenHalfAngle)
                    return true;
            }

            return false;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }
    }
}
