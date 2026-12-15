// V2 cooperative moves, end to end over Fusion Shared: three NetworkRunners in one process join Scenes/V2/AlturasRed, the match
// starts, and two gnomes owned by different peers (1) boost, (2) climb into a tower and throw, (3) land on a puffball. Every
// launch must happen on the launched gnome's own peer and be seen by the others. Game types are reached by reflection, like
// SmokeMultiPeerTests (an asmdef cannot reference Assembly-CSharp).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using Fusion;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Assert = NUnit.Framework.Assert;

namespace BetterTogether.Tests
{
    public class AlturasCoopTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/V2/AlturasRed.unity";
        private const float StepTimeout = 40f;
        private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;

        private static readonly HashSet<ShutdownReason> NetworkReasons = new()
        {
            ShutdownReason.PhotonCloudTimeout, ShutdownReason.ConnectionTimeout, ShutdownReason.ConnectionRefused,
            ShutdownReason.OperationTimeout, ShutdownReason.MaxCcuReached, ShutdownReason.InvalidRegion,
        };

        private readonly List<NetworkRunner> _runners = new();
        private readonly List<Task> _shutdowns = new();
        private NetworkProjectConfig _config;
        private NetworkProjectConfig.PeerModes _previousPeerMode;
        private bool _previousIgnore;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            var deadline = Time.realtimeSinceStartup + 10f;
            foreach (var shutdown in _shutdowns)
                while (!shutdown.IsCompleted && Time.realtimeSinceStartup < deadline)
                    yield return null;
            _shutdowns.Clear();
            _runners.Clear();
            if (_config != null)
                _config.PeerMode = _previousPeerMode;
            LogAssert.ignoreFailingMessages = _previousIgnore;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Gnomes_Boost_Throw_AndBounce_AcrossPeers()
        {
            _config = NetworkProjectConfig.Global;
            _previousPeerMode = _config.PeerMode;
            _previousIgnore = LogAssert.ignoreFailingMessages;
            _config.PeerMode = NetworkProjectConfig.PeerModes.Multiple;
            LogAssert.ignoreFailingMessages = true;

            try
            {
                var room = "ALTURAS" + Guid.NewGuid().ToString("N");
                for (var i = 0; i < 3; i++)
                {
                    var runner = CreateRunner("AlturasPeer" + i);
                    _runners.Add(runner);
                    var start = runner.StartGame(MakeArgs(runner, room));
                    var deadline = Time.realtimeSinceStartup + StepTimeout;
                    while (!start.IsCompleted && Time.realtimeSinceStartup < deadline)
                        yield return null;
                    if (!start.IsCompleted)
                        Assert.Ignore("No network: the session did not start in time.");
                    if (start.IsFaulted || !start.Result.Ok)
                    {
                        var reason = start.IsFaulted ? ShutdownReason.Error : start.Result.ShutdownReason;
                        if (NetworkReasons.Contains(reason))
                            Assert.Ignore($"No network: {reason}.");
                        Assert.Fail($"Session failed to start: {reason}");
                    }
                }

                // Start the match (repeat the request until the authority sees everyone), then wait for the role respawn.
                var nextAsk = 0f;
                yield return WaitUntil(() =>
                {
                    if (Time.realtimeSinceStartup >= nextAsk)
                    {
                        foreach (var r in _runners)
                            if (!MatchPlaying(r))
                                Call(Manager(r), "StartMatch");
                        nextAsk = Time.realtimeSinceStartup + 1f;
                    }

                    return _runners.TrueForAll(MatchPlaying);
                }, "the match to reach Playing on every peer");

                (NetworkRunner runner, NetworkBehaviour assist) a = default, b = default;
                yield return WaitUntil(() =>
                {
                    var gnomes = new List<(NetworkRunner, NetworkBehaviour)>();
                    foreach (var r in _runners)
                    {
                        var own = OwnAssist(r);
                        if (own != null)
                            gnomes.Add((r, own));
                    }

                    if (gnomes.Count < 2)
                        return false;
                    a = gnomes[0];
                    b = gnomes[1];
                    return true;
                }, "two peers to play a gnome");
                yield return new WaitForSeconds(1.5f);

                // B's height is sampled after every simulated tick on B's own peer: an editor hitch runs several ticks in one
                // frame (gaps of 200-300 ms here), so per-frame sampling can skip the apex and report a flight lower than it was.
                var peak = b.runner.gameObject.AddComponent<TickPeak>();
                peak.Target = b.assist.transform;
                b.runner.AddGlobal(peak);

                // ---- 1. Boost: A pushes B up.
                yield return PlaceSideBySide(a, b, new Vector3(-6f, 0.1f, -6.5f));
                var bOnA = Same(a.runner, b.assist);
                Assert.IsNotNull(bOnA, "B must exist on A's peer.");
                if (!(bool)Call(a.assist, "TestBoost", bOnA))
                {
                    string Describe(NetworkBehaviour g)
                    {
                        var m = g.GetComponent(GameType("BetterTogether.Player.PlayerMovement"));
                        var st = g.GetComponent(GameType("BetterTogether.Player.GnomeStack"));
                        return $"{g.transform.position} airborne={Prop(m, "IsAirborne")} stunned={Prop(m, "IsStunned")} frozen={Prop(m, "IsFrozen")} captured={Prop(m, "IsCaptured")} riding={Prop(st, "IsRiding")}";
                    }

                    Assert.Fail($"A could not boost B. A: {Describe(a.assist)} | B on A: {Describe(bOnA)} | B own: {Describe(b.assist)} | playing={MatchPlaying(a.runner)}");
                }
                var framePeak = 0f;
                var boostPeakSeenByA = 0f;
                var trace = new System.Text.StringBuilder();
                var t0 = Time.realtimeSinceStartup;
                peak.Restart();
                // Up to 6 s: three heavy scenes in one process delay what the helper's peer receives (not the case in a real match).
                yield return Track(6f, () =>
                {
                    trace.Append($"{Time.realtimeSinceStartup - t0:0.00}:{b.assist.transform.position.y:0.00} ");
                    framePeak = Mathf.Max(framePeak, b.assist.transform.position.y);
                    boostPeakSeenByA = Mathf.Max(boostPeakSeenByA, bOnA.transform.position.y);
                });
                var boostPeak = peak.Peak;
                Debug.Log($"[AlturasCoopTests] boost peak {boostPeak:0.00} per tick over {peak.Ticks} ticks (per frame {framePeak:0.00}, seen by A {boostPeakSeenByA:0.00})");
                Debug.Log($"[AlturasCoopTests] boost trace (tick {b.runner.DeltaTime:0.000}s) start {b.assist.transform.position}: {trace}");
                Assert.That(boostPeak, Is.GreaterThan(1.15f), "Boosted gnome did not reach the 1.2 m design height on its own peer.");
                Assert.That(boostPeakSeenByA, Is.GreaterThan(0.8f), "The helper's peer did not see the boost.");

                // ---- 2. Tower and throw: B climbs A, A throws B.
                yield return PlaceSideBySide(a, b, new Vector3(-6f, 0.1f, -6.5f));
                var aOnB = Same(b.runner, a.assist);
                var stackB = b.assist.GetComponent(GameType("BetterTogether.Player.GnomeStack"));
                var stackAOnB = aOnB.GetComponent(GameType("BetterTogether.Player.GnomeStack"));
                Assert.IsTrue((bool)Call(stackB, "TestClimbOnto", stackAOnB), "B could not climb onto A.");
                var stackA = a.assist.GetComponent(GameType("BetterTogether.Player.GnomeStack"));
                yield return WaitUntil(() => Prop(stackA, "Rider") != null, "A's peer to see B riding");
                var start2 = b.assist.transform.position;
                Call(stackA, "ThrowRider", Vector3.forward);
                peak.Restart();
                yield return Track(2.2f, () => { });
                var throwPeak = peak.Peak;
                var travelled = Vector3.ProjectOnPlane(b.assist.transform.position - start2, Vector3.up).magnitude;
                Debug.Log($"[AlturasCoopTests] throw peak {throwPeak:0.00}, travelled {travelled:0.00} m, riding {Prop(stackB, "IsRiding")}");
                Assert.IsFalse((bool)Prop(stackB, "IsRiding"), "Thrown gnome is still riding.");
                Assert.That(throwPeak, Is.GreaterThan(2.0f), "Thrown gnome did not fly high.");
                Assert.That(travelled, Is.GreaterThan(3.4f), "Thrown gnome did not travel the ~4 m of the design.");

                // ---- 3. Puffball: B drops on it and bounces.
                Teleport(b.assist, new Vector3(-3f, 1.6f, -6f));
                yield return new WaitForSeconds(0.5f);
                peak.Restart();
                yield return Track(1.5f, () => { });
                var bouncePeak = peak.Peak;
                Debug.Log($"[AlturasCoopTests] puffball peak {bouncePeak:0.00}");
                Assert.That(bouncePeak, Is.GreaterThan(1.0f), "Landing on the puffball did not launch the gnome.");
            }
            finally
            {
                foreach (var runner in _runners)
                    if (runner != null && _shutdowns.Count < _runners.Count)
                        _shutdowns.Add(runner.Shutdown());
            }
        }

        // ------------------------------------------------------------------ helpers

        // Highest Y of Target after each simulated tick of the runner it is registered on (the target's own peer, which
        // moves it in FixedUpdateNetwork). Independent of the editor frame rate.
        private sealed class TickPeak : SimulationBehaviour, IAfterTick
        {
            public Transform Target;
            public float Peak { get; private set; }
            public int Ticks { get; private set; }

            public void Restart()
            {
                Peak = Target != null ? Target.position.y : float.MinValue;
                Ticks = 0;
            }

            public void AfterTick()
            {
                if (Target == null)
                    return;
                Ticks++;
                Peak = Mathf.Max(Peak, Target.position.y);
            }
        }

        private IEnumerator PlaceSideBySide((NetworkRunner runner, NetworkBehaviour assist) a, (NetworkRunner runner, NetworkBehaviour assist) b, Vector3 at)
        {
            Teleport(a.assist, at);
            Teleport(b.assist, at + Vector3.right * 0.6f);
            // Wait until each peer sees the other where it really is: with three heavy scenes in one process, replication of the
            // teleport can take several seconds, and a fixed wait made the boost fail on stale positions.
            var aOnB = Same(b.runner, a.assist);
            var bOnA = Same(a.runner, b.assist);
            var deadline = Time.realtimeSinceStartup + 20f;
            while (Time.realtimeSinceStartup < deadline &&
                   (Vector3.Distance(aOnB.transform.position, a.assist.transform.position) > 0.15f ||
                    Vector3.Distance(bOnA.transform.position, b.assist.transform.position) > 0.15f))
                yield return null;
            yield return new WaitForSeconds(0.5f);
        }

        // Each peer only moves its own gnome (PlayerMovement.Teleport works on the state authority).
        private static void Teleport(NetworkBehaviour assist, Vector3 position)
        {
            var movement = assist.GetComponent(GameType("BetterTogether.Player.PlayerMovement"));
            Call(movement, "Teleport", position, Quaternion.identity);
        }

        private static IEnumerator Track(float seconds, Action sample)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                sample();
                yield return null;
            }
        }

        private static IEnumerator WaitUntil(Func<bool> condition, string what)
        {
            var deadline = Time.realtimeSinceStartup + StepTimeout;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail($"Timed out waiting for {what}.");
                yield return null;
            }
        }

        private static NetworkRunner CreateRunner(string name)
        {
            var go = new GameObject(name);
            UnityEngine.Object.DontDestroyOnLoad(go);
            var runner = go.AddComponent<NetworkRunner>();
            runner.ProvideInput = true;
            go.AddComponent(GameType("BetterTogether.Networking.PathSceneManager"));
            go.AddComponent(GameType("Photon.Voice.Fusion.FusionVoiceClient"));
            return runner;
        }

        private static StartGameArgs MakeArgs(NetworkRunner runner, string room)
        {
            var scenes = new NetworkSceneInfo();
            scenes.AddSceneRef(SceneRef.FromPath(ScenePath), LoadSceneMode.Additive);
            return new StartGameArgs
            {
                GameMode = GameMode.Shared,
                SessionName = room,
                PlayerCount = 8,
                Scene = scenes,
                SceneManager = (INetworkSceneManager)runner.GetComponent(GameType("BetterTogether.Networking.PathSceneManager")),
            };
        }

        private static List<NetworkBehaviour> OfRunner(NetworkRunner runner, string typeName)
        {
            var result = new List<NetworkBehaviour>();
            foreach (var found in UnityEngine.Object.FindObjectsByType(GameType(typeName), FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var behaviour = (NetworkBehaviour)found;
                if (behaviour.Runner == runner && behaviour.Object != null && behaviour.Object.IsValid)
                    result.Add(behaviour);
            }

            return result;
        }

        private static NetworkBehaviour OwnAssist(NetworkRunner runner)
        {
            foreach (var assist in OfRunner(runner, "BetterTogether.Player.GnomeAssist"))
                if (assist.Object.StateAuthority == runner.LocalPlayer)
                    return assist;
            return null;
        }

        private static NetworkBehaviour Same(NetworkRunner runner, NetworkBehaviour behaviour) =>
            runner.TryFindObject(behaviour.Object.Id, out var obj) ? obj.GetComponent(behaviour.GetType()) as NetworkBehaviour : null;

        private static NetworkBehaviour Manager(NetworkRunner runner)
        {
            var found = OfRunner(runner, "BetterTogether.Match.MatchManager");
            return found.Count > 0 ? found[0] : null;
        }

        private static bool MatchPlaying(NetworkRunner runner)
        {
            var manager = Manager(runner);
            return manager != null && string.Equals(Prop(manager, "Phase").ToString(), "Playing", StringComparison.Ordinal);
        }

        private static object Call(object target, string name, params object[] args)
        {
            if (target == null)
                return null;
            foreach (var method in target.GetType().GetMethods(Any))
                if (method.Name == name && method.GetParameters().Length == args.Length)
                    return method.Invoke(target, args);
            throw new MissingMethodException(target.GetType().Name, name);
        }

        private static object Prop(object target, string name) =>
            (target.GetType().GetProperty(name, Any) ?? throw new MissingMemberException(target.GetType().Name, name)).GetValue(target);

        private static readonly Dictionary<string, Type> Types = new();

        private static Type GameType(string fullName)
        {
            if (Types.TryGetValue(fullName, out var cached))
                return cached;
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(fullName);
                if (type == null)
                    continue;
                Types[fullName] = type;
                return type;
            }

            throw new InvalidOperationException($"Game type {fullName} not found.");
        }
    }
}
