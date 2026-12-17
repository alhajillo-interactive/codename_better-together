using BetterTogether.Environment;
using BetterTogether.Interaction;
using BetterTogether.Localization;
using BetterTogether.Match;
using BetterTogether.Networking;
using BetterTogether.Player;
using BetterTogether.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.Repair
{
    /// <summary>
    /// The objective list of the repair HUD, top left: the side's goal, its lines with the current one marked, and (gnomes) what the
    /// camper is doing. <see cref="CamperObjective"/> and <see cref="GnomeObjective"/> decide the one thing the local player should do
    /// now; the same answer feeds the top pill, the marked line and the arrow, so the three never disagree.
    /// Everything is read from replicated state every frame (late joiner and new master see the same thing at once; a player who leaves
    /// is simply no longer counted). Texts are rebuilt only when the list changes or the language changes.
    /// </summary>
    public sealed partial class RepairHUD
    {
        private const int NoRow = -1;
        private const int ListRows = 4;
        private const int RowHoney = 0, RowCone = 1, RowHorn = 2;

        [Header("Objective list")]
        [Tooltip("Width of the objective list, top left (px at 1080p).")]
        [SerializeField, Min(200f)] private float _listWidth = 470f;
        [Tooltip("Colour of a trap that is already planted in the gnomes' list.")]
        [SerializeField] private Color _plantedColor = new Color32(0x7C, 0xE3, 0x8B, 0xFF);

        /// <summary>The one thing to do now: a sentence, the list line it belongs to and, when there is somewhere to go, the arrow.</summary>
        private readonly struct Objective
        {
            public readonly string Text;
            public readonly int Row;
            public readonly bool HasTarget;
            public readonly string Label;
            public readonly Vector3 Target;

            public Objective(string text, int row)
            {
                Text = text;
                Row = row;
                HasTarget = false;
                Label = null;
                Target = default;
            }

            public Objective(string text, int row, string label, Vector3 target)
            {
                Text = text;
                Row = row;
                HasTarget = true;
                Label = label;
                Target = target;
            }
        }

        private enum RowLook : byte { Pending, Current, Done, Closed, Planted }

        private GameObject _list;
        private TMP_Text _listTitle;
        private TMP_Text _listGoal;
        private TMP_Text[] _listRows;
        private Image[] _listBullets;
        private TMP_Text _listFooter;
        private int _listKey = -1;
        private string _lastFooter;
        private BurrowKey _burrowKey;
        private Carryable _burrowKeyItem;
        private float _nextKeySearch;

        #region What to do now

        // The camper's objective. Rows are the four repair steps, in order (Gone = all done).
        private Objective CamperObjective(CarRepair repair, PlayerInteractor camper, bool local)
        {
            var row = Mathf.Min((int)repair.Step, ListRows);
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
                return new Objective(text, row, Loc.T("objetivo.f_pantalones"), repair.PantsItem.transform.position);
            }

            // What a trap broke comes first: the car cannot start with it.
            if (repair.IsClogged && repair.Step < RepairStep.Gone)
                return new Objective(Loc.T("objetivo.destapa_escape"), row, Loc.T("objetivo.f_escape"), repair.Exhaust.Position);

            switch (repair.Step)
            {
                case RepairStep.TakeEngine:
                    return carried != null && carried == repair.EngineItem
                        ? new Objective(Loc.T("objetivo.lleva_motor_mesa"), row, Loc.T("objetivo.f_mesa"), repair.Bench.Position)
                        : new Objective(Loc.T("objetivo.saca_motor"), row, Loc.T("objetivo.f_motor"), repair.EngineItem.transform.position);
                case RepairStep.Repair:
                    // The bot camper's honey break comes before the oil (a human camper has none: his honey is on the table by itself).
                    var bot = BetterTogether.Bot.CampistaBot.Instance;
                    if (!local && BotHoneyBreak(repair) && bot != null && (repair.HoneyState < HoneyStage.OnTable
                        || repair.HoneyState == HoneyStage.OnTable && bot.HoneyGuarding))
                    {
                        return repair.HoneyState switch
                        {
                            HoneyStage.InCamper => new Objective(Loc.T("objetivo.c_saca_miel"), row),
                            HoneyStage.Carried => new Objective(Loc.T("objetivo.c_lleva_miel"), row),
                            _ when bot.HoneyAboutToEat => new Objective(Loc.T("objetivo.c_come_miel"), row),
                            // Up from his chair (lured away): his honey is alone.
                            _ when bot.HoneyWatchStarted && !SeatedSteady(bot) => new Objective(Loc.T("objetivo.c_miel_sola"), row),
                            _ => new Objective(Loc.T("objetivo.c_vigila_miel"), row),
                        };
                    }
                    if (carried != null && (carried == repair.OilItem && !repair.OilOnBench || carried == repair.ToolsItem && !repair.ToolsOnBench))
                        return new Objective(Loc.T("objetivo.dejalo_mesa"), row, Loc.T("objetivo.f_mesa"), repair.Bench.Position);
                    if (!repair.OilOnBench)
                        return new Objective(Loc.T("objetivo.trae_aceite"), row, Loc.T("objetivo.f_aceite"), repair.OilItem.transform.position);
                    if (!repair.ToolsOnBench)
                        return new Objective(Loc.T("objetivo.trae_herramientas"), row, Loc.T("objetivo.f_herramientas"), repair.ToolsItem.transform.position);
                    return new Objective(Loc.T("objetivo.repara_motor"), row, Loc.T("objetivo.f_mesa"), repair.Bench.Position);
                case RepairStep.MountEngine:
                    return carried != null && carried == repair.EngineItem
                        ? new Objective(Loc.T("objetivo.monta_motor"), row, Loc.T("objetivo.f_carro"), repair.Hood.Position)
                        : new Objective(Loc.T("objetivo.coge_motor"), row, Loc.T("objetivo.f_motor"), repair.EngineItem.transform.position);
                case RepairStep.Start:
                    return new Objective(Loc.T("objetivo.arranca"), row, Loc.T("objetivo.f_carro"), repair.Door.Position);
                default:
                    return new Objective(Loc.T("objetivo.se_va"), row);
            }
        }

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
                return new Objective(Loc.T("objetivo.coge_seta"), NoRow, Loc.T("objetivo.f_seta"), key.transform.position);
            }

            if (carried != null && carried.TryGetComponent<RepairItem>(out var item))
            {
                // The arrow follows the engine itself (on the car, on the bench or in the camper's arms), not the spot it left.
                if (item.Kind == RepairItemKind.Honey)
                {
                    if (repair.WindowOpen(TrapKind.Honey))
                        return new Objective(Loc.T("objetivo.miel_echa"), RowHoney, Loc.T("objetivo.f_motor"), EnginePosition(repair));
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
            var bestPosition = Vector3.zero;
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
                    bestPosition = ingredient.transform.position;
                }
            }

            if (bestTrap == (int)TrapKind.Honey)
                return new Objective(Loc.T(repair.HoneyRoutine ? "objetivo.coge_miel" : "objetivo.coge_miel_panal"), RowHoney,
                    Loc.T("objetivo.f_miel"), bestPosition);
            if (bestTrap == (int)TrapKind.Cone)
                return new Objective(Loc.T("objetivo.coge_pina"), RowCone, Loc.T("objetivo.f_pina"), bestPosition);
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
            switch (repair.HoneyState)
            {
                case HoneyStage.InCamper:
                    // Still in the caravan. While the engine comes out (nothing else is open in act 1 yet) the gnomes follow the engine:
                    // that is where the honey will go. Once it is on the bench the bot goes for his honey, and the gnomes follow him.
                    if (repair.Step == RepairStep.TakeEngine)
                    {
                        objective = new Objective(Loc.T("objetivo.miel_sigue_motor"), RowHoney, Loc.T("objetivo.f_motor"), EnginePosition(repair));
                        return true;
                    }
                    if (repair.Step != RepairStep.Repair || !bot)
                        return false;
                    objective = new Objective(Loc.T("objetivo.miel_guardada"), RowHoney, Loc.T("objetivo.f_campista"), camper.PresentedPosition);
                    return true;
                case HoneyStage.Carried when honey.Inert && bot:
                    objective = new Objective(Loc.T("objetivo.miel_la_lleva"), RowHoney, Loc.T("objetivo.f_campista"), camper.PresentedPosition);
                    return true;
                case HoneyStage.OnTable when bot && camper.HoneyGuarding && camper.HoneyAboutToEat:
                    // His watch is over: he stands at the table eating it. The last chance.
                    objective = new Objective(Loc.T("objetivo.miel_se_la_come"), RowHoney, Loc.T("objetivo.f_miel"), honey.transform.position);
                    return true;
                case HoneyStage.OnTable when bot && camper.HoneyGuarding && (SeatedSteady(camper) || !camper.HoneyWatchStarted):
                    // Sitting by it (or about to sit, just after putting it down): lure him off the chair.
                    objective = new Objective(Loc.T("objetivo.miel_distrae"), RowHoney, Loc.T("objetivo.f_campista"), camper.PresentedPosition);
                    return true;
                case HoneyStage.OnTable:
                    // Lured off his chair, busy with the oil first, or gave up the chair: nobody guards it.
                    var key = !bot ? "objetivo.miel_roba" : camper.HoneyGuarding ? "objetivo.miel_roba_ya" : "objetivo.miel_libre";
                    objective = new Objective(Loc.T(key), RowHoney, Loc.T("objetivo.f_miel"), honey.transform.position);
                    return true;
                case HoneyStage.Taken when honey.IsHeld && !honey.Inert && bot && repair.Step == RepairStep.Repair:
                    // A teammate runs with it: keep the camper busy so the thief reaches the engine.
                    objective = new Objective(Loc.T("objetivo.miel_cubre"), RowHoney, Loc.T("objetivo.f_campista"), camper.PresentedPosition);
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

        #region The list

        private void UpdateObjectiveList(CarRepair repair, bool camper, Objective now)
        {
            var language = (int)Loc.Current;
            int key;
            if (camper)
            {
                key = 1 | ((now.Row + 1) << 2) | (language << 24);
            }
            else
            {
                var needed = MatchManager.Instance != null ? MatchManager.Instance.DisastersToWin : 2;
                var traps = TrapState(repair, TrapKind.Honey) | (TrapState(repair, TrapKind.Cone) << 3);
                var horn = repair.HornUsed ? 2 : HornAvailable(repair) ? 1 : 0;
                var gone = repair.Step >= RepairStep.Gone ? 1 : 0;
                key = 2 | ((now.Row + 1) << 2) | (traps << 6) | (horn << 12) | (gone << 14) | (Mathf.Clamp(needed, 0, 63) << 15) | (language << 24);
            }

            if (key != _listKey)
            {
                _listKey = key;
                if (camper)
                    FillCamperList(now.Row);
                else
                    FillGnomeList(repair, now.Row);
            }

            // Gnomes also read what the camper is doing (the old top line), as the list's last line.
            if (camper)
            {
                if (_listFooter.gameObject.activeSelf)
                    _listFooter.gameObject.SetActive(false);
                _lastFooter = null;
                return;
            }

            if (!_listFooter.gameObject.activeSelf)
                _listFooter.gameObject.SetActive(true);

            var camperNow = CamperObjective(repair, CamperInteractor(), false).Text;
            if (!ReferenceEquals(camperNow, _lastFooter))
            {
                _lastFooter = camperNow;
                _listFooter.SetText(string.Format(Loc.T("objetivo.el_campista"), camperNow));
            }
        }

        private const int TrapLater = 0, TrapNow = 1, TrapPlanted = 2, TrapBlew = 3, TrapMissed = 4, TrapEaten = 5;

        // How a trap's line reads. The honey stays "now" for its whole act (the window only shuts while the engine is carried, and
        // flickering "not yet" there read as broken); a trap that blew says so, and one whose act passed without it says it was missed.
        private static int TrapState(CarRepair repair, TrapKind trap)
        {
            if (repair.IsArmed(trap))
                return TrapPlanted;

            var act = trap == TrapKind.Honey ? 1 : 2;
            if (repair.ActSabotaged(act))
                return TrapBlew;
            if (trap == TrapKind.Honey && repair.HoneyState == HoneyStage.Eaten)
                return TrapEaten;
            if (trap == TrapKind.Honey && repair.HoneyRoutine && repair.HoneyState == HoneyStage.InCamper && repair.Step < RepairStep.Repair)
                return TrapLater;
            if (repair.WindowOpen(trap) || trap == TrapKind.Honey && repair.HoneyActOn)
                return TrapNow;

            var missed = trap == TrapKind.Honey ? repair.Step > RepairStep.Repair : repair.Step >= RepairStep.Gone;
            return missed ? TrapMissed : TrapLater;
        }

        private void FillCamperList(int current)
        {
            _listGoal.SetText(Loc.T("objetivo.meta_campista"));
            SetRow(0, Loc.T("objetivo.paso_motor"), CamperLook(0, current));
            SetRow(1, Loc.T("objetivo.paso_reparar"), CamperLook(1, current));
            SetRow(2, Loc.T("objetivo.paso_montar"), CamperLook(2, current));
            SetRow(3, Loc.T("objetivo.paso_arrancar"), CamperLook(3, current));
        }

        private static RowLook CamperLook(int row, int current) =>
            row < current ? RowLook.Done : row == current ? RowLook.Current : RowLook.Pending;

        private void FillGnomeList(CarRepair repair, int current)
        {
            var needed = MatchManager.Instance != null ? MatchManager.Instance.DisastersToWin : 2;
            _listGoal.SetText(Loc.T("objetivo.meta_gnomos"), needed);

            var gone = repair.Step >= RepairStep.Gone;
            SetTrapRow(RowHoney, Loc.T("objetivo.trampa_miel"), TrapState(repair, TrapKind.Honey), current == RowHoney, gone);
            SetTrapRow(RowCone, Loc.T("objetivo.trampa_pina"), TrapState(repair, TrapKind.Cone), current == RowCone, gone);

            RowLook horn;
            string hornText;
            if (repair.HornUsed)
            {
                horn = RowLook.Done;
                hornText = Loc.T("objetivo.fila_bocina");
            }
            else if (HornAvailable(repair))
            {
                horn = current == RowHorn ? RowLook.Current : RowLook.Pending;
                hornText = Loc.T("objetivo.fila_bocina");
            }
            else
            {
                horn = RowLook.Closed;
                hornText = Loc.T("objetivo.fila_bocina") + ": " + Loc.T("objetivo.estado_aun_no");
            }

            SetRow(RowHorn, hornText, gone ? RowLook.Closed : horn);

            for (var i = RowHorn + 1; i < ListRows; i++)
            {
                if (_listRows[i].gameObject.activeSelf)
                    _listRows[i].gameObject.SetActive(false);
            }
        }

        private void SetTrapRow(int row, string label, int state, bool current, bool gone)
        {
            var word = state switch
            {
                TrapPlanted => Loc.T("objetivo.estado_puesta"),
                TrapNow => Loc.T("objetivo.estado_ahora"),
                TrapBlew => Loc.T("objetivo.estado_estallo"),
                TrapMissed => Loc.T("objetivo.estado_escapo"),
                TrapEaten => Loc.T("objetivo.estado_comida"),
                _ => Loc.T("objetivo.estado_aun_no"),
            };
            var look = state == TrapBlew ? RowLook.Done
                : gone || state == TrapMissed || state == TrapEaten ? RowLook.Closed
                : current ? RowLook.Current
                : state == TrapPlanted ? RowLook.Planted
                : state == TrapNow ? RowLook.Pending
                : RowLook.Closed;
            SetRow(row, label + ": " + word, look);
        }

        // Only called when the list changes: building the struck string here allocates once per change, never per frame.
        private void SetRow(int index, string text, RowLook look)
        {
            var row = _listRows[index];
            if (!row.gameObject.activeSelf)
                row.gameObject.SetActive(true);

            row.SetText(look == RowLook.Done ? "<s>" + text + "</s>" : text);
            var theme = UiTheme.Safe;
            row.color = look switch
            {
                RowLook.Current => _beaconColor,
                RowLook.Done => UiTheme.WithAlpha(theme.cream, 0.45f),
                RowLook.Closed => UiTheme.WithAlpha(theme.cream, 0.45f),
                RowLook.Planted => _plantedColor,
                _ => theme.cream,
            };
            row.fontStyle = look == RowLook.Current ? FontStyles.Bold : FontStyles.Normal;
            _listBullets[index].enabled = look == RowLook.Current;
        }

        private void BuildObjectiveList(UiTheme theme)
        {
            var panel = NewImage("ObjectiveList", _root.transform, UiTheme.WithAlpha(theme.ink, 0.82f));
            _list = panel.gameObject;
            var rect = panel.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(24f, -24f);
            rect.sizeDelta = new Vector2(_listWidth, 0f);

            var layout = _list.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(18, 18, 12, 14);
            layout.spacing = 4f;
            layout.childAlignment = TextAnchor.UpperLeft;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            var fitter = _list.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _listTitle = ListText("Title", theme, 22f, theme.ember);
            _listTitle.SetText(Loc.T("objetivo.titulo"));
            _listGoal = ListText("Goal", theme, 26f, theme.cream);

            _listRows = new TMP_Text[ListRows];
            _listBullets = new Image[ListRows];
            for (var i = 0; i < ListRows; i++)
            {
                var row = ListText("Row" + i, theme, 24f, theme.cream);
                // Room on the left for the marker of the current line.
                row.margin = new Vector4(30f, 0f, 0f, 0f);
                _listRows[i] = row;

                var bullet = NewImage("Marker", row.transform, _beaconColor);
                bullet.sprite = TriangleSprite();
                var bulletRect = bullet.rectTransform;
                bulletRect.anchorMin = bulletRect.anchorMax = new Vector2(0f, 1f);
                bulletRect.pivot = new Vector2(0.5f, 0.5f);
                bulletRect.anchoredPosition = new Vector2(11f, -16f);
                bulletRect.sizeDelta = new Vector2(20f, 18f);
                // The triangle points down; turned a quarter it points at the text.
                bulletRect.localRotation = Quaternion.Euler(0f, 0f, 90f);
                bullet.enabled = false;
                _listBullets[i] = bullet;
            }

            _listFooter = ListText("Camper", theme, 21f, UiTheme.WithAlpha(theme.cream, 0.7f));
            _listFooter.fontStyle = FontStyles.Italic;
            _listFooter.gameObject.SetActive(false);

            // Refresh the title when the language changes (the rest is rebuilt through the list key).
            Loc.Changed += RefreshListTitle;
        }

        private void RefreshListTitle()
        {
            if (_listTitle != null)
                _listTitle.SetText(Loc.T("objetivo.titulo"));
        }

        private void OnDestroy() => Loc.Changed -= RefreshListTitle;

        private TMP_Text ListText(string name, UiTheme theme, float size, Color color)
        {
            var text = NewText(name, _list.transform, theme, size, color);
            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            return text;
        }

        #endregion
    }
}
