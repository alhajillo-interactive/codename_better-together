using BetterTogether.Localization;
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
            _ => "",
        };
    }
}
