// V2 editor tool: the lobby (StartMatch_Canvas, shown in the match scene while MatchPhase.Waiting) in the style of the new
// main menu. Menu: GnoMore/V2/Estilo de la sala. Idempotent, edits the prefab only:
// - the world shows: the V1 painted backdrop goes (players already walk around the burrow while they wait);
// - one column on the left, anchored to the 16:10 safe frame like the main menu: room code with its copy button, the
//   players, who will be the camper; the status and the buttons (ready, start, bots) at the bottom of the column;
// - a soft aubergine shade behind the column so cream text reads over anything; the centre stays free.
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace BetterTogether.EditorTools.V2
{
    public static class LobbyStyleBuilder
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/UI/StartMatch_Canvas.prefab";
        private const string ShadePath = "Assets/_Project/Sprites/UI/T_MenuSombraIzquierda.png";

        // Same column as the main menu: x from the centre of a 1920x1080 reference scaled by height (16:10 = 1728 wide).
        private const float SafeHalfWidth = 864f;
        private const float Inset = 70f;
        private const float ColumnWidth = 640f;
        private const float RowHeight = 42f;

        [MenuItem("GnoMore/V2/Estilo de la sala")]
        public static void BuildMenu() => Debug.Log($"[LobbyStyle] {Build()}");

        public static string Build()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var lobby = root.transform.Find("Panel/Lobby");
                if (lobby == null)
                    return "Panel/Lobby not found.";

                if (root.TryGetComponent<CanvasScaler>(out var scaler))
                {
                    scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                    scaler.referenceResolution = new Vector2(1920f, 1080f);
                    scaler.matchWidthOrHeight = 1f;
                }

                // The world shows through: no painted backdrop, no full-screen vignette.
                foreach (var name in new[] { "LobbyBackground", "Vignette" })
                    if (lobby.Find(name) is { } backdrop && backdrop.TryGetComponent<Image>(out var image))
                        image.enabled = false;

                Shade(lobby);
                // The old centred "waiting" line was hidden by the painted backdrop; the lobby itself says it all now.
                if (root.transform.Find("Panel/Text (TMP)") is { } oldWaiting)
                    oldWaiting.gameObject.SetActive(false);
                // The theme tool would paint these ink-on-paper again: this screen styles them itself.
                foreach (var role in lobby.GetComponentsInChildren<BetterTogether.UI.UiStyleRole>(true))
                    if (role.GetComponent<TMP_Text>() != null)
                        role.Role = BetterTogether.UI.UiRole.Skip;
                var theme = BetterTogether.UI.UiTheme.Current;
                var x = -SafeHalfWidth + Inset;

                Place(lobby, "RoomCodeLabel", new Vector2(0.5f, 1f), new Vector2(x, -70f), new Vector2(ColumnWidth, 36f), 26f, theme);
                Place(lobby, "RoomCodeText", new Vector2(0.5f, 1f), new Vector2(x, -100f), new Vector2(420f, 110f), 84f, theme);
                PlaceButton(lobby, "CopyButton", new Vector2(0.5f, 1f), new Vector2(x + 430f, -122f), new Vector2(210f, 56f));
                Place(lobby, "PlayersHeader", new Vector2(0.5f, 1f), new Vector2(x, -232f), new Vector2(ColumnWidth, 46f), 36f, theme);

                if (lobby.Find("PlayerRows") is RectTransform rows)
                {
                    Anchor(rows, new Vector2(0.5f, 1f), new Vector2(x, -284f), new Vector2(ColumnWidth + 120f, RowHeight * 10f));
                    var i = 0;
                    foreach (RectTransform row in rows)
                    {
                        Anchor(row, new Vector2(0f, 1f), new Vector2(0f, -i * RowHeight), new Vector2(ColumnWidth + 120f, RowHeight));
                        Style(row.GetComponent<TMP_Text>(), 30f, theme);
                        i++;
                    }
                }

                // Bottom of the column: who will be the camper, the status, then the buttons.
                Place(lobby, "CamperInfo", new Vector2(0.5f, 0f), new Vector2(x, 300f), new Vector2(1100f, 44f), 30f, theme, bottom: true);
                Place(lobby, "StatusText", new Vector2(0.5f, 0f), new Vector2(x, 346f), new Vector2(1100f, 38f), 26f, theme, bottom: true);
                PlaceButton(lobby, "ReadyButton", new Vector2(0.5f, 0f), new Vector2(x, 112f), new Vector2(320f, 80f), bottom: true);
                PlaceButton(lobby, "Button", new Vector2(0.5f, 0f), new Vector2(x + 340f, 112f), new Vector2(340f, 80f), bottom: true);

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                return "Lobby restyled.";
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void Shade(Transform lobby)
        {
            var shade = lobby.Find("SombraIzquierda");
            if (shade == null)
            {
                shade = new GameObject("SombraIzquierda", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).transform;
                shade.SetParent(lobby, false);
            }

            shade.SetSiblingIndex(0);
            var rect = (RectTransform)shade;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1000f, 0f);
            var image = shade.GetComponent<Image>();
            image.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ShadePath);
            image.color = new Color(0.09f, 0.05f, 0.16f, 0.8f);
            image.raycastTarget = false;
        }

        private static void Anchor(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size, bool bottom = false)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0f, bottom ? 0f : 1f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        private static void Place(Transform lobby, string name, Vector2 anchor, Vector2 position, Vector2 size, float fontSize,
            BetterTogether.UI.UiTheme theme, bool bottom = false)
        {
            if (lobby.Find(name) is not RectTransform rect)
                return;
            Anchor(rect, anchor, position, size, bottom);
            Style(rect.GetComponent<TMP_Text>(), fontSize, theme);
        }

        private static void PlaceButton(Transform lobby, string name, Vector2 anchor, Vector2 position, Vector2 size, bool bottom = false)
        {
            if (lobby.Find(name) is RectTransform rect)
                Anchor(rect, anchor, position, size, bottom);
        }

        // Cream text with the ink outline, left aligned, no auto size (the column is wide enough in every language).
        private static void Style(TMP_Text text, float size, BetterTogether.UI.UiTheme theme)
        {
            if (text == null)
                return;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.enableAutoSizing = false;
            text.fontSize = size;
            text.enableWordWrapping = false;
            // Overflow, not ellipsis: a big line (the 84 px room code) is taller than its box and ellipsis would hide it whole.
            text.overflowMode = TextOverflowModes.Overflow;
            if (theme != null)
            {
                text.color = theme.cream;
                if (theme.titleOutline != null)
                    text.fontSharedMaterial = theme.titleOutline;
            }
        }
    }
}
