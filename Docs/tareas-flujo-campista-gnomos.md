# Tareas: flujo del campista bot visto por los gnomos

Fecha 2026-12-15. Revisión de diseño sin tocar código. **Nota actual: diversión 3/10, claridad 4/10.** Ahora mismo el campista es un temporizador de ~80 s con un bucle roto; el gnomo no tiene tiempo ni motivo para mirarlo. El esqueleto (motor pesado, mesa, 2 trampas con ventana) es bueno; falta ritmo, lectura y recompensa.

Referencias: Hello Neighbor / Granny (rutina larga y legible, ventanas de oportunidad), Untitled Goose Game (cada paso del NPC dura lo suficiente para planear), Thief/Hitman (patrulla con anticipación), Alien: Isolation (sonido y cambio de pose antes de la acción).

Tiempos objetivo (campista sin molestias, ~7 min; con molestias y persecuciones, 9-11 min):
| Paso | Objetivo | Hoy |
|---|---|---|
| Sacar motor del carro (agarrar pesado) | 3 s (pose + gruñido) | ~1.5 s |
| Llevar motor a mesa (12 m) | 12-15 s (ver T-R1, T-R2) | ~10 s |
| Soltar motor en mesa | 2.5 s (se oye el golpe) | 1 s |
| Ir a la lata (otro extremo, ~40 m) + buscar + volver | 60-80 s | 5 s |
| Herramientas (zona conocida, búsqueda) | 45-60 s | 5 s |
| Reparar (mantener) | 14-16 s | 8 s |
| Motor al carro + montar | 14 s + 6 s | ~10 s + 4 s |
| Arrancar | 5 s | 3 s |

## Bloqueos (P0)

- **P0 Bucle lata/fogata.** `CampistaBot`/`BotBrain`: la meta "recado de la fogata" suelta lo que lleva y, sin leña, vuelve a por la lata. Cambiar: no soltar un objeto de la secuencia por un recado; el recado solo se inicia con manos libres o se descarta si no hay leña/objetivo válido (comprobar existencia antes de elegirlo). Verificar: log 3 min seguidos sin repetir `Agarrar` en la misma lata más de una vez.
- **P0 Reparación en 60-90 s.** Ver Ritmo T-R1..R5. Verificar: partida sin molestias dura 6-8 min.
- **P0 Aceite y herramientas a 2 m del carro.** Mover `Carryable` Lata y CajaHerramientas en `AlturasRed` (y puntos `IPinSpot` en `CarRepair`): lata al extremo opuesto del mapa; herramientas en una zona de 3-4 escondites. Sin esto no hay ventana de travesuras. Verificar: distancia lata-mesa >= 35 m medida en el log.
- **P0 Gnomos bot sin travesuras.** Miel y piña piden torre y la bocina no se usa: con 3 gnomos de bot nadie sabotea y la prueba solo mide al humano. Añadir a `GnomeBotBrain.Prank` la bocina (`_holdHorn` 0.8 s, cooldown 10 s) y robar/esconder la lata. Verificar: en 5 min de partida con bots hay >= 2 bocinazos y el campista reacciona.
- **P0 Tarjeta vieja "Hito 1: Arma la fogata... salchicha" en el lobby.** Sustituir por el objetivo real ("El campista repara el carro; causad 2 Desastres"). Verificar: captura del lobby.

## Ritmo

- **T-R1 P0 Velocidad cargando el motor.** `_carrySpeed` 2.8 -> **1.4 m/s** solo para el motor (la lata y la caja 2.2). 12 m en ~9 s mas pausas (T-R2). Es el momento "tiempo para travesuras" que pide Bryan (Goose Game: el NPC lento = el jugador planea). Verificar: cronometrar tramo motor-mesa 12-15 s.
- **T-R2 P1 Pausas de esfuerzo.** Cada ~5 m con el motor se detiene 1 s, resopla y lo recoloca (pose `AgarrarPesado` parcial). Da ventana de empujón/miel y lee como "pesa". Campos nuevos en `CampistaBot`: `_heavyRestEvery` (5 m), `_heavyRestSeconds` (1).
- **T-R3 P1 Velocidades.** `_walkSpeed` 3 -> **2.2** (paseo), `_runSpeed` 4.5 -> 4.2 (solo persecución; un gnomo humano debe poder huir: comparar con la velocidad del gnomo), buscando 1.6.
- **T-R4 P1 Tiempos de mantener.** `CarRepair`: `_holdRepair` 8 -> 15, `_holdMount` 4 -> 6, `_holdStart` 3 -> 5, `_holdPlace` 1 -> 2.5 (soltar el motor se ve). `_useSeconds` 1.5 -> 2.5. Ventana de la piña/miel sube de ~8 s a ~16 s.
- **T-R5 P1 Pausa antes de cada paso.** 1-1.5 s de "mirar el plan" (cabeza al objetivo, rascarse) antes de salir hacia el siguiente objetivo. Anticipación = reacción posible.
- **T-R6 P2 Presión creciente.** Tras el 1.er Desastre el campista acelera un 15 % (enojo): remonta al jugador que ya va ganando sin tocar el inicio.

## Legibilidad

- **T-L1 P1 Que la búsqueda no se delate en el HUD.** (Corregido al verificar: hoy el gnomo NO ve la baliza del campista; `RepairHUD` solo se la muestra al campista o a un gnomo con ingrediente en la mano, línea ~94. Solo lee el texto.) Cuando exista la búsqueda, no darle al campista ni al gnomo el punto exacto de las herramientas. Para gnomos: baliza de "zona" (radio 8-10 m, círculo difuso) en la lata/herramientas hasta que el campista la vea/coja; la posición exacta solo al cogerla. Verificar: el gnomo ve un círculo, no un punto.
- **T-L2 P1 Texto con intención y estado.** "El campista: Trae el aceite" -> "Va a por el aceite (lejos)", "Busca las herramientas...", "Lleva el motor: ¡pesa!", "Repara: 15 s". Añadir cuenta atrás de mantener visible a gnomos (ya existe `_warningSeconds`; reutilizar).
- **T-L3 P1 Anticipación por pose y sonido.** 0.6 s antes de salir a un paso: `Frenar` + silbido/voz distinta por paso (silbido = herramientas, bufido = motor, tarareo = reparar). Reusar `SoundCue` en `CampistaBot`.
- **T-L4 P1 El objeto en brazos se debe leer a 15 m.** Motor: escala/silueta, vapor/humo suave, chasquidos metálicos; lata: gotas que gotean; caja: tintineo al caminar. Verificar: captura a 15 m reconoce el objeto.
- **T-L5 P2 Soltar el motor.** Golpe en la mesa: `DejarPesado` con rebote de 0.15 s y polvo (ver Juice). Hoy el soltar dura 1 s y no se ve en las capturas.

## HUD gnomos

- **T-H1 P1 Linea de pasos.** Mini-barra de 6 hitos (motor, aceite, herramientas, reparar, montar, arrancar) con el actual resaltado. El gnomo sabe "cuanto queda" sin leer texto. Sustituye la tarjeta vieja.
- **T-H2 P1 Baliza de ventana.** `GnomeGuide` ya dice "Miel: espera, ya no es el momento". Hacer que la baliza sea verde/pulsante solo con `WindowOpen` y gris si no; añadir "se cierra en N s" (la ventana de miel dura mientras `Repair && EngineOnBench`). Verificar: un gnomo novato coloca la miel a la primera.
- **T-H3 P2 Contador de Desastres.** "Desastres 0/2" solo texto; añadir dos iconos que se rellenan con sacudida + sonido (usa `_disasterCue`). Aviso fuerte cuando falte 1.
- **T-H4 P2 Alerta de peligro.** Anillo rojo en pantalla del gnomo cuando el campista lo ve (`BotBrain` Chase), 1 s antes de la persecución.

## Juice (impacto / coste)

- **T-J1 P1 (alto/bajo) Soltar el motor:** polvo + chispas + shake de cámara corto a <12 m + sonido metálico grave. Squash 0.9 en el campista al recibir el peso.
- **T-J2 P1 (alto/bajo) Reparar:** chispas y humo de soldadura en bucle, golpes de llave con ritmo (3 golpes + pausa), el motor tiembla. El último segundo: ding + destello.
- **T-J3 P1 (alto/medio) Estallido de miel/piña:** ya hay `_oilSplash`/`_disasterCue`; añadir hit stop visual (Animator, nunca `timeScale`) 0.12 s, zoom de cámara al gnomo autor y repetición de texto "¡Desastre 1!".
- **T-J4 P2 (medio/bajo) Pasos pesados** con el motor: polvo por paso y bob vertical; el motor se mece en los brazos.
- **T-J5 P2 (medio/bajo) Arranque:** tos del motor 2 veces antes de arrancar (intento fallido) como tensión de 3 s extra.
- **T-J6 P2 (medio/medio) Confeti al completar un paso** solo visible a gnomos: tic "Paso 2/6" para dar sensación de avance y peligro.

## Búsqueda / patrulla

- **T-B1 P1 Lata lejana = ruta con puntos de paso.** 3-4 puntos entre carro y lata; el campista va a por la lata por una ruta fija con una parada en cada punto (mira alrededor 1.5 s). Los gnomos aprenden la ruta y preparan el sabotaje (es la ventana que pide Bryan).
- **T-B2 P1 Herramientas: búsqueda por zona.** Zona conocida (radio ~8 m) con 4 escondites (`Transform` en `CarRepair`); la caja está en uno aleatorio por partida. El bot visita escondites por proximidad (nearest-first), 4-5 s por escondite con animación de agacharse; el gnomo puede **mover la caja** a otro escondite (Carryable) y el campista pierde tiempo. Verificar: 2 partidas = 2 sitios distintos.
- **T-B3 P1 Legibilidad de la búsqueda.** Cabeza girando con mano en la frente (pose nueva en `CampistaV2Animator`), "?" sobre la cabeza al llegar a un escondite vacío, "¡!" al encontrar. Linterna (ya existe `_flash`) barre el escondite.
- **T-B4 P2 Mapa mental del campista.** Recuerda donde vio la caja por última vez (`_noiseMemory` ya existe para ruido): si un gnomo la mueve a la vista, la sigue; si no, vuelve al escondite viejo y cae en la trampa. Buen "momento Goose".
- **T-B5 P2 Descanso tras fallo.** Tras 3 escondites vacíos, se rasca la cabeza y suspira 2 s (ventana larga + risa).

## Orden sugerido
1. P0 bucle, distancias, bots gnomo, tarjeta. 2. T-R1/R3/R4 (tiempos). 3. T-L1/L2/H1/H2 (HUD). 4. T-B1/B2/B3 (búsqueda). 5. T-J1/J2/J3.
