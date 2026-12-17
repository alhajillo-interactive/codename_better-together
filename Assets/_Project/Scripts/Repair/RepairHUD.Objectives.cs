using BetterTogether.Environment;
using BetterTogether.Interaction;
using BetterTogether.Localization;
using BetterTogether.Match;
using BetterTogether.Networking;
using BetterTogether.Player;
using BetterTogether.UI;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.Repair
{
    /// <summary>The current mission checklist and navigation, using MatchHUD's authored Objectives panel.</summary>
    public sealed partial class RepairHUD
    {
        private const int NoRow = -1;
        private const int CamperSteps = 4;
        // RowHoneySteal: the honey act's first half (Bryan, 2026-12-17: "roba la miel y ponla en un lugar seguro"); RowHoney: on the engine.
        // RowFirstHit: the gnomes' first mission (Bryan, 2026-12-17: "encuentra fruta y lánzasela al campista").
        private const int RowHoney = 0, RowCone = 1, RowHorn = 2, RowHoneySteal = 3, RowFirstHit = 4;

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

        private ObjectivePanel _objectives;
        private CarRepair _checklistRepair;
        private int _checklistRow = NoRow;
        private float _checklistHoldUntil;
        // The first mission: the nearest throwable to point at (looked up twice a second, no allocations) and whether one is in hand.
        private Carryable _nearestThrowable;
        private float _nextThrowableSearch;
        private bool _throwableInHand;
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

        // Carrying an item only changes the next step of its active act; it never selects another mission.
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
                if (item.Kind == RepairItemKind.Honey && IsMissionTrap(repair, TrapKind.Honey))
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
                if (item.Kind == RepairItemKind.Cone && IsMissionTrap(repair, TrapKind.Cone))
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

            // The first mission, before the honey: make him angry with a thrown fruit, so they learn what a throw does.
            if (FirstHitObjective(repair, from, carried, out var hitNow))
                return hitNow;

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

        // The gnomes' first mission (Bryan, 2026-12-17: "la primera misión debería ser lánzale fruta al campista, para que entiendan que el
        // campista se va a enojar cuando le lance"): find a fruit, then throw it at him. It is done at the first hit (any thrown item or
        // tin can, CarRepair.ScoreCamperHit) or once the honey is stolen anyway. A level without throwables skips it.
        private bool FirstHitObjective(CarRepair repair, Vector3 from, Carryable carried, out Objective objective)
        {
            objective = default;
            _throwableInHand = false;
            if (!repair.FirstHitMissionOn)
                return false;

            var bot = BetterTogether.Bot.CampistaBot.Instance;
            var botCamper = bot != null && bot.IsPresentable;
            if (carried != null && IsThrowable(carried))
            {
                _throwableInHand = true;
                objective = botCamper
                    ? new Objective(Loc.T("objetivo.fruta_lanzasela"), RowFirstHit, Loc.T("objetivo.f_campista"), bot.PresentedPosition)
                    : new Objective(Loc.T("objetivo.fruta_lanzasela"), RowFirstHit);
                return true;
            }

            var item = NearestThrowable(from);
            if (item == null)
                return false;

            objective = new Objective(Loc.T("objetivo.fruta_encuentra"), RowFirstHit, Loc.T("objetivo.f_fruta"), item.transform);
            return true;
        }

        // A thrown-at-the-camper item: one of the level's throwables (they carry ThrowJuice, GnoMore > V2 > Lanzables).
        private static bool IsThrowable(Carryable item) =>
            item != null && item.Throwable && item.TryGetComponent<ThrowJuice>(out _);

        // The nearest free throwable, fruit first (a stone only when no fruit is left). Looked up at most twice a second.
        private Carryable NearestThrowable(Vector3 from)
        {
            if (_nearestThrowable != null && FreeThrowable(_nearestThrowable) && Time.unscaledTime < _nextThrowableSearch)
                return _nearestThrowable;

            _nextThrowableSearch = Time.unscaledTime + 0.5f;
            _nearestThrowable = null;
            Carryable stone = null;
            var best = float.MaxValue;
            var bestStone = float.MaxValue;
            // The stones' shown name (ThrowablesBuilder names them "piedra"), in the current language: no allocation per item.
            var stoneName = Loc.FromSpanish("piedra");
            var items = Carryable.AllItems;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (!FreeThrowable(item) || !IsThrowable(item))
                    continue;

                var distance = (item.transform.position - from).sqrMagnitude;
                if (item.DisplayName == stoneName)
                {
                    if (distance < bestStone)
                    {
                        bestStone = distance;
                        stone = item;
                    }
                }
                else if (distance < best)
                {
                    best = distance;
                    _nearestThrowable = item;
                }
            }

            if (_nearestThrowable == null)
                _nearestThrowable = stone;
            return _nearestThrowable;
        }

        private static bool FreeThrowable(Carryable item) => item != null && !item.IsHeld && !item.IsPinned && !item.Inert;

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

        private static bool IsMissionTrap(CarRepair repair, TrapKind trap) =>
            MatchAct.ForStep(repair.Step) == (trap == TrapKind.Honey ? 1 : 2);

        // Navigation follows the active act. Objects from other acts can still be picked up normally.
        private static bool WorthFetching(CarRepair repair, TrapKind trap)
        {
            if (!IsMissionTrap(repair, trap) || repair.IsArmed(trap))
                return false;
            if (repair.WindowOpen(trap))
                return true;
            return trap == TrapKind.Honey && repair.HoneyActOn;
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

        private int MissionProgress(CarRepair repair, int row) => row switch
        {
            RowFirstHit => repair.CamperHit ? 2 : _throwableInHand ? 1 : 0,
            RowHoneySteal => repair.HoneyHidingStep,
            _ => repair.ObjectiveStep(row == RowHoney ? TrapKind.Honey : TrapKind.Cone),
        };

        // Stamps of a mission's checklist: two for the first hit (find, throw), three for the others.
        private static int MissionSteps(int row) => row == RowFirstHit ? 2 : 3;

        private static bool HasChecklist(int row) => row == RowHoney || row == RowCone || row == RowHoneySteal || row == RowFirstHit;

        private Objective ChecklistObjective(CarRepair repair, bool camper, Objective now)
        {
            if (_checklistRepair != repair || camper)
            {
                _checklistRepair = repair;
                _checklistRow = NoRow;
                _checklistHoldUntil = 0f;
            }
            if (camper) return now;
            // Show all three stamps briefly before advancing to the next mission. Urgent rescue/exit targets still take priority.
            if (HasChecklist(_checklistRow) && MissionProgress(repair, _checklistRow) == MissionSteps(_checklistRow)
                && !(now.Row == NoRow && now.HasTarget))
            {
                if (_checklistHoldUntil == 0f) _checklistHoldUntil = Time.unscaledTime + 2.5f;
                if (Time.unscaledTime < _checklistHoldUntil)
                    return new Objective(Loc.T("objetivo.sabotaje_completo"), _checklistRow);
            }
            _checklistRow = now.Row;
            _checklistHoldUntil = 0f;
            if (now.Row != RowCone) return now;
            var completed = repair.ObjectiveStep(TrapKind.Cone);
            var cone = repair.GetIngredient(TrapKind.Cone);
            if (completed is 1 or 2 && cone != null && !cone.IsHeld && !cone.Inert)
                return new Objective(Loc.T("objetivo.recoge_pina"), RowCone, Loc.T("objetivo.f_pina"), cone.transform);
            if (completed == 1 || completed == 2 && repair.WindowOpen(TrapKind.Cone))
                return new Objective(Loc.T(completed == 1 ? "objetivo.lleva_pina" : "objetivo.coloca_pina"), RowCone,
                    Loc.T("objetivo.f_escape"), repair.Exhaust.Position);
            return now;
        }

        private void UpdateObjectivePanel(CarRepair repair, bool camper, Objective now)
        {
            var view = MatchHUD.Instance != null ? MatchHUD.Instance.Objectives : null;
            if (view == null) return;
            if (_objectives != view)
            {
                if (_objectives != null) _objectives.Hide(this);
                _objectives = view;
            }
            _objectives.Show(this);
            if (!camper && now.Row == RowFirstHit)
            {
                var done = MissionProgress(repair, RowFirstHit);
                _objectives.SetTitle(Loc.T("objetivo.hazlo_enojar"));
                _objectives.SetCounter(done, 2);
                _objectives.SetVisibleRows(2);
                SetMissionStep(0, Loc.T("objetivo.fruta_encuentra"), done);
                SetMissionStep(1, Loc.T("objetivo.fruta_lanzasela"), done);
                return;
            }
            if (!camper && HasChecklist(now.Row))
            {
                var honey = now.Row == RowHoney;
                var hiding = now.Row == RowHoneySteal;
                var completed = MissionProgress(repair, now.Row);
                _objectives.SetTitle(Loc.T(hiding ? "objetivo.esconde_miel" : honey ? "objetivo.sabotea_motor" : "objetivo.sabotea_carro"));
                _objectives.SetCounter(completed, 3);
                _objectives.SetVisibleRows(3);
                SetMissionStep(0, hiding && completed == 0 ? now.Text : Loc.T(honey || hiding ? "objetivo.recoge_miel" : "objetivo.recoge_pina"), completed);
                SetMissionStep(1, Loc.T(hiding ? "objetivo.lleva_miel_escondite" : honey ? "objetivo.lleva_miel" : "objetivo.lleva_pina"), completed);
                var place = Loc.T(hiding ? "objetivo.deja_miel_escondite" : honey ? "objetivo.coloca_miel" : "objetivo.coloca_pina");
                if (!hiding && completed == 2 && !repair.WindowOpen(honey ? TrapKind.Honey : TrapKind.Cone)) place = now.Text;
                SetMissionStep(2, place, completed);
                return;
            }
            _objectives.SetTitle(Loc.T(camper ? "objetivo.meta_campista"
                : now.Row == RowHorn ? "objetivo.sabotea_bocina" : "objetivo.titulo"));
            if (camper) _objectives.SetCounter(now.Row, CamperSteps);
            else if (now.Row == RowHorn) _objectives.SetCounter(repair.HornUsed ? 1 : 0, 1);
            else _objectives.ClearCounter();
            _objectives.SetVisibleRows(1);
            _objectives.SetRow(0, now.Text, ObjectiveRowState.Current);
        }

        private void SetMissionStep(int index, string text, int completed)
        {
            _objectives.SetRow(index, text, index < completed ? ObjectiveRowState.Done
                : index == completed ? ObjectiveRowState.Current : ObjectiveRowState.Pending);
        }
    }
}
