#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Text;
using BetterTogether.Match;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Debug overlay of the gnome bots (B1.3): F7 shows one row per bot (state, threat, destination, route, anti-stuck rung, teleports,
    /// hold progress) and the mean CPU of each brain tick; gizmos in the scene view draw each route and destination.
    /// Added at run time by the MatchManager on the master only; reads the brains and never changes anything. Editor and
    /// development builds only (the whole file is compiled out otherwise). Nothing networked.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BotDebugOverlay : MonoBehaviour
    {
        private const float RebuildInterval = 0.25f; // The text is rebuilt at most 4 times per second.

        private static readonly Color[] SeatColors =
        {
            Color.white, new Color(1f, 0.55f, 0.1f), new Color(0.2f, 0.9f, 1f), new Color(0.85f, 0.4f, 1f),
        };

        private readonly StringBuilder _text = new StringBuilder(512);
        private readonly StringBuilder _footer = new StringBuilder(128);
        private MatchManager _match;
        private bool _visible;
        private float _nextRebuild;
        private string _textCache = string.Empty;
        private string _footerCache = string.Empty;
        private const float FlashSeconds = 4f;
        private string _flash = string.Empty;
        private float _flashUntil;

        private void Awake()
        {
            _match = GetComponent<MatchManager>();
        }

        private bool IsMaster => _match != null && _match.Object != null && _match.Object.IsValid && _match.HasStateAuthority;

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.f7Key.wasPressedThisFrame)
            {
                _visible = !_visible;
                _nextRebuild = 0f;
            }

            // F8: the coordinator starts the next cooperative recipe with the two free bots that suit it best (B2.2).
            if (keyboard != null && keyboard.f8Key.wasPressedThisFrame)
                Report("F8", _match.DebugBlocker(true) ?? (_match.DebugStartCoopJob() ? null : "no hay dos bots libres o una receta está ocupada (mira la consola)"));

            // F9: two bots carry the nearest loose heavy item to a point in front of the local player (B2.4).
            if (keyboard != null && keyboard.f9Key.wasPressedThisFrame)
                Report("F9", _match.DebugBlocker(false) ?? (_match.DebugStartCarryPair() ? null : "no hay dos bots libres o ningún objeto pesado suelto cerca"));

            // F10: forces the next gag between bots (B3.3); every press tries the next gag of the list.
            if (keyboard != null && keyboard.f10Key.wasPressedThisFrame)
                Report("F10", _match.DebugBlocker(false) ?? (_match.DebugStartMischief() ? null : "no se puede: hacen falta dos bots libres, sin amenaza (mira la consola)"));
        }

        // Debug keys always answer on screen for a few seconds, also with F7 closed, so a press is never silent.
        private void Report(string key, string blocker)
        {
            _flash = blocker == null ? $"{key}: lanzado" : $"{key}: no se lanzó, {blocker}";
            _flashUntil = Time.unscaledTime + FlashSeconds;
            if (blocker != null)
                Debug.LogWarning($"[BotDebugOverlay] {_flash}");
        }

        private void OnGUI()
        {
            if (Time.unscaledTime < _flashUntil)
            {
                GUI.Box(new Rect(8f, Screen.height - 40f, 620f, 30f), GUIContent.none);
                GUI.Label(new Rect(14f, Screen.height - 35f, 610f, 24f), _flash);
            }

            if (!_visible || !IsMaster)
                return;

            if (Time.unscaledTime >= _nextRebuild)
            {
                _nextRebuild = Time.unscaledTime + RebuildInterval;
                Rebuild();
            }

            var lines = _text.Length == 0 ? 1 : CountLines(_textCache) + 2;
            GUI.Box(new Rect(8f, 8f, 780f, 16f * lines + 12f), GUIContent.none);
            GUI.Label(new Rect(14f, 12f, 770f, 16f * lines), _textCache);
        }

        private static int CountLines(string text)
        {
            var count = 1;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '\n')
                    count++;
            }

            return count;
        }

        private void Rebuild()
        {
            _text.Clear();
            _footer.Clear();
            _text.Append("Bots (F7) | F8: lanzar receta cooperativa | F9: carga entre dos bots | F10: broma entre bots (las tres cancelan lo que hagan)\n");
            var director = _match.BotCoordinator != null ? _match.BotCoordinator.Director : null;
            if (director != null)
            {
                _text.Append("Director | modo ").Append(director.Mode).Append(" | estrategia ").Append(director.Strategy)
                    .Append(" | motivo ").Append(director.Why).Append('\n');
            }

            var intent = _match.BotIntent;
            for (var i = 0; intent != null && i < intent.Count; i++)
            {
                var reading = intent.GetAt(i);
                if (reading.human == null)
                    continue;

                _text.Append("Humano ").Append(reading.human.DisplayName).Append(" | intención ").Append(reading.state)
                    .Append(" | confianza ").Append(reading.confidence.ToString("0.00"))
                    .Append(director != null && director.Focus == reading.human ? " | seguido" : string.Empty).Append('\n');
            }

            var any = false;
            for (var seat = 1; seat <= _match.BotSeatCount; seat++)
            {
                var brain = _match.GetBotBrain(seat);
                if (brain == null || brain.Character == null)
                    continue;

                any = true;
                var navigator = brain.Navigator;
                _text.Append(brain.Character.DisplayName).Append(" #").Append(seat)
                    .Append(" | ").Append(brain.StateLabel)
                    .Append(" | amenaza ").Append(brain.LastThreat.ToString("0.00"));

                var role = director != null ? director.RoleOf(seat) : string.Empty;
                if (director != null)
                    _text.Append(" | modo ").Append(director.Mode).Append(" | estrategia ").Append(director.Strategy).Append(" | papel ").Append(role.Length > 0 ? role : "-");

                if (brain.TryGetDestination(out var destination))
                {
                    var flat = destination - brain.Character.transform.position;
                    flat.y = 0f;
                    _text.Append(" | dest (").Append(destination.x.ToString("0.0")).Append(", ").Append(destination.z.ToString("0.0"))
                        .Append(") ").Append(flat.magnitude.ToString("0.0")).Append(" m");
                }
                else
                {
                    _text.Append(" | sin destino");
                }

                _text.Append(" | ruta ").Append(navigator.CornerCount > 0 ? navigator.CornerIndex + 1 : 0).Append('/').Append(navigator.CornerCount)
                    .Append(" | atasco ").Append(navigator.StuckPhase).Append(" (").Append(navigator.StuckEvents).Append(')')
                    .Append(" | tp ").Append(navigator.Teleports)
                    .Append(" | hold ").Append(brain.IsHolding ? brain.HoldProgress.ToString("0.00") : "-")
                    .Append(" | enlace ").Append(navigator.TryGetRouteLink(out var routeLink) ? routeLink.kind.ToString() : "-")
                    .Append('\n');

                _footer.Append(brain.Character.DisplayName).Append(' ').Append(brain.CpuAverageMs.ToString("0.000")).Append(" ms   ");
            }

            var coordinator = _match.BotCoordinator;
            if (coordinator != null)
            {
                for (var i = 0; i < BotCoordinator.MaxJobs; i++)
                {
                    var job = coordinator.GetJob(i);
                    if (job == null || job.Status == CoopJob.JobStatus.Idle)
                        continue;

                    _text.Append("Trabajo ").Append(job.Recipe != null ? job.Recipe.Id : "?").Append(" | ").Append(job.Status)
                        .Append(" | ").Append(job.Reason ?? "-")
                        .Append(" | barreras ").Append(job.Barrier[0]).Append('/').Append(job.Barrier[1]).Append('\n');
                }
            }

            if (coordinator != null)
            {
                for (var i = 0; i < BotCoordinator.MaxCarryJobs; i++)
                {
                    var carry = coordinator.GetCarryJob(i);
                    if (carry == null || carry.Status == CarryJob.CarryStatus.Idle)
                        continue;

                    _text.Append("Carga ").Append(carry.Kind).Append(' ').Append(carry.Item != null ? carry.Item.DisplayName : "?")
                        .Append(" | ").Append(carry.Status).Append(" | ").Append(carry.Reason ?? "-").Append('\n');
                }
            }

            if (!any)
                _text.Append("(sin bots en este master)\n");
            else
                _text.Append("CPU media por tick: ").Append(_footer);

            _textCache = _text.ToString();
        }

#if UNITY_EDITOR
        // Scene view: the route of each bot (corners already passed are dimmed) and a line to its destination.
        private void OnDrawGizmos()
        {
            if (!Application.isPlaying || !IsMaster)
                return;

            for (var seat = 1; seat <= _match.BotSeatCount; seat++)
            {
                var brain = _match.GetBotBrain(seat);
                if (brain == null || brain.Character == null)
                    continue;

                var color = SeatColors[Mathf.Clamp(seat, 0, SeatColors.Length - 1)];
                var navigator = brain.Navigator;
                var previous = brain.Character.transform.position + Vector3.up * 0.1f;
                for (var i = navigator.CornerIndex; i < navigator.CornerCount; i++)
                {
                    var corner = navigator.GetCorner(i) + Vector3.up * 0.1f;
                    Gizmos.color = color;
                    Gizmos.DrawLine(previous, corner);
                    Gizmos.DrawSphere(corner, 0.06f);
                    previous = corner;
                }

                if (navigator.TryGetRouteLink(out var link))
                {
                    // B6: Throw orange, Pad green, Tower3Human violet; the other kinds keep the colour of the bot.
                    Gizmos.color = link.kind == HeightLinkKind.Throw ? new Color(1f, 0.55f, 0.1f) : link.kind == HeightLinkKind.Pad ? new Color(0.2f, 0.9f, 0.3f)
                        : link.kind == HeightLinkKind.Tower3Human ? new Color(0.65f, 0.3f, 0.95f) : color;
                    Gizmos.DrawLine(link.origin + Vector3.up * 0.1f, link.destination + Vector3.up * 0.1f);
                    Gizmos.DrawWireSphere(link.origin + Vector3.up * 0.1f, 0.2f);
                }

                if (brain.TryGetDestination(out var destination))
                {
                    Gizmos.color = color;
                    Gizmos.DrawWireSphere(destination + Vector3.up * 0.1f, 0.3f);
                    Gizmos.color = new Color(color.r, color.g, color.b, 0.35f);
                    Gizmos.DrawLine(brain.Character.transform.position + Vector3.up * 0.4f, destination + Vector3.up * 0.1f);
                }
            }
        }
#endif
    }
}
#endif
