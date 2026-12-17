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
5. Si en **5 minutos sentado** nadie se la quitó, se la come: los gnomos pierden esa travesura y él sigue con el aceite. Solo cuenta el tiempo en la silla; mientras lo distraen el reloj se para. A los 30 s del final avisa («Un ratito más y me la como…»). (Eran 2 minutos; Bryan pidió hasta 5 el 2026-12-17.)

En código: `CampistaBot._honeyWatchSeconds` (300) y `_honeyWarnSeconds` (30), con la regla en `Bot/Logic/HoneyWait.cs` y sus pruebas en `Tests/Editor/HoneyWaitAndLightEaseTests.cs`.

- **Reloj visible** (2026-12-17): el tablero de los gnomos muestra cuánto le queda sentado (m:ss) junto a la misión mientras vigila la miel; se ve apagado cuando lo distraen (el reloj se para) y en rojo los últimos 30 s.
- **Volver a la silla**: tras una distracción tiene 72 s para regresar a su silla (antes 24 s). Si tardaba más, dejaba la miel y seguía con el aceite el resto de la partida, mucho antes de los 5 minutos.
- La partida en AlturasRed dura **15 min** (`_matchDuration` 900 en el GameManager de la escena). Cuenta: salir y llevar el motor a la mesa (~1 min), desayuno con miel (hasta 5), aceite y herramientas (~1,5), trabajo en el motor (hasta 5), montar el motor y el acto de la piña (~2): unos 14,5 min con las dos esperas completas. Antes 6 min y luego 10 min, donde no cabían las dos.

## Decisiones de Bryan (2026-12-17): el trabajo en el motor

6. Con la miel ya resuelta (robada o comida) y el aceite y las herramientas en la mesa, el campista pasa **hasta 5 minutos** trabajando en el motor. Solo cuenta el tiempo en la mesa; si lo distraen, el reloj se para. A los 30 s del final avisa («Ya casi queda este motor…»).
7. Mientras trabaja en el motor nadie puede echarle la miel: los gnomos tienen que alejarlo primero (lanzarle algo, que los persiga). Con él lejos se abre la ventana y se echa la miel; al volver, la reparación corta hace que estalle (Desastre).
8. Si se acaban los 5 minutos sin miel en el motor, queda reparado («¡Listo el motor!»), los gnomos pierden esa travesura y él sigue con montarlo en el carro.
9. Si la miel ya no se puede usar (se la comió o ya estalló) o ya está en el motor, la reparación es la de siempre (12 s de mantener).

En código: `CampistaBot.EngineWork.cs` (`_engineWork`, `_engineWorkSeconds` 300, `_engineWarnSeconds` 30; reloj en red como el de la miel), la regla en `Bot/Logic/EngineWork.cs` (`IsLong`, `HoneyWindow`), la ventana en `CarRepair.WindowOpen` y sus pruebas en `Tests/Editor/EngineWorkTests.cs`. Los gnomos bot usan el mismo señuelo que en el desayuno: el que lleva la miel espera a distancia junto al motor y otro le lanza algo o lo provoca (`GnomeBotBrain.Lure.cs`). El tablero de los gnomos muestra el tiempo que le queda en el motor y les dice «Aleja al campista del motor y echa la miel». Solo aplica al campista bot; un campista humano repara como antes.

### Los gnomos bot y la miel

- Con **2 gnomos bot o más**, uno se queda junto a la silla para coger la miel (ladrón) y otro distrae al campista: le lanza un objeto lanzable desde detrás de la silla (`GnomeBotBrain.Lure.cs`), el golpe lo hace levantarse a investigar y el ladrón coge la miel. Con un solo bot y un humano, el bot es el ladrón y distraer le toca al humano.
- Para lanzar hacen falta objetos lanzables en la escena: `Carryable` con *Throwable* que no sean piezas de la reparación, a menos de 14 m del campista. El AlturasRed de la rama no tenía ninguno (no se había corrido *GnoMore > V2 > Lanzables > Repartir objetos lanzables en AlturasRed*), así que los bots nunca lo distraían y la miel se comía al final.
- Plan B (2026-12-17, sin probar): si no hay nada que lanzar, el bot que distrae se planta a la vista del campista, delante y un poco al lado de la silla, y lo provoca. Cuando el ladrón está listo, avanza; el campista lo ve y va tras él, y el ladrón coge la miel.
- Al lanzar o al provocar, el bot dice «¡Nyeh nyeh!», que los gnomos humanos cercanos ven en su globo: así se sabe que los bots están en la travesura.

### Guía de la misión (2026-12-17)

- **Tablero**: arriba a la izquierda, con el marco de piedra del Figma (`Resources/TableroMisiones.png`) y el pergamino dentro. Muestra solo la misión actual: título («Reparación» o «Lista de travesuras») con la píldora de conteo (paso de 4 para el campista, Desastres para los gnomos), casilla y nombre de la misión, y la explicación corta debajo. Se infla un poco cuando cambia la misión (`RepairHUD.Objectives.cs`).
- **Baliza en el mundo**: columna de luz y anillo en el suelo sobre el objetivo, con una luz puntual pequeña, y un borde brillante alrededor del objeto a coger (`MissionBeacon.cs`, shaders `Resources/Shaders/MissionBeacon.shader` y `MissionRim.shader`). Aparece y se mueve con suavidad y se atenúa cuando el jugador ya está al lado.
- **Brújula**: tira arriba al centro, en pizarra del Figma, con N/E/S/O y marcas que se mueven al girar la cámara: la misión (triángulo naranja con su nombre), el carro, el motor y, para los gnomos, el campista (en rojo) y la miel o la piña cuando vale la pena ir por ellas. Lo que queda detrás se queda atenuado en el borde (`RepairHUD.Compass.cs`).
- La lista anterior (todas las filas) se quitó; el tablero de la rama `claude/tablero-figma` (`RepairHUD.ObjectiveBoard.cs`) queda reemplazado por este.

### Luz de la escena

- El cielo sigue el avance de la reparación (`MatchManager._repairSkyEnd`). Cada paso movía el día de golpe al dejar el motor, el aceite o las herramientas, o cuando una travesura cambiaba el paso; ahora el cielo llega al nuevo punto en unos 6 s (`_repairSkyEaseSeconds`).
- La linterna del campista ilumina buena parte de la escena: se apaga y se prende en 0,25 s al cargar algo, y su color y su pulso siguen la rabia en unos 2 s en lugar de saltar con cada travesura (`CampistaRageView`).
- El flash de la foto (al fotografiar a un gnomo) sigue siendo un destello a propósito.

## Decisiones de Bryan (2026-12-17): mini cinemática de las travesuras principales

Pedido: "cuando le explote el motor en la cara, si lo logramos, salga como una mini cinemática in game donde veamos cómo le explota la cara, se le llena de miel y le siguen abejas".

10. **Cuándo sale:** cuando la miel del motor le revienta en la cara (el contador replicado `CarRepair.Bursts`). `CarRepairView.OnBurst` llama a `PrankCinematic.OnPrankBurst` en cada cliente, así que todos la ven al mismo tiempo. Quien entra tarde no la repite.
11. **Qué se ve (unos 4 s):** corte rápido a un primer plano de su cara de tres cuartos (de lado, para que la mesa no tape) con golpe de cámara al llegar la miel; luego un plano más abierto que lo rodea mientras las abejas salen de la miel y le dan vueltas a la cabeza; luego vuelve a la cámara del jugador. Barras de cine arriba y abajo.
12. **Saltable:** Espacio, Enter o A/Start del mando, después de 0.6 s (el golpe siempre se ve). Texto `cinematica.saltar`.
13. **No rompe la partida:** es solo presentación local. No pausa nada ni toca el reloj de la partida; los bots siguen. Solo se congela el movimiento y la mirada del jugador local mientras la cámara está fuera (como la cinemática de la puerta).
14. **La miel y las abejas se quedan:** la miel le queda pegada a la cara 12 s y gotea del mentón; las abejas lo persiguen 14 s y luego se van volando. Esto lo ven todos, aunque su cámara no se haya movido.
15. **Reutilizable:** el mismo componente sirve para otras travesuras principales. Ya tiene la opción del cono del escape (solo cámara, apagada por defecto). La lógica de tiempos está en `Bot/Logic/PrankCinematicPlan.cs` con pruebas.
16. **Montaje:** no hace falta nada en la escena; el componente se crea solo con valores por defecto. Para afinarlo (materiales de miel y abejas, sonido de salpicón, zumbido en bucle, distancias de cámara), se pone un objeto con `PrankCinematic` en AlturasRed.

## Decisiones de Bryan (2026-12-17): primero la miel, luego el motor

Pedido: "que el campista primero saque la miel y se siente a comerla, dejándola en una mesita; aleja esto de la camper; la misión es roba la miel y ponla en un lugar seguro; cuando regrese y no vea la miel se enoja y va a arreglar el motor; hay que alejarlo del motor para ponerle miel; la luz fija; la ira no baja". Reemplaza el orden de los puntos 1 a 4 y 6 a 7 de arriba; los tiempos (5 min sentado, hasta 5 min en el motor, avisos a los 30 s) y el plan B de los bots siguen igual.

17. **Orden nuevo:** al empezar, el campista saca su miel y se sienta a comerla con el frasco en la mesita (el motor sigue en el carro). Si en 5 min sentado nadie se la quita, se la come y sigue con el motor como antes (los gnomos pierden esa travesura).
18. **Misión de los gnomos:** «Roba la miel y ponla en un lugar seguro». Uno lo distrae, otro roba el frasco y lo deja en el **escondite** (`EsconditeMiel`, un círculo de piedras cerca de la madriguera). Debajo de la misión sale el tip «las piedras y los cocos suelen tener un buen poder de convencimiento» (es/en/pt). La brújula marca el escondite. Mientras el motor no esté en la mesa, el frasco no sirve todavía: el tablero dice que lo escondan y el aviso al acercarse al motor dice que aún no.
19. **Se enoja:** al volver a la silla y no ver la miel dice «¿¡Mi miel!? ¡¿Quién fue?!», hace un berrinche (sube la rabia de golpe) y va por el motor: lo saca del carro, lo pone en la mesa de trabajo y trabaja en él hasta 5 min.
20. **La miel en el motor:** con el motor ya en la mesa, los gnomos sacan el frasco del escondite, alejan al campista del motor y se la echan. Al volver estalla: cinemática y Desastre. El frasco escondido no regresa solo a la mesita; un frasco suelto fuera del escondite sí regresa como antes.
21. **Lugar nuevo del desayuno:** la silla, la mesita, sus patas y la hielera se mueven unos 3,5 m a la izquierda y 1,5 m hacia la fogata, lejos de la caravana (`CarRepairBuilder.PicnicShift`). Los gnomos bot llevan el frasco al escondite y vuelven por él cuando el motor está en la mesa (`Bot/Logic/HoneyStash.cs`, pruebas en `Tests/Editor/HoneyStashTests.cs`).
22. **Cinemática mejorada:** un chorro de gotas sale del motor y le da en la cara, salpica al golpe, la cámara se acerca con una entrada suave y las abejas llegan volando desde atrás y siguen su cabeza sin saltos. Tras un momento con la cara llena de miel, **sale corriendo** unos 7 m lejos del motor con el enjambre detrás (`CampistaBot.BeeFlee.cs`) y luego vuelve a lo suyo. La cámara lo sigue un poco más abierta.
23. **Luz fija:** la luz de AlturasRed se queda como está en la escena (el punto de vista que muestra el editor, `SkyLighting._previewTimeOfDay`). Ya no cambia con la reparación ni con el reloj (`DayNightCycle._fixedLight`, encendido por defecto). La linterna del campista ya no cambia de color con la rabia (`CampistaRageView._rageTintsTorch` apagado) y no se apaga al cargar algo (`_pocketTorch` apagado). El fuego y el flash de la foto no cambian. Esto reemplaza la sección «Luz de la escena» de arriba.
24. **La ira no baja:** la rabia del campista solo sube durante la partida (`CampistaBot._rageCalms` apagado). Solo se reinicia al empezar otra partida.

## Decisiones de Bryan (2026-12-17): medallones de travesura

25. **Reemplazan a las caritas enojadas.** Un medallón de piedra lila con musgo y pergamino, con la cara del campista (las mismas caras del medidor de enojo), y debajo una pastilla con lo que suma («+6 ¡Bocina!»). Propuesta en `figma-ref/10-caritas-travesura-propuesta.png`.
26. **Solo cuando se puede hacer:** aparece si el gnomo local está a menos de 2,8 m y la travesura se puede hacer ya: bocina y fogata disponibles, robar la miel de la mesita con las manos vacías, o llevar la miel o la piña a su sitio con la ventana abierta. El campista nunca los ve.
27. **La cara según lo que suma:** molesto hasta 8 (bocina, fogata), enojado hasta 15 (robar la miel), furioso arriba (miel en el motor, piña en el escape). En la misión principal es más grande y va arriba de la columna de luz.
28. **Juice:** entra con rebote y tambaleo, la pastilla sale un instante después, flota y respira, brillo que late, el enojado resopla cada tanto y el furioso tiembla con vapor. Al alejarse se encoge; al hacer la travesura revienta más grande y se desvanece. En código: `Bot/PrankMedallion.cs`, `Bot/MedallionArt.cs` (arte hecho en código a partir de las caras), `Bot/Logic/MedallionMotion.cs` con pruebas en `Tests/Editor/MedallionMotionTests.cs`; ajustes en `CampistaRageView` (tamaño, alcance, alturas). **Sin desenfoque:** se dibujan en un canvas de pantalla (overlay) que sigue el punto de la travesura y conserva su tamaño en metros, así el desenfoque del gnomo no los toca; quedan debajo del HUD (`_medallionSortingOrder` -10) y ya no los tapan las paredes.

## Decisiones de Bryan (2026-12-17): mesa lista, patrulla, escape y primera misión

> «Lo del aceite y las herramientas ya deberían estar en la mesa donde va a poner el motor. Ahí el objetivo es distraerle para que deje el motor, y ponerle la miel.» «Si le lanzamos una fruta, debería patrullar un poquito antes de regresar a su lugar.» «No me gusta que cuando me captura, si yo me suelto, me patee y me vuelve a capturar. Deberíamos darle un espacio al jugador para que pueda escapar.» «La primera misión debería ser lánzale fruta al campista. Encuentra fruta y lánzasela al campista. Para que entiendan que el campista se va a enojar cuando le lance.»

29. **Aceite y herramientas ya en la mesa:** al empezar la partida la lata y la caja quedan puestas en la mesa de trabajo (ranuras `SlotOil` y `SlotTools`) y no se mueven de ahí: después de reparar y después de que la miel estalla vuelven a la mesa en vez de a su sitio de inicio. El campista ya no va por el aceite ni busca las herramientas: lleva el motor a la mesa y trabaja. Esto reemplaza el «sigue con el aceite» de los puntos 4, 5 y 19 y la vuelta por aceite tras el estallido. Opción `CarRepair._suppliesOnBench` (encendida; apagada vuelve a los mandados de antes). Hace falta que la escena tenga los puntos de la mesa para el aceite y las herramientas (AlturasRed ya los tiene).
30. **Patrulla tras un frutazo:** cuando algo lanzado le pega, se asusta, va adonde lo lanzaron, mira alrededor y revisa 3 puntos a 4,5 m de ese lugar (1,2 s mirando en cada uno, máximo 7 s para llegar a cada punto) antes de volver al trabajo. Si ve un gnomo en el camino lo persigue como siempre. `CampistaBot.Patrol.cs` y `Bot/Logic/ThrowPatrol.cs` (pruebas en `Tests/Editor/ThrowPatrolTests.cs`); valores en el Inspector (Patrol after a thrown hit).
31. **Espacio para escapar:** si un gnomo se le escapa de las manos antes de llegar a la jaula (por ejemplo, machacando Espacio), el campista se queda desconcertado 1,2 s y durante 4 s no persigue a nadie ni patea, agarra o fotografía a ese gnomo. Se suma a los 2,5 s de inmunidad que el gnomo ya tenía tras soltarse. `CampistaBot.Escape.cs`; valores en el Inspector (Escape window).
32. **Primera misión de los gnomos: «Hazlo enojar»:** antes del robo de la miel, el tablero muestra dos pasos, «Encuentra una fruta» y «Lánzasela al campista». La flecha marca la fruta lanzable más cercana (una piedra solo si no queda fruta) y, con la fruta en la mano, al campista. Se cumple con el primer golpe de algo lanzado (o una lata) al campista, bot o humano (`CarRepair.ScoreCamperHit`, replicado), y entonces sale «¡Travesura completada!» y sigue la misión de la miel. Si roban la miel antes, la misión se salta. Un nivel sin objetos lanzables no la muestra. En AlturasRed hay que correr *GnoMore > V2 > Lanzables > Repartir objetos lanzables en AlturasRed* para que haya fruta. Textos `objetivo.hazlo_enojar`, `objetivo.fruta_encuentra`, `objetivo.fruta_lanzasela`, `objetivo.f_fruta` (es/en/pt).

### Arreglos tras la prueba de Bryan (2026-12-17)

> «A veces cojo la miel y me atrapa o la dejo por ahí, y de repente aparece de nuevo en la mesa. O ya pongo la miel en el motor y de repente igual no se hace la misión.»

33. **La miel robada se queda donde cae:** si un gnomo suelta el frasco robado o lo pierde porque el campista lo atrapa, el frasco se queda en el suelo para que otro lo recoja; ya no vuelve solo a la mesita a los 20 s (antes volvía y el campista se sentaba otra vez a vigilarla). Si cae fuera del mapa, aparece en el escondite de los gnomos. Si un gnomo lo deja sobre la mesita del campista, vuelve a ser suyo como antes. Opción `CarRepair._stolenHoneyStays` (encendida).
34. **La miel en el motor siempre estalla:** el campista bot ya no puede descubrir la miel echada en el motor y limpiarla (antes tenía 50 % de probabilidad al acercarse a 4 m: la limpiaba, la travesura se perdía y el frasco volvía a su mesita). Ahora, al volver a reparar, estalla. La piña del escape sigue igual. Opción `CampistaBot._spotsHoneyOnEngine` (apagada).

> «Cuando alguien ya le pone la miel al motor, el campista debe dejar todo lo que está haciendo, ya no ataca los gnomos, va directo a reparar el motor para que le explote.»

35. **Con la miel en el motor va directo a repararlo:** en cuanto la miel está armada en el motor durante la reparación, el campista suelta al gnomo que lleve, deja lo que tenga en las manos, no persigue, no patea, no atrapa, no saca fotos, no patrulla ni investiga, se salta los pantalones y su descanso de la miel, y camina a la mesa a reparar hasta que estalla. Un berrinche, un golpe o una estatua aún lo frenan un momento; luego sigue al motor. Archivo `CampistaBot.HoneyRush.cs`, opción `_honeyRush` (encendida).

> «Si por alguna razón pasa cerca de la miel, unos 3 metros, ahí sí la recoja y la lleve a ese lugar. Los gnomos no lo tienen que llevar a la miel, tiene que estar en un lugar donde no lo ve. No debe saber dónde está la miel a menos de que pase de verdad cerca.»

36. **Solo encuentra la miel robada si pasa cerca y la ve:** el campista nunca va a buscar la miel robada; solo si pasa a menos de `_honeySpotRadius` (3 m, ajustable) y nada le tapa la vista, dice «¡Mi miel!», la recoge y la lleva a su mesita como en su descanso, y se sienta a vigilarla otra vez (los gnomos tienen que robarla de nuevo). No lo hace persiguiendo, con un gnomo en las manos ni cargando el motor, y nunca saca la miel del escondite de los gnomos. Si un gnomo la agarra antes o no la alcanza en `_honeyReclaimSeconds` (10 s), la deja. Archivo `CampistaBot.HoneySpot.cs`, opción `_reclaimSeenHoney` (encendida); en `CarRepair`, `BotReclaimHoney`.

> «Una vez que ya le pusieron la miel… el campista deja de hacer todo, va al motor y apenas empieza se le explota el motor. No hay que esperar mucho.» Y luego: «Esté haciendo lo que esté haciendo, esté donde esté, el momento en que ponen la miel, él deja de hacer lo que está haciendo y va a la mesa. Coge el motor y explota.»

37. **Coge el motor y explota:** con la miel en el motor, el campista corre a la mesa (opción `CampistaBot._honeyRushRuns`), ningún berrinche ni golpe lo frena en el camino (`_honeyRushNoStops`; la ira igual se suma), y al llegar agarra el motor (animación `AgarrarPesado`) y estalla casi enseguida: `CarRepair._holdRepairHoney` (0,3 s) en vez de los 12 s de reparación. Con la miel puesta ya no hacen falta el aceite ni las herramientas en la mesa para que estalle. Solo la explosión de una estatua lo tumba un momento.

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
