# Campista bot: secuencia de reparación con pesos y prioridades

Documento de contexto para la sesión que lo implementa. Fecha: 2026-12-15. Rama `unificado`.

## Decisiones de Bryan (2026-12-15)

- El campista lo juega **el bot** (`Scripts/Bot/CampistaBot.cs`); el `Camper` jugador queda como está.
- La reparación de `Docs/diseno-partida.md` §4 se **reemplaza** (fuera llantas, bomba, cabrestante y paso «Salir») por esta secuencia:
  1. Ir al carro, **coger el motor** (objeto pesado, en brazos) y llevarlo a la **mesa**; dejarlo.
  2. Ir a por la **lata de aceite**, llevarla a la mesa; dejarla.
  3. Ir a por las **herramientas**, llevarlas a la mesa; dejarlas.
  4. **Reparar** en la mesa (aceite + herramientas, mantener X s).
  5. Coger el motor y **llevarlo al carro**; ponerlo.
  6. **Arrancar** (mantener en la puerta). Sin trampa: gana el campista (el carro se va).
- Trampas de los gnomos:
  - **Miel en el motor** (la trampa de miel actual, con torre al panal): estalla al **reparar** → chorro de aceite a la cara. **1 Desastre**; el campista sigue, enojado.
  - **Escape tapado** (la piña actual, torre al escape): estalla al **arrancar** → explosión. **1 Desastre**; hay que destapar y volver a arrancar.
  - El cardo sale (no hay llantas).
- **Los gnomos ganan con 2 Desastres** (antes 3).
- El bot decide con **pesos y prioridades configurables** (Inspector, no constantes en el código): si ve gnomos, debe poder ir a **atraparlos** (patear/foto/jaula) según el peso; si no, sigue la secuencia. Ejemplos de lo que se ajusta: peso de reparar por paso, peso de perseguir según distancia/certeza, peso de vigilar el sitio donde hay una trampa, cansancio (presión) tras perseguir, prioridad de lo urgente (aturdido, gnomo en brazos).

## Decisiones de Bryan (2026-12-17): el desayuno con miel en el primer acto

Pedido por llamada; reemplaza los 35 s del desayuno.

1. El campista coge el motor y lo deja en la mesa.
2. Regresa al carro, saca su miel, se sienta a desayunar y la deja en la mesita al lado de su silla.
3. Se queda sentado vigilándola. Para quitársela, los gnomos tienen que distraerlo y alejarlo de la silla.
4. Si los gnomos cogen la miel, al regresar ve que ya no está («¿¡Mi miel!? Bah…») y sigue con el aceite. Con la miel robada los gnomos pueden preparar la trampa del motor.
5. Si en **2 minutos sentado** nadie se la quitó, se la come: los gnomos pierden esa travesura y él sigue con el aceite. Solo cuenta el tiempo en la silla; mientras lo distraen el reloj se para. A los 20 s del final avisa («Un ratito más y me la como…»).

En código: `CampistaBot._honeyWatchSeconds` (120) y `_honeyWarnSeconds` (20), con la regla en `Bot/Logic/HoneyWait.cs` y sus pruebas en `Tests/Editor/HoneyWaitAndLightEaseTests.cs`.

### Luz de la escena

- El cielo sigue el avance de la reparación (`MatchManager._repairSkyEnd`). Cada paso movía el día de golpe al dejar el motor, el aceite o las herramientas, o cuando una travesura cambiaba el paso; ahora el cielo llega al nuevo punto en unos 6 s (`_repairSkyEaseSeconds`).
- La linterna del campista ilumina buena parte de la escena: se apaga y se prende en 0,25 s al cargar algo, y su color y su pulso siguen la rabia en unos 2 s en lugar de saltar con cada travesura (`CampistaRageView`).
- El flash de la foto (al fotografiar a un gnomo) sigue siendo un destello a propósito.

## Lo que ya existe

- `BotBrain` (utility AI, metas Cook/Eat/Investigate/Chase/Carry/Recover; pesos fijos en `Score`): convertir los pesos en `Settings` serializados y cambiar Cook/Eat por metas de la secuencia (o una meta Reparar con subpasos).
- `CampistaBot.DoRepair()`: ejecuta la reparación actual (capó, aceite, bomba, llantas…); se reescribe para la secuencia nueva.
- `CarRepair` (`Scripts/Repair/`, objeto de red del master, RPC + `CanAct`): pasos, esperas, presiones, trampas y Desastres. Consumidores que cambian con él: `RepairHUD`, `CarRepairView`, `RepairSpot`, `RepairItem`, los bots gnomo (`WindowOpen`, `EngineSpot`, `GnomeBotBrain.Prank`/`Trap`), `MatchManager` (umbral de Desastres) y el montaje `Editor/V2/CarRepairBuilder.cs` (menú *GnoMore > V2 > Reparación > Montar la reparación del carro en AlturasRed*; hace falta el motor y la caja de herramientas como `Carryable` en la escena).
- Animaciones V2 ya conectadas: `CampistaV2Animator` + `CampistaBotAnimationV2` (enojo = Desastres; miel → `ChorroEnCara`; cono → `Explosion`; berrinche según Desastres; derrota → berrinche final). Con 2 Desastres para perder, el segundo debe disparar `BerrincheFinal`. Faltan los disparos de la secuencia: `AgarrarPesado`/`DejarPesado` (motor), `Agarrar`/`Dejar` (aceite, herramientas), `EcharAceite` + `Reparar` (mesa), `Arrancar` (puerta), `Frenar` + `Patada` (gnomo cerca). Deben salir de estado replicado (regla 6 de CLAUDE.md), p. ej. un byte de acción + secuencia en `CampistaBot`.

## Reglas

CLAUDE.md completo (autoridad, `_isSpawned`, sin asignaciones por frame, late joiner / cambio de master / salida). Un revisor Opus al final (toca red y autoridad). Bucle corto: implementar → hoja de capturas o prueba en editor → Bryan revisa.

## Estado (2026-12-15, implementado; falta probarlo en partida)

- `CarRepair` reescrito: pasos `TakeEngine → Repair → MountEngine → Start → Gone`. El motor, la lata de aceite y la caja de herramientas son `Carryable` que descansan en puntos de `CarRepair` (`IPinSpot`, ranuras motor en carro / motor en mesa / aceite / herramientas): dónde están es el estado. Sin esperas ni presiones; los tiempos de mantener (`_holdRepair` 8 s, `_holdMount` 4 s, `_holdStart` 3 s…) están en el Inspector.
- Miel en el motor: estalla al reparar → chorro de aceite, se pierde el aceite (vuelve a su sitio) y hay que repararlo otra vez. Piña en el escape: estalla al arrancar → explosión (el carro salta), hay que destapar. Cada una es 1 Desastre; `MatchManager._disastersToWin` = 2 (lo pone el montaje).
- Fuera: llantas, bomba, cardo, rueda de repuesto, enjambre, válvula. Los gnomos bot no ponen trampas (miel y piña necesitan torre); son de los humanos.
- `BotBrain.Settings` (Inspector del `CampistaBot` → Brain): pesos del trabajo, de perseguir (certeza, cercanía, gnomo junto al motor/escape, penalización si lleva el motor, presión, calma tras enjaular), curiosidad, y prioridades (llevar gnomo a la jaula, levantarse).
- Bot: entrega motor → mesa, aceite → mesa, herramientas → mesa, repara, motor → carro, arranca; quita trampas que ve; si un gnomo le roba algo, va tras él; al perseguir frena, patea si está cerca (`_kickRange`) y luego foto → jaula.
- Animaciones: `CampistaBot` replica acción + secuencia + carga; `CampistaBotAnimationV2` las reproduce (Agarrar/AgarrarPesado, Dejar/DejarPesado, EcharAceite → Reparar en bucle, Arrancar, Frenar, Patada). El objeto cargado va entre las manos animadas.
