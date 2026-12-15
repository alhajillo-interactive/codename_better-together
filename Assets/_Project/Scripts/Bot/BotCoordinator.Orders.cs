using BetterTogether.Diagnostics;
using BetterTogether.Gaze;
using BetterTogether.Interaction;
using BetterTogether.Player;
using Fusion;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Orders of the ping wheel (B2.5). The master receives them from <c>MatchManager.RPC_BotOrder</c> (already validated: the sender is a free
    /// human gnome) and hands them to <see cref="HandleOrder"/>, which picks the best free bot and answers at once: the bot that takes the order
    /// says "¡Voy!", and when nobody can the closest bot says "No llego" (or "No puedo" when the order is refused for risk). "¡Ayuda!" is
    /// contextual: a heavy item gets <see cref="RequestCarryHelp"/>, a cage or a stone gnome a rescue, a coop spot an offer
    /// (<see cref="TryStartHumanOffer"/> for that human) and anything else is "Ven". Master only; a new master starts with no orders.
    /// </summary>
    public sealed partial class BotCoordinator
    {
        private BotOrderSettings _orders = new();

        /// <summary>Balance values of the orders of the wheel. Never null.</summary>
        public BotOrderSettings Orders
        {
            get => _orders;
            set => _orders = value ?? new BotOrderSettings();
        }

        /// <summary>
        /// A human gnome gave an order with the wheel. <paramref name="target"/> is what it was looking at (may be null). Returns true when a bot
        /// took it; otherwise the closest bot has already said why. <see cref="BotOrderKind.Cancel"/> cancels what the human ordered.
        /// </summary>
        public bool HandleOrder(PlayerCharacter human, byte kind, Vector3 point, NetworkBehaviour target)
        {
            if (human == null || !IsHumanGnome(human))
                return false;

            if (kind == BotOrderKind.Cancel)
            {
                CancelOrdersOf(human);
                return true;
            }

            if (kind > BotOrderKind.Distract)
                return false;

            var raw = human.Participant.Raw;
            var ok = !IsFrozen(human) && (kind == BotOrderKind.Help ? HandleHelp(human, point, target) : GiveOrder(kind, point, raw));

            if (Telemetry.Enabled)
                Telemetry.Begin("bot_order_cmd", human).Int("kind", kind).Int("ok", ok ? 1 : 0).Send();

            return ok;
        }

        // "Ven", "Torre aquí" and "Distrae": the best free bot walks to the point.
        private bool GiveOrder(byte kind, Vector3 point, int senderRaw)
        {
            var brain = PickFreeBot(point, null, float.MinValue, out _);
            var near = brain != null && FlatDistance(brain, point) <= _orders.maxBotDistance;
            if (near && brain.TryOrder(kind, point, senderRaw, _orders, _now))
            {
                brain.Say(BotBark.Voy, senderRaw);
                return true;
            }

            // Nobody can: the closest bot answers, "No puedo" when a free bot was in reach but the order is unsafe (Distrae) and "No llego" otherwise.
            NearestBrain(point)?.Say(kind == BotOrderKind.Distract && near ? BotBark.NoPuedo : BotBark.NoLlego, senderRaw);
            return false;
        }

        private bool HandleHelp(PlayerCharacter human, Vector3 point, NetworkBehaviour target)
        {
            var radius = _orders.helpContextRadius;
            var raw = human.Participant.Raw;
            target = ValidTarget(human, point, target, radius);

            // 1. A heavy item: the second holder, like the signal of B2.4 but explicit.
            var item = target as Carryable;
            if (item == null || item.GnomesRequired != 2)
                item = FindHeavyItem(point);

            if (item != null)
            {
                if (RequestCarryHelp(human, item))
                {
                    var carrier = BrainCarrying(item);
                    carrier?.Say(BotBark.Voy, raw);
                    return carrier != null;
                }

                NearestBrain(item.transform.position)?.Say(BotBark.NoLlego, raw);
                return false;
            }

            // 2. A caged or stone gnome: the best free bot goes to free it.
            if (target is GnomeCage || target is Petrifiable || HasTroubleNear(point, radius))
            {
                var brain = PickFreeBot(point, null, float.MinValue, out _);
                if (brain != null && FlatDistance(brain, point) <= _orders.maxBotDistance && brain.TryOrderRescue(point, radius, _now))
                {
                    brain.Say(BotBark.Voy, raw);
                    return true;
                }

                NearestBrain(point)?.Say(BotBark.NoLlego, raw);
                return false;
            }

            // 3. A coop spot (a ledge, a base): one bot offers its hands or its back to this human.
            var recipe = FindRecipeAt(point, radius);
            if (recipe != null)
            {
                _lastOfferBrain = null;
                if (TryStartHumanOffer(recipe, WatchDwellSeconds, human) && _lastOfferBrain != null)
                {
                    _lastOfferBrain.Say(BotBark.Voy, raw);
                    return true;
                }

                NearestBrain(point)?.Say(BotBark.NoLlego, raw);
                return false;
            }

            // 4. Nothing to help with where they look: the closest bot just comes.
            return GiveOrder(BotOrderKind.Come, point, human.Participant.Raw);
        }

        /// <summary>The master refused an order of <paramref name="human"/> (it could not be given now): the closest bot says "No puedo" to them.</summary>
        public void RefuseOrder(PlayerCharacter human, Vector3 point)
        {
            if (human != null)
                NearestBrain(point)?.Say(BotBark.NoPuedo, human.Participant.Raw);
        }

        /// <summary>Cancels (silently) the orders of bots whose human left, is no longer a gnome or no longer exists. 5 Hz.</summary>
        private void DropOrphanOrders()
        {
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || !brain.HasOrder)
                    continue;

                var raw = brain.OrderSenderRaw;
                var present = false;
                var all = PlayerCharacter.All;
                for (var i = 0; i < all.Count && !present; i++)
                    present = IsHumanGnome(all[i]) && all[i].Participant.Raw == raw;

                if (!present)
                    brain.CancelOrder(0); // Also takes the "Torre aqui" offer down.
            }
        }

        // The target the client names is untrusted: same runner, a live object near the point (plus its own size) and not absurdly far from the sender.
        private NetworkBehaviour ValidTarget(PlayerCharacter human, Vector3 point, NetworkBehaviour target, float radius)
        {
            if (target == null || target.Runner != _runner || target.Object == null || !target.Object.IsValid)
                return null;

            var size = target is Carryable item ? item.HoldHalfExtents.magnitude : 0f;
            var reach = radius + size;
            if ((target.transform.position - point).sqrMagnitude > reach * reach)
                return null;

            var far = _orders.maxOrderRange + size;
            return (target.transform.position - human.transform.position).sqrMagnitude <= far * far ? target : null;
        }

        // The human repeated a ping on the marker of its order: the bots they ordered go back to their business.
        private void CancelOrdersOf(PlayerCharacter human)
        {
            var raw = human.Participant.Raw;
            for (var seat = 1; seat < _brains.Length; seat++)
                _brains[seat]?.CancelOrder(raw);

            for (var i = 0; i < MaxJobs; i++)
            {
                var job = _jobs[i];
                if (job.Status == CoopJob.JobStatus.Running && job.HumanSlot >= 0 && job.GetSlot(job.HumanSlot) == human)
                    job.Cancel("human_cancel", _now);
            }

            for (var i = 0; i < MaxCarryJobs; i++)
            {
                var job = _carryJobs[i];
                if (job.Status == CarryJob.CarryStatus.Running && job.Kind == CarryJob.CarryKind.HelpHuman && job.Human == human)
                    job.Cancel("human_cancel", _now);
            }
        }

        private Carryable FindHeavyItem(Vector3 point)
        {
            var items = Carryable.AllItems;
            for (var i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (item != null && item.GnomesRequired == 2 && !item.IsPinned && !item.Inert && PingOnItem(item, point))
                    return item;
            }

            return null;
        }

        private GnomeBotBrain BrainCarrying(Carryable item)
        {
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain != null && brain.CarryJob != null && brain.CarryJob.Item == item)
                    return brain;
            }

            return null;
        }

        // A caged gnome or a stone gnome (not carried, not locked in a cage) within the radius of the point.
        private bool HasTroubleNear(Vector3 point, float radius)
        {
            var radiusSqr = radius * radius;
            var cages = GnomeCage.All;
            for (var i = 0; i < cages.Count; i++)
            {
                var cage = cages[i];
                if (cage != null && cage.Runner == _runner && cage.Occupant != null && FlatSqr(cage.ExitPoint.position - point) <= radiusSqr)
                    return true;
            }

            var all = Petrifiable.All;
            for (var i = 0; i < all.Count; i++)
            {
                var stone = all[i];
                if (stone != null && stone.Runner == _runner && stone.IsStone && !stone.IsLockedInCage && FlatSqr(stone.transform.position - point) <= radiusSqr)
                    return true;
            }

            return false;
        }

        // The recipe that uses the coop spot nearest to the point (within the radius), or null.
        private CoopRecipe FindRecipeAt(Vector3 point, float radius)
        {
            CoopSpot best = null;
            var bestSqr = radius * radius;
            var spots = CoopSpot.All;
            for (var i = 0; i < spots.Count; i++)
            {
                var spot = spots[i];
                var offset = spot.transform.position - point;
                var sqr = FlatSqr(offset);
                if (sqr <= bestSqr && Mathf.Abs(offset.y) <= radius)
                {
                    bestSqr = sqr;
                    best = spot;
                }
            }

            if (best == null)
                return null;

            for (var r = 0; r < _recipes.Length; r++)
            {
                var steps = _recipes[r] != null ? _recipes[r].Steps : null;
                if (steps == null)
                    continue;

                for (var s = 0; s < steps.Length; s++)
                {
                    if (steps[s].spotId == best.Id)
                        return _recipes[r];
                }
            }

            return null;
        }

        // The usable bot closest to the point (any state): the one that answers when nobody can take the order.
        private GnomeBotBrain NearestBrain(Vector3 point)
        {
            GnomeBotBrain best = null;
            var bestSqr = float.MaxValue;
            for (var seat = 1; seat < _brains.Length; seat++)
            {
                var brain = _brains[seat];
                if (brain == null || brain.Character == null || !brain.Character.IsBotSimulated)
                    continue;

                var sqr = FlatSqr(brain.Character.transform.position - point);
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = brain;
                }
            }

            return best;
        }

        private static float FlatDistance(GnomeBotBrain brain, Vector3 point) => Mathf.Sqrt(FlatSqr(brain.Character.transform.position - point));

        private static float FlatSqr(Vector3 offset)
        {
            offset.y = 0f;
            return offset.sqrMagnitude;
        }
    }
}
