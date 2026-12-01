# Fase 16 — Bots gnomo

Diseño: [`Docs/v2/bots-gnomo.md`](../../v2/bots-gnomo.md), aprobado por Bryan el 2026-11-24 con las decisiones del §14. Rama local `v2`, sin push.

## Cómo se trabaja esta fase
- Flujo de `Docs/plan/README.md`: worker → auditor (Opus si toca red, autoridad o física) → worker corrige → auditor aprueba → el orquestador integra → Bryan hace V2.
- **Mismo checkout que la sesión de animación.** No se usan worktrees: partirían de un `HEAD` sin los cambios sin confirmar. Cada worker toca solo los archivos de su tarjeta.
- **No se tocan** `GnomeCoopAnimations*`, `GnomeCartoonCues` ni la presentación de `PlayerMovement`/`GnomeStack` (`Render`, `LateUpdate`, Animator, `PresentTower`, `PlayCoopGesture`).
- **Se conserva** el `Physics.SyncTransforms()` del principio de `PlayerMovement.FixedUpdateNetwork` (arreglo del apex del aupar).
- **V0 con el editor abierto:**
  - `unity command script recompile`;
  - esperar a que `unity command script recompile_status` diga `completed`;
  - `unity command console status` (o `console get`) sin errores C# nuevos.

  Con el editor cerrado se usa `Tools/compile-check.ps1`.
- Sin commits hasta que Bryan lo pida.

## Tarjetas

| Tarjeta | Título | Worker | Auditor | Depende de | Estado |
| --- | --- | --- | --- | --- | --- |
| [B0.1](B0.1-is-local-human.md) | `IsLocalHuman` y capa de intención | Sonnet | Opus | — | aprobada (falta V2): Opus vuelta 1 + guarda de `Kickable` y menores aplicados por el orquestador; pendiente `CamperKick` (lo editaba la sesión de animación) |
| [B0.2](B0.2-participant-id.md) | Identidad por participante | Sonnet | Opus | B0.1 (comparten `PlayerCharacter`) | aprobada (falta V2): Opus vuelta 1 sin bloqueantes; compila con el weaver. Deuda menor: cachear el `ParticipantId` por `Petrifiable` en `TeammatesHUD.AssignNewMates` (hoy hace `TryGetComponent` por frame, sin asignar); los humanos con `RawEncoded ≥ 1000` se leerían como bot (imposible en la práctica) |
| [B0.3](B0.3-bot-roster.md) | `BotRoster`: crear, rellenar y ceder plazas | Sonnet | Opus | B0.1, B0.2 | aprobada (falta V2): Opus vuelta 2; el orquestador añadió `TryGetGnomePoseByRank` (sin bot en el origen si falta un punto). `BotRosterTests` sin ejecutar: necesitan el prefab `GnomeBot` (menú de Bryan) y el editor libre |
| [B0.4](B0.4-navmesh-gnomo.md) | NavMesh del gnomo | Sonnet | Sonnet | — | aprobada (falta V2): correcciones 1 y 2 del auditor aplicadas por el orquestador. **Arreglo posterior (2026-11-25):** en Unity 6000.3 la entrada de agente ya no tiene `accuratePlacement` (es `buildHeightMesh`, serializedVersion 3) y el menú daba NullReference en `GnomeNavMeshBaker.cs:70`; ahora escribe con un helper tolerante. Ejecutado en `AlturasRed`: agente Gnomo id 1816896544 (0,18 / 0,5), Humanoid intacto, 30 islas, 0 errores. *Crear prefab GnomeBot* también se ejecutó sin errores. La escena queda sucia (`BotNavMesh`) para que Bryan la guarde |
| [B1.1](B1.1-cuerpo-del-bot.md) | Cuerpo del bot: seguir ruta con `PlayerMovement`, salto a muebles bajos, escolta y merodeo, anti-atasco humano y teletransporte de último recurso (§5) | Sonnet | Opus | B0 | aprobada (falta V2): Opus vuelta 2; el orquestador cambió la detección de «humano congelado» a estado replicado (`IsStone`, `IsTowerFrozen`, `IsCaptured`). Deuda: los valores de balance son `const` (pasan a `[SerializeField]` en B4) |
| [B1.2](B1.2-interrupciones.md) | Interrupciones: machacar E, esconderse o huir (≥ 0,35 s con varianza), rescate de jaula o piedra, percepción de equipo; adelanta `BotPress` y `BotHold` de B2.1 | Sonnet | Opus | B1.1 | aprobada (falta V2): el orquestador aplicó el recálculo de `_requiredForFreeze` tras una migración y la caché de colliders de `BotHold`. Deuda: `Petrifiable.RPC_RescueStone` no valida quién rescata (es anterior a B1) |
| [B1.3](B1.3-overlay-telemetria.md) | Overlay F7 y telemetría `bot_*` | Sonnet | Sonnet | B1.1, B1.2 | aprobada (falta V2), con los menores 4 y 5 de B1.2. El orquestador arregló la coordinación de rescate: un bot que ya va hacia un sitio se lo queda para él |
| [B2.1](B2.1-verbos-publicos.md) | Verbos públicos (`TryBoost`, `TryTaunt`, `TryClimbOnto`, `RequestDismount`, `TryInteract`, `TryRelease`, `PingAt`) en lugar de los `Test*` | Sonnet | Opus | B1 | aprobada (falta V2): Opus vuelta 1 con CORREGIR. El orquestador aplicó literalmente las correcciones del auditor: `TryInteract` rechaza si va montado, con un agarre pendiente, con un globo sobre un `Carryable` o sobre un objetivo de mantener; `TryClimbOnto` rechaza con globo; telemetría de los `ThrowRider` fallidos |
| [B2.2](B2.2-coordinador-y-recetas.md) | Coordinador, `CoopSpot`/`CoopRecipe` (herramienta que los coloca en Alturas), test de recetas, aupar y torre de 2 entre bots | Sonnet | Opus | B2.1 | aprobada (falta V2): Opus vuelta 2. Spots calculados sobre el papel (capó y parrilla): hay que medirlos en V2. *Colocar CoopSpots en Alturas* ya está ejecutado en `AlturasRed` y guardado (recetas en `Settings/V2/Bots`, override en GameManager), y `CoopRecipeTests` pasa. **Arreglo posterior:** F8/F9 no hacían nada visible fuera de Playing o sin recetas; ahora `MatchManager.DebugBlocker` y el overlay avisan 4 s en pantalla, también con F7 cerrado, si arrancó o por qué no |
| [B2.3](B2.3-contrato-con-humanos.md) | Contrato con humanos: `RPC_RequestBoost`, `RPC_RequestThrow` («¡A la de tres!»), «¿Vienes?» con espera de 3–5 s, nunca robar el final | Sonnet | Opus | B2.2 | aprobada (falta V2): Opus vuelta 2. El orquestador aplicó tres menores: nunca lanzar ni bajar de una repisa a un humano montado, y contar una R aceptada durante la espera. Límite aceptado: «humano manteniendo E» solo se detecta por proximidad |
| [B2.4](B2.4-carga-entre-dos.md) | Carga entre dos siguiendo al líder (y entre bots) | Sonnet | Opus | B2.1, B2.2 | aprobada (falta V2): Opus vuelta 2, tras 1 bloqueante (el líder bot no andaba) y 3 importantes (tensión, giro y agarre fuera de alcance) corregidos. Deuda: el líder bot no cuenta el ancho del objeto en las esquinas |
| [B2.5](B2.5-ping-y-feedback.md) | Ping con rueda, acuse ≤ 300 ms, burbujas, glifos accesibles, «Charla de bots» (**pulido**) | Sonnet | Opus (código, por RPC y estado de red) + `ux-ui-critico` | B2.3, B2.4 | aprobada en código (Opus vuelta 2) y en UX vuelta 1; faltan las **2 vueltas de playtest**. Pregunta abierta para Bryan: la insignia y el verbo solo existen en los bots, así que distinguen a un bot de un humano entre gnomos; o se acepta, o se dan también a los humanos |
| [B3.1](B3.1-perfil-social.md) | Perfil social por personalidad (distancias, acercarse, saludo; nadie huye de Bryan) | Sonnet | Opus | B2 | aprobada (falta V2), Opus vuelta 1 + correcciones literales |
| [B3.2](B3.2-bromista.md) | El bromista: cebo y cambiazo hacia aterrizajes seguros, y carrusel (siempre con la tecla del humano) | Sonnet | Opus | B3.1 | aprobada (falta V2), Opus vuelta 1 + correcciones; 11 SafeLanding en escena; el cambiazo solo se planifica con un aterrizaje a alcance |
| [B3.3](B3.3-caos-entre-bots.md) | Caos entre bots: bromas en tres tiempos, imitador, lanzar a Pipo, torre de presumir, persecuciones | Sonnet | Opus | B3.1 | aprobada (falta V2), Opus vuelta 1 + correcciones 1–4 |
| [B3.4](B3.4-travesuras-alturas.md) | Travesuras en Alturas (Bocinazo, Salchicha, Leño a la hielera) y recetas de bots con `UsePoint` real | Sonnet | Opus | B2, B3.1 | aprobada (falta V2): quedan 2 travesuras (Bocinazo y Salchicha). Se quitó Leño a la hielera porque `Wood` no tiene tag; para recuperarla hay que etiquetar el prefab |
| [B3.5](B3.5-paridad-campista.md) | Paridad ante el campista: `GnomeChatter` del bot, marca «bot» solo en lobby y pantalla final | Sonnet | Sonnet | B0.3, B2.5 | aprobada (falta V2); además, los bots ya salen en la lista del lobby |
| [B4.1](B4.1-sombrero-vivo.md) | Sombrero vivo: Ramón se sube a tu cabeza a veces (autorizado por Bryan) | Sonnet | Opus | B3 | aprobada (falta V2): Opus vuelta 1 y arreglos del orquestador (nunca bajar encima de alguien, sin salto si no hay hueco). Riesgo aceptado: un humano subido encima de Ramón-sombrero forma una torre humano-bot-humano; se deshace agachándose |
| [B4.2](B4.2-dificultad-y-ajustes.md) | Dificultad Fácil/Normal/Difícil en el lobby y balance de los bots al inspector | Sonnet | Opus | B3 | aprobada (falta V2): 102 valores en `BotBalance` (Normal idéntico, verificado), multiplicadores en `BotDifficulty` y selector en el lobby. El orquestador arregló que el botón tapaba el de listo |
| [B4.3](B4.3-gestos-nuevos.md) | Gestos nuevos (choca los cinco, taparse, puño, tieso…), con los clips de la sesión de animación (**pulido**) | Sonnet | Sonnet | clips (08d68ad) | aprobada (falta V2 + 2 playtests); el orquestador hizo que la pausa del encogerse de hombros no bloquee amenaza, órdenes ni rescate |
| [B5.1](B5-companeros-que-entienden.md#b51--bajar-siempre-y-grafo-de-alturas) | Bajar siempre y grafo de alturas automático (validado en editor) | Sonnet | Opus | B4 | aprobada (falta V2): Opus vuelta 1 y correcciones. Grafo generado en AlturasRed: 29 islas y 126 enlaces (Drop 81, Tower2 14, PullUp 14, Boost 10, Jump 7). Quedan fuera las repisas de 2 m o más (toldo, techo, antena), que necesitan torre de 3 o lanzar (B6) |
| [B5.2](B5-companeros-que-entienden.md#b52--verbo-tirar-desde-arriba) | Verbo «tirar desde arriba» (bots y humanos; decisión de Bryan) (**pulido**) | Sonnet | Opus | B5.1 | aprobada (falta V2 + playtests): gestos PullUp y PulledUp (8352bd0) |
| [B5.3](B5-companeros-que-entienden.md#b53--lector-de-intención) | Lector de intención del jugador y confirmación social de Tina | Sonnet | Opus | B4 | aprobada (falta V2) |
| [B5.4](B5-companeros-que-entienden.md#b54--director-de-equipo) | Director de equipo: inicio en corro, modos, estrategias, iniciativa tardía | Sonnet | Opus | B5.3 | aprobada (falta V2); sustituye el arranque automático de las travesuras |
| [B5.5](B5-companeros-que-entienden.md#b55--imitar-y-reaccionar) | Imitar y reaccionar (burlas, bailes, arco de Tina) | Sonnet | Sonnet | B5.3 | aprobada (falta V2) |
| [B5.6](B5-companeros-que-entienden.md#b56--depuración-y-visibilidad) | F8–F10 se adelantan siempre; F7 muestra intención y estrategia | Sonnet | Sonnet | B5.4 | aprobada (falta V2) |
| [B6](B6-alturas-altas.md) | Alturas altas: lanzar, plataformas y torre de 3 con el humano arriba | Sonnet | Opus | B5 | aprobada (falta V2): Opus vuelta 3. Grafo regenerado en AlturasRed: 157 enlaces (Throw 28, Pad 2, Tower3Human 1 mesa→toldo). Bejines (0,8 m) sin destino a propósito; el balancín apunta al parasol, que no tiene NavMesh (fuera de alcance). EditMode 23/23; PlayMode sin ejecutar (la CLI devolvió 0 tests) |
| B7.x | Más travesuras, campista contra 3 bots con director de ritmo, menú «Jugar con bots» (fuera de alcance por decisión de Bryan, 2026-11-26) | — | — | B6 | aparcada |

Las tarjetas «por detallar» se escriben al cerrar B0, con lo aprendido.

## V2 de toda la fase B0 (Bryan, una sola sesión)

En B0 los bots existen pero **están quietos**: el cerebro llega en B1. Hay que avisar a la sesión de animación antes de entrar en play mode, porque comparte el editor.

**Preparación (una vez):**
1. Abrir `Scenes/V2/AlturasRed.unity`.
2. Ejecutar *GnoMore → V2 → Bots → Hornear NavMesh del gnomo*. Si sale «agent type … not loaded yet», ejecutarlo otra vez.
   - En Window → AI → Navigation (Agents) aparece «Gnomo» (radio 0,18, alto 0,5, escalón 0,15, pendiente 40). Humanoid no cambia; en el `git diff` de `ProjectSettings/NavMeshAreas.asset` solo hay una entrada nueva.
   - El NavMesh azul cubre el suelo alrededor de los muebles. Hielera, mesa, capó, toldo y techo salen como islas aparte.
   - Al ejecutarlo dos veces queda un único `Settings/V2/AlturasRed_GnomeNavMesh.asset`.
   - Pegar el log de islas en `B0.4`.
3. Ejecutar *GnoMore → V2 → Bots → Crear prefab GnomeBot*. La consola dice:
   - «Removed: PlayerVoice MicAmplifier Recorder VoiceNetworkObject Speaker Speaker-AudioSource | flags 262402 -> 131330»;
   - «GnomeBot is in Fusion's prefab table»;
   - que asignó la variante en `GameManager`.
4. En el `GameManager` de la escena, activar `Fill With Bots` (y `Bot Camper` para jugar de gnomo). Guardar la escena.

**A. Sin cambios para humanos (B0.1 + B0.2)**, con 1 editor + 3 virtuales y `Fill With Bots` apagado:
1. Andar, correr, agacharse bajo techo, levantarse y bailar.
2. Saltar justo antes de aterrizar (buffer) y justo después de dejar un borde (coyote).
3. Aupar, lanzar, torre (subir, bajar saltando, pasar objeto arriba y abajo) y carga pesada.
4. Burla, ping, estatua y bomba, disfraz en hierba (E lo rompe), petrificar y escapar con saltitos, y globo de agua.
5. Sostener objetos: los demás ven hacia dónde miras.
6. Voz con push-to-talk y mute (M). Tras cambiar de rol con el panel F1, la cámara sigue al personaje nuevo y no se mezclan los grupos de voz.
7. Una patada del campista sacude solo la cámara del pateado.
8. Puntos por cubeta, esconder, liberar y robar, con el nombre correcto en el marcador.
9. Travesura de 2 papeles: se completa entre 2 humanos, y un humano solo no puede hacer la segunda parte (salvo que sea el único gnomo).
10. El Jefe rota y su nombre sale en el HUD de misión.
11. Spawns de gnomo distintos e iguales en todas las ventanas.
12. Pantalla final y MVP como siempre. Un compañero que reaparece conserva su ranura en el HUD de compañeros.
13. Los tres casos: entrar tarde, cerrar el master a mitad de partida (Jefe y puntos se conservan) y que se vaya alguien con algo en la mano.

**B. Bots (B0.3)**, con `Fill With Bots` encendido:
1. **Solo:** 3 gnomos-bot (o 2 más tú, con `Bot Camper`) llamados Ramón, Tina y Pipo, quietos y sin solaparse en el lobby. Tu control, cámara, micro (M) y voz van igual. La consola no muestra NullReference de componentes de voz.
2. **Cuenta atrás:** los bots pasan a sus spawns de gnomo a la vez que tú.
3. **1 + 1 virtual:** cuando el virtual entra en el lobby, desaparece un bot. Si lo llevas a cuestas, no se retira hasta que lo sueltes.
4. **Cerrar el editor master:** los mismos bots siguen en el virtual (mismos nombres, sin parpadeo) y nadie pierde el micro.
5. **En partida:** el virtual se va y a los ~5 s aparece un bot en un spawn de gnomo libre, nunca dentro de otro bot.
6. **Un humano entra en partida:** el bot sobrante se va cuando está libre y a más de 8 m de todos, o a los 20 s si está libre pero cerca.
7. **Pantalla final:** los bots tienen su fila de puntos.

**C. Tests**, en el Test Runner, con el editor libre:
- EditMode: `LocalHumanGuardTests` en verde.
- PlayMode, con red: `SmokeMultiPeerTests`, `AlturasCoopTests` y `BotRosterTests` en verde (o ignorados si no hay red).

## V2 de B1 (Bryan): bots que se mueven y sobreviven

Escena `AlturasRed`, con `Fill With Bots` activado. Hay que avisar a la sesión de animación antes de entrar en play mode. Con **F7** (en el master) se ve el estado de cada bot; las rutas se ven en la vista de escena.

1. **Bryan gnomo con 2 bots, 5 min** (`Bot Camper` activado):
   - escoltan a 3–6 m, detrás o a un lado y nunca delante; miran a Bryan al llegar;
   - corren cuando él corre;
   - saltan a la hielera y a los asientos;
   - ninguno se queda quieto más de 4 s;
   - ningún teletransporte visible;
   - el pie de F7 marca < 0,3 ms por bot.
2. **Bryan campista contra 3 bots:** merodean a 6–15 m con pausas, mirando alrededor, y no se acercan a menos de 8 m.
3. **Atasco forzado** (encajar un bot en una esquina):
   - primero intenta salir como una persona: salta, retrocede, prueba otra ruta y se menea;
   - solo se teletransporta si nadie lo ve y no hay ningún humano a menos de 8 m, como mucho 3 m, sin subirse a nada y sin acercarse al objetivo; como mucho una vez cada 15 s;
   - F7 cuenta `stuck` y `tp`.
4. **Piedra:** petrificar a un bot. No se mueve, empieza a machacar tras ≥ 0,35 s a ritmo humano y sale; el salto va hacia su propio frente.
5. **Cámara:** levantarla apuntando a un bot. Reacciona en un tiempo visible (≥ 0,35 s): en hierba alta se agacha; fuera, huye sin cruzar por delante o se queda quieto hasta disfrazarse de adorno. Al bajarla, vuelve a lo suyo a ~1,5 s, sin parpadeos. De espaldas, a 6–10 m, no huye.
6. **Rescate:** enjaular a un gnomo y alejarse más de 12 m. Va **un solo** bot, mantiene la tecla y lo libera; los puntos van al bot. Repetir con un gnomo de piedra que no esté enjaulado. Si te acercas, el bot abandona tras reaccionar. Si un bot huye, el otro sí va.
7. **Contra `CampistaBot`:** los bots se esconden o huyen cuando se acerca a menos de 6 m.
8. **Los tres casos:**
   - Late joiner: ve moverse a los bots con normalidad.
   - Cerrar el master con un bot de piedra y otro rescatando: el de piedra sigue de piedra y el otro empieza de cero; los bots siguen andando en el nuevo master.
   - Que se vaya el humano escoltado o el gnomo rescatado: el bot cambia de objetivo, sin NullReference.
9. **Colisiones y animación:** nadie empuja ni atraviesa a nadie; el Animator anda y corre con la velocidad real; los saltos no flotan.
10. **Telemetría:** al terminar la partida aparecen `bot_cpu`, `bot_stuck`, `bot_teleport`, `bot_interrupt`, `bot_rescue` y `bot_freed_self`.

**Tests de PlayMode (2026-11-25, lanzados por el orquestador):**
- `AlturasCoopTests` y los 3 `BotRosterTests` pasan al ejecutarlos por separado.
- En un lote, `AlturasCoopTests` falló una vez por tiempo de espera y `BotRosterTests.MasterLeaves` falló por un log de error de Photon Voice durante el teardown (ruido de la red, pendiente de silenciarlo en el test).
- `SmokeMultiPeerTests` falla porque `CampBryan` no carga objetos: la escena no está en Build Settings. Es anterior a la fase 16 y hay que apuntar el test a `AlturasRed` o devolver la escena a Build Settings.

## V2 de B2 (Bryan): cooperación

Antes de nada:
- jugar en **`Scenes/V2/AlturasRed.unity`** (la escena en red), no en `Alturas.unity`, que es el blockout sin red: ahí no hay partida ni bots;
- los CoopSpots ya están colocados y guardados, y `CoopRecipeTests` pasa;
- F8/F9 solo funcionan en partida (fase Playing); si no arrancan, el aviso en pantalla dice por qué;
- avisar a la sesión de animación antes de dar a Play.

Montaje: `Fill With Bots` activado y Multiplayer Play Mode. F7 muestra el estado de cada bot, F8 lanza una receta entre bots y F9 una carga entre bots.

1. **Recetas entre bots (F8):**
   - capó: A aúpa a B y B aterriza dentro del capó. Repetir 5 veces y anotar dónde aterriza;
   - parrilla: B trepa, salta y no se pasa; A se aparta a `parrilla.clear`;
   - cancelación por el campista o por petrificar a A: nadie se queda esperando y quien está arriba baja;
   - si se va el master con un bot montado o en una repisa: el montado se baja y el de la repisa sale andando.
2. **Contrato con humanos:**
   - el bot se coloca, hace ping y dice «¿Vienes?» (espera 3–5 s);
   - si llegas, ves «[R] Subir a las manos de X» y R te aúpa a la primera. Sin R, nadie te mueve;
   - en la parrilla, el clic te sube, «[T] Pedir lanzamiento» te lanza tras ~0,9 s y el bot no se mueve con un humano encima;
   - si no aceptas, otro bot ocupa la plaza;
   - a ≤ 1,5 m de un spot, ningún bot lo usa.
3. **Carga entre dos:**
   - la leña solo trae ayuda con señal (ping al objeto, «¡Ayuda!» o mirar a un bot tras 2 s solo);
   - el bot agarra sin tirarla y sigue 20 s sin soltar; no orbita y ayuda a girar;
   - al soltar, suelta en ≤ 0,3 s;
   - F9: dos bots la llevan 6 m.
4. **Rueda de ping (pulido, 2 vueltas):**
   - un toque es solo información; mantener ≥ 250 ms abre la rueda y la cámara queda quieta;
   - un fantasma muestra el punto; sin punto, «Apunta a un sitio»;
   - cada orden recibe acuse en < 1 s y en el marcador se lee quién respondió; «No puedo» en rosa si no se puede;
   - con dos humanos, los acuses no se cruzan;
   - las burbujas no se pisan y hay indicador o flecha para peticiones que no están a la vista;
   - probar «Charla de bots» Poca y Nada;
   - el campista no ve nada de esto;
   - probar a 720p, 4K y 21:9, y con filtro de deuteranopía (lugar frente a orden).
5. **Los tres casos:** late joiner (ofertas y ladridos sin repetir los viejos), se va el master (ofertas a 0 y órdenes perdidas) y se va quien dio una orden (el bot la abandona sin errores).
6. **Siempre:** nada atraviesa ni flota, el Animator va coherente, `PerfProbe` sin caídas y F4 sin hallazgos.

**Tests tras B2 (2026-11-25, orquestador):**
- EditMode: `LocalHumanGuardTests` y `UiColorLintTests` en verde. `CoopRecipeTests` da Inconclusive hasta que se ejecute *Colocar CoopSpots en Alturas*.
- PlayMode: `AlturasCoopTests` y los 3 `BotRosterTests` (en un mismo lote) en verde.
- El fallo de teardown de `BotRosterTests` era el `LeaveRoom` de Photon Voice: el test ahora espera 1,5 s antes de dejar de ignorar ese ruido.

## V2 de B3 (Bryan): personalidades, bromas, caos y travesuras

Escena `AlturasRed` (ya preparada y guardada), con `Fill With Bots` activado y `Bot Camper` para jugar de gnomo. Hay que avisar a la sesión de animación antes de dar a Play. F7 muestra el estado, F8 lanza una receta, F9 una carga y F10 fuerza una broma entre bots (cada pulsación pasa a la siguiente).

1. **Personalidades** (quédate quieto en el centro y luego acércate a cada uno):
   - **Ramón** se pega a 1,5–3 m aunque estés quieto. Al acercarte dice «¡Eh!» y hace la burla.
   - **Tina** se queda a 2,5–4,5 m, a tu lado. Al acercarte dice «Vale».
   - **Pipo** se queda a 3,5–6 m y te sigue. Si te pegas a él (< 3,5 m) dice «…», da como mucho un paso atrás andando y se agacha un momento.
   - Ninguno corre para alejarse. Si avanzas hacia un bot, este se aparta de lado.
   - Sin humanos gnomo (tú de campista), Pipo merodea cerca de Tina.
2. **Bromista** (cada 45–90 s; para verlo antes, baja `prankCooldownRange` en la persona):
   - Ramón se planta delante, hace la burla y dice «¿Te aúpo?».
   - Con R te aúpa; si hay un aterrizaje seguro a alcance, 1 de cada 3–4 veces te manda allí con «¡Jajaja!».
   - «¡Súbete, una vuelta!»: te subes con clic, da vueltas 3 s y Espacio te baja siempre.
   - Sin tecla no pasa nada. Nunca con el campista cerca, cerca de una travesura ni con un compañero en apuros.
3. **Caos entre bots** (en calma; F10 para forzarlo):
   - imitador detrás de ti, que se congela al girarte;
   - lanzar a Pipo;
   - torre de presumir que se derrumba;
   - empujones, subirse encima y burlas.

   Cada broma lleva «jeje», el gag y la reacción («¡RAMÓN!» con persecución, o Tina riñendo). Las bromas no se hacen fuera de cámara, cerca de la jaula ni cerca de travesuras, y se cortan en cuanto aparece el campista.
4. **Travesuras** (se activan solas):
   - **Bocinazo:** volante en el capó y pedal a la vez, con ventana de 5 s.
   - **Salchicha:** encima de la parrilla con torre de 2, más vigilar.
   - Los bots te ofrecen la plaza con «¿Vienes?»; si no vas, la hacen ellos a los 6–12 s.
   - Nunca usan un punto que estás usando.
   - Si haces la primera mitad tú solo, la terminan ellos.
   - Al completarla, ronda de baile.
5. **Paridad:**
   - como campista oyes chirriar a los bots igual que a los humanos que hablan;
   - la marca «bot» sale en el lobby y en la pantalla final, y no en partida;
   - los bots aparecen en la lista del lobby.
6. **Los tres casos y siempre:**
   - cerrar el master con una broma o una travesura a medias: nadie se queda montado y los bots replanifican;
   - nada atraviesa ni flota, `PerfProbe` sin caídas y F4 sin hallazgos.

**Tests tras B3 (2026-11-25):**
- EditMode: los 5 en verde (`CoopRecipeTests`, `LocalHumanGuardTests`, `SafeLandingTests`, `TravesurasAlturasTests`, `UiColorLintTests`).
- PlayMode: `AlturasCoopTests` y los 3 `BotRosterTests` en verde.

## V2 de B4 (Bryan)

`AlturasRed` con `Fill With Bots` activado. Hay que avisar a la otra sesión si tiene el editor abierto.

1. **Dificultad:** en el lobby aparece «Bots: Normal» encima del botón de listo y los dos responden al clic.
   - Cámbiala a Fácil y a Difícil: los otros jugadores lo ven enseguida.
   - Durante la partida no se puede cambiar.
   - En Fácil los bots se esconden antes, reaccionan más lento y hacen más payasadas; en Difícil, al revés. En Normal todo igual que en B3.
2. **Sombrero vivo:** cada 60–120 s Ramón puede subírsete a la cabeza («jeje», por detrás, «¡Arre!» con gesto).
   - Te lo quitas agachándote o saltando, y se baja solo al cabo de 6–10 s, si coges algo, si entras en una travesura o si aparece el campista.
   - Nunca se sube si llevas algo o estás cerca de una travesura.
   - Al bajar no cae encima de nadie.
   - Para verlo antes, baja `hatCooldownRange` en la persona.
3. **Gestos:**
   - Ramón choca los cinco y Tina asiente y señala al saludar; Pipo se tapa la cara si lo agobias.
   - La víctima de una broma agita el puño, Pipo se queda tieso al caer, el imitador se queda tieso al pillarlo y Tina riñe con el dedo.
   - Ramón se encoge de hombros si rechazas su oferta.
   - Cada gesto sale una vez y no se corta a medias, salvo que aparezca el campista o haya una orden.
   - 2 vueltas de playtest: ¿se reconoce cada personalidad sin leer las burbujas?

**Tests tras B4 (2026-11-26):** EditMode 16/16 y PlayMode `AlturasCoopTests` y los 3 `BotRosterTests` en verde.

**Tests tras B5 (2026-11-26):** EditMode 20/20 (el de grafo ya tiene en cuenta que los puntos del NavMesh flotan unos 4 cm sobre el suelo). PlayMode: `AlturasCoopTests` en verde; `BotRosterTests` 3/3 por separado, con un fallo intermitente por la red en el lote.

## Orden
1. B0.4 y B0.1 en paralelo: no comparten archivos.
2. B0.2, después de B0.1.
3. B0.3.
4. V2 de B0 con Bryan.
