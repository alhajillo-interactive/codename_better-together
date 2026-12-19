# GnoMore Campers: estado del juego

Documento de entrada. Revisado el 2026-12-18 sobre la rama remota `feature-MusicSFX` (la más completa; se llevará a `main` después).
Si algo de otro documento contradice a este, manda este. Lo que viene después está en `Docs/siguiente-iteracion.md`.

## 1. Qué juego es hoy

**Multijugador cooperativo de travesuras** (1–4 jugadores, Photon Fusion 2 en modo Shared + Photon Voice).
Los jugadores son **gnomos**; el **campista es un bot** (`CampistaBot`). Los gnomos protegen el bosque de un campista de ciudad
que contamina sin respeto, y ganan **haciéndolo enojar**: llenan su medidor de enojo con travesuras hasta la broma grande.
Si faltan jugadores, los huecos los llenan **gnomos bot**.

Ya **no** es el asimétrico 1 campista vs. 3 gnomos con el carro y los 3 Desastres: eso está superado (ver §6).
Diferencial del pitch (2026-12-18): «Untitled Goose Game en cooperativo online, con el caos físico de los friendslop»,
con **niveles con historia** (cada nivel, su campista y sus travesuras) frente al bucle único de los friendslop.

## 2. La partida en Alturas (lo que hay)

Flujo: `MainMenu` → `Lobby` → `AlturasRed` (las tres escenas de Build Settings). Los gnomos salen de la **madriguera**
(casa-champiñón), con tutorial de movimientos y carteles (`TutorialBurrow`, `TutorialSign`).

| Pieza | Qué hace | Código / doc |
| --- | --- | --- |
| Rutina del campista | Repara el carro paso a paso (sacar motor → reparar → montar → arrancar). Es el reloj de la partida y abre las ventanas de travesura. | `Repair/CarRepair`, `Bot/CampistaBot*`, `Docs/campista-bot-secuencia.md` |
| Medidor de enojo | Placa de piedra lila con la cara del campista; molesto → enojado → ¡furioso! | `Repair/RepairHUD.RageMeter`, `Docs/ui-medidor-enojo.md` |
| Barreras de ira | Las molestias se topan con una barrera que solo rompe una broma grande: 40 = robar la miel, 70 = miel en el motor. Configurables en el Inspector. | `CampistaBot` (Rage barriers), `Docs/barreras-ira.md` |
| Molestias | Lanzar objetos (con apuntado y juice), latas, bailarle, bocina, apagar la fogata. | `Interaction/Carryable.Throw`, `ThrowAim`, `ThrowJuice` |
| Broma grande | Robar la miel del poste (hace falta torre) y echarla en el motor. Al estallar: cinemática de la miel y las abejas, y **ganan los gnomos**. | `Cinematics/PrankCinematic*`, `Match/MatchManager.PrankWin`, `Docs/cinematica-miel.md` |
| Medallones | Sobre cada travesura disponible: cara del campista + cuánto suma («+6 ¡Bocina!»). | `Bot/PrankMedallion` |
| Avisos de misión | Feed solo para gnomos con lo que hace cada compañero. | `UI/MissionFeedHUD`, `Docs/avisos-mision.md` |
| Objetivo y flecha | Lista «Objetivo» + flecha en el mundo, iguales en los tres sitios. | `Repair/RepairHUD.Objectives` |
| Riesgo para el gnomo | El campista persigue, patea, fotografía (piedra + minijuego de la aguja) y enjaula; un compañero rescata. | `Combat/`, `Interaction/GnomeCage`, `StoneRescue` |
| Estatua | Disfraz de jardín desde la rueda de emotes para esconderse. | `Player/GardenDisguise` |
| Área de gnomos | Nada se lanza ni aparece fuera del NavMesh de los gnomos. | `Interaction/GnomeArea`, `Docs/area-gnomos.md` |
| Audio | Segunda pasada del diseñador de sonido (pasos de gnomo, voz al correr, champiñones, atrapamoscas), música y ambiente. | `Audio/` (`SoundCue`, `MusicTrack`, `NatureAmbience`, `Footsteps`) |
| Textos | Español, inglés y portugués en `Resources/Textos.txt`. | `Localization/` |

El final hoy: pantalla de fin con `MatchResult` (`GnomesWin`, `CamperWins`, `Draw`) y, en desarrollo, la encuesta
`PostMatchSurvey`. **No hay métricas de partida para el jugador** (tiempo, estrellas): es la próxima iteración.

## 3. Arquitectura

- Unity 6000.3.15f1, URP 17, Input System, Cinemachine 3, PrimeTween, AI Navigation (NavMesh de bots), Multiplayer Play Mode,
  Test Framework. Desde `feature-MusicSFX` también **Alchemy** (inspector).
- Código en `Assets/_Project/Scripts/<Área>/`, namespace `BetterTogether.<Área>`:

| Área | Para qué |
| --- | --- |
| `Networking` | Conexión, lobby, escenas, spawn (`ConnectionManager`, `LobbyFlow`, `PlayerSpawner`). |
| `Match` | Reglas y fases de la partida (`MatchManager` y sus partes: Bots, Missions, PrankWin, Travesuras, Tutorial), niveles (`MissionLayout`, `TravesuraLayout`). |
| `Player` | Gnomo/campista: movimiento, cámara, torre (`GnomeStack`), clic contextual (`ClickIntent`), animación. |
| `Interaction` | Cargar, colocar, lanzar (`Carryable` + `IPinSpot`), jaula, rescate, carteles. |
| `Bot` | ~80 archivos: percepción, cerebro por utilidad, navegación, coordinador y director de gnomos bot, campista bot, lógica pura con pruebas en `Bot/Logic`. |
| `Repair` | Rutina del carro y HUD de misión (objetivos, brújula, medidor). |
| `Cinematics` | Cinemáticas de broma y de la puerta de la madriguera; marionetas de la intro. |
| `UI` | HUDs, menús, glifos de mando/teclado, minimapa, encuesta. |
| `Audio`, `Voice`, `Rendering`, `Environment`, `Gaze`, `Combat`, `Diagnostics`, `Localization`, `Helpers`, `Fireplace` | Lo que dicen sus nombres. |

- Autoridad (Fusion Shared): cada jugador manda sobre su personaje; el **master client** manda sobre el mundo y sobre los bots.
  Las 8 reglas de red de `CLAUDE.md` siguen vigentes.
- Herramientas de editor en el menú **GnoMore > V2** (reparación, lanzables, bots/NavMesh, animaciones del campista).
  `Tools/compile-check.ps1` compila sin abrir el editor.

## 4. Mapa de documentos

| Documento | Estado |
| --- | --- |
| `Docs/estado-del-juego.md` (este) | **Vigente.** Entrada. |
| `Docs/siguiente-iteracion.md` | **Vigente.** Logros de Steam, trajes, vestidor, métricas de fin de partida. |
| `barreras-ira.md`, `cinematica-miel.md`, `ui-medidor-enojo.md`, `avisos-mision.md`, `area-gnomos.md`, `vibracion-mando.md` | Vigentes: detalle de cada sistema. |
| `campista-bot-secuencia.md`, `plan-bots-ia.md`, `pendientes-bots.md` | Vigentes en lo de bots; las menciones a «Desastres» y campista humano son del diseño viejo. |
| `propuesta-flujo-campista.md`, `tareas-flujo-campista-gnomos.md` | Diagnóstico del 15 dic; parte ya resuelta. Consultar, no seguir. |
| `diseno-partida.md` | **Superado** (asimétrico, carro, 3 Desastres). Se conserva por las piezas reutilizadas. |
| `animacion-ik/` | Estado del arreglo IK del campista. |
| `pitch-gjp/` | Video pitch para Game Jam Plus (escaleta, guion, montaje HyperFrames). Solo local por ahora. |
| `_archivo/` | Histórico. No es plan. |

## 5. Pendientes conocidos

- `README.md` es la plantilla del proyecto limpio: no describe el juego.
- Con campista humano los gnomos bot aún no lanzan cosas; el modo «campista jugable» quedó sin pulir (el juego ya no lo necesita).
- Varios cambios de la rama marcan «código hecho, sin probar en Play» (apuntado del lanzamiento, estatua, objetivos): falta una pasada de prueba con Multiplayer Play Mode.
- Niveles: hoy solo Alturas. `MissionLayout`/`TravesuraLayout` son la base para variar cada nivel.

## 6. Lo que se descartó (para no volver a ello)

- Asimétrico 1 vs 3, campista jugable, carro con 3 Desastres, temporizador (dic 2026).
- Hondonada, plátanos, botín, túneles, campista Loco (rama local `respaldo/local-2026-12-13`).
- Intro y tráiler viejos (borrados el 14 dic; queda `Campista_Intro` para la nueva).
