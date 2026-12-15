using BetterTogether.Environment;
using BetterTogether.Interaction;
using BetterTogether.Match;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// The burrow's way out (Bryan 2026-12-01): the key mushroom goes up a tower of three by the central trunk, hand to hand, and the
    /// top gnome puts it in (<see cref="BurrowKeySlot"/>); the round door opens. The bots do it with whoever is there:
    /// - three bots (the human plays the camper or is elsewhere): one picks the key up and stands at the trunk's foot, the other two climb
    ///   onto it, the key is passed up and the top one puts it in;
    /// - a human gnome and two bots: the bots build a tower of two at the trunk with the key and call the human to the top ("¡Súbete
    ///   arriba del todo!"); the key is passed up to them and they put it in with E;
    /// - a human holding the key by the trunk is the base ("¡Quieto ahí, que subimos!"): the bots climb onto them and the human passes it up.
    /// It starts when the human goes for the way out (holds the key, or stands by the key or the trunk), after
    /// <see cref="BotBalance.keyAutoSeconds"/> of tutorial, at once with no human gnome, or when the clock runs with the door still shut.
    /// Once the door opens the bots step down and walk out of it.
    /// <para>
    /// Plain C#, master only, nothing networked, no allocation. Each tick reads the world as it is (who holds the key, who rides whom), so
    /// nothing must be remembered: a new master claims the bots again a second later and carries on from the replicated stacks and holder
    /// (a bot left riding with no plan steps down by itself, one holding the key is claimed with it). A late joiner is just another gnome.
    /// A player who leaves mid-tower: the tower comes apart by itself (their stack goes) and the key drops where they were (Carryable);
    /// the next tick a bot picks it up again.
    /// </para>
    /// </summary>
    public sealed partial class BotDirector
    {
        private bool _keyOn;
        private bool _keyOpen;
        private float _keyHeldSince = -1f;
        private float _keyNextAsk;
        private float _keyNextFind;
        private float _keyExitUntil;
        private Carryable _key;

        // 1 Hz, from Decide: true when the key decides the plan of this second (the other plans wait).
        private bool TryKey(MatchManager match, PlayerCharacter focus, float now)
        {
            var slot = BurrowKeySlot.Current;
            var key = FindKey(now);
            if (slot == null || key == null)
            {
                if (_keyOn)
                    EndKey("key_gone");
                return false;
            }

            if (slot.IsOpen)
            {
                if (!_keyOpen)
                {
                    _keyOpen = true;
                    _keyExitUntil = now + B.keyExitSeconds;
                    if (_keyOn)
                        PingBy(SeatTina, slot.ExitPoint, BotBark.Abierta, now);
                }

                if (!_keyOn)
                    return false;

                if (now > _keyExitUntil || !AnyKeySeat())
                {
                    EndKey("door_open");
                    return false;
                }

                SetPlan(DirectorMode.Start, DirectorStrategy.Tutorial, "key_exit");
                return true;
            }

            _keyOpen = false;
            if (match.TutorialHeld)
            {
                if (_keyHeldSince < 0f)
                    _keyHeldSince = now;
            }
            else
            {
                _keyHeldSince = -1f;
            }

            if (!_keyOn && !KeyWanted(match, focus, slot, key, now))
                return false;

            if (!_keyOn)
            {
                _keyOn = true;
                _keyNextAsk = now;
                // The way out, said once: Tina pings the trunk.
                PingBy(SeatTina, slot.PinPoint != null ? slot.PinPoint.position : slot.TowerFoot, BotBark.AlTronco, now);
            }

            _c.KeyBusy = true;
            CancelOrders(now);
            SetPlan(DirectorMode.Start, DirectorStrategy.Tutorial, "key");
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task != Task.Key)
                    ClaimForKey(seat, key, now);
            }

            return true;
        }

        private bool KeyWanted(MatchManager match, PlayerCharacter focus, BurrowKeySlot slot, Carryable key, float now)
        {
            // No human gnome to wait for, or the clock already runs with everybody shut in.
            if (focus == null || !match.TutorialHeld)
                return true;

            if (_keyHeldSince >= 0f && now - _keyHeldSince >= B.keyAutoSeconds)
                return true;

            // The human goes for the way out: holds the key, or stands by the key or the trunk.
            if (focus.TryGetComponent<PlayerInteractor>(out var interactor) && key.IsHeldBy(interactor))
                return true;

            var human = focus.transform.position;
            var near = B.tutorialExitNear * 0.5f;
            return Flat(human - key.transform.position) <= near || Flat(human - slot.TowerFoot) <= near;
        }

        // The key Carryable of the scene, looked up again at most once a second while it is missing.
        private Carryable FindKey(float now)
        {
            if (_key != null && _key.Object != null && _key.Object.IsValid)
                return _key;

            _key = null;
            if (now < _keyNextFind)
                return null;

            _keyNextFind = now + 1f;
            var all = Carryable.AllItems;
            for (var i = 0; i < all.Count; i++)
            {
                if (all[i] != null && all[i].TryGetComponent<BurrowKey>(out _))
                {
                    _key = all[i];
                    break;
                }
            }

            return _key;
        }

        // A bot joins the routine: free for a job, or the one that holds the key (a new master finds it with the key in its hands).
        private void ClaimForKey(int seat, Carryable key, float now)
        {
            var brain = _brains[seat];
            if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated || brain.IsStoneOrCaptured || brain.InJob)
                return;

            var holdsKey = brain.Interactor != null && key.IsHeldBy(brain.Interactor);
            // A bot on an order of the wheel belongs to the human who gave it (the player's orders come first).
            if (!holdsKey && (!brain.IsFreeForJob(now) || brain.HasOrder))
                return;

            if (_slots[seat].task != Task.None)
                Release(seat, "key");

            if (brain.InMischief && !holdsKey)
                return; // A gag or the lookout has it: next second.

            brain.MischiefBegin();
            _slots[seat] = new Slot { task = Task.Key, nextFace = now };
        }

        private bool AnyKeySeat()
        {
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task == Task.Key)
                    return true;
            }

            return false;
        }

        private void EndKey(string reason)
        {
            _keyOn = false;
            _c.KeyBusy = false;
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task == Task.Key)
                    Release(seat, reason);
            }
        }

        // ---- 5 Hz ----

        private void TickKey(float now)
        {
            if (!_keyOn)
                return;

            var slot = BurrowKeySlot.Current;
            var key = _key;
            if (slot == null || key == null || key.Object == null || !key.Object.IsValid)
            {
                EndKey("key_gone");
                return;
            }

            // A bot that something with priority took (stone, cage, a job) leaves the routine; nothing to undo.
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task != Task.Key)
                    continue;

                var b = _brains[seat];
                if (b == null || b.Character == null || !b.InMischief || b.IsStoneOrCaptured || b.InJob)
                {
                    _slots[seat] = default;
                    if (b != null && b.InMischief)
                        b.MischiefEnd();
                }
            }

            if (slot.IsOpen)
            {
                TickKeyExit(slot, now);
                return;
            }

            if (key.IsPinned)
                return; // In the socket: the door opens on the next render.

            var holder = key.FirstHolder;
            if (holder == null)
            {
                TickKeyFetch(key, slot, now);
                return;
            }

            if (!holder.TryGetComponent<GnomeStack>(out var holderStack))
                return;

            var baseStack = holderStack.Base;
            var baseIsHuman = baseStack.TryGetComponent<PlayerCharacter>(out var baseCharacter) && !baseCharacter.IsBot;
            var basePosition = baseStack.transform.position;

            // The key goes up: a bot holding it with somebody on its head passes it on; at the top of a tall enough tower, it goes in.
            var keySeat = SeatOf(holder);
            if (keySeat > 0)
            {
                if (holderStack.Rider != null)
                    holderStack.TryPassCarried(true);
                else if (holderStack.TowerHeight >= slot.TowerHeight && slot.CanPlace(holder))
                    holder.TryUseCarriedItem();
            }
            else if (holderStack.Rider == null && holderStack.TowerHeight >= slot.TowerHeight && slot.CanPlace(holder))
            {
                AskHuman(BotBark.PonLaLlave, slot.PinPoint != null ? slot.PinPoint.position : basePosition, now);
            }

            // The base stands at the trunk's foot: a bot base walks there (with its riders, slowly); a human base must come close.
            var baseReady = baseIsHuman
                ? baseStack.Rider != null || Flat(basePosition - TrunkAxis(slot)) <= B.keyHumanBaseRadius
                : Flat(basePosition - slot.TowerFoot) <= B.keyFootTolerance;
            var baseSeat = baseIsHuman ? 0 : SeatOf(baseStack.Interactor);
            if (baseSeat > 0)
            {
                var brain = _brains[baseSeat];
                if (!baseReady)
                    Walk(brain, slot.TowerFoot, B.keyFootTolerance * 0.6f);
                else if (brain.MischiefArrived || now >= _slots[baseSeat].nextFace)
                {
                    _slots[baseSeat].nextFace = now + 1f;
                    brain.MischiefFace(TrunkAxis(slot));
                }
            }
            else if (baseIsHuman && !baseReady)
            {
                // The human holds it away from the trunk: the bots wait there and call them over.
                AskHuman(BotBark.AlTronco, TrunkAxis(slot), now);
            }

            // The others climb onto the base one by one until the tower is tall enough; a bot already up holds still.
            var height = baseStack.TowerHeight;
            var climberSent = false;
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task != Task.Key || seat == baseSeat)
                    continue;

                var brain = _brains[seat];
                var stack = brain.MischiefStack;
                if (stack == null)
                    continue;

                if (stack.IsRiding || stack.Rider != null)
                {
                    brain.MischiefHold();
                    continue;
                }

                if (!baseReady || height >= slot.TowerHeight || climberSent)
                {
                    StandBy(seat, brain, slot, basePosition, now);
                    continue;
                }

                // The climber comes from the side away from the trunk (the trunk would hide the base from its eyes).
                climberSent = true;
                var away = basePosition - TrunkAxis(slot);
                away.y = 0f;
                var approach = basePosition + (away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.forward) * B.keyReach;
                if (Flat(brain.Character.transform.position - basePosition) <= B.keyReach + 0.15f)
                {
                    brain.MischiefFace(basePosition);
                    if (stack.TryClimbOnto(baseStack) && baseIsHuman)
                        AskHuman(BotBark.Quieto, basePosition, now);
                }
                else
                {
                    Walk(brain, approach, 0.2f);
                }
            }

            // Two bots up and the top still missing: only the human can finish the tower.
            if (baseReady && !climberSent && height < slot.TowerHeight && !baseIsHuman && _focus != null)
                AskHuman(BotBark.SubeArriba, basePosition + Vector3.up * (0.4f * height), now);
        }

        // Nobody holds the key: the nearest free bot on its feet goes and takes it; the others wait by the trunk.
        private void TickKeyFetch(Carryable key, BurrowKeySlot slot, float now)
        {
            var keyPosition = key.transform.position;
            var fetcher = 0;
            var best = float.MaxValue;
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task != Task.Key)
                    continue;

                var stack = _brains[seat].MischiefStack;
                if (stack != null && stack.IsRiding)
                {
                    // A tower left without its key comes apart (the base below was waiting for it).
                    stack.RequestDismount(false, Vector3.zero);
                    continue;
                }

                if (stack != null && stack.Rider != null)
                    continue;

                var distance = Flat(_brains[seat].Character.transform.position - keyPosition);
                if (distance < best)
                {
                    best = distance;
                    fetcher = seat;
                }
            }

            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task != Task.Key || seat == fetcher)
                    continue;

                var stack = _brains[seat].MischiefStack;
                if (stack == null || (!stack.IsRiding && stack.Rider == null))
                    StandBy(seat, _brains[seat], slot, slot.TowerFoot, now);
            }

            if (fetcher == 0)
                return;

            var brain = _brains[fetcher];
            if (best <= B.keyReach + 0.35f && brain.Interactor != null && brain.Interactor.TryInteract(key))
            {
                brain.MischiefHold();
                return;
            }

            Walk(brain, keyPosition, Mathf.Min(B.keyReach, 0.35f));
        }

        // A walk of the routine. One that failed (the route was blocked a moment) starts afresh: a walk keeps its failed flag otherwise.
        private static void Walk(GnomeBotBrain brain, Vector3 point, float stop)
        {
            if (brain.MischiefFailed)
                brain.MischiefHold();
            brain.MischiefWalk(point, false, 1f, stop);
        }

        // Waiting near the tower, on the far side of the trunk from the base, facing it.
        private void StandBy(int seat, GnomeBotBrain brain, BurrowKeySlot slot, Vector3 towerAt, float now)
        {
            var axis = TrunkAxis(slot);
            var side = axis - towerAt;
            side.y = 0f;
            side = side.sqrMagnitude > 0.0001f ? side.normalized : Vector3.forward;
            var spot = axis + Quaternion.Euler(0f, seat == SeatTina ? 60f : -60f, 0f) * side * 1.2f;
            if (Flat(brain.Character.transform.position - spot) > 0.6f)
            {
                Walk(brain, spot, 0.4f);
                return;
            }

            if (now >= _slots[seat].nextFace)
            {
                _slots[seat].nextFace = now + 1f;
                brain.MischiefFace(towerAt);
            }
        }

        // The door is open: down from the tower and out of it; each bot is given back once outside or after keyExitSeconds.
        private void TickKeyExit(BurrowKeySlot slot, float now)
        {
            var any = false;
            for (var seat = 1; seat < _slots.Length; seat++)
            {
                if (_slots[seat].task != Task.Key)
                    continue;

                any = true;
                var brain = _brains[seat];
                var stack = brain.MischiefStack;
                if (stack != null && stack.IsRiding)
                {
                    var outward = slot.ExitPoint - brain.Character.transform.position;
                    outward.y = 0f;
                    stack.RequestDismount(true, outward.sqrMagnitude > 0.0001f ? outward.normalized : Vector3.forward);
                    continue;
                }

                if (stack != null && stack.Rider != null)
                {
                    brain.MischiefHold();
                    continue;
                }

                if (now > _keyExitUntil || brain.MischiefArrived || Flat(brain.Character.transform.position - slot.ExitPoint) < 1f)
                {
                    Release(seat, "key_out");
                    continue;
                }

                Walk(brain, slot.ExitPoint, 0.8f);
            }

            if (!any)
                EndKey("door_open");
        }

        private void AskHuman(BotBark line, Vector3 place, float now)
        {
            if (now < _keyNextAsk || _focus == null)
                return;

            _keyNextAsk = now + B.keyAskSeconds;
            PingBy(SeatTina, place, line, now);
        }

        private static Vector3 TrunkAxis(BurrowKeySlot slot)
        {
            var axis = slot.PinPoint != null ? slot.PinPoint.position : slot.transform.position;
            axis.y = slot.TowerFoot.y;
            return axis;
        }

        // The seat of the bot behind this interactor, or 0 (a human, or a bot of another master).
        private int SeatOf(PlayerInteractor interactor)
        {
            if (interactor == null)
                return 0;

            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain != null && brain.Interactor == interactor && brain.Character != null && brain.Character.IsBotSimulated)
                    return seat;
            }

            return 0;
        }

        private void ResetKey()
        {
            _keyOn = false;
            _keyOpen = false;
            _keyHeldSince = -1f;
            _keyNextAsk = 0f;
            _keyNextFind = 0f;
            _key = null;
            _c.KeyBusy = false;
        }
    }
}
