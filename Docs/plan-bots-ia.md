# Plan: IA del campista y de los gnomos bot (2026-12-15)

Pedido de Bryan (15 dic, voz). Rama base `unificado` (3750d93). Todo sin probar en Unity hasta que alguien abra el proyecto.

## 1. Lo que hay hoy (resumen de la arquitectura)

- **Campista** (`CampistaBot`, objeto del master): `BotPerception` (cono lejos 12 m / ±50°, cerca 5 m / ±110°, sospecha por niveles) → `BotBrain` (IA por utilidad: puntajes con inercia y "presión" inspirada en Alien: Isolation) → `Act()` ejecuta la meta (reparar, investigar, perseguir, llevar a la jaula). Replica solo meta, sospecha, acción+secuencia, carga y flash. Animación V2 (`CampistaBotAnimationV2`) lee eso; el enojo era igual a los desastres.
- **Gnomos bot**: `GnomeBotBrain` (prioridad fija: piedra > carga a dos > trabajo coop > travesura > broma > orden/rescate/escolta/deambular), `BotCoordinator` (trabajos, cargas, torres, órdenes de la rueda) y `BotDirector` (director de equipo a 1 Hz: llave de la madriguera, roles de cebo, imitación).
- Problemas encontrados: el director solo corría con `TravesuraLayout` activo (arreglado en el parche de la puerta); el campista no esperaba a que se abriera la puerta; la P solo abría la puerta en la escena de look-dev; la foto tenía recarga en vez de ser única y la patada iba antes; no había medidor de furia; la bocina se podía repetir cada 10 s; el fuego empezaba apagado; las órdenes de la rueda no podían quitarle un bot a una broma o a una trampa.

## 2. Ideas tomadas de la investigación

- **Alien: Isolation** (Creative Assembly): director que sabe todo + alien que solo sabe lo que percibe; "menace gauge" que sube con cercanía y línea de visión y, en el pico, aleja al alien para dar respiro. → El campista solo actúa por lo que ve (el cono de la linterna ES su visión); la furia es el medidor visible.
- **Sid Meier, GDC 2010 "The Psychology of Game Design (Everything You Know Is Wrong)"**: el jugador debe sentirse el héroe; el azar se percibe injusto; conviene "arreglar" los números a favor de la sensación. → Topes de furia por etapa (35/70/100): las molestias nunca hacen perder ni ganar solas, los momentos icónicos son las dos travesuras grandes; la foto es una sola y se ve venir (alza la cámara 0,8 s).
- **Left 4 Dead AI Director** (Mike Booth, 2009): ritmo de tensión con subida, pico y relajación. → Berrinche en cada hito: el campista se detiene unos segundos (ventana para los gnomos). La silla para descansar queda en el plan (abajo).
- **IA por utilidad** (Dave Mark, Infinite Axis Utility System): ya es la base de `BotBrain`; los roles de los gnomos se deciden con reglas puras y probables.
- **Aprendizaje automático (ML-Agents)**: no ahora. Requiere entrenamiento largo, red neuronal en el master y es difícil de afinar para que sea divertido; el comportamiento "que parezca que aprende" se logra mejor con utilidad + director + memoria de lo que el jugador hizo.

## 3. Diseño

### Campista
1. **Arranque**: la rutina empieza solo cuando la puerta de la madriguera está abierta (`BurrowKeySlot.IsOpen`). En Editor y builds de desarrollo, **P** abre la puerta en partida (RPC al master).
2. **Rutina** (ya existía en `DoRepair`): auto → motor → mesa → aceite → mesa → herramientas → mesa → reparar (miel → explota, chorro en la cara) → motor al auto → arrancar (cono → explosión, berrinche final, fin).
3. **Furia 0–100** (`CamperRage`, lógica pura): tope 35 antes del primer desastre, 70 después del primero, 100 con el segundo. Cada desastre suma +20 y nunca deja la furia por debajo de 35 × desastres. Hito alcanzado por molestias → berrinche (se detiene 2,5 s). Nivel de enojo de la animación = tramo de furia. La furia lo hace más rápido y patea más fuerte.
4. **Molestias únicas** (`CamperAnnoyances`): bocina +10, apagar la fogata +8, cada una solo una vez por partida; mientras estén disponibles tienen una **carita enojada** flotando encima. Bailar dentro de su cono suma +3 por segundo. Latas +2: no existen en el juego todavía (ver pendientes).
5. **Fuego siempre prendido**: lo enciende al empezar si hay leña; si lo apagan, va a encenderlo antes de seguir (no cuando carga el motor).
6. **Linterna amarilla**: luz de foco en la cabeza con el mismo alcance y ángulo que su visión (mínimo 12 m), se pone naranja con la furia. Es la lectura justa de "me ve / no me ve".
7. **Foto y patada**: primero la foto (una sola por partida, se ve un ícono de cámara tachada cuando ya no tiene), después solo patada.
8. **Descanso en la silla** (solo plan): cuando la furia baja de un tramo y no hay gnomos a la vista, se sienta N segundos y baja la furia hasta el piso de su etapa; los gnomos aprovechan para trampas. No implementado.

### Gnomos bot
1. **Órdenes primero**: "Ven", "Torre aquí" y "Distrae" pueden quitarle el bot a una broma, una travesura, una trampa o un trabajo entre bots (no a uno con un humano ni a una carga a dos). Una orden aguanta amenaza media; solo la amenaza alta la corta. El director ya no reclama a un bot con orden para la llave.
2. **Portador y protectores** (`CarrierHandoff`, lógica pura): si un ingrediente de trampa está suelto y alcanzable y ningún humano lo agarra en 10 s, un bot lo toma (el humano pasa a protector). Si el campista está a menos de 7 m del punto de la trampa, el portador espera a 8 m y pide a otro bot que distraiga; luego planta y se retira.

## 4. Pruebas

- Lógica pura en `Assets/_Project/Scripts/Bot/Logic` (asmdef sin motor) con pruebas NUnit en `Tests/Editor/BotLogicTests.cs`. Se corren también fuera de Unity con `dotnet test` (proyecto en `Tools/BotLogicTests`).
- En Unity (pendiente de alguien con el editor): compilar, EditMode, y una partida en AlturasRed: P abre → el campista arranca; bocina → +10 y la carita desaparece; apagar fuego → +8 y lo vuelve a prender; bailar en la linterna → sube; a 35 berrinche; foto una vez y luego patadas; orden "Ven" a un bot en broma → obedece.

## 5. Controles, jaula y emotes (2026-12-15, segunda ronda)

- **Controles**: E usa, agarra, suelta y sube a la torre (`ClickIntent.Use`); clic izquierdo patea o toma la foto (campista); clic derecho cámara (campista) o movimientos de torre y lanzar lata (gnomo); Space salta y juega los minijuegos.
- **Captura**: si el campista bot alcanza a un gnomo que persigue (1,5 m) y la jaula está libre, lo agarra (`Petrifiable.RPC_BotGrab`), lo carga y lo mete a la jaula. Cargado, machacar Space lo suelta (`StruggleMeter`). En la jaula, aguja: 3 Space en lo verde abren la jaula (`NeedleGauge`, `GnomeCage.RPC_RequestSelfFree`). Un gnomo bot enjaulado sale solo a los 15 s.
- **Rueda de emotes** (clic central, F o cruceta arriba): Ayuda, Ven aquí, Cuidado, Distrae, Reír, Bailar, Torre aquí. Toque corto la deja abierta; se elige con la misma tecla, E o clic. Las órdenes se apagan sin bots o sin apuntar. Bailar queda puesto hasta que te mueves. Funciona en el lobby.
- **Campista atorado**: si camina 2,5 s sin moverse en la reparación, da un paso a un lado y recalcula; atorado dos veces, alcanza el objeto desde más lejos (`StuckWatch`).
- **Latas de prueba**: clic derecho con la lata y el campista en la mira (9 m): cae a sus pies, +2 de furia y va a ver de dónde vino.
- **Probar en Unity**: E sobre cubeta, troncos y motor; machacar cargado; aguja en la jaula; rueda con y sin bots; bailar y moverse; reír; campista junto al aceite; lata al campista; linterna en la mano; caminar y correr del campista tras regenerar animaciones.
