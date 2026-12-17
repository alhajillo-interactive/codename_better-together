using BetterTogether.Localization;
using BetterTogether.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.Repair
{
    /// <summary>
    /// Look of the anger thermometer (top right) in the menus' art line: the stone and parchment frame of the Figma behind it,
    /// the camper's illustrated head (Bryan's drawings: annoyed, angry, furious) in place of the drawn circle face, and a slate
    /// chip with the level's name under the bulb. The face crossfades when the level changes; going up it also punches and shakes,
    /// at the top level it trembles, and when the gnomes win it shakes hard. The logic of the tube, the marks and the crack stays in
    /// RepairHUD.Thermometer; this file only dresses it and drives the head.
    /// The pictures are Resources/CampistaMolesto, CampistaEnojado and CampistaFurioso, the frame Resources/TableroMisiones. Without
    /// the faces the drawn portrait stays as it was. Notes: Docs/ui-termometro-enojo.md.
    /// </summary>
    public sealed partial class RepairHUD
    {
        private const int RageLevels = 4;
        private const string RageFrameResource = "TableroMisiones";
        private static readonly string[] RageFaceResources = { "CampistaMolesto", "CampistaEnojado", "CampistaFurioso" };
        // Face of the thermometer (0 calm, 1 annoyed, 2 angry, 3 desperate) to picture: there is no calm drawing, calm uses the mildest.
        private static readonly int[] RageFacePicture = { 0, 0, 1, 2 };

        [Header("Anger thermometer: illustrated look")]
        [Tooltip("Dress the thermometer with the stone frame and the camper's illustrated faces. Off = the drawn portrait.")]
        [SerializeField] private bool _rageIllustrated = true;
        [Tooltip("Faces from the mildest to the angriest. Empty = Resources/CampistaMolesto, CampistaEnojado, CampistaFurioso.")]
        [SerializeField] private Sprite[] _rageFaces;
        [Tooltip("Stone and parchment frame behind the thermometer (sliced). Empty = Resources/TableroMisiones; none = no frame.")]
        [SerializeField] private Sprite _rageFrame;
        [Tooltip("Seconds of the crossfade between two faces.")]
        [SerializeField, Min(0.01f)] private float _rageFadeSeconds = 0.18f;
        [Tooltip("Seconds of the shake when the anger goes up a level.")]
        [SerializeField, Min(0.05f)] private float _rageShakeSeconds = 0.55f;
        [Tooltip("Degrees of the shake when the anger goes up a level.")]
        [SerializeField, Range(0f, 30f)] private float _rageShakeDegrees = 12f;

        private bool _rageOn;
        private Sprite[] _rageFaceSprites;
        private RectTransform _rageHead;
        private Image _rageFaceNow;
        private Image _rageFaceBefore;
        private TMP_Text _rageLabel;
        private int _rageShown = -1;
        private Language _rageLabelLanguage;
        private float _rageChangedAt = -10f;
        private bool _rageWentUp;

        #region Build

        private void DressThermometer(RectTransform box, UiTheme theme)
        {
            if (!_rageIllustrated)
                return;

            _rageFaceSprites = new Sprite[RageFaceResources.Length];
            for (var i = 0; i < RageFaceResources.Length; i++)
            {
                var sprite = _rageFaces != null && i < _rageFaces.Length ? _rageFaces[i] : null;
                _rageFaceSprites[i] = sprite != null ? sprite : Resources.Load<Sprite>(RageFaceResources[i]);
                if (_rageFaceSprites[i] == null)
                {
                    Debug.LogWarning("[RepairHUD] Missing camper face " + RageFaceResources[i] + ": the thermometer keeps the drawn portrait.", this);
                    return;
                }
            }

            _rageOn = true;
            box.sizeDelta = new Vector2(330f, 360f);

            // The frame behind everything, filling the box. Its parchment holds the tube; the head sits over its right side.
            var frameSprite = _rageFrame != null ? _rageFrame : Resources.Load<Sprite>(RageFrameResource);
            if (frameSprite != null)
            {
                var frame = NewImage("Marco", box, Color.white);
                frame.sprite = frameSprite;
                frame.type = Image.Type.Sliced;
                frame.pixelsPerUnitMultiplier = 1f / 0.28f;
                Stretch(frame.rectTransform);
                frame.transform.SetAsFirstSibling();
            }

            // The tube on the left of the parchment, the marks' icons between the tube and the head.
            Replace(box, "Contorno", new Vector2(-250f, -45f));
            Replace(box, "Tubo", new Vector2(-250f, -50f));
            Replace(box, "BulboContorno", new Vector2(-250f, -50f - TubeHeight + 6f));
            for (var i = 0; i < _thermoMarks.Length; i++)
            {
                if (_thermoMarks[i] != null)
                    _thermoMarks[i].Icon.anchoredPosition = new Vector2(58f, 0f);
            }

            _thermoCrackX = 58f;

            // The head: bigger than the old circle, over the right side of the frame (it pokes out a little, like the players' heads
            // over their name chips in the menus). The drawn layers of the old portrait are switched off.
            PlaceTopRight(_thermoPortrait, new Vector2(-82f, -152f), new Vector2(156f, 270f), new Vector2(0.5f, 0.5f));
            for (var i = 0; i < _thermoPortrait.childCount; i++)
                _thermoPortrait.GetChild(i).gameObject.SetActive(false);

            var head = new GameObject("Cabeza", typeof(RectTransform));
            head.transform.SetParent(_thermoPortrait, false);
            _rageHead = (RectTransform)head.transform;
            Stretch(_rageHead);
            // Shakes turn around the chin, so the hat swings the most.
            _rageHead.pivot = new Vector2(0.5f, 0.12f);
            _rageFaceBefore = FaceImage("CaraAntes", _rageHead);
            _rageFaceNow = FaceImage("CaraAhora", _rageHead);
            _rageFaceNow.sprite = _rageFaceSprites[0];
            _rageFaceBefore.enabled = false;

            // The level's name on a slate chip, under the head, between the bulb and the mushrooms.
            var chip = NewImage("Nivel", box, theme.aubergine);
            chip.sprite = _capsule;
            chip.type = Image.Type.Sliced;
            chip.pixelsPerUnitMultiplier = 2f;
            PlaceTopRight(chip.rectTransform, new Vector2(-148f, -320f), new Vector2(126f, 34f), new Vector2(0.5f, 0.5f));
            _rageLabel = NewText("Texto", chip.transform, theme, 22f, theme.cream);
            if (theme.titleFont != null)
            {
                _rageLabel.font = theme.titleFont;
                _rageLabel.fontSharedMaterial = theme.titleFont.material;
            }

            Stretch(_rageLabel.rectTransform);
            _rageLabel.enableAutoSizing = true;
            _rageLabel.fontSizeMin = 14f;
            _rageLabel.fontSizeMax = 22f;
        }

        private static void Replace(RectTransform box, string child, Vector2 position)
        {
            var found = box.Find(child) as RectTransform;
            if (found != null)
                found.anchoredPosition = position;
        }

        private static Image FaceImage(string name, Transform parent)
        {
            var image = NewImage(name, parent, Color.white);
            image.preserveAspect = true;
            Stretch(image.rectTransform);
            return image;
        }

        #endregion

        /// <summary>
        /// Drives the illustrated head. Called every frame after the drawn face; <paramref name="face"/> is the thermometer's face
        /// (0..3) and <paramref name="top"/> the gnomes' win. Writes only what changes, apart from the shake while it runs.
        /// </summary>
        private void UpdateRageFace(int face, bool top, float now)
        {
            if (!_rageOn)
                return;

            face = Mathf.Clamp(face, 0, RageLevels - 1);
            if (face != _rageShown)
            {
                var animate = _thermoPrimed && _rageShown >= 0;
                var picture = _rageFaceSprites[RageFacePicture[face]];
                if (animate && picture != _rageFaceNow.sprite)
                {
                    _rageFaceBefore.sprite = _rageFaceNow.sprite;
                    _rageFaceBefore.enabled = true;
                }

                _rageWentUp = animate && face > _rageShown;
                _rageChangedAt = animate ? now : now - 10f;
                _rageShown = face;
                _rageFaceNow.sprite = picture;
                _rageLabelLanguage = Loc.Current;
                _rageLabel.SetText(Loc.T("termometro.nivel" + face));
            }
            else if (_rageLabelLanguage != Loc.Current)
            {
                _rageLabelLanguage = Loc.Current;
                _rageLabel.SetText(Loc.T("termometro.nivel" + face));
            }

            // Crossfade: the old face fades out over the new one.
            var t = now - _rageChangedAt;
            if (_rageFaceBefore.enabled)
            {
                var fade = Mathf.Clamp01(t / _rageFadeSeconds);
                if (fade >= 1f)
                    _rageFaceBefore.enabled = false;
                else
                    _rageFaceBefore.color = new Color(1f, 1f, 1f, 1f - fade);
            }

            // Shake: a decaying wobble going up a level, a hard one at the win, a tremble at the angriest level.
            var angle = 0f;
            var scale = 1f;
            if (top)
            {
                angle = Mathf.Sin(now * 31f) * 9f;
                scale = 1f + 0.06f * Mathf.Abs(Mathf.Sin(now * 9f));
            }
            else if (_rageWentUp && t < _rageShakeSeconds)
            {
                var k = 1f - t / _rageShakeSeconds;
                angle = Mathf.Sin(t * 52f) * _rageShakeDegrees * k * k;
                scale = 1f + 0.12f * k * k;
            }
            else if (face == RageLevels - 1)
            {
                angle = Mathf.Sin(now * 43f) * 1.6f;
            }

            _rageHead.localRotation = Quaternion.Euler(0f, 0f, angle);
            _rageHead.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
