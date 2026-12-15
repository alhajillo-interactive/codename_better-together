using BetterTogether.Localization;
using System;
using BetterTogether.Audio;
using UnityEngine;

namespace BetterTogether.Bot
{
    /// <summary>Lines a gnome bot can say (B2.5). The value is what is replicated in <c>PlayerCharacter.BarkId</c>; 0 means nothing.</summary>
    public enum BotBark : byte
    {
        None = 0,
        Voy,
        NoLlego,
        Vienes,
        YaVoy,
        ALaDeTres,
        Aupame,
        ValeSolo,
        YYo,
        NoPuedo,
        Eh,
        Vale,
        Puntos,
        Jeje,
        Ramon,
        Regana,
        MiraMira,
        Burla,
        Aupo,
        Subete,
        Jajaja,
        Arre,
        Vamos,
        Viene,
        PorAqui,
        Pues,
        Juntos,
        Venga,
        Bueno,
        OsVigilo,
        TorreDeTres,
        // Tutorial of the mushroom house (BotDirector.Tutorial).
        MiraSalto,
        AsiSeSube,
        PorArriba,
        TiraDeMi,
        Fuera,
        // The key mushroom of the burrow's door (BotDirector.Key).
        AlTronco,
        SubeArriba,
        PonLaLlave,
        Quieto,
        Abierta,
    }

    /// <summary>What a bark is for, so the option "Charla de bots" can filter it.</summary>
    public enum BotBarkKind : byte
    {
        /// <summary>Answer to an order of the human. Never silent, never rate limited, replaces the bubble on screen.</summary>
        Ack,
        /// <summary>The bot asks the human for something (an offer, a wait). Has an off-screen arrow while it is alive.</summary>
        Request,
        /// <summary>Comment with no consequence. Hidden by the option "Poca".</summary>
        Chatter,
        /// <summary>A warning with no consequence on its own ("¡Viene!"). Shown even with the option "Poca".</summary>
        Alert,
    }

    /// <summary>
    /// Texts and presentation values of the bot feedback (B2.5): the speech bubbles, the arrow, the ping wheel, the badge and the
    /// intention label. The asset is optional: without one in Resources/BotBarkTable the defaults of this class apply
    /// (<see cref="Current"/>), so nothing breaks when it was not created. Texts are shown to the player, so they are Spanish.
    /// </summary>
    [CreateAssetMenu(fileName = "BotBarkTable", menuName = "Better Together/Bots/Bark Table")]
    public sealed class BotBarkTable : ScriptableObject
    {
        private const string ResourcePath = "BotBarkTable";

        [Serializable]
        public struct Entry
        {
            public BotBark id;
            public string text;
            public BotBarkKind kind;
            [Tooltip("Short sound played where the line is shown. May stay empty.")]
            public SoundCue sound;
        }

        [Header("Lines")]
        [Tooltip("What each bark says and what it is for.")]
        [SerializeField] private Entry[] _entries =
        {
            new Entry { id = BotBark.Voy, text = "¡Voy!", kind = BotBarkKind.Ack },
            new Entry { id = BotBark.NoLlego, text = "No llego", kind = BotBarkKind.Ack },
            new Entry { id = BotBark.Vienes, text = "¿Vienes?", kind = BotBarkKind.Request },
            new Entry { id = BotBark.YaVoy, text = "¡Ya voy!", kind = BotBarkKind.Request },
            new Entry { id = BotBark.ALaDeTres, text = "¡A la de tres!", kind = BotBarkKind.Ack },
            new Entry { id = BotBark.Aupame, text = "¡Aúpame!", kind = BotBarkKind.Request },
            new Entry { id = BotBark.ValeSolo, text = "Vale, solo", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.YYo, text = "¡Y yo!", kind = BotBarkKind.Ack },
            new Entry { id = BotBark.NoPuedo, text = "No puedo", kind = BotBarkKind.Ack },
            new Entry { id = BotBark.Eh, text = "¡Eh!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Vale, text = "Vale", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Puntos, text = "…", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Jeje, text = "Jeje", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Ramon, text = "¡RAMÓN!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Regana, text = "¡Ramón!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.MiraMira, text = "¡Mira, mira!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Burla, text = "¡Nyeh nyeh!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Aupo, text = "¿Te aúpo?", kind = BotBarkKind.Request },
            new Entry { id = BotBark.Subete, text = "¡Súbete, una vuelta!", kind = BotBarkKind.Request },
            new Entry { id = BotBark.Jajaja, text = "¡Jajaja!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Arre, text = "¡Arre!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Vamos, text = "¿Vamos?", kind = BotBarkKind.Request },
            new Entry { id = BotBark.Viene, text = "¡Viene!", kind = BotBarkKind.Alert },
            new Entry { id = BotBark.PorAqui, text = "Por aquí", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Pues, text = "¡Pues vamos nosotros!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Juntos, text = "¡Juntos!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Venga, text = "Venga, que se cena…", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.Bueno, text = "Bueno…", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.OsVigilo, text = "¡Os vigilo!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.TorreDeTres, text = "¡Torre de tres! Sube", kind = BotBarkKind.Request },
            new Entry { id = BotBark.MiraSalto, text = "¡Mira cómo salto!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.AsiSeSube, text = "¡Mirad, así se sube!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.PorArriba, text = "¡Se sale por arriba!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.TiraDeMi, text = "¡Tira de mí desde arriba!", kind = BotBarkKind.Request },
            new Entry { id = BotBark.Fuera, text = "¡Fuera todos!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.AlTronco, text = "¡El champiñón, al tronco!", kind = BotBarkKind.Chatter },
            new Entry { id = BotBark.SubeArriba, text = "¡Súbete arriba del todo!", kind = BotBarkKind.Request },
            new Entry { id = BotBark.PonLaLlave, text = "¡Ponlo en el tronco con E!", kind = BotBarkKind.Request },
            new Entry { id = BotBark.Quieto, text = "¡Quieto ahí, que subimos!", kind = BotBarkKind.Request },
            new Entry { id = BotBark.Abierta, text = "¡Abierta! ¡Afuera!", kind = BotBarkKind.Chatter },
        };

        [Tooltip("Verb shown when a human looks at a bot, indexed by PlayerCharacter.JobIcon (0 = nothing).")]
        [SerializeField] private string[] _jobVerbs = { string.Empty, "Base", "Cebo", "Rescate", "De camino" };

        [Header("Speech bubble")]
        [Tooltip("Font size (px at 1080p) of the bubble.")]
        [Min(8f)] public float bubbleFontSize = 28f;
        [Tooltip("Margin (px at 1080p) between the text of a bubble and the edge of its pill.")]
        [Min(0f)] public float bubbleMargin = 10f;
        [Tooltip("Seconds a bubble is shown before a line of a second bot may replace it (the second one waits instead of cutting it).")]
        [Min(0f)] public float bubbleMinSeconds = 0.6f;
        [Tooltip("Seconds a bubble stays on screen.")]
        [Min(0.5f)] public float bubbleSeconds = 2.5f;
        [Tooltip("Farthest distance (m) from which a bubble is shown (and only with line of sight).")]
        [Min(1f)] public float bubbleRange = 15f;
        [Tooltip("Seconds before the same bot may show another bubble. Answers to an order ignore it.")]
        [Min(0f)] public float perBotCooldown = 8f;
        [Tooltip("Height (m) above the bot's feet where the bubble is anchored.")]
        [Min(0f)] public float bubbleHeight = 1.3f;
        [Tooltip("Layers that block the line of sight of a bubble: Environment(11), Occluder(12).")]
        public LayerMask bubbleBlockers = (1 << 11) | (1 << 12);

        [Header("Off-screen arrow")]
        [Tooltip("Size (px at 1080p) of the arrow at the screen edge.")]
        [Min(8f)] public float arrowSize = 24f;
        [Tooltip("Seconds a request of a bot stays alive: the arrow and the raised hand of the teammates row last that long.")]
        [Min(0.5f)] public float requestAliveSeconds = 6f;
        [Tooltip("Margin (px at 1080p) between the arrow and the screen edge.")]
        [Min(0f)] public float arrowMargin = 48f;

        [Header("Teammates badge and intention")]
        [Tooltip("Size (px at 1080p) of the raised-hand indicator over a bot that asks for help while its bubble is not shown (far or hidden).")]
        [Min(8f)] public float indicatorSize = 36f;
        [Tooltip("Size (px at 1080p) of the raised-hand badge of the teammates row.")]
        [Min(8f)] public float badgeSize = 24f;
        [Tooltip("Looking at a bot within this angle (degrees) of the view centre counts as looking at it.")]
        [Range(1f, 45f)] public float lookAngle = 10f;
        [Tooltip("Seconds the bot must stay in the view centre before its verb appears.")]
        [Min(0f)] public float lookSeconds = 0.3f;
        [Tooltip("Farthest distance (m) at which looking at a bot shows its verb.")]
        [Min(1f)] public float lookRange = 15f;
        [Tooltip("Font size (px at 1080p) of the verb label.")]
        [Min(8f)] public float verbFontSize = 22f;

        [Header("Ping wheel")]
        [Tooltip("Seconds the ping key must be held to open the wheel (a shorter press is a normal ping).")]
        [Min(0.05f)] public float holdSeconds = 0.25f;
        [Tooltip("Distance (px at 1080p) from the wheel centre to the centre of each option plate.")]
        [Min(40f)] public float wheelRadius = 150f;
        [Tooltip("Size (px at 1080p) of an option plate: width and height.")]
        public Vector2 wheelPlateSize = new Vector2(230f, 84f);
        [Tooltip("Size (px at 1080p) of the dark disc behind the wheel.")]
        [Min(100f)] public float wheelDiscSize = 440f;
        [Tooltip("Opacity of that disc (0..1).")]
        [Range(0f, 1f)] public float wheelDiscAlpha = 0.4f;
        [Tooltip("Size (px at 1080p) of the glyph of each option plate.")]
        [Min(8f)] public float wheelGlyphSize = 32f;
        [Tooltip("Opacity of the plates while the player aims at nothing (the order would be ignored).")]
        [Range(0f, 1f)] public float wheelInvalidAlpha = 0.4f;
        [Tooltip("Opacity of the ghost marker (raised hand) shown at the aimed point while the wheel is open.")]
        [Range(0f, 1f)] public float ghostAlpha = 0.5f;
        [Tooltip("Dead zone (0..1) of a gamepad stick on the wheel; the stick direction is absolute.")]
        [Range(0.1f, 0.9f)] public float wheelStickDeadZone = 0.5f;
        [Tooltip("Font size (px at 1080p) of the option labels.")]
        [Min(8f)] public float wheelFontSize = 34f;
        [Tooltip("Mouse or stick travel needed (0..1 of the full range) before an option is selected; below it releasing cancels.")]
        [Range(0.05f, 0.9f)] public float wheelDeadZone = 0.35f;
        [Tooltip("How much a mouse count moves the selection (full range = 1). A stick adds its value times this per frame.")]
        [Min(0.0001f)] public float wheelSensitivity = 0.004f;
        [Tooltip("Seconds an order marker stays visible for its sender, so a repeated ping on it can cancel the order.")]
        [Min(1f)] public float orderMarkerSeconds = 12f;
        [Tooltip("A ping this close (m) to the last order marker repeats it: it cancels the order.")]
        [Min(0.5f)] public float cancelRadius = 2.5f;

        private static BotBarkTable _current;
        private static BotBarkTable _fallback;
        private static bool _searched;

        /// <summary>The table in Resources/BotBarkTable, or a hidden instance with the defaults when there is none. Never null.</summary>
        public static BotBarkTable Current
        {
            get
            {
                if (_current == null && !_searched)
                {
                    _searched = true;
                    _current = Resources.Load<BotBarkTable>(ResourcePath);
                }

                if (_current != null)
                    return _current;

                if (_fallback == null)
                {
                    _fallback = CreateInstance<BotBarkTable>();
                    _fallback.hideFlags = HideFlags.HideAndDontSave;
                }

                return _fallback;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _current = null;
            _fallback = null;
            _searched = false;
        }

        /// <summary>What the bark says; empty for <see cref="BotBark.None"/> or an id this table does not know. Does not allocate.</summary>
        public string Text(BotBark id)
        {
            if (_entries != null)
            {
                for (var i = 0; i < _entries.Length; i++)
                {
                    if (_entries[i].id == id)
                        return Loc.FromSpanish(_entries[i].text) ?? string.Empty;
                }
            }

            return string.Empty;
        }

        /// <summary>What the bark is for (Chatter when unknown).</summary>
        public BotBarkKind Kind(BotBark id)
        {
            if (_entries != null)
            {
                for (var i = 0; i < _entries.Length; i++)
                {
                    if (_entries[i].id == id)
                        return _entries[i].kind;
                }
            }

            return BotBarkKind.Chatter;
        }

        /// <summary>Sound of the line, or null.</summary>
        public SoundCue Sound(BotBark id)
        {
            if (_entries != null)
            {
                for (var i = 0; i < _entries.Length; i++)
                {
                    if (_entries[i].id == id)
                        return _entries[i].sound;
                }
            }

            return null;
        }

        /// <summary>The bot says it cannot do what was asked ("No llego", "No puedo"): shown in another colour as well as in words.</summary>
        public static bool IsNegative(BotBark id) => id == BotBark.NoLlego || id == BotBark.NoPuedo;

        /// <summary>The answers addressed to one human (they go on that human's ping marker): "¡Voy!", "No llego" and "No puedo".</summary>
        public static bool IsDirectedAck(BotBark id) => id == BotBark.Voy || id == BotBark.NoLlego || id == BotBark.NoPuedo;

        /// <summary>Verb of a job icon (see <c>PlayerCharacter.JobIcon</c>); empty for 0 or an unknown icon.</summary>
        public string JobVerb(byte icon) => _jobVerbs != null && icon > 0 && icon < _jobVerbs.Length ? Loc.FromSpanish(_jobVerbs[icon]) ?? string.Empty : string.Empty;
    }
}
