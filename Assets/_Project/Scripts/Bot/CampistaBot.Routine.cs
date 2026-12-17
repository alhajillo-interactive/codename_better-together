using BetterTogether.Localization;
using BetterTogether.Player;
using BetterTogether.Repair;
using Fusion;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>What the camper says about his routine (the bark over his head, Docs/propuesta-flujo-campista.md §3).</summary>
    public enum CampistaLinea : byte
    {
        Ninguna,
        Motor,
        Aceite,
        Herramientas,
        Buscando,
        Encontradas,
        Uf,
        Reparar,
        AlCarro,
        Arrancar,
        QuienLanzo,
        MiMiel,
        ComoMiel,
    }

    /// <summary>
    /// The pace of the camper's repair (Docs/propuesta-flujo-campista.md §3): he never goes straight and fast. Before each new step he
    /// stops, faces where he goes and says it (anticipation); with the engine in his arms he stops every few metres to catch his
    /// breath; and he does not know where the tool box is: he searches the hiding places of <see cref="Repair.CarRepair"/> in his own
    /// order, looking around at each, until he sees it. These pauses are the gnomes' windows.
    /// Master only for the simulation (local state, rebuilt from scratch by a new master: he re-anticipates and searches again).
    /// Replicated: only the line he says and a sequence (<see cref="NetLine"/>), shown as the bark by every peer, late joiners
    /// included. A gnome leaving changes nothing.
    /// </summary>
    public partial class CampistaBot
    {
        [Header("Routine pace")]
        [Tooltip("Seconds he stops before each new step of the repair, facing where he goes and saying it (the gnomes read it).")]
        [SerializeField, Min(0f)] private float _anticipateSeconds = 1.2f;
        [Tooltip("Metres he walks with the engine in his arms before he stops to catch his breath.")]
        [SerializeField, Min(0.5f)] private float _restEvery = 5f;
        [Tooltip("Seconds of each breather with the engine.")]
        [SerializeField, Min(0f)] private float _restSeconds = 1.2f;
        [Tooltip("Walking speed while he looks for the tool box (m/s).")]
        [SerializeField, Min(0.1f)] private float _searchSpeed = 1.6f;
        [Tooltip("Seconds he searches each hiding place, looking around.")]
        [SerializeField, Min(0f)] private float _searchSeconds = 2.5f;
        [Tooltip("Metres at which he notices the tool box (walking past it or searching its hiding place).")]
        [SerializeField, Min(0.5f)] private float _toolsNoticeRadius = 3f;
        [Tooltip("Seconds he may take to reach a hiding place before he gives up on it and tries the next one.")]
        [SerializeField, Min(1f)] private float _searchLegTimeout = 20f;
        [Tooltip("Degrees he turns to each side while he looks around a hiding place.")]
        [SerializeField, Range(0f, 120f)] private float _lookAroundDegrees = 60f;
        [Tooltip("Metres from a spot's ground point at which he counts as arrived and starts the hold.")]
        [SerializeField, Min(0.2f)] private float _standArrive = 0.7f;
        [Tooltip("Share of the distance his speed should cover that counts as progress (below it, for a while, he is stuck and steps aside).")]
        [SerializeField, Range(0.1f, 0.9f)] private float _stuckProgress = 0.35f;
        [Tooltip("Seconds without getting closer to a spot's ground point after which he uses the spot from where he is (if it is in reach).")]
        [SerializeField, Min(0.2f)] private float _approachPatience = 1.2f;

        [Networked] private CampistaLinea NetLine { get; set; }
        [Networked] private byte NetLineSeq { get; set; }

        // Master only.
        private CampistaLinea _task;
        private float _anticipateUntil;
        private float _restUntil;
        private float _heavyWalked;
        private bool _restSaid;
        private bool _toolsKnown;
        private bool _searchShuffled;
        private int _searchIndex;
        private float _searchUntil = -1f;
        private float _searchLegStart = -1f;
        private Quaternion _searchFacing;
        private readonly int[] _searchOrder = new int[8];
        // Every peer: the line shown last.
        private byte _shownLineSeq;

        private bool Resting => Time.time < _restUntil;

        // Master only: how close he got to the ground point he walks to, and since when he has not got closer.
        private Vector3 _approachTarget;
        private float _approachBest;
        private float _approachSince;

        /// <summary>Authority: true while he still gets closer to <paramref name="target"/> (false after a while without progress).</summary>
        private bool Approaching(Vector3 target)
        {
            var offset = target - transform.position;
            offset.y = 0f;
            var distance = offset.magnitude;
            if ((target - _approachTarget).sqrMagnitude > 0.25f || distance < _approachBest - 0.1f)
            {
                _approachTarget = target;
                _approachBest = distance;
                _approachSince = Time.time;
                return true;
            }

            return Time.time - _approachSince < _approachPatience;
        }

        // Authority: a new routine (a match reset).
        private void ResetRoutine()
        {
            _task = CampistaLinea.Ninguna;
            _anticipateUntil = 0f;
            _restUntil = 0f;
            _heavyWalked = 0f;
            _restSaid = false;
            ResetSearch();
            ResetHoney();
        }

        private void ResetSearch()
        {
            _toolsKnown = false;
            _searchShuffled = false;
            _searchIndex = 0;
            _searchUntil = -1f;
            _searchLegStart = -1f;
        }

        // Authority: the bark line, replicated (every peer shows it from the sequence).
        private void Say(CampistaLinea line)
        {
            NetLine = line;
            NetLineSeq++;
        }

        /// <summary>Authority: true while he stops before a new step of the repair, facing <paramref name="target"/> and saying it.</summary>
        private bool Anticipate(CampistaLinea task, Vector3 target)
        {
            if (task != _task)
            {
                _task = task;
                _anticipateUntil = Time.time + _anticipateSeconds;
                CancelPerform();
                Say(task);
            }

            if (Time.time >= _anticipateUntil)
                return false;

            Stop();
            Face(target);
            return true;
        }

        /// <summary>
        /// Authority, from <see cref="Move"/>: counts the metres walked with the engine and starts a breather every <see cref="_restEvery"/>.
        /// True while he rests (he does not walk).
        /// </summary>
        private bool TickRest(float walkedThisTick)
        {
            if (Resting)
                return true;

            if (_restSaid)
            {
                // The breather is over: back to what he was doing.
                _restSaid = false;
                Say(_task);
            }

            if (!IsHeavy(_held))
            {
                _heavyWalked = 0f;
                return false;
            }

            _heavyWalked += walkedThisTick;
            if (_heavyWalked < _restEvery)
                return false;

            _heavyWalked = 0f;
            _restUntil = Time.time + _restSeconds;
            _restSaid = true;
            Say(CampistaLinea.Uf);
            return true;
        }

        /// <summary>
        /// Authority, in the repair step: true once he knows where the tool box is. Until then he walks from hiding place to hiding
        /// place in a shuffled order and looks around each one; he notices the box when he comes near it. Having searched them all he
        /// remembers where he left it (no dead end).
        /// </summary>
        private bool FindTools()
        {
            var tools = _repair.ToolsItem;
            if (_toolsKnown || tools == null || tools.IsHeld)
                return true;

            if (Near(tools.transform.position, _toolsNoticeRadius))
                return Found();

            var count = _repair.ToolSpotCount;
            if (!_searchShuffled)
                Shuffle(count);

            if (_searchIndex >= count)
                return Found();

            var spot = _repair.ToolSpot(_searchOrder[_searchIndex]);
            if (_searchUntil < 0f)
            {
                if (_searchLegStart < 0f)
                {
                    _searchLegStart = Time.time;
                    Say(CampistaLinea.Herramientas);
                }

                GoTo(spot, _searchSpeed);
                var timedOut = Time.time - _searchLegStart > _searchLegTimeout;
                if (!Near(spot, 1.2f) && !timedOut)
                    return false;

                _searchUntil = Time.time + _searchSeconds;
                _searchFacing = transform.rotation;
                Say(CampistaLinea.Buscando);
            }

            Stop();
            if (Time.time < _searchUntil)
            {
                // Looks to one side, then the other: the gnomes see him search.
                var phase = Mathf.Sin((_searchUntil - Time.time) / Mathf.Max(0.1f, _searchSeconds) * Mathf.PI * 2f);
                var look = _searchFacing * Quaternion.Euler(0f, phase * _lookAroundDegrees, 0f);
                transform.rotation = Quaternion.RotateTowards(transform.rotation, look, _turnSpeed * Runner.DeltaTime);
                return false;
            }

            _searchUntil = -1f;
            _searchLegStart = -1f;
            _searchIndex++;
            return false;
        }

        private bool Found()
        {
            if (!_toolsKnown)
            {
                _toolsKnown = true;
                Say(CampistaLinea.Encontradas);
            }

            return true;
        }

        // A new random order of the hiding places (no allocation: a fixed buffer).
        private void Shuffle(int count)
        {
            _searchShuffled = true;
            for (var i = 0; i < count; i++)
                _searchOrder[i] = i;
            for (var i = count - 1; i > 0; i--)
            {
                var j = Random.Range(0, i + 1);
                (_searchOrder[i], _searchOrder[j]) = (_searchOrder[j], _searchOrder[i]);
            }
        }

        // ---- The honey breakfast (CarRepair.HoneyStage): his own honey, which the gnomes must take from him ----

        [Header("Honey breakfast")]
        [Tooltip("The bot camper takes the honey from the hive for his breakfast once the engine is on the bench, leaves it on the bench and eats it just before the repair (then no honey trap in act 1).")]
        [SerializeField] private bool _honeyBreakfast = true;
        [Tooltip("Seconds he eats his honey, standing at the bench (the gnomes' last chance).")]
        [SerializeField, Min(0f)] private float _eatHoneySeconds = 3f;

        // Master only: when he started going for the honey, and whether he gave up on it this match.
        private float _honeySince = -1f;
        private bool _honeyGaveUp;

        private void ResetHoney()
        {
            _honeySince = -1f;
            _honeyGaveUp = false;
        }

        /// <summary>
        /// Authority, at the start of the repair step: true while he goes for his honey on the hive and leaves it on the bench. He does
        /// it once, only while the honey is free on its hive (a gnome holding it, or the honey already on the engine, and he goes on).
        /// </summary>
        private bool FetchHoney()
        {
            var honey = _repair.GetIngredient(TrapKind.Honey);
            if (!_honeyBreakfast || _honeyGaveUp || honey == null || _repair.HoneyState != HoneyStage.AtHive)
                return false;

            if (_held == honey)
            {
                var stand = _repair.Bench.StandPosition;
                GoTo(stand, _walkSpeed);
                if (_movingNow && !Near(stand, _standArrive) && Approaching(stand))
                    return true;

                Face(_repair.HoneyRestPoint);
                if (Perform(_useSeconds, CampistaAccion.Dejar) && _repair.BotKeepHoney(honey))
                    _held = null;
                return true;
            }

            if (honey.IsHeld || honey.Inert || !_repair.WindowOpen(TrapKind.Honey))
                return false;

            if (_honeySince < 0f)
                _honeySince = Time.time;
            else if (Time.time - _honeySince > _stepTimeout * 2f)
            {
                // Out of reach (or the route fails): no breakfast this match.
                _honeyGaveUp = true;
                return false;
            }

            if (!Anticipate(CampistaLinea.MiMiel, honey.transform.position))
            {
                KeepOnly(honey);
                Take(honey);
            }

            return true;
        }

        /// <summary>
        /// Authority, right before the repair: true while he eats the honey he left on the bench. Once eaten, the honey trap is over
        /// for act 1. If a gnome took it, he goes on with the repair.
        /// </summary>
        private bool EatHoney()
        {
            var honey = _repair.GetIngredient(TrapKind.Honey);
            if (honey == null || _repair.HoneyState != HoneyStage.Kept || honey.IsHeld || honey.Inert)
                return false;

            if (_held != null)
            {
                DropHeld();
                return true;
            }

            var reach = _reach + _takeSlack;
            if (!Near(honey.transform.position, reach))
            {
                GoTo(honey.transform.position, _walkSpeed);
                return true;
            }

            if (Anticipate(CampistaLinea.ComoMiel, honey.transform.position))
                return true;

            Face(honey.transform.position);
            if (Perform(_eatHoneySeconds, CampistaAccion.Agarrar))
                _repair.BotEatHoney(transform.position, reach);
            return true;
        }

        // Every peer, from Render: a new line is shown when its sequence changes.
        private bool LineChanged()
        {
            if (NetLineSeq == _shownLineSeq)
                return false;

            _shownLineSeq = NetLineSeq;
            return true;
        }

        private static string LineText(CampistaLinea line) => line switch
        {
            CampistaLinea.Motor => Loc.T("campistabot.motor"),
            CampistaLinea.Aceite => Loc.T("campistabot.aceite"),
            CampistaLinea.Herramientas => Loc.T("campistabot.herramientas"),
            CampistaLinea.Buscando => Loc.T("campistabot.buscando"),
            CampistaLinea.Encontradas => Loc.T("campistabot.encontradas"),
            CampistaLinea.Uf => Loc.T("campistabot.uf"),
            CampistaLinea.Reparar => Loc.T("campistabot.reparar"),
            CampistaLinea.AlCarro => Loc.T("campistabot.al_carro"),
            CampistaLinea.Arrancar => Loc.T("campistabot.arrancar"),
            CampistaLinea.QuienLanzo => Loc.T("campistabot.quien_lanzo"),
            CampistaLinea.MiMiel => Loc.T("campistabot.mi_miel"),
            CampistaLinea.ComoMiel => Loc.T("campistabot.como_miel"),
            _ => "",
        };
    }
}
