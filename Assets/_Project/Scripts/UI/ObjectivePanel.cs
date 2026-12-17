using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.UI
{
    public enum ObjectiveRowState : byte { Pending, Current, Done, Closed, Planted, Info }

    /// <summary>The shared Objectives panel. Each game mode writes into the same authored title and four rows.</summary>
    public sealed class ObjectivePanel : MonoBehaviour
    {
        [SerializeField] private TMP_Text _title;
        [SerializeField] private GameObject _counterRoot;
        [SerializeField] private TMP_Text _counterText;
        [SerializeField] private TMP_Text[] _rows;
        [SerializeField] private Color _activeColor = new Color32(0xB3, 0x60, 0x08, 0xFF);
        [SerializeField] private Color _completedColor = new Color32(0x74, 0x74, 0x74, 0xFF);

        private Object _owner;
        private Image[] _stamps, _icons;
        private int _lastCompleted = -1, _lastTotal = -1;

        public int RowCount => _rows != null ? _rows.Length : 0;

        private void Awake()
        {
            ClearCounter();
            if (_owner == null) gameObject.SetActive(false);
        }

        private void BindCounter()
        {
            if (_counterRoot == null && _title != null)
                _counterRoot = _title.transform.Find("Counter")?.gameObject;
            if (_counterText == null && _counterRoot != null)
                _counterText = _counterRoot.GetComponentInChildren<TMP_Text>(true);
        }

        /// <summary>Displays completed/total in the authored Title/Counter. A nonpositive total hides it.</summary>
        public void SetCounter(int completed, int total)
        {
            BindCounter();
            if (_counterRoot == null || _counterText == null) return;
            if (total <= 0) { ClearCounter(); return; }
            completed = Mathf.Clamp(completed, 0, total);
            if (!_counterRoot.activeSelf) _counterRoot.SetActive(true);
            if (completed == _lastCompleted && total == _lastTotal) return;
            _lastCompleted = completed;
            _lastTotal = total;
            _counterText.SetText("{0}/{1}", completed, total);
        }

        public void ClearCounter()
        {
            BindCounter();
            if (_counterRoot != null && _counterRoot.activeSelf) _counterRoot.SetActive(false);
            if (_counterText != null && _counterText.text.Length > 0) _counterText.SetText("");
            _lastCompleted = _lastTotal = -1;
        }

        private void CacheRows()
        {
            if (_stamps != null) return;
            _stamps = new Image[RowCount];
            _icons = new Image[RowCount];
            for (var i = 0; i < RowCount; i++)
            {
                _stamps[i] = _rows[i].transform.Find("Stamp")?.GetComponent<Image>();
                _icons[i] = _rows[i].transform.Find("Icon")?.GetComponent<Image>();
            }
        }

        /// <returns>True when a different controller took over, so its cached content must be refreshed.</returns>
        public bool Show(Object owner)
        {
            CacheRows();
            var changed = _owner != owner;
            if (changed)
            {
                ClearCounter();
                for (var i = 0; i < RowCount; i++)
                {
                    _rows[i].gameObject.SetActive(false);
                    _rows[i].fontStyle = FontStyles.Normal;
                    if (_stamps[i] != null) _stamps[i].enabled = false;
                    if (_icons[i] != null) _icons[i].enabled = false;
                }
            }
            _owner = owner;
            if (!gameObject.activeSelf) gameObject.SetActive(true);
            return changed;
        }

        public void Hide(Object owner)
        {
            if (_owner != owner) return;
            _owner = null;
            ClearCounter();
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        public void SetTitle(string text)
        {
            if (_title == null || _title.text == text) return;
            _title.SetText(text);
            _title.GetComponentInParent<ElasticPlate>(true)?.Refresh();
        }

        public void SetVisibleRows(int count, int first = 0)
        {
            for (var i = 0; i < RowCount; i++)
            {
                var visible = i >= first && i < first + count;
                if (_rows[i].gameObject.activeSelf != visible) _rows[i].gameObject.SetActive(visible);
            }
        }

        public void SetRow(int index, string text, ObjectiveRowState state = ObjectiveRowState.Pending)
        {
            if (index < 0 || index >= RowCount) return;
            CacheRows();
            var row = _rows[index];
            if (!row.gameObject.activeSelf) row.gameObject.SetActive(true);
            var body = state == ObjectiveRowState.Done ? "<s>" + text + "</s>" : text;
            if (row.text != body) row.SetText(body);
            var theme = UiTheme.Safe;
            row.color = state == ObjectiveRowState.Current ? _activeColor
                : state == ObjectiveRowState.Done ? _completedColor
                : state is ObjectiveRowState.Closed or ObjectiveRowState.Info ? theme.inkSoft : theme.ink;
            row.fontStyle = state == ObjectiveRowState.Current ? FontStyles.Bold
                : state == ObjectiveRowState.Info ? FontStyles.Italic : FontStyles.Normal;
            if (_icons[index] != null) _icons[index].enabled = false;
            if (_stamps[index] != null)
            {
                if (_stamps[index].sprite == null) _stamps[index].sprite = theme.stamp;
                _stamps[index].enabled = (state is ObjectiveRowState.Done or ObjectiveRowState.Planted) && _stamps[index].sprite != null;
            }
        }
    }
}
