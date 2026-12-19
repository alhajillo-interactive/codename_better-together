# GnoMore Campers (codename Better Together) — guía para agentes y personas

Multijugador **cooperativo de travesuras**: 1–4 gnomos (los huecos los llenan bots) contra un **campista bot** al que hay que hacer enojar (desde 2026-12-18; ya no es el asimétrico 1 vs. 3). **Empieza por `Docs/estado-del-juego.md`** (estado y mapa de documentos) y `Docs/siguiente-iteracion.md` (lo próximo). Unity 6000.3.15f1 + URP 17 + **Photon Fusion 2.1.3 en modo Shared** + Photon Voice.
**Rama `unificado` (2026-12-13): se rehace casi todo desde cero.** Los documentos anteriores están archivados en `Docs/_archivo/` (`plan/` en git; `v2/` y `pitch/` solo en local): no son el plan vigente, solo se consultan para reutilizar algo concreto.

## Dónde está cada cosa

- Código del juego: `Assets/_Project/Scripts/<Área>/`, namespace `BetterTogether.<Área>`. Nada va fuera de `_Project`.
- Prefabs: `Assets/_Project/Prefabs/` (`Camper`, `Gnome`, `Items/Wood|Matches|Sausage`, `Fireplace`, `GameManager`, `Interactuables`).
- Escenario: **Alturas**. El mapa vive en el prefab `Prefabs/MapaAlturas.prefab` (instanciado en `Scenes/V2/Alturas.unity`) y se edita a mano con las piezas de la escena catálogo `Scenes/V2/Biblioteca.unity` (prefabs en `Prefabs/V2/`), según el flujo de BlueFeet. El suelo es el `Terrain` de Unity (`Vestido/TerrainAlturas`, datos y capas en `Settings/V2/Terreno/`): se esculpe, se pintan caminos (capa arena) y prados (`PradoClaro`) y se planta hierba (`cespedLargo`/`cespedCorto`) con los pinceles de Unity, sin código. Se creó a partir del suelo original (mismas alturas en la zona de juego, mismos caminos y colores); el suelo original de mallas (`Terreno`, `Suelo`, `CespedVivo`) sigue en el prefab, desactivado, solo como referencia. `AlturasRed` usa el mismo prefab `MapaAlturas`, así que lo que se edita en el prefab llega a la partida. Al añadir piezas: colisiones en la capa **Environment** (la usan movimiento, cámara y bots); después de cambiar el suelo o los obstáculos, con `AlturasRed` abierta, se vuelve a hornear el NavMesh de los bots (menú *GnoMore > V2 > Bots > Hornear NavMesh del gnomo*). La llave de la madriguera (`LlaveChampinon`, objeto de red) vive en la escena `AlturasRed`, fuera del prefab. **No se regenera `Alturas.unity` con `HeightsBlockoutBuilder.Build()`**: borraría el trabajo hecho a mano en el prefab.
- Campista: modelo final en `Models/V2/CampistaFinal/` (usado por `Camper` y `CampistaBot`). Sus animaciones cartoon salen de **GnoMore > V2 > Campista > Generar animaciones del campista final** (`Editor/V2/CampistaFinalAnimationBuilder.cs`): las tablas de poses están en ese archivo; se cambia un número y se vuelve a ejecutar el menú. `CamperAnimationCues` las dispara desde el estado replicado (cargar, apuntar, foto) y con un RPC de presentación (interactuar), detecta arranque/derrape/impaciencia y hace el squash & stretch. Para revisarlas: **GnoMore > V2 > Campista > Hoja de poses del campista** (`Docs/capturas/campista-animaciones/`). Con el editor abierto, ambos menús se ejecutan desde la CLI: `unity cmd editor invoke_menu --path "<menú>"`.
- Partida: ver `Docs/estado-del-juego.md`. `Docs/diseno-partida.md` está superado. Base técnica que sigue: el campista bot repara el carro (`Scripts/Repair/`, montado en `AlturasRed` con **GnoMore > V2 > Reparación > Montar la reparación del carro en AlturasRed**, que se vuelve a ejecutar tras mover sus posiciones en `Editor/V2/CarRepairBuilder.cs`); es su rutina y abre las ventanas de travesura; los gnomos ganan con la broma grande (miel en el motor).
- Flujo del juego: `Scenes/MainMenu.unity` → `Scenes/V2/Lobby.unity` → `Scenes/V2/AlturasRed.unity` (partida en red; las tres escenas de Build Settings en `feature-MusicSFX`). `AlturasTutorial.unity` es una copia sin uso. **Sin intro (2026-12-14):** la intro anterior y su tráiler (escena `IntroCampista`, `CamperIntro`, `IntroSceneBuilder*`, el viejito provisional) se borraron; siguen en git. Se hará una nueva. Lo que queda para ella: la marioneta del campista final `Prefabs/V2/Campista_Intro.prefab` (`IntroPuppet`/`CampistaPuppet`, 15 poses de **GnoMore > V2 > Campista > Generar poses de la intro del campista**), que también usa el menú principal.
- `Assets/_Project/_Archive/`: V1 (escenas CampAbrazo, CampClaro, CampBryan y sus assets; sus builders de editor se borraron, están en git) y todo lo que el flujo ya no usa, con la misma estructura de carpetas. No se usa ni se amplía; cuando se confirme que no hace falta, se borra entera. Tarjetas V1: `Docs/_archivo/plan/v1/`.
- SDK de Photon: `Assets/Photon/` — **nunca se modifica**. Config de red: `Assets/Photon/Fusion/Resources/NetworkProjectConfig.fusion`.
- Paquetes ya disponibles que se deben usar antes de escribir algo propio: Cinemachine 3 (cámara, impulsos, ruido), PrimeTween (tweens), URP Volumes (post-procesado), Input System (acciones en `Assets/InputSystem_Actions.inputactions`), `SoundCue` + `AudioManager` (audio), Multiplayer Play Mode (pruebas con varios jugadores), Unity Test Framework.

## Modelo de autoridad (Fusion Shared)

| Objeto | Autoridad (State Authority) | Quién simula | Quién presenta |
| --- | --- | --- | --- |
| Jugador (`Camper`, `Gnome`) | Su propio cliente | Su dueño en `FixedUpdateNetwork` | Todos en `Render`/`LateUpdate` |
| Objetos del mundo (`Carryable`, `FireplaceManager`, `MatchManager`, `Sausage`) | Master client (`MasterClientObject`, migra si el master se va) | Master en `FixedUpdateNetwork` | Todos |

Reglas obligatorias (se auditan en cada cambio):

1. **Acción sobre un objeto ajeno = RPC a `StateAuthority`** (`RpcSources.All, RpcTargets.StateAuthority`) pasando `NetworkBehaviourId`. La autoridad **valida** con el mismo predicado `CanX(...)` que el cliente usa para mostrar el prompt (patrón espejo: `CanInteract` / `CanPlace` / `CanDouse`).
2. **Leer `[Networked]` solo después de `Spawned()`**: flag `_isSpawned`; `Despawned` lo apaga. `LateUpdate` y `Update` también corren antes de `Spawned`, así que llevan guardia. `Object.IsValid` no basta.
3. **Simulación solo con `HasStateAuthority` en `FixedUpdateNetwork`. Presentación en `Render`/`LateUpdate`.** Nunca escribir `[Networked]` desde `Update`.
4. **Estado de red mínimo.** Nada que cambie cada tick si se puede derivar: usa `TickTimer` o «ancla + tick» (`valor en t0` + `Runner.Tick` en t0) y calcula el valor actual en cada cliente. Sin strings, listas ni floats que decaen por frame. Las referencias a `NetworkBehaviour` se replican como ids (barato). **Límite del patrón:** un valor derivado del tick local vale para presentación y para decisiones de la propia autoridad, nunca para una decisión que toma otro peer (p. ej. el gnomo congelándose por el bloqueo del campista): esa decisión necesita un bool/evento replicado por la autoridad que la toma, porque con latencia el otro peer extrapolaría.
5. **Física:** solo la autoridad simula Rigidbodies; en proxies el Rigidbody es **kinemático** y `NetworkTransform` manda. Jugadores usan `CharacterController`. Cuando la autoridad migra, se recalcula el estado kinemático.
6. **Feedback local a partir de estado replicado**: sonidos, partículas, punches de cámara y UI se disparan al detectar cambios en `Render` (o `[Networked, OnChangedRender]`), no con RPCs. Los RPC de presentación se reservan a eventos sin estado (impacto, animación de patada).
7. **Cero asignaciones por frame**: nada de LINQ, `FindObjectsByType`, `GetComponentsInChildren` o `new` en `Update`/`Render`/`FixedUpdateNetwork`. Cachear en `Awake`/`Spawned`; buffers `NonAlloc`.
8. **Robustez multijugador**: todo debe funcionar para quien entra tarde (late joiner), cuando el master cambia y cuando un jugador se va a mitad de partida. Cada cambio dice explícitamente qué pasa en esos tres casos.

## Estilo

- Campos privados `_camelCase`; `[SerializeField]` con `[Tooltip]` en inglés; propiedades públicas `PascalCase`. Comentarios y tooltips en **inglés**; textos para el jugador en **español**.
- Componentes pequeños, una responsabilidad, sin herencia innecesaria. Antes de crear un sistema, buscar si ya existe (`Carryable`/`IPinSpot` sirve para «colocar» cosas en cualquier sitio; `SoundCue` para audio; `CameraPunch` para FOV/roll).
- Los valores de balance van en `[SerializeField]` con tooltip, nunca como constantes mágicas repartidas.

## Qué no hacer

- No editar escenas `.unity` ni archivos de `Assets/Photon`, `Library`, `ProjectSettings` desde un agente salvo que la tarjeta lo pida con el campo exacto.
- No editar prefabs YAML a mano salvo campos serializados existentes y nombrados en la tarjeta.
- No ejecutar Unity en batchmode si existe `Temp/UnityLockfile` (el editor está abierto). Usa `Tools/compile-check.ps1`, que lo comprueba.
- No usar `Time.timeScale` para hit stop ni pausas: Fusion sigue simulando. El hit stop es visual (Animator/cámara).
- No cambiar el tick rate de Fusion sin una medición antes y después (tarjeta C0.1).

## Validación que pasa todo cambio

- **V0 Compila** sin errores ni warnings nuevos (`Tools/compile-check.ps1`, o el editor abierto sin errores en consola).
- **V1 Auditoría estática** (la hace el auditor con la checklist de `Docs/_archivo/plan/README.md`): autoridad, `_isSpawned`, sin escrituras networked en `Update`, sin asignaciones por frame, late joiner / migración / salida de jugador, capas y máscaras correctas, nada «flotando» (posiciones derivadas de un `Transform` de referencia, no de números mágicos).
- **V2 Prueba en editor** (una persona, con Multiplayer Play Mode, 1 editor + 3 jugadores virtuales): pasos y resultado esperado escritos en la tarjeta. Incluye siempre: colisiones (nada atraviesa ni flota), animaciones (parámetros del Animator coherentes con el estado replicado), interacciones (prompt coincide con lo que la autoridad acepta), rendimiento (FPS y bytes/s con `PerfProbe`).

## Tráiler (intro del campista)

Cualquier trabajo sobre la intro nueva sigue **obligatoriamente** `Docs/_archivo/v2/trailer/ficha-de-plano.md`:
- se trabaja plano a plano, con su ficha y el porqué de cada decisión;
- cada respuesta termina preguntando a Bryan qué cambiar;
- con su aprobación se optimiza, se congela el plano y se pasa al siguiente;
- nada de workers en paralelo ni de modelos con aspecto de borrador.
- todo lo que haya que **modelar** lo hace el agente `modelador-estilo` (boceto, aprobación, modelado, evaluación de estilo e implementación), con `Docs/_archivo/v2/trailer/biblia-visual.md` como contexto.

## Forma de trabajar (prioridad: pocos tokens)

- **Reducir antes que añadir:** se pule cada mecánica que ya existe antes de sacar una nueva. Los bots son prioritarios. Lo descartado (Hondonada, plátanos, botín, túneles, campista Loco) está en la rama local `respaldo/local-2026-12-13`.
- **Una sesión por tarea.** Al pasar de unos 300k tokens, se cierra y se abre otra desde el documento de contexto. Sin sesiones de relevo.
- **Bucle corto:** implementar → una hoja de capturas → Bryan revisa → ajustar → commit cuando Bryan lo pida.
- **Revisión:** como mucho **un** revisor por iteración (Opus solo si el cambio toca red, autoridad o física; Sonnet en el resto). Los agentes especializados (animación, modelado) solo cuando Bryan los pida, salvo la regla del tráiler de arriba.
