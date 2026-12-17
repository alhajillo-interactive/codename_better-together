using BetterTogether.Match;
using BetterTogether.Player;
using BetterTogether.Repair;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>
    /// Feeds the V2 camper animations (CampistaV2Animator) from the bot's replicated state, the same on every peer:
    /// - what he does (CampistaBot.Action / ActionSeq): grab, put down, repair (oil, then the tools in a loop), start the car,
    ///   brake and kick when he spots a gnome; Ninguna ends a loop;
    /// - what he carries (CampistaBot.Carry): the engine or a gnome in both arms, the oil or the tools in one hand;
    /// - anger level = the stage of the rage meter (CampistaBot.RageTier: 0 calm, 1 angry, 2 furious);
    /// - a tantrum when an annoyance takes the rage to a stage edge (CampistaBot.TantrumSeq / TantrumLevel);
    /// - each trap that bursts (CarRepair.Bursts / LastBurstKind): honey → oil in the face, exhaust cone → explosion, followed by
    ///   the tantrum of that disaster, the final one (on the floor) when it is the one that loses the match;
    /// - the camera flash (CampistaBot.FlashSeq) → photo;
    /// - gnomes win (MatchManager.Result) → the final tantrum, then the floor loop for good;
    /// - the honey break (CampistaBot.Seated): on his chair, in the seated clip of CarRepair, hips on its seat.
    /// Presentation only (LateUpdate), reads only replicated values through their owners' guarded getters. Late joiner: the
    /// first frame only records the counters (no old reactions replayed) and, if the match is already lost, snaps him onto the
    /// floor. Master change: the counters are replicated, nothing is lost. A gnome leaving changes nothing here.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-20)]
    public sealed class CampistaBotAnimationV2 : MonoBehaviour
    {
        [SerializeField] private CampistaBot _bot;
        [SerializeField] private CampistaV2Animator _animator;

        private bool _primed;
        private byte _shownBursts;
        private byte _shownFlash;
        private byte _shownAction;
        private byte _shownTantrum;
        private bool _shownLost;
        // Running from the bees after the honey (CampistaBot.BeeFlee): shown as locomotion, then the burst's tantrum.
        private bool _shownFlee;
        private CampistaAccion _fleeTantrum;

        private void Awake()
        {
            if (_bot == null)
                _bot = GetComponent<CampistaBot>();
            if (_animator == null)
                _animator = GetComponent<CampistaV2Animator>();
        }

        private void LateUpdate()
        {
            if (_bot == null || _animator == null || !_bot.IsPresentable)
            {
                _primed = false;
                return;
            }

            var repair = CarRepair.Current;
            var disasters = repair != null && repair.IsReady ? repair.Disasters : 0;
            var bursts = repair != null && repair.IsReady ? repair.Bursts : (byte)0;
            var match = MatchManager.Instance;
            var needed = match != null ? match.DisastersToWin : 2;
            var lost = match != null && match.Result == MatchResult.GnomesWin;

            if (!_primed)
            {
                _primed = true;
                _shownBursts = bursts;
                _shownFlash = _bot.FlashSeq;
                _shownAction = _bot.ActionSeq;
                _shownTantrum = _bot.TantrumSeq;
                _shownLost = lost;
                _shownFlee = _bot.FleeingBees;
                if (lost)
                    _animator.Snap(CampistaAccion.BerrincheSuelo);
            }

            _animator.SetGait(_bot.GaitWalkSpeed, _bot.GaitRunSpeed, _bot.GaitCarrySpeed);
            PresentSeat(repair, lost);
            _animator.SetAnger(Mathf.Max(_bot.RageTier, Mathf.Min(disasters, 2)));
            var reacting = _animator.Current is CampistaAccion.Explosion or CampistaAccion.ChorroEnCara or CampistaAccion.Berrinche1
                or CampistaAccion.Berrinche2 or CampistaAccion.BerrincheFinal or CampistaAccion.BerrincheSuelo;
            if (!lost && !reacting)
                _animator.SetCarry(_bot.Carry);

            if (lost && !_shownLost)
            {
                _shownLost = true;
                // The last burst's reaction already queued the final tantrum; otherwise (the camper left, say) play it now.
                if (!reacting)
                {
                    _animator.SetCarry(CampistaCarga.Nada);
                    _animator.Play(CampistaAccion.BerrincheFinal);
                }
            }

            if (bursts != _shownBursts)
            {
                _shownBursts = bursts;
                var reaction = repair.LastBurstKind == TrapKind.Honey ? CampistaAccion.ChorroEnCara : CampistaAccion.Explosion;
                var tantrum = disasters >= needed || lost ? CampistaAccion.BerrincheFinal
                    : disasters <= 1 ? CampistaAccion.Berrinche1 : CampistaAccion.Berrinche2;
                _animator.SetCarry(CampistaCarga.Nada);
                // The honey with the bees after it: the splash alone; he runs (locomotion) and the tantrum comes once he stops.
                var bees = reaction == CampistaAccion.ChorroEnCara && _bot.FleesBees;
                _fleeTantrum = tantrum;
                _animator.Play(reaction, bees ? CampistaAccion.Ninguna : tantrum);
                _shownAction = _bot.ActionSeq; // A trap's reaction wins over the action that set it off (the repair, the start).
                return;
            }

            var fleeing = _bot.FleeingBees;
            if (fleeing != _shownFlee)
            {
                _shownFlee = fleeing;
                if (fleeing)
                {
                    _animator.Stop(); // Off his face and running.
                    return;
                }
                if (_fleeTantrum != CampistaAccion.Ninguna)
                {
                    _animator.Play(_fleeTantrum);
                    _fleeTantrum = CampistaAccion.Ninguna;
                    _shownAction = _bot.ActionSeq;
                    return;
                }
            }

            if (_bot.TantrumSeq != _shownTantrum)
            {
                _shownTantrum = _bot.TantrumSeq;
                if (!lost && !reacting)
                {
                    _animator.SetCarry(CampistaCarga.Nada);
                    _animator.Play(_bot.TantrumLevel >= 2 ? CampistaAccion.Berrinche2 : CampistaAccion.Berrinche1);
                    _shownAction = _bot.ActionSeq;
                    return;
                }
            }

            if (_bot.ActionSeq != _shownAction)
            {
                _shownAction = _bot.ActionSeq;
                if (!lost && !reacting)
                    PlayAction(_bot.Action);
            }

            if (_bot.FlashSeq != _shownFlash)
            {
                _shownFlash = _bot.FlashSeq;
                if (!_animator.IsBusy && !lost)
                    _animator.Play(CampistaAccion.Foto);
            }
        }

        // The honey break: on his chair while the bot sits (replicated), the seat and the pose are the scene's (CarRepair). The bot
        // stands up by itself for anything else (a chase, a startle, a tantrum drop NetSeated); the lost match stands him up here.
        private void PresentSeat(CarRepair repair, bool lost)
        {
            var seat = repair != null && repair.IsReady ? repair.Seat : null;
            var clip = repair != null ? repair.SitClip : null;
            if (_bot.Seated && !lost && seat != null && clip != null)
                _animator.Sit(clip, seat.position, Quaternion.Euler(0f, seat.eulerAngles.y, 0f));
            else
                _animator.StandUp();
        }

        private void PlayAction(CampistaAccion action)
        {
            switch (action)
            {
                case CampistaAccion.Ninguna:
                    if (_animator.Current is CampistaAccion.EcharAceite or CampistaAccion.Reparar)
                        _animator.Stop();
                    break;
                case CampistaAccion.EcharAceite:
                    // The oil first, then the tools until the hold ends.
                    _animator.Play(CampistaAccion.EcharAceite, CampistaAccion.Reparar);
                    break;
                default:
                    _animator.Play(action);
                    break;
            }
        }
    }
}
