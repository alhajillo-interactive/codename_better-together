using BetterTogether.Audio;
using BetterTogether.Bot;
using UnityEditor;
using UnityEngine;
using UnityEngine.Audio;

namespace BetterTogether.EditorTools.Audio
{
    /// <summary>
    /// Puts the sound designer's audio (Assets/_Project/Audio/Sonidista, same folders as the delivery) into the game: creates or
    /// updates the <see cref="SoundCue"/> assets (Audio/SFX/SFX_*.asset) with their variations and wires them to the prefabs.
    /// Run it again after changing a clip, a volume or a field below: it only sets what it owns. Menu:
    /// GnoMore > Audio > Montar sonidos del sonidista.
    /// </summary>
    public static class SonidistaAudioBuilder
    {
        private const string Clips = "Assets/_Project/Audio/Sonidista/";
        private const string Cues = "Assets/_Project/Audio/SFX/";
        private const string Prefabs = "Assets/_Project/Prefabs/";

        [MenuItem("GnoMore/Audio/Montar sonidos del sonidista")]
        public static void Build()
        {
            // ---- Gnome: steps (the cuts of the sonidista's step loops), running voice (only its owner hears it), tower, stone,
            // marker and the camper's kick landing on it.
            var stepGnome = GnomeStepsCue();
            var runGnome = Cue("FootstepRun_Gnome", 0.55f, 0.95f, 1.08f, true, 14f, 0.06f, Range("Gnomes/Footsteps/Cortes/gnomo_paso_carrera_", 'a', 'f'));
            var whoosh = Cue("GnomeRunWhoosh", 0.45f, 0.95f, 1.05f, false, 20f, 0.3f, "Gnomes/Run/Whoosh run.wav");
            var breath = Cue("GnomeRunBreath", 0.5f, 0.95f, 1.08f, false, 20f, 0.3f, "Gnomes/Run/Run first breath.wav");
            var mount = Cue("GnomeMount", 0.6f, 0.95f, 1.05f, true, 14f, 0.1f, "Gnomes/Jump/Jump to tower/Jump to tower.wav");
            var dismount = Cue("GnomeDismount", 0.6f, 0.95f, 1.05f, true, 14f, 0.1f, "Gnomes/Jump/Leave jump.wav");
            var freeze = Cue("GnomeFreeze", 0.75f, 0.97f, 1.03f, true, 20f, 0.1f, "Gnomes/Stone freeze/Freeze one shot.wav");
            var unfreeze = Cue("BreakFree", 0.7f, 0.97f, 1.03f, true, 18f, 0.1f, "Gnomes/Stone freeze/Despertar (De-freeze).wav");
            var marker = Cue("GnomePing", 0.7f, 0.99f, 1.01f, true, 50f, 0.2f, "General/Place marker.wav");
            var kickGnome = Cue("KickGnome", 0.85f, 0.95f, 1.05f, true, 25f, 0.08f, Range("Campista/Kick Gnome/Kick gnome ", '1', '5'));

            var gnome = PrefabUtility.LoadPrefabContents(Prefabs + "Gnome.prefab");
            try
            {
                Set<Footsteps>(gnome, "_stepSfx", stepGnome);
                Set<Footsteps>(gnome, "_runStepSfx", runGnome);
                Set<Player.SprintFeel>(gnome, "_runStartSfx", whoosh);
                Set<Player.SprintFeel>(gnome, "_runBreathSfx", breath);
                Set<Player.SprintFeel>(gnome, "_runLoop", RunLoopSource(gnome.transform, "Gnomes/Run/Run Mimimi loop.wav"));
                Set<Player.GnomeStack>(gnome, "_mountSfx", mount);
                Set<Player.GnomeStack>(gnome, "_dismountSfx", dismount);
                Set<Gaze.Petrifiable>(gnome, "_petrifySfx", freeze);
                Set<Gaze.Petrifiable>(gnome, "_releaseSfx", unfreeze);
                Set<Player.GnomePing>(gnome, "_pingSfx", marker);
                Set<Combat.Kickable>(gnome, "_kickedSfx", kickGnome);
                PrefabUtility.SaveAsPrefabAsset(gnome, Prefabs + "Gnome.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(gnome);
            }

            // ---- Camper: his steps and the kick that misses (the player camper and the bot camper share the steps).
            var stepCamper = Cue("Footstep_Camper", 0.7f, 0.95f, 1.05f, true, 18f, 0.08f, Range("Campista/Footsteps/Footstep ", '1', '5'));
            var kickAir = Cue("KickAir", 0.8f, 0.95f, 1.05f, true, 20f, 0.1f, "Campista/Kick Gnome/Kick Air.wav");
            var grunt = Cue("CamperGrunt", 0.85f, 0.95f, 1.05f, true, 30f, 0.3f,
                "Campista/Mumble noises/Gruñido 3.wav", "Campista/Mumble noises/Gruñido 4.wav",
                "Campista/Mumble noises/Gruñido 6.wav", "Campista/Mumble noises/Gruñido 7.wav");
            var tantrum = Cue("CamperTantrum", 1f, 0.97f, 1.03f, true, 40f, 0.5f,
                "Campista/Mumble noises/Gruñido 1.wav", "Campista/Mumble noises/Gruñido 2.wav", "Campista/Mumble noises/Gruñido 5.wav");

            var camper = PrefabUtility.LoadPrefabContents(Prefabs + "Camper.prefab");
            try
            {
                Set<Footsteps>(camper, "_stepSfx", stepCamper);
                Set<Player.PlayerMovement>(camper, "_kickSwingSfx", kickAir);
                PrefabUtility.SaveAsPrefabAsset(camper, Prefabs + "Camper.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(camper);
            }

            var bot = PrefabUtility.LoadPrefabContents(Prefabs + "CampistaBot.prefab");
            try
            {
                if (!bot.TryGetComponent<Footsteps>(out var steps))
                    steps = bot.AddComponent<Footsteps>();
                SetOn(steps, "_stepSfx", stepCamper);
                SetFloat(steps, "_strideLength", 0.7f);
                if (!bot.TryGetComponent<CamperGrunts>(out var grunts))
                    grunts = bot.AddComponent<CamperGrunts>();
                SetOn(grunts, "_gruntSfx", grunt);
                SetOn(grunts, "_tantrumSfx", tantrum);
                PrefabUtility.SaveAsPrefabAsset(bot, Prefabs + "CampistaBot.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(bot);
            }

            // ---- Match end (each player hears his side's piece) and music: the burrow house while waiting, outdoors in the match.
            Cue("Win", 0.9f, 1f, 1f, false, 20f, 0.05f, "Music/Match End/Winner.wav");
            Cue("Lose", 0.9f, 1f, 1f, false, 20f, 0.05f, "Music/Match End/Looser.wav");
            var house = Track("Assets/_Project/Audio/Music/Music_House.asset", "Music/Inside the house/Inside the house LOOP.wav", 0.7f);
            Track("Assets/_Project/Audio/Music/Music_Match.asset", "Music/Outdoors/Gnomore Campers Outdoors LOOP.wav", 0.6f);
            Track("Assets/_Project/Audio/Ambience/Amb_Day.asset", "Ambient/Drones/Morning birds.wav", 0.6f);
            Track("Assets/_Project/Audio/Ambience/Amb_Night.asset", "Ambient/Drones/Wind 1 soft.wav", 0.6f);

            var manager = PrefabUtility.LoadPrefabContents(Prefabs + "GameManager.prefab");
            try
            {
                Set<MatchMusic>(manager, "_lobby", house);
                SetObject(manager.GetComponent<MatchMusic>(), "_ended", null);
                PrefabUtility.SaveAsPrefabAsset(manager, Prefabs + "GameManager.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(manager);
            }

            BuildSecondBatch();
            AssetDatabase.SaveAssets();
            Debug.Log("[SonidistaAudioBuilder] Sonidos del sonidista montados.");
        }

        // Second batch: music with its first take, the nature bed and spatial loops, jumps, mushrooms, objects, stone, surfaces.
        private static void BuildSecondBatch()
        {
            ImportFirstTakes();
            PreloadShortClips();
            // The sonidista marked the woodpecker "Cambiar a mono" (2026-12-17).
            ForceMono("Ambient/One Shots/Bird 1 carpenter.wav");
            ForestMushroomsReact();

            // ---- Music: the mushroom house song (first take, then its loop) from the main menu on, and it carries on into the
            // match lobby: the menu and AlturasRed play Music_Lobby, and the lobby phase asks for the same track, so it never
            // restarts. The outdoors plays its first take, then loops, a little louder to sit level with the effects.
            var lobby = Track("Assets/_Project/Audio/Music/Music_Lobby.asset", "Music/Inside the house/Inside the house LOOP.wav", 0.7f,
                "Music/Inside the house/Inside the house First take.wav");
            Track("Assets/_Project/Audio/Music/Music_House.asset", "Music/Inside the house/Inside the house LOOP.wav", 0.7f,
                "Music/Inside the house/Inside the house First take.wav");
            Track("Assets/_Project/Audio/Music/Music_Match.asset", "Music/Outdoors/Gnomore Campers Outdoors LOOP.wav", 0.85f,
                "Music/Outdoors/Gnomore Campers Outdoors First take.wav");

            // The old day/night beds go silent: NatureAmbience plays the whole bed now (the scene's DayNightAmbience stays untouched).
            foreach (var path in new[] { "Assets/_Project/Audio/Ambience/Amb_Day.asset", "Assets/_Project/Audio/Ambience/Amb_Night.asset" })
            {
                var bed = AssetDatabase.LoadAssetAtPath<MusicTrack>(path);
                bed.Clip = null;
                bed.Intro = null;
                EditorUtility.SetDirty(bed);
            }

            // ---- Nature: 2D bed of drones and crickets while the match is played, one-shots around the listener now and then.
            var oneShots = Cue("AmbientOneShots", 0.45f, 0.92f, 1.08f, true, 35f, 1f,
                "Ambient/One Shots/Bird 1 carpenter.wav", "Ambient/One Shots/Bird 2.wav", "Ambient/One Shots/Bird 3.wav",
                "Ambient/One Shots/Bird 4.wav", "Ambient/One Shots/Crickets 1.wav");
            // The insect drones are louder clips: their own cue, about 5 dB under the birds.
            var bugs = Cue("AmbientBugs", 0.25f, 0.92f, 1.08f, true, 35f, 1f, "Ambient/One Shots/Bugs 1.wav", "Ambient/One Shots/Bugs 2.wav");
            var manager = PrefabUtility.LoadPrefabContents(Prefabs + "GameManager.prefab");
            try
            {
                // The lobby phase keeps the menu's song playing (same track asset, so AudioManager does not restart it).
                Set<MatchMusic>(manager, "_lobby", lobby);
                if (!manager.TryGetComponent<NatureAmbience>(out var nature))
                    nature = manager.AddComponent<NatureAmbience>();
                var so = new SerializedObject(nature);
                var layers = so.FindProperty("_layers");
                var beds = new (string clip, float volume)[]
                {
                    ("Ambient/Drones/Morning birds.wav", 0.5f), ("Ambient/Drones/Wind 1 soft.wav", 0.35f),
                    ("Ambient/Drones/Wind 2.wav", 0.22f), ("Ambient/Loops/Crickets loop.wav", 0.3f),
                };
                layers.arraySize = beds.Length;
                for (var i = 0; i < beds.Length; i++)
                {
                    var layer = layers.GetArrayElementAtIndex(i);
                    layer.FindPropertyRelative("Clip").objectReferenceValue = Load(beds[i].clip);
                    layer.FindPropertyRelative("Volume").floatValue = beds[i].volume;
                }

                var shots = so.FindProperty("_oneShots");
                shots.arraySize = 2;
                shots.GetArrayElementAtIndex(0).objectReferenceValue = oneShots;
                shots.GetArrayElementAtIndex(1).objectReferenceValue = bugs;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(manager, Prefabs + "GameManager.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(manager);
            }

            // ---- Campfire crackle, louder the closer you get, only while it burns.
            var fire = PrefabUtility.LoadPrefabContents(Prefabs + "Fireplace.prefab");
            try
            {
                var loop = SpatialLoopOn(fire.transform, "FogataLoop", "Ambient/Loops/Fogata loop.wav", 0.8f, 14f, 1);
                SetOn(loop, "_onlyWhileLit", fire.GetComponentInChildren<Fireplace.FireplaceManager>(true));
                // The old fire loop (its source was disabled, so it only warned) gives way to the sonidista's.
                foreach (var old in fire.GetComponentsInChildren<LoopEmitter>(true))
                    old.enabled = false;
                PrefabUtility.SaveAsPrefabAsset(fire, Prefabs + "Fireplace.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(fire);
            }

            // ---- Mushrooms by colour: bumping into one. Blue (farolillo) also hums its aura; the umbrella one (parasol) has its own
            // sound, now and then by itself too, and lights up while it sounds.
            var red = Cue("MushroomRedPush", 0.55f, 0.92f, 1.08f, true, 14f, 0.3f, "Ambient/One Shots/Mushrooms/Red mushroom push.wav");
            var blue = Cue("MushroomBluePush", 0.55f, 0.92f, 1.08f, true, 14f, 0.3f, "Ambient/One Shots/Mushrooms/Blue mushroom push.wav");
            var orange = Cue("MushroomOrangePush", 0.55f, 0.92f, 1.08f, true, 14f, 0.3f, "Ambient/One Shots/Mushrooms/orange mushroom push.wav");
            // Its clip rings on for 5 s: it fades out after the push.
            FadeOut(orange, 1.2f, 1f);
            var umbrella = Cue("MushroomUmbrella", 0.6f, 0.95f, 1.05f, true, 16f, 0.3f, "Ambient/One Shots/Mushrooms/orange mushroom switch.wav");
            Plant("seta", red, null, Color.black);
            Plant("retorcido", orange, null, Color.black);
            Plant("farolillo", blue, null, Color.black);
            Plant("parasol", umbrella, umbrella, new Color(2.2f, 0.9f, 0.25f));
            var lantern = PrefabUtility.LoadPrefabContents(Prefabs + "V2/farolillo.prefab");
            try
            {
                // A soft aura under everything else (0.3 is about 4.5 dB under the first 0.5).
                SpatialLoopOn(lantern.transform, "AuraLoop", "Ambient/Loops/Aura blue mushrooms loop.wav", 0.3f, 9f, 2);
                PrefabUtility.SaveAsPrefabAsset(lantern, Prefabs + "V2/farolillo.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(lantern);
            }

            // ---- Every launching plant boings when a gnome bounces on it: the puffballs (Bejin), the leaf see-saw and the pitcher
            // geysers; the big launches (all but the puffballs) also make the gnome yell its jump while it flies. The flytraps bite.
            var boing = Cue("MushroomBoing", 0.7f, 0.95f, 1.08f, false, 15f, 0.1f,
                "Gnomes/Jump/BOING Mushroom jump.wav", "Gnomes/Jump/BOING Mushroom jump 2.wav", "Gnomes/Jump/BOING Mushroom jump 3.wav");
            foreach (var prefab in new[] { "alturasRebotesBase", "alturasCarnivorasBase", "alturasTiendaYHelechoBase" })
            {
                var pads = PrefabUtility.LoadPrefabContents(Prefabs + "V2/" + prefab + ".prefab");
                try
                {
                    foreach (var pad in pads.GetComponentsInChildren<Environment.LaunchPad>(true))
                    {
                        SetOn(pad, "_popSfx", boing);
                        SetBool(pad, "_yell", !pad.name.StartsWith("Bejin"));
                    }

                    PrefabUtility.SaveAsPrefabAsset(pads, Prefabs + "V2/" + prefab + ".prefab");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(pads);
                }
            }

            // The bite take is a whole scene (a second of silence, a stalking growl, the bite at 3.2 s): played from its start on
            // each snap, the bite came 3 s late. The trap plays it on its head instead: the growl while it stalks someone, the bite
            // with the jaws. Loud, heard a bit farther.
            var bite = Cue("CarnivorousBite", 1f, 0.92f, 1.08f, true, 20f, 0.2f, "Ambient/One Shots/Carnivorous bite.wav");
            var trap = PrefabUtility.LoadPrefabContents(Prefabs + "V2/atrapamoscas.prefab");
            try
            {
                Set<Environment.CarnivoreTrap>(trap, "_biteSfx", bite);
                var jaws = trap.GetComponentInChildren<Environment.CarnivoreTrap>(true);
                var head = new SerializedObject(jaws).FindProperty("_head").objectReferenceValue as Transform;
                var voice = StepLoopSource(head != null ? head : jaws.transform, "BiteVoice", "Ambient/One Shots/Carnivorous bite.wav", 20f);
                voice.loop = false;
                SetOn(jaws, "_voice", voice);
                SetFloat(jaws, "_growlFrom", 1f);
                SetFloat(jaws, "_biteAt", 3.15f);
                PrefabUtility.SaveAsPrefabAsset(trap, Prefabs + "V2/atrapamoscas.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(trap);
            }

            // ---- Gnome: steps by surface, its own jump, thrown from a tower, bot tower murmurs, interface sounds, stone hum.
            var stepGeneral = Cue("Footstep_GnomeGeneral", 0.5f, 0.95f, 1.08f, true, 12f, 0.08f, Range("Gnomes/Footsteps/Cortes/gnomo_paso_tierra_", 'a', 'f'));
            var jump = Cue("GnomeJump", 0.55f, 0.95f, 1.08f, false, 12f, 0.15f, "Gnomes/Jump/Gnome jump (normal).wav");
            var thrown = Cue("GnomeThrown", 0.75f, 0.95f, 1.05f, true, 18f, 0.2f, "Gnomes/Jump/THROW PARTNER.wav");
            var botTower = Cue("GnomeBotTower", 0.6f, 0.95f, 1.08f, true, 14f, 0.3f,
                "Gnomes/Mumbs/Tower 1.wav", "Gnomes/Mumbs/Tower 2.wav", "Gnomes/Mumbs/Tower 3.wav");
            var botBalance = Cue("GnomeBotBalance", 0.5f, 0.95f, 1.08f, true, 12f, 1f,
                "Gnomes/Jump/Jump to tower/tower equilibrium mumbs.wav", "Gnomes/Jump/Jump to tower/tower equilibrium mumbs 2.wav",
                "Gnomes/Jump/Jump to tower/tower equilibrium mumbs 3.wav");
            var grab = Cue("UiGrab", 0.6f, 0.97f, 1.03f, false, 10f, 0.05f, "General/Pick Up Objects.wav");
            var drop = Cue("UiDrop", 0.6f, 0.97f, 1.03f, false, 10f, 0.05f, "General/Drop objects.wav");
            var caught = AssetDatabase.LoadAssetAtPath<SoundCue>(Cues + "SFX_GnomeFreeze.asset");
            // The marker is an interface sound: 2D for whoever sees it.
            Cue("GnomePing", 0.7f, 0.99f, 1.01f, false, 50f, 0.2f, "General/Place marker.wav");

            var gnome = PrefabUtility.LoadPrefabContents(Prefabs + "Gnome.prefab");
            try
            {
                // One walking sound on every ground: the sonidista's single steps (Footsteps 1-8), a step every 0.25 s at 2 m/s.
                // Running (the sprint key) plays his running steps as a 3D loop on the gnome instead. No ground types, no tall
                // grass brushing: several sounds at once read as a mess.
                var stepGnome = GnomeStepsCue();
                var steps = gnome.GetComponentInChildren<Footsteps>(true);
                Set<Footsteps>(gnome, "_stepSfx", stepGnome);
                Set<Footsteps>(gnome, "_generalStepSfx", null);
                Set<Footsteps>(gnome, "_tallGrassLoop", null);
                Set<Footsteps>(gnome, "_walkLoop", null);
                Set<Footsteps>(gnome, "_runLoop", StepLoopSource(gnome.transform, "RunStepsLoop", "Gnomes/Run/Running steps.wav", 14f));
                SetFloat(steps, "_strideLength", 0.5f);
                RemoveChild(gnome.transform, "WalkStepsLoop");
                RemoveChild(gnome.transform, "TallGrassLoop");
                // Running voice: breath, whoosh 0.3 s later (as the breath fades), effort loop after the whoosh; every run unless
                // sprint is tapped again within 1.5 s.
                var feel = gnome.GetComponentInChildren<Player.SprintFeel>(true);
                SetFloat(feel, "_runVoiceCooldown", 1.5f);
                SetFloat(feel, "_whooshDelay", 0.3f);
                SetFloat(feel, "_runLoopDelay", 0.9f);
                Set<Player.PlayerMovement>(gnome, "_jumpSfx", jump);
                Set<Player.PlayerMovement>(gnome, "_thrownSfx", thrown);
                Set<Player.GnomeStack>(gnome, "_botTowerSfx", botTower);
                Set<Player.GnomeStack>(gnome, "_botBalanceSfx", botBalance);
                Set<Interaction.PlayerInteractor>(gnome, "_grabSfx", grab);
                Set<Interaction.PlayerInteractor>(gnome, "_dropSfx", drop);
                Set<Interaction.PlayerInteractor>(gnome, "_chargeLoop", LoopSource(gnome.transform, "ChargeLoop", "General/Charging bar.wav", 0.5f));
                Set<Gaze.Petrifiable>(gnome, "_stoneLoop", LoopSource(gnome.transform, "StoneLoop", "Gnomes/Stone freeze/Freeze Loop.wav"));
                Set<Interaction.GnomeCapture>(gnome, "_caughtSfx", caught);
                PrefabUtility.SaveAsPrefabAsset(gnome, Prefabs + "Gnome.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(gnome);
            }

            var camper = PrefabUtility.LoadPrefabContents(Prefabs + "Camper.prefab");
            try
            {
                Set<Interaction.PlayerInteractor>(camper, "_grabSfx", grab);
                Set<Interaction.PlayerInteractor>(camper, "_dropSfx", drop);
                Set<Interaction.PlayerInteractor>(camper, "_chargeLoop", LoopSource(camper.transform, "ChargeLoop", "General/Charging bar.wav", 0.5f));
                PrefabUtility.SaveAsPrefabAsset(camper, Prefabs + "Camper.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(camper);
            }

            // ---- The bot camper's kick swing.
            var bot = PrefabUtility.LoadPrefabContents(Prefabs + "CampistaBot.prefab");
            try
            {
                Set<CamperGrunts>(bot, "_kickSwingSfx", AssetDatabase.LoadAssetAtPath<SoundCue>(Cues + "SFX_KickAir.asset"));
                PrefabUtility.SaveAsPrefabAsset(bot, Prefabs + "CampistaBot.prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(bot);
            }
        }

        // The first takes are long pieces heard once: streamed like the loops.
        private static void ImportFirstTakes()
        {
            foreach (var clip in new[] { "Music/Inside the house/Inside the house First take.wav", "Music/Outdoors/Gnomore Campers Outdoors First take.wav" })
            {
                if (AssetImporter.GetAtPath(Clips + clip) is not AudioImporter importer)
                    continue;

                var settings = importer.defaultSampleSettings;
                if (settings.loadType == AudioClipLoadType.Streaming)
                    continue;

                settings.loadType = AudioClipLoadType.Streaming;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.6f;
                importer.defaultSampleSettings = settings;
                importer.loadInBackground = true;
                importer.SaveAndReimport();
            }
        }

        // Short effects must be in memory before their first play: loaded on demand in the background, the first step, breath or
        // effort loop of a session came late or not at all. The long streamed pieces (music, beds) are left alone.
        private static void PreloadShortClips()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Clips.TrimEnd('/') }))
            {
                if (AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) is not AudioImporter importer)
                    continue;

                var settings = importer.defaultSampleSettings;
                if (settings.loadType == AudioClipLoadType.Streaming || settings.preloadAudioData && !importer.loadInBackground)
                    continue;

                settings.preloadAudioData = true;
                importer.defaultSampleSettings = settings;
                importer.loadInBackground = false;
                importer.SaveAndReimport();
            }
        }

        // The sonidista's single gnome steps (2026-12-18), the same on every ground. They are quiet takes: full volume, nearly
        // steady pitch (a wide pitch range made the walk sound hurried).
        private static SoundCue GnomeStepsCue()
        {
            ForceMono(Range("Gnomes/Footsteps/Footsteps ", '1', '8'));
            return Cue("Footstep_Gnome", 1f, 0.97f, 1.03f, true, 12f, 0.08f, Range("Gnomes/Footsteps/Footsteps ", '1', '8'));
        }

        // 3D effects delivered in stereo: mono, so they come from where they happen.
        private static void ForceMono(params string[] clips)
        {
            foreach (var clip in clips)
            {
                if (AssetImporter.GetAtPath(Clips + clip) is not AudioImporter importer || importer.forceToMono)
                    continue;

                importer.forceToMono = true;
                importer.SaveAndReimport();
            }
        }

        private static void RemoveChild(Transform root, string name)
        {
            var child = root.Find(name);
            if (child != null)
                Object.DestroyImmediate(child.gameObject);
        }

        // The forest's mushrooms (Vestido/Bosque, laid by the old forest builder) were set not to react to touch at all, so most
        // blue lanterns and umbrella mushrooms never sounded. Their reaction goes back to the prefab's (radius, squash, lean).
        private static void ForestMushroomsReact()
        {
            const string map = Prefabs + "MapaAlturas.prefab";
            var root = PrefabUtility.LoadPrefabContents(map);
            var fixedCount = 0;
            try
            {
                foreach (var plant in root.GetComponentsInChildren<Environment.LivingPlant>(true))
                {
                    var source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(plant.gameObject);
                    var kind = source != null ? source.transform.root.name : null;
                    if (kind is not ("farolillo" or "parasol" or "seta" or "retorcido"))
                        continue;

                    var so = new SerializedObject(plant);
                    var radius = so.FindProperty("_reactRadius");
                    if (radius.floatValue > 0f)
                        continue;

                    var reverted = false;
                    foreach (var field in new[] { "_reactRadius", "_squash", "_lean" })
                    {
                        var property = so.FindProperty(field);
                        if (!property.prefabOverride)
                            continue;
                        PrefabUtility.RevertPropertyOverride(property, InteractionMode.AutomatedAction);
                        reverted = true;
                    }

                    if (reverted)
                        fixedCount++;
                }

                if (fixedCount > 0)
                    PrefabUtility.SaveAsPrefabAsset(root, map);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }

            Debug.Log($"[SonidistaAudioBuilder] Hongos del bosque que ahora reaccionan al tocarlos: {fixedCount}");
        }

        private static void FadeOut(SoundCue cue, float after, float time)
        {
            cue.FadeOutAfter = after;
            cue.FadeOutTime = time;
            EditorUtility.SetDirty(cue);
        }

        private static void Plant(string prefab, SoundCue touch, SoundCue ambient, Color flash)
        {
            var root = PrefabUtility.LoadPrefabContents(Prefabs + "V2/" + prefab + ".prefab");
            try
            {
                foreach (var plant in root.GetComponentsInChildren<Environment.LivingPlant>(true))
                {
                    var so = new SerializedObject(plant);
                    so.FindProperty("_touchSfx").objectReferenceValue = touch;
                    so.FindProperty("_ambientSfx").objectReferenceValue = ambient;
                    so.FindProperty("_flashColor").colorValue = flash;
                    var length = ambient != null && ambient.Sound is AudioClip clip ? clip.length : 0.8f;
                    so.FindProperty("_flashTime").floatValue = Mathf.Max(0.5f, length);
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "V2/" + prefab + ".prefab");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static SpatialLoop SpatialLoopOn(Transform root, string child, string clip, float volume, float maxDistance, int voices)
        {
            var node = root.Find(child);
            if (node == null)
            {
                node = new GameObject(child).transform;
                node.SetParent(root, false);
            }

            if (!node.TryGetComponent<SpatialLoop>(out var loop))
                loop = node.gameObject.AddComponent<SpatialLoop>();
            var so = new SerializedObject(loop);
            so.FindProperty("_clip").objectReferenceValue = Load(clip);
            so.FindProperty("_volume").floatValue = volume;
            so.FindProperty("_maxDistance").floatValue = maxDistance;
            so.FindProperty("_voices").intValue = voices;
            so.ApplyModifiedPropertiesWithoutUndo();
            return loop;
        }

        // A looping 3D source on a player (heard from where it walks), silent until Footsteps fades it in.
        private static AudioSource StepLoopSource(Transform root, string name, string clip, float maxDistance)
        {
            var source = RunLoopSource(root, clip, name);
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1f;
            source.maxDistance = maxDistance;
            source.dopplerLevel = 0f;
            source.pitch = 1f;
            return source;
        }

        // A looping 2D source on a player, silent until its component fades it in for the local player.
        private static AudioSource LoopSource(Transform root, string name, string clip, float volume = 0f)
        {
            var source = RunLoopSource(root, clip, name);
            source.volume = volume;
            return source;
        }

        // The gnome's running mimimi: a looping 2D source on the player, silent until SprintFeel fades it in for its owner.
        private static AudioSource RunLoopSource(Transform root, string clip, string name = "RunLoop")
        {
            var child = root.Find(name);
            if (child == null)
            {
                child = new GameObject(name).transform;
                child.SetParent(root, false);
            }

            if (!child.TryGetComponent<AudioSource>(out var source))
                source = child.gameObject.AddComponent<AudioSource>();
            source.clip = Load(clip);
            source.loop = true;
            source.playOnAwake = false;
            source.volume = 0f;
            source.spatialBlend = 0f;
            source.outputAudioMixerGroup = SfxGroup();
            return source;
        }

        private static AudioMixerGroup SfxGroup()
        {
            var mixer = AssetDatabase.LoadAssetAtPath<AudioMixer>("Assets/_Project/Audio/Resources/MainMixer.mixer");
            var groups = mixer != null ? mixer.FindMatchingGroups("SFX") : null;
            return groups != null && groups.Length > 0 ? groups[0] : null;
        }

        private static SoundCue Cue(string name, float volume, float pitchMin, float pitchMax, bool spatial, float maxDistance,
            float minInterval, params string[] clips)
        {
            var path = Cues + "SFX_" + name + ".asset";
            var cue = AssetDatabase.LoadAssetAtPath<SoundCue>(path);
            if (cue == null)
            {
                cue = ScriptableObject.CreateInstance<SoundCue>();
                AssetDatabase.CreateAsset(cue, path);
            }

            var loaded = new AudioClip[clips.Length];
            for (var i = 0; i < clips.Length; i++)
                loaded[i] = Load(clips[i]);

            cue.Sound = loaded.Length == 1 ? loaded[0] : null;
            cue.Variations = loaded.Length > 1 ? loaded : new AudioClip[0];
            cue.Volume = volume;
            cue.PitchRange = new Vector2(pitchMin, pitchMax);
            cue.Spatial = spatial;
            cue.MaxDistance = maxDistance;
            cue.MinInterval = minInterval;
            EditorUtility.SetDirty(cue);
            return cue;
        }

        private static MusicTrack Track(string path, string clip, float volume, string intro = null)
        {
            var track = AssetDatabase.LoadAssetAtPath<MusicTrack>(path);
            if (track == null)
            {
                track = ScriptableObject.CreateInstance<MusicTrack>();
                AssetDatabase.CreateAsset(track, path);
            }

            track.Intro = intro != null ? Load(intro) : null;
            track.Clip = Load(clip);
            track.Volume = volume;
            track.Loop = true;
            EditorUtility.SetDirty(track);
            return track;
        }

        private static AudioClip Load(string clip)
        {
            var loaded = AssetDatabase.LoadAssetAtPath<AudioClip>(Clips + clip);
            if (loaded == null)
                Debug.LogError("[SonidistaAudioBuilder] Falta el audio " + Clips + clip);
            return loaded;
        }

        private static string[] Range(string prefix, char from, char to)
        {
            var list = new string[to - from + 1];
            for (var c = from; c <= to; c++)
                list[c - from] = prefix + c + ".wav";
            return list;
        }

        private static void Set<T>(GameObject root, string field, Object value) where T : Component
        {
            var component = root.GetComponentInChildren<T>(true);
            if (component == null)
            {
                Debug.LogError($"[SonidistaAudioBuilder] {root.name} no tiene {typeof(T).Name}");
                return;
            }

            SetObject(component, field, value);
        }

        private static void SetOn(Component component, string field, Object value) => SetObject(component, field, value);

        private static void SetObject(Component component, string field, Object value)
        {
            var so = new SerializedObject(component);
            var property = so.FindProperty(field);
            if (property == null)
            {
                Debug.LogError($"[SonidistaAudioBuilder] {component.GetType().Name} no tiene el campo {field}");
                return;
            }

            property.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Component component, string field, float value)
        {
            var so = new SerializedObject(component);
            var property = so.FindProperty(field);
            if (property == null)
                return;

            property.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Component component, string field, bool value)
        {
            var so = new SerializedObject(component);
            var property = so.FindProperty(field);
            if (property == null)
            {
                Debug.LogError($"[SonidistaAudioBuilder] {component.GetType().Name} no tiene el campo {field}");
                return;
            }

            property.boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
