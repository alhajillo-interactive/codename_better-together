using System.Collections;
using BetterTogether.Player;
using UnityEngine;

namespace BetterTogether.Diagnostics
{
    /// <summary>
    /// Offline review of the V2 camper animations (no Fusion): the camper plays the match flow on his own in a scene the editor
    /// menu builds (GnoMore > V2 > Campista > V2: Demo de la secuencia). Engine → table, oil → table, a gnome shows up (stop and
    /// photo), tools → table, pour the oil and repair (oil in the face if the prank is on: take + tantrum 1, then he walks angry),
    /// a gnome too close (stop and kick), the engine to the car, start it (plugged exhaust: explosion, final tantrum, end).
    /// Placeholder props only: this is for judging the poses, timing and the anger escalation.
    /// </summary>
    public sealed class CampistaV2Demo : MonoBehaviour
    {
        [SerializeField] private CampistaV2Animator _camper;
        [Tooltip("Where things are: engine, table, oil, tools, car, and the gnome that shows up.")]
        [SerializeField] private Transform _engine, _table, _oil, _tools, _car, _gnome;
        [Tooltip("Gnome prank 1: the engine spits oil in his face while he repairs it.")]
        [SerializeField] private bool _oilPrank = true;
        [Tooltip("Gnome prank 2: the exhaust is plugged, the car explodes when he starts it (final tantrum).")]
        [SerializeField] private bool _exhaustPrank = true;
        [Tooltip("Walking speed (m/s) at anger 0, 1 and 2, and with the engine in his arms.")]
        [SerializeField] private Vector4 _speeds = new(2.2f, 2.6f, 3f, 1.4f);
        [SerializeField, Min(0f)] private float _turnSpeed = 540f;
        [SerializeField, Min(0f)] private float _repairSeconds = 3f;
        [Tooltip("Seconds to wait before starting, so the play view is ready.")]
        [SerializeField, Min(0f)] private float _startDelay = 1f;

        private Transform _held;
        private CampistaCarga _heldKind;

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(_startDelay);
            var t = _camper.transform;

            // 1. Engine → table.
            yield return WalkTo(_engine.position, 0.75f);
            yield return Act(CampistaAccion.AgarrarPesado, _engine, CampistaCarga.Pesada, 0.6f);
            yield return WalkTo(_table.position, 0.9f);
            yield return Drop(CampistaAccion.DejarPesado, TableSlot(-0.25f), 0.35f);

            // 2. Oil → table. A gnome appears on the way back: stop, photo.
            yield return WalkTo(_oil.position, 0.6f);
            yield return Act(CampistaAccion.Agarrar, _oil, CampistaCarga.Ligera, 0.45f);
            _gnome.position = t.position + t.right * 3f + t.forward * 2f;
            yield return WalkTo(Vector3.Lerp(_oil.position, _table.position, 0.4f), 0.1f);
            yield return Face(_gnome.position);
            yield return Play(CampistaAccion.Frenar);
            _camper.SetCarry(CampistaCarga.Nada);
            _held.gameObject.SetActive(false);
            yield return Play(CampistaAccion.Foto);
            _held.gameObject.SetActive(true);
            _camper.SetCarry(CampistaCarga.Ligera);
            _gnome.position += Vector3.down * 50f;
            yield return WalkTo(_table.position, 0.9f);
            yield return Drop(CampistaAccion.Dejar, TableSlot(0.25f), 0.3f);

            // 3. Tools → table.
            yield return WalkTo(_tools.position, 0.6f);
            yield return Act(CampistaAccion.Agarrar, _tools, CampistaCarga.Ligera, 0.45f);
            yield return WalkTo(_table.position, 0.9f);
            yield return Drop(CampistaAccion.Dejar, TableSlot(0.45f), 0.3f);

            // 4. Repair: pour the oil, wrench loop, and the first prank.
            yield return Face(_table.position);
            yield return Play(CampistaAccion.EcharAceite);
            _camper.Play(CampistaAccion.Reparar);
            yield return new WaitForSeconds(_repairSeconds);
            if (_oilPrank)
            {
                _camper.Play(CampistaAccion.ChorroEnCara, CampistaAccion.Berrinche1);
                yield return WaitIdle();
                _camper.SetAnger(1);
            }
            else
                _camper.Stop();

            // 5. A gnome comes too close: stop and kick.
            _gnome.position = t.position - t.forward * 1.2f + t.right * 0.4f;
            yield return Face(_gnome.position);
            yield return Play(CampistaAccion.Patada);
            _gnome.position += Vector3.down * 50f;

            // 6. Engine → car, start it.
            var engine = _engine;
            yield return Face(engine.position);
            yield return Act(CampistaAccion.AgarrarPesado, engine, CampistaCarga.Pesada, 0.6f);
            yield return WalkTo(_car.position, 1.1f);
            yield return Drop(CampistaAccion.DejarPesado, _car.position + Vector3.up * 0.6f, 0.35f);
            yield return Face(_car.position);
            if (_exhaustPrank)
            {
                _camper.Play(CampistaAccion.Arrancar);
                yield return new WaitForSeconds(32f / 24f);
                _camper.SetAnger(2);
                _camper.Play(CampistaAccion.Explosion, CampistaAccion.BerrincheFinal);
            }
            else
                yield return Play(CampistaAccion.Arrancar);
        }

        private Vector3 TableSlot(float side) => _table.position + _table.right * side + Vector3.up * 0.75f;

        private IEnumerator WalkTo(Vector3 target, float stopAt)
        {
            var t = _camper.transform;
            target.y = t.position.y;
            while (true)
            {
                var to = target - t.position;
                to.y = 0f;
                if (to.magnitude <= stopAt)
                    break;
                var look = Quaternion.LookRotation(to);
                t.rotation = Quaternion.RotateTowards(t.rotation, look, _turnSpeed * Time.deltaTime);
                var speed = _heldKind == CampistaCarga.Pesada ? _speeds.w : _camper.Anger == 0 ? _speeds.x : _camper.Anger == 1 ? _speeds.y : _speeds.z;
                // Ease into the walk and slow down near the target: a real start and stop, not a constant glide.
                speed *= Mathf.Clamp01(to.magnitude / 1.2f + 0.25f);
                t.position += t.forward * Mathf.Min(speed * Time.deltaTime, to.magnitude);
                CarryHeld();
                yield return null;
            }

            // Let the legs settle into the idle before the next action.
            var until = Time.time + 0.2f;
            while (Time.time < until)
            {
                CarryHeld();
                yield return null;
            }
        }

        private IEnumerator Face(Vector3 point)
        {
            var t = _camper.transform;
            var to = point - t.position;
            to.y = 0f;
            if (to.sqrMagnitude < 1e-4f)
                yield break;
            var look = Quaternion.LookRotation(to);
            while (Quaternion.Angle(t.rotation, look) > 1f)
            {
                t.rotation = Quaternion.RotateTowards(t.rotation, look, _turnSpeed * Time.deltaTime);
                CarryHeld();
                yield return null;
            }
        }

        private IEnumerator Play(CampistaAccion action)
        {
            _camper.Play(action);
            yield return WaitIdle();
        }

        private IEnumerator WaitIdle()
        {
            yield return null;
            while (_camper.IsBusy || _camper.Current != CampistaAccion.Ninguna && !_camper.InLoop)
            {
                CarryHeld();
                yield return null;
            }
        }

        // Picks an item up at the action's grab moment (fraction of the clip) and keeps it in the hands after.
        private IEnumerator Act(CampistaAccion action, Transform item, CampistaCarga kind, float grabAt)
        {
            yield return Face(item.position);
            _camper.SetCarry(kind);
            _camper.Play(action);
            yield return null;
            var started = Time.time;
            var length = _camper.Animator.GetNextAnimatorStateInfo(0).length;
            if (length <= 0f)
                length = _camper.Animator.GetCurrentAnimatorStateInfo(0).length;
            while (Time.time - started < length * grabAt)
                yield return null;
            _held = item;
            _heldKind = kind;
            yield return WaitIdle();
        }

        private IEnumerator Drop(CampistaAccion action, Vector3 place, float releaseAt)
        {
            yield return Face(place);
            _camper.SetCarry(CampistaCarga.Nada);
            _camper.Play(action);
            yield return null;
            var started = Time.time;
            var length = _camper.Animator.GetNextAnimatorStateInfo(0).length;
            if (length <= 0f)
                length = _camper.Animator.GetCurrentAnimatorStateInfo(0).length;
            while (Time.time - started < length * releaseAt)
            {
                CarryHeld();
                yield return null;
            }

            if (_held != null)
                _held.position = place;
            _held = null;
            _heldKind = CampistaCarga.Nada;
            yield return WaitIdle();
        }

        private void CarryHeld()
        {
            if (_held == null)
                return;
            _held.position = _camper.HoldPoint(_heldKind);
            _held.rotation = _camper.transform.rotation;
        }

        [Tooltip("Camera that follows the camper (optional).")]
        [SerializeField] private Camera _camera;
        [SerializeField] private Vector3 _cameraOffset = new(3.2f, 2.2f, -3.6f);

        private void LateUpdate()
        {
            CarryHeld();
            if (_camera == null)
                return;
            var target = _camper.transform.position + Vector3.up * 0.7f;
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, target + _cameraOffset, 1f - Mathf.Exp(-Time.deltaTime * 3f));
            _camera.transform.rotation = Quaternion.LookRotation(target - _camera.transform.position);
        }
    }
}
