using BetterTogether.Environment;
using BetterTogether.Interaction;
using BetterTogether.Localization;
using BetterTogether.Match;
using BetterTogether.Networking;
using BetterTogether.Player;
using BetterTogether.UI;
using PrimeTween;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.Repair
{
    /// <summary>
    /// The mission board of the repair HUD, top left (Bryan, 2026-12-17: "mostrar solo la misión actual en el tablero"), in the art line
    /// of the menus' Figma ("Lista de Travesuras" of its HUD mockup, Docs/ui-figma-tablero.md): the lilac stone frame around parchment
    /// (Resources/TableroMisiones), the side's title with a slate pill (the camper's step, the gnomes' disasters), one unticked box with
    /// the current step or trap, and under it the one thing to do now.
    /// <see cref="CamperObjective"/> and <see cref="GnomeObjective"/> decide that one thing; the same answer feeds the sign, the arrow and
    /// the beacon in the world (<see cref="MissionBeacon"/>), so they never disagree.
    /// Everything is read from replicated state every frame (late joiner and new master see the same thing at once; a player who leaves
    /// is simply no longer counted). Texts are set only when the mission or the language changes.
    /// </summary>
    public sealed partial class RepairHUD
    {
        private const int NoRow = -1;
        private const int CamperSteps = 4;
        // RowHoneySteal: the honey act's first half (Bryan, 2026-12-17: "roba la miel y ponla en un lugar seguro"); RowHoney: on the engine.
        private const int RowHoney = 0, RowCone = 1, RowHorn = 2, RowHoneySteal = 3;

        private const string BoardFrameResource = "TableroMisiones";
        // The parchment inside the frame, in pixels of the frame sprite (867 x 658): left, right, top, bottom; and the glowing mushrooms
        // of the bottom right corner, from the sprite's right edge. Text stays inside the parchment and clear of the mushrooms.
        private const float FrameInsetLeft = 124f, FrameInsetRight = 122f, FrameInsetTop = 150f, FrameInsetBottom = 68f;
        private const float FrameMushrooms = 255f;

        [Header("Mission board")]
        [Tooltip("Width of the mission board, top left (px at 1080p). The stone frame scales with it.")]
        [SerializeField, Min(300f)] private float _signWidth = 540f;
        [Tooltip("Slate of the board's pill (dark indigo of the Figma).")]
        [SerializeField] private Color _slateColor = new Color32(0x29, 0x2B, 0x40, 0xFF);
        [Tooltip("Scale the board pops from when the mission changes (1 = no pop).")]
        [SerializeField, Min(1f)] private float _signPopScale = 1.08f;
        [Tooltip("Seconds of that pop.")]
        [SerializeField, Min(0.05f)] private float _signPopSeconds = 0.3f;

        /// <summary>
        /// The one thing to do now: a sentence, the step or trap it belongs to (its row) and, when there is somewhere to go, the arrow; when
        /// that place is an item, the item itself (<see cref="Focus"/>) for the beacon to light up.
        /// </summary>
        private readonly struct Objective
        {
            public readonly string Text;
            public readonly int Row;
            public readonly bool HasTarget;
            public readonly string Label;
            public readonly Vector3 Target;
            public readonly Transform Focus;

            public Objective(string text, int row)
            {
                Text = text;
                Row = row;
                HasTarget = false;
                Label = null;
                Target = default;
                Focus = null;
            }

            public Objective(string text, int row, string label, Vector3 target)
            {
                Text = text;
                Row = row;
                HasTarget = true;
                Label = label;
                Target = target;
                Focus = null;
            }

            // An item to go to: the arrow follows it wherever it is, and the beacon lights it up.
            public Objective(string text, int row, string label, Transform item)
            {
                Text = text;
                Row = row;
                HasTarget = true;
                Label = label;
                Target = item.position;
                Focus = item;
            }
        }

        private RectTransform _sign;
        private TMP_Text _signTitle;
        private TMP_Text _signCount;
        private TMP_Text _signHeader;
        // The tip under the honey steal ("las piedras y los cocos suelen tener un buen poder de convencimiento").
        private TMP_Text _signTip;
        private int _signTipLanguage = -1;
        private int _signKey = -1;
        private string _signNameText;
        // The honey countdown beside the mission (gnomes, while he guards it): m:ss, rewritten only when the second changes.
        private TMP_Text _signTimer;
        private readonly char[] _timerChars = new char[4];
        private int _timerShown = -1;
        private bool _timerPaused;
        private Tween _signPop;
        private BurrowKey _burrowKey;
        private Carryable _burrowKeyItem;
        private float _nextKeySearch;

        #region What to do now

        // The camper's objective. Rows are the four repair steps, in order (Gone = all done).
        private Objective CamperObjective(CarRepair repair, PlayerInteractor camper, bool local)
        {
            var row = Mathf.Min((int)repair.Step, CamperSteps);
            if (local)
            {
                var lobby = LobbyFlow.Instance;
                if (lobby != null && lobby.LocalStillInside)
                    return new Objective(Loc.T("objetivo.sal_casa"), row, Loc.T("objetivo.f_puerta"), lobby.DoorPosition);
            }

            // Shut out until the gnomes open their burrow (only in a level with one): nothing to point at.
            if (MatchManager.CamperWaits)
                return new Objective(Loc.T("objetivo.espera_puerta"), row);

            var carried = camper != null && camper.Role == PlayerRole.Camper ? camper.Carried : null;

            // Without trousers: get them back (a gnome may be running off with them).
            if (repair.NoPants && repair.PantsItem != null && repair.Step < RepairStep.Gone)
            {
                var text = repair.PantsItem.IsHeldByGnomes ? Loc.T("objetivo.pantalones_gnomo") : Loc.T("objetivo.recupera_pantalones");
                return new Objective(text, row, Loc.T("objetivo.f_pantalones"), repair.PantsItem.transform);
            }

            // What a trap broke comes first: the car cannot start with it.
            if (repair.IsClogged && repair.Step < RepairStep.Gone)
                return new Objective(Loc.T("objetivo.destapa_escape"), row, Loc.T("objetivo.f_escape"), repair.Exhaust.Position);

            // The bot camper's honey break comes first, before the engine (Bryan, 2026-12-17; a human camper has none: his honey is on
            // the table by itself).
            if (!local && repair.Step <= RepairStep.Repair && CamperHoneyBreak(repair, row, out var honeyNow))
                return honeyNow;

            switch (repair.Step)
            {
                case RepairStep.TakeEngine:
                    return carried != null && carried == repair.EngineItem
                        ? new Objective(Loc.T("objetivo.lleva_motor_mesa"), row, Loc.T("objetivo.f_mesa"), repair.Bench.Position)
                        : new Objective(Loc.T("objetivo.saca_motor"), row, Loc.T("objetivo.f_motor"), repair.EngineItem.transform);
                case RepairStep.Repair:
                    if (carried != null && (carried == repair.OilItem && !repair.OilOnBench || carried == repair.ToolsItem && !repair.ToolsOnBench))
                        return new Objective(Loc.T("objetivo.dejalo_mesa"), row, Loc.T("objetivo.f_mesa"), repair.Bench.Position);
                    if (!repair.OilOnBench)
                        return new Objective(Loc.T("objetivo.trae_aceite"), row, Loc.T("objetivo.f_aceite"), repair.OilItem.transform);
                    if (!repair.ToolsOnBench)
                        return new Objective(Loc.T("objetivo.trae_herramientas"), row, Loc.T("objetivo.f_herramientas"), repair.ToolsItem.transform);
                    return new Objective(Loc.T("objetivo.repara_motor"), row, Loc.T("objetivo.f_mesa"), repair.Bench.Position);
                case RepairStep.MountEngine:
                    return carried != null && carried == repair.EngineItem
                        ? new Objective(Loc.T("objetivo.monta_motor"), row, Loc.T("objetivo.f_carro"), repair.Hood.Position)
                        : new Objective(Loc.T("objetivo.coge_motor"), row, Loc.T("objetivo.f_motor"), repair.EngineItem.transform);
                case RepairStep.Start:
                    return new Objective(Loc.T("objetivo.arranca"), row, Loc.T("objetivo.f_carro"), repair.Door.Position);
                default:
                    return new Objective(Loc.T("objetivo.se_va"), row);
            }
        }

        // The bot camper's honey break, for the camper's board (watched as a spectator): what he does with his honey right now.
        private bool CamperHoneyBreak(CarRepair repair, int row, out Objective objective)
        {
            objective = default;
            var bot = BetterTogether.Bot.CampistaBot.Instance;
            if (!BotHoneyBreak(repair) || bot == null
                || !(repair.HoneyState < HoneyStage.OnTable || repair.HoneyState == HoneyStage.OnTable && bot.HoneyGuarding))
                return false;

            objective = repair.HoneyState switch
            {
                HoneyStage.InCamper => new Objective(Loc.T("objetivo.c_saca_miel"), row),
                HoneyStage.Carried => new Objective(Loc.T("objetivo.c_lleva_miel"), row),
                _ when bot.HoneyAboutToEat => new Objective(Loc.T("objetivo.c_come_miel"), row),
                // Up from his chair (lured away): his honey is alone.
                _ when bot.HoneyWatchStarted && !SeatedSteady(bot) => new Objective(Loc.T("objetivo.c_miel_sola"), row),
                _ => new Objective(Loc.T("objetivo.c_vigila_miel"), row),
            };
            return true;
        }

        // The honey act's row now: stealing and hiding it while the engine is not on the bench yet (a level with a hiding place), then
        // the honey on the engine.
        private static int HoneyRow(CarRepair repair) =>
            repair.HasHoneySafe && !repair.EngineReadyForHoney ? RowHoneySteal : RowHoney;

        // The gnomes' objective, in order: leave the house; open the burrow (a level with one); plant what is in hand; free a caged
        // teammate; fetch the nearest ingredient of an open trap (or help with the cone's tower); sound the horn; otherwise annoy him.
        private Objective GnomeObjective(CarRepair repair, PlayerCharacter local, PlayerInteractor me)
        {
            var lobby = LobbyFlow.Instance;
            if (lobby != null && lobby.LocalStillInside)
                return new Objective(Loc.T("objetivo.sal_casa"), NoRow, Loc.T("objetivo.f_puerta"), lobby.DoorPosition);

            if (repair.Step >= RepairStep.Gone)
                return new Objective(Loc.T("objetivo.se_va"), NoRow);

            var carried = me != null ? me.Carried : null;

            // The burrow's door, only when it belongs to this level (the house of the lobby has its own exit line above).
            var slot = BurrowKeySlot.Current;
            if (slot != null && !slot.IsOpen && slot.gameObject.scene == repair.gameObject.scene)
            {
                var key = BurrowKeyItem();
                if (key == null || key.IsHeld || carried == key)
                    return new Objective(Loc.T("objetivo.sube_seta"), NoRow, Loc.T("objetivo.f_tronco"), slot.TowerFoot);
                return new Objective(Loc.T("objetivo.coge_seta"), NoRow, Loc.T("objetivo.f_seta"), key.transform);
            }

            if (carried != null && carried.TryGetComponent<RepairItem>(out var item))
            {
                // The arrow follows the engine itself (on the car, on the bench or in the camper's arms), not the spot it left.
                if (item.Kind == RepairItemKind.Honey)
                {
                    if (repair.WindowOpen(TrapKind.Honey))
                        return new Objective(Loc.T("objetivo.miel_echa"), RowHoney, Loc.T("objetivo.f_motor"), EnginePosition(repair));
                    // The engine still in the car: the jar goes to the gnomes' hiding place and waits there.
                    if (repair.HoneyActOn && repair.HasHoneySafe && !repair.EngineReadyForHoney)
                        return new Objective(Loc.T("objetivo.miel_esconde"), RowHoneySteal, Loc.T("objetivo.f_escondite"), repair.HoneySafePoint);
                    // He works at the engine (up to five minutes): it opens only once someone gets him away from it.
                    var worker = BetterTogether.Bot.CampistaBot.Instance;
                    if (repair.Step == RepairStep.Repair && worker != null && worker.WorkingOnEngine && repair.HoneyActOn)
                        return new Objective(Loc.T("objetivo.miel_alejalo"), RowHoney, Loc.T("objetivo.f_motor"), EnginePosition(repair));
                    return repair.HoneyActOn
                        ? new Objective(Loc.T("objetivo.miel_espera"), RowHoney, Loc.T("objetivo.f_motor"), EnginePosition(repair))
                        : new Objective(Loc.T("objetivo.miel_tarde"), RowHoney);
                }
                if (item.Kind == RepairItemKind.Cone)
                {
                    if (repair.WindowOpen(TrapKind.Cone))
                        return new Objective(Loc.T("objetivo.pina_escape"), RowCone, Loc.T("objetivo.f_escape"), repair.Exhaust.Position);
                    return repair.ConeActAhead
                        ? new Objective(Loc.T("objetivo.pina_espera"), RowCone, Loc.T("objetivo.f_escape"), repair.Exhaust.Position)
                        : new Objective(Loc.T("objetivo.pina_tarde"), RowCone);
                }
            }

            var from = local.transform.position;
            if (FindCagedTeammate(local, from, out var cage))
                return new Objective(Loc.T("objetivo.rescata"), NoRow, Loc.T("objetivo.f_jaula"), cage);

            if (HoneyBreakObjective(repair, out var honeyNow))
                return honeyNow;

            var best = float.MaxValue;
            var bestTrap = NoRow;
            Transform bestItem = null;
            var helpCone = false;
            for (var trap = TrapKind.Honey; trap <= TrapKind.Cone; trap++)
            {
                var ingredient = repair.GetIngredient(trap);
                if (ingredient == null || !WorthFetching(repair, trap) || !repair.IngredientFree(trap))
                    continue;

                if (ingredient.IsHeld)
                {
                    // A teammate carries the cone: the exhaust needs a tower, so the useful thing is to go and be its base.
                    helpCone |= trap == TrapKind.Cone && carried != ingredient;
                    continue;
                }

                var distance = (ingredient.transform.position - from).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    bestTrap = (int)trap;
                    bestItem = ingredient.transform;
                }
            }

            if (bestTrap == (int)TrapKind.Honey)
                return new Objective(Loc.T(repair.HoneyRoutine ? "objetivo.coge_miel" : "objetivo.coge_miel_panal"), HoneyRow(repair),
                    Loc.T("objetivo.f_miel"), bestItem);
            if (bestTrap == (int)TrapKind.Cone)
                return new Objective(Loc.T("objetivo.coge_pina"), RowCone, Loc.T("objetivo.f_pina"), bestItem);
            if (helpCone)
                return new Objective(Loc.T("objetivo.ayuda_pina"), RowCone, Loc.T("objetivo.f_escape"), repair.Exhaust.Position);

            if (HornAvailable(repair))
                return new Objective(Loc.T("objetivo.bocina"), RowHorn, Loc.T("objetivo.f_bocina"), repair.Door.Position);

            return new Objective(Loc.T("objetivo.molesta"), NoRow);
        }

        // The bot camper is the one playing the honey break (a human camper's honey simply waits on the side table).
        private static bool BotHoneyBreak(CarRepair repair) => repair.HoneyBreakByBot;

        // Seated, or up for less than a moment: a stand-up of a tick or two (a startle) does not flip the signs back and forth. Per HUD
        // (not static): a static would outlive a match and leak into the next one.
        private float _lastSeatedAt = -10f;
        private const float SeatedGraceSeconds = 0.4f;

        private bool SeatedSteady(BetterTogether.Bot.CampistaBot bot)
        {
            if (bot.Seated)
                _lastSeatedAt = Time.time;
            return Time.time - _lastSeatedAt < SeatedGraceSeconds;
        }

        // The honey break, step by step, for a gnome with empty hands: wait while the honey is hidden, follow the camper while he
        // carries it, lure him off his chair while he sits by it, and steal it the moment he is up. Once it is free anywhere else
        // (dropped, put back after a steal) the ingredient list below points at it like any other.
        private bool HoneyBreakObjective(CarRepair repair, out Objective objective)
        {
            objective = default;
            if (!repair.HoneyRoutine || !repair.HoneyActOn)
                return false;

            var honey = repair.GetIngredient(TrapKind.Honey);
            var camper = BetterTogether.Bot.CampistaBot.Instance;
            var bot = BotHoneyBreak(repair) && camper != null && camper.IsPresentable;
            var row = HoneyRow(repair);
            switch (repair.HoneyState)
            {
                case HoneyStage.InCamper:
                    // Still in the caravan: the bot goes for his honey first (Bryan, 2026-12-17), and the gnomes follow him. Without his
                    // honey break it comes out to the table by itself; until then the gnomes follow the engine.
                    if (bot)
                    {
                        objective = new Objective(Loc.T("objetivo.miel_guardada"), row, Loc.T("objetivo.f_campista"), camper.PresentedPosition);
                        return true;
                    }
                    if (repair.Step != RepairStep.TakeEngine)
                        return false;
                    objective = new Objective(Loc.T("objetivo.miel_sigue_motor"), RowHoney, Loc.T("objetivo.f_motor"), EnginePosition(repair));
                    return true;
                case HoneyStage.Carried when honey.Inert && bot:
                    objective = new Objective(Loc.T("objetivo.miel_la_lleva"), row, Loc.T("objetivo.f_campista"), camper.PresentedPosition);
                    return true;
                case HoneyStage.OnTable when bot && camper.HoneyGuarding && camper.HoneyAboutToEat:
                    // His watch is over: he stands at the table eating it. The last chance.
                    objective = new Objective(Loc.T("objetivo.miel_se_la_come"), row, Loc.T("objetivo.f_miel"), honey.transform);
                    return true;
                case HoneyStage.OnTable when bot && camper.HoneyGuarding && (SeatedSteady(camper) || !camper.HoneyWatchStarted):
                    // Sitting by it (or about to sit, just after putting it down): lure him off the chair.
                    objective = new Objective(Loc.T("objetivo.miel_distrae"), row, Loc.T("objetivo.f_campista"), camper.PresentedPosition);
                    return true;
                case HoneyStage.OnTable:
                    // Lured off his chair, busy with the oil first, or gave up the chair: nobody guards it.
                    var key = !bot ? "objetivo.miel_roba" : camper.HoneyGuarding ? "objetivo.miel_roba_ya" : "objetivo.miel_libre";
                    objective = new Objective(Loc.T(key), row, Loc.T("objetivo.f_miel"), honey.transform);
                    return true;
                case HoneyStage.Taken when repair.HoneyStashed && !repair.EngineReadyForHoney:
                    // Hidden: it waits there until he has the engine on the bench. Meanwhile, follow the engine.
                    objective = new Objective(Loc.T("objetivo.miel_escondida"), RowHoney, Loc.T("objetivo.f_motor"), EnginePosition(repair));
                    return true;
                case HoneyStage.Taken when repair.HoneyStashed:
                    // The engine is on the bench: out of the hiding place, and onto the engine once he is away from it.
                    objective = new Objective(Loc.T("objetivo.miel_saca_escondite"), RowHoney, Loc.T("objetivo.f_miel"), honey.transform);
                    return true;
                case HoneyStage.Taken when honey.IsHeld && !honey.Inert && bot:
                    // A teammate runs with it: keep the camper busy so the thief reaches the hiding place or the engine.
                    objective = new Objective(Loc.T("objetivo.miel_cubre"), row, Loc.T("objetivo.f_campista"), camper.PresentedPosition);
                    return true;
            }

            return false;
        }

        // An ingredient is worth fetching while its act is on, even if the window is shut for a moment (the engine on its way to the
        // bench), and the cone already once Act 1 is won, so the gnomes are ready when Act 2 opens.
        private static bool WorthFetching(CarRepair repair, TrapKind trap)
        {
            if (repair.IsArmed(trap))
                return false;
            if (repair.WindowOpen(trap))
                return true;
            return trap == TrapKind.Honey ? repair.HoneyActOn : repair.ConeActAhead && repair.ActSabotaged(1);
        }

        private static Vector3 EnginePosition(CarRepair repair) =>
            repair.EngineItem != null ? repair.EngineItem.transform.position : repair.EngineSpot.Position;

        private static bool HornAvailable(CarRepair repair) =>
            repair.Door != null && !repair.HornUsed && repair.Step >= RepairStep.Repair && repair.Step < RepairStep.Gone;

        // The nearest cage holding another gnome (a teammate locked in). No allocations: the cages' own list.
        private static bool FindCagedTeammate(PlayerCharacter local, Vector3 from, out Vector3 position)
        {
            position = default;
            var best = float.MaxValue;
            var cages = GnomeCage.All;
            for (var i = 0; i < cages.Count; i++)
            {
                var cage = cages[i];
                var occupant = cage != null ? cage.Occupant : null;
                if (occupant == null || occupant.Object == local.Object)
                    continue;

                var distance = (cage.transform.position - from).sqrMagnitude;
                if (distance < best)
                {
                    best = distance;
                    position = cage.transform.position;
                }
            }

            return best < float.MaxValue;
        }

        // The burrow's key mushroom (scene Carryable), looked up at most once a second while it is not known.
        private Carryable BurrowKeyItem()
        {
            if (_burrowKey == null && Time.unscaledTime >= _nextKeySearch)
            {
                _nextKeySearch = Time.unscaledTime + 1f;
                _burrowKey = FindFirstObjectByType<BurrowKey>();
                _burrowKeyItem = _burrowKey != null ? _burrowKey.GetComponent<Carryable>() : null;
            }

            return _burrowKey != null ? _burrowKeyItem : null;
        }

        #endregion

        #region The board

        // The title, the pill and the step or trap of the current mission. Set only when one of them changes (or the language): no
        // allocation. A mission that belongs to no step or trap (leave the house, rescue, annoy him) is its own name, with no line under it.
        private void UpdateSignHeader(bool camper, Objective now)
        {
            int count, total;
            if (camper)
            {
                count = Mathf.Clamp(now.Row + 1, 1, CamperSteps);
                total = CamperSteps;
            }
            else
            {
                total = MatchManager.Instance != null ? MatchManager.Instance.DisastersToWin : 2;
                count = CarRepair.Current != null ? Mathf.Clamp(CarRepair.Current.Disasters, 0, total) : 0;
            }

            var name = RowName(camper, now.Row);
            var key = (camper ? 1 : 2) | ((now.Row + 1) << 2) | ((int)Loc.Current << 6) | (count << 10) | (Mathf.Clamp(total, 0, 63) << 16);
            if (key != _signKey)
            {
                _signKey = key;
                _signTitle.SetText(Loc.T(camper ? "objetivo.lista_campista" : "objetivo.lista_gnomos"));
                _signCount.SetText("{0}/{1}", count, total);
                if (_disasters.gameObject.activeSelf != camper)
                    _disasters.gameObject.SetActive(camper);
            }

            // Its own name: the sentence itself, the line under it hidden.
            var text = name ?? now.Text;
            if (!ReferenceEquals(text, _signNameText))
            {
                _signNameText = text;
                _signHeader.SetText(text ?? string.Empty);
            }

            if (_instruction.gameObject.activeSelf != (name != null))
                _instruction.gameObject.SetActive(name != null);

            // The tip under the honey steal (Bryan, 2026-12-17), rewritten only when the language changes.
            var tip = !camper && now.Row == RowHoneySteal;
            if (_signTip.gameObject.activeSelf != tip)
                _signTip.gameObject.SetActive(tip);
            if (tip && _signTipLanguage != (int)Loc.Current)
            {
                _signTipLanguage = (int)Loc.Current;
                _signTip.SetText(Loc.T("objetivo.tip_miel"));
            }
        }

        // The gnomes' honey countdown (Bryan, 2026-12-17: the 5 minute wait has to be felt): how long the camper still sits before he
        // eats it, then how long he still works at the engine before it is repaired without honey. It stops while a lure has him away
        // (shown faded), and turns to the warning colour in the last seconds.
        private void UpdateHoneyClock(bool camper, CarRepair repair)
        {
            var bot = BetterTogether.Bot.CampistaBot.Instance;
            var breakfast = !camper && bot != null && repair.HoneyState == HoneyStage.OnTable && bot.HoneyGuarding && bot.HoneyWatchStarted
                            && !bot.HoneyAboutToEat;
            // Then his work on the engine: how long until it is repaired and the honey prank is lost.
            var engine = !breakfast && !camper && bot != null && repair.Step == RepairStep.Repair && repair.HoneyActOn
                         && !repair.IsArmed(TrapKind.Honey) && bot.EngineWorkStarted;
            var show = breakfast || engine;
            if (_signTimer.gameObject.activeSelf != show)
            {
                _signTimer.gameObject.SetActive(show);
                _timerShown = -1;
            }
            if (!show)
                return;

            var left = Mathf.CeilToInt(breakfast ? bot.HoneyWaitLeft : bot.EngineWorkLeft);
            var paused = breakfast ? !bot.HoneyClockRunning : !bot.EngineClockRunning;
            if (left == _timerShown && paused == _timerPaused)
                return;

            _timerShown = left;
            _timerPaused = paused;
            var minutes = Mathf.Min(left / 60, 9);
            var seconds = left % 60;
            _timerChars[0] = (char)('0' + minutes);
            _timerChars[1] = ':';
            _timerChars[2] = (char)('0' + seconds / 10);
            _timerChars[3] = (char)('0' + seconds % 10);
            _signTimer.SetCharArray(_timerChars, 0, 4);
            var color = left <= 30 ? _warningColor : _signHeader.color;
            color.a = paused ? 0.55f : 1f;
            _signTimer.color = color;
        }

        private static string RowName(bool camper, int row)
        {
            if (camper)
            {
                return row switch
                {
                    0 => Loc.T("objetivo.paso_motor"),
                    1 => Loc.T("objetivo.paso_reparar"),
                    2 => Loc.T("objetivo.paso_montar"),
                    3 => Loc.T("objetivo.paso_arrancar"),
                    _ => null,
                };
            }

            return row switch
            {
                RowHoney => Loc.T("objetivo.trampa_miel"),
                RowHoneySteal => Loc.T("objetivo.trampa_miel_roba"),
                RowCone => Loc.T("objetivo.trampa_pina"),
                RowHorn => Loc.T("objetivo.fila_bocina"),
                _ => null,
            };
        }

        // A new mission: the board pops once (not on the first one of a match, which arrives with the HUD).
        private void PopSign()
        {
            if (_signPop.isAlive)
                _signPop.Stop();
            _sign.localScale = Vector3.one;
            if (_signPopScale > 1f)
                _signPop = Tween.Scale(_sign, _signPopScale, 1f, _signPopSeconds, Ease.OutBack, useUnscaledTime: true);
        }

        // The stone frame of the Figma when it is there (Resources/TableroMisiones, 9-sliced), else plain parchment: a missing sprite never
        // hides the mission.
        private void BuildMissionSign(UiTheme theme)
        {
            var frame = Resources.Load<Sprite>(BoardFrameResource);
            if (frame == null)
                Debug.LogWarning("[RepairHUD] No board frame (Resources/" + BoardFrameResource + "): the mission board is plain parchment.", this);

            var board = NewImage("MissionBoard", _root.transform, frame != null ? Color.white : UiTheme.WithAlpha(theme.paper, 0.95f));
            _sign = board.rectTransform;
            _sign.anchorMin = _sign.anchorMax = new Vector2(0f, 1f);
            _sign.pivot = new Vector2(0f, 1f);
            // The leaves stick out of the frame: a little in from the corner so they stay on screen.
            _sign.anchoredPosition = new Vector2(12f, -10f);
            _sign.sizeDelta = new Vector2(_signWidth, 0f);

            var scale = 1f;
            if (frame != null)
            {
                board.sprite = frame;
                board.type = Image.Type.Sliced;
                // The whole sprite as wide as the board: the stones and the mushrooms keep their proportions.
                scale = _signWidth / frame.rect.width;
                board.pixelsPerUnitMultiplier = 1f / scale;
            }

            var layout = board.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.padding = frame != null
                ? new RectOffset(Mathf.RoundToInt(FrameInsetLeft * scale) + 14, Mathf.RoundToInt(FrameInsetRight * scale) + 14,
                    Mathf.RoundToInt(FrameInsetTop * scale) + 2, Mathf.RoundToInt(FrameInsetBottom * scale) + 10)
                : new RectOffset(24, 24, 16, 18);
            layout.spacing = 6f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = board.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Title and pill.
            var titleRow = Row("Title", 10f);
            _signTitle = BoardText("Text", titleRow, theme, theme.titleFont, 28f, theme.ink);
            _signTitle.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var pill = NewImage("Count", titleRow, _slateColor);
            pill.sprite = theme.pill;
            pill.type = theme.pill != null && theme.pill.border.sqrMagnitude > 0f ? Image.Type.Sliced : Image.Type.Simple;
            var pillSize = pill.gameObject.AddComponent<LayoutElement>();
            pillSize.minWidth = pillSize.preferredWidth = 76f;
            pillSize.minHeight = pillSize.preferredHeight = 38f;
            _signCount = BoardText("Text", pill.transform, theme, theme.titleFont, 24f, theme.cream);
            Stretch(_signCount.rectTransform);
            _signCount.alignment = TextAlignmentOptions.Center;
            _signCount.textWrappingMode = TextWrappingModes.NoWrap;

            // The current step or trap, its box unticked.
            var missionRow = Row("Mission", 10f);
            var box = NewImage("Box", missionRow, theme.ink);
            box.sprite = BoxSprite();
            var boxSize = box.gameObject.AddComponent<LayoutElement>();
            boxSize.minWidth = boxSize.preferredWidth = 24f;
            boxSize.minHeight = boxSize.preferredHeight = 24f;
            _signHeader = BoardText("Name", missionRow, theme, theme.bodyFont, 25f, theme.ink);
            _signHeader.fontStyle = FontStyles.Bold;
            _signHeader.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            _signTimer = BoardText("HoneyClock", missionRow, theme, theme.bodyFont, 25f, theme.ink);
            _signTimer.fontStyle = FontStyles.Bold;
            _signTimer.alignment = TextAlignmentOptions.Right;
            _signTimer.textWrappingMode = TextWrappingModes.NoWrap;
            var timerSize = _signTimer.gameObject.AddComponent<LayoutElement>();
            timerSize.minWidth = timerSize.preferredWidth = 64f;
            _signTimer.gameObject.SetActive(false);

            // The one thing to do now, small, kept clear of the mushrooms in the corner.
            _instruction = BoardText("Now", _sign, theme, theme.bodyFont, 21f, theme.inkSoft);
            var margin = Mathf.Max(0f, Mathf.Round(FrameMushrooms * scale) - layout.padding.right + 6f);
            _instruction.margin = new Vector4(34f, 0f, frame != null ? margin : 0f, 0f);

            // A tip under it, in italics (the honey steal's: rocks and coconuts are persuasive), only while it applies.
            _signTip = BoardText("Tip", _sign, theme, theme.bodyFont, 18f, theme.inkSoft);
            _signTip.fontStyle = FontStyles.Italic;
            _signTip.margin = _instruction.margin;
            _signTip.gameObject.SetActive(false);
            _signTipLanguage = -1;
        }

        // A horizontal line of the board: its children sized by their layout elements, centred on the line.
        private Transform Row(string name, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup));
            go.transform.SetParent(_sign, false);
            var row = go.GetComponent<HorizontalLayoutGroup>();
            row.spacing = spacing;
            row.childAlignment = TextAnchor.MiddleLeft;
            row.childControlWidth = true;
            row.childControlHeight = true;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            return go.transform;
        }

        // Ink on parchment: the font's own material, no outline (the outline material is for text over the game).
        private static TMP_Text BoardText(string name, Transform parent, UiTheme theme, TMP_FontAsset font, float size, Color color)
        {
            var text = NewText(name, parent, theme, size, color);
            if (font != null)
            {
                text.font = font;
                text.fontSharedMaterial = font.material;
            }
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        private static Sprite _box;

        // An empty tick box: a rounded square outline, made once.
        private static Sprite BoxSprite()
        {
            if (_box != null)
                return _box;

            const int size = 48;
            const float radius = 9f, thickness = 5f;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            var half = size * 0.5f;
            for (var y = 0; y < size; y++)
            {
                for (var x = 0; x < size; x++)
                {
                    // Distance to a rounded square (signed, negative inside), antialiased over one pixel at both edges of the outline.
                    var qx = Mathf.Abs(x + 0.5f - half) - (half - 1f - radius);
                    var qy = Mathf.Abs(y + 0.5f - half) - (half - 1f - radius);
                    var outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                    var a = Mathf.Clamp01(0.5f - outside) * Mathf.Clamp01(outside + thickness + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            _box = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
            return _box;
        }

        #endregion
    }
}
