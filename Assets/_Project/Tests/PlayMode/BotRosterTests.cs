// B0.3 bot roster over Fusion Shared: NetworkRunners in one process join Scenes/V2/AlturasRed and the master fills the gnome seats with
// bots. (1) one peer gets its bots with seats and names, (2) when the master closes the other peer inherits every bot, (3) a human
// joining the lobby takes a bot's seat. Needs GameManager.prefab's MatchManager._botGnomePrefab (menu GnoMore/V2/Bots/Crear prefab
// GnomeBot); without it, or without network, the tests are ignored. Fill With Bots is switched on by reflection, never saved.
// Game types are reached by reflection, like AlturasCoopTests (an asmdef cannot reference Assembly-CSharp).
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
    public class BotRosterTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/V2/AlturasRed.unity";
        private const float StepTimeout = 40f;
        private const int GnomeTarget = 3;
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
        private string _room;
        // ignoreFailingMessages hides Photon noise, but errors thrown from our own code (BetterTogether.*) must still fail the test.
        private readonly List<string> _ownErrors = new();

        private void OnLog(string message, string stackTrace, UnityEngine.LogType type)
        {
            if (type == UnityEngine.LogType.Log || type == UnityEngine.LogType.Warning)
                return;
            if ((stackTrace != null && stackTrace.Contains("BetterTogether.")) || (message != null && message.Contains("BetterTogether.")))
                _ownErrors.Add($"{type}: {message} | {stackTrace}");
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            _config = NetworkProjectConfig.Global;
            _previousPeerMode = _config.PeerMode;
            _previousIgnore = LogAssert.ignoreFailingMessages;
            _config.PeerMode = NetworkProjectConfig.PeerModes.Multiple;
            LogAssert.ignoreFailingMessages = true;
            _ownErrors.Clear();
            Application.logMessageReceived += OnLog;
            _room = "BOTS" + Guid.NewGuid().ToString("N");
            yield break;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var runner in _runners)
                if (runner != null)
                    _shutdowns.Add(runner.Shutdown());
            var deadline = Time.realtimeSinceStartup + 10f;
            foreach (var shutdown in _shutdowns)
                while (!shutdown.IsCompleted && Time.realtimeSinceStartup < deadline)
                    yield return null;
            _shutdowns.Clear();
            _runners.Clear();
            // Photon Voice's follow client leaves its own room a moment after the runner shut down and may log a harmless
            // "LeaveRoom not allowed" error: keep ignoring Photon noise until it settles.
            var settle = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < settle)
                yield return null;
            if (_config != null)
                _config.PeerMode = _previousPeerMode;
            LogAssert.ignoreFailingMessages = _previousIgnore;
            Application.logMessageReceived -= OnLog;
            Assert.IsEmpty(_ownErrors, "Errors or exceptions from game code were logged: " + string.Join(" || ", _ownErrors));
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator OnePeer_WithFill_GetsMissingBotsWithSeatsAndNames()
        {
            yield return StartPeer();
            var runner = _runners[0];
            var expected = Expected(1, runner);
            yield return WaitUntil(() => Bots(runner).Count == expected, $"{expected} bots");

            var seats = new HashSet<int>();
            var names = new HashSet<string>();
            foreach (var bot in Bots(runner))
            {
                Assert.IsTrue((bool)Prop(bot, "IsBot"));
                Assert.IsFalse((bool)Prop(bot, "IsLocalHuman"), "A bot must never be a local human.");
                seats.Add(Convert.ToInt32(Prop(bot, "BotSeat")));
                names.Add((string)Prop(bot, "DisplayName"));
            }

            Assert.AreEqual(expected, seats.Count, "Seats must be distinct.");
            for (var seat = 1; seat <= expected; seat++)
                Assert.IsTrue(seats.Contains(seat), $"Seat {seat} missing.");
            var all = new[] { "Ramón", "Tina", "Pipo" };
            for (var i = 0; i < expected; i++)
                Assert.IsTrue(names.Contains(all[i]), $"Bot name {all[i]} missing, got {string.Join(",", names)}.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator MasterLeaves_OtherPeerInheritsEveryBot()
        {
            yield return StartPeer();
            yield return StartPeer();
            NetworkRunner master = null;
            NetworkRunner other = null;
            yield return WaitUntil(() =>
            {
                foreach (var r in _runners)
                {
                    var manager = Manager(r);
                    if (manager == null)
                        return false;
                    if ((bool)Prop(manager, "HasStateAuthority"))
                        master = r;
                    else
                        other = r;
                }

                return master != null && other != null;
            }, "a master and a second peer");

            var before = Expected(2, master);
            yield return WaitUntil(() => Bots(other).Count == before, $"{before} bots on the second peer");
            var ids = new HashSet<NetworkId>();
            foreach (var bot in Bots(other))
                ids.Add(((NetworkBehaviour)bot).Object.Id);

            _runners.Remove(master);
            _shutdowns.Add(master.Shutdown());

            // Alone, the survivor's lobby needs one more bot to reach the target: the old ones stay and a new one joins.
            var after = Expected(1, other);
            yield return WaitUntil(() =>
            {
                var bots = Bots(other);
                if (bots.Count != after)
                    return false;
                foreach (var bot in bots)
                    if (!((NetworkBehaviour)bot).HasStateAuthority)
                        return false;
                return true;
            }, "the second peer to own every bot");

            var kept = 0;
            foreach (var bot in Bots(other))
            {
                Assert.IsTrue((bool)Prop(bot, "IsBot"), "Still a bot after the migration.");
                Assert.IsFalse((bool)Prop(bot, "IsLocalHuman"), "Never a local human.");
                if (ids.Contains(((NetworkBehaviour)bot).Object.Id))
                    kept++;
            }

            Assert.AreEqual(before, kept, "Every bot from before the migration must survive it.");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator HumanJoinsLobby_TakesABotSeat()
        {
            yield return StartPeer();
            yield return StartPeer();
            var first = _runners[0];
            var withTwo = Expected(2, first);
            yield return WaitUntil(() => Bots(first).Count == withTwo, $"{withTwo} bots with two players");

            yield return StartPeer();
            var withThree = Expected(3, first);
            Assert.Less(withThree, withTwo, "A third human must free a seat (check the scene's Bot Camper setting).");
            yield return WaitUntil(() => Bots(first).Count == withThree, $"{withThree} bots with three players");
        }

        // Bots that should exist with this many humans in the lobby (the camper is a human unless a bot plays it).
        private static int Expected(int humans, NetworkRunner runner)
        {
            var botCamper = (bool)Prop(Manager(runner), "HasBotCamper");
            var humanGnomes = Math.Max(0, humans - (botCamper ? 0 : 1));
            return Math.Clamp(GnomeTarget - humanGnomes, 0, 3);
        }

        private IEnumerator StartPeer()
        {
            var runner = CreateRunner("BotPeer" + _runners.Count);
            _runners.Add(runner);
            var start = runner.StartGame(MakeArgs(runner, _room));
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

            yield return WaitUntil(() => Manager(runner) != null, "the MatchManager to spawn");
            var manager = Manager(runner);
            var prefab = manager.GetType().GetField("_botGnomePrefab", Any).GetValue(manager);
            if (prefab == null || (prefab is UnityEngine.Object o && o == null))
                Assert.Ignore("MatchManager._botGnomePrefab is not assigned: run GnoMore/V2/Bots/Crear prefab GnomeBot first.");

            // In memory only: every peer's own copy of the manager, so whoever becomes master keeps filling.
            manager.GetType().GetField("_fillWithBots", Any).SetValue(manager, true);
        }

        private static List<NetworkBehaviour> Bots(NetworkRunner runner)
        {
            var bots = new List<NetworkBehaviour>();
            foreach (var character in OfRunner(runner, "BetterTogether.Player.PlayerCharacter"))
                if ((bool)Prop(character, "IsBot"))
                    bots.Add(character);
            return bots;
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

        private static NetworkBehaviour Manager(NetworkRunner runner)
        {
            var found = OfRunner(runner, "BetterTogether.Match.MatchManager");
            return found.Count > 0 ? found[0] : null;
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
