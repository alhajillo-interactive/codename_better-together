# Flujo completo de AlturasRed: diagnóstico y propuesta (2026-12-15)

Prueba hecha en el editor con la CLI de Unity: sala privada, 1 gnomo humano quieto + 2 gnomos bot + campista bot, puerta abierta con el atajo de desarrollo. Capturas y registro en `Docs/capturas/flujo-campista-qa/`. Tareas del revisor de diseño en `Docs/tareas-flujo-campista-gnomos.md`.

## 1. Arquitectura actual (lo que hay)

| Pieza | Dónde | Qué hace |
| --- | --- | --- |
| `CarRepair` | `ReparacionCarro` en AlturasRed (objeto del master) | Pasos `TakeEngine → Repair → MountEngine → Start → Gone`. Motor, aceite y herramientas son `Carryable` fijados a ranuras (`IPinSpot`): dónde están es el estado. Trampas: miel (estalla al reparar) y piña (estalla al arrancar). Bocina y pantalones son molestias. |
| `CampistaBot` | prefab `CampistaBot`, creado por `MatchManager.Bots` | `BotPerception` → `BotBrain` (utilidad: Cook = reparar, Investigate, Chase, Carry…) → `DoRepair()`. Furia (`CamperRage`) y molestias (`CamperAnnoyances`). |
| Gnomos bot | `GnomeBotBrain` (+ `.Trap`, `.Prank`, `.Order`…), `BotCoordinator`, `BotDirector` | Prioridad fija; trampas solo si un humano deja el ingrediente en el suelo (`CarrierHandoff`). |
| HUD | `RepairHUD`, `CampistaRageView` | Campista: una baliza. Gnomo: texto «El campista: …», contador de Desastres; baliza solo si lleva un ingrediente; caritas sobre bocina y fogata. |

Posiciones reales en la escena (m): carro/capó (3,4; 5), mesa (−1; −7,5), **aceite (−6,6; 5,3) y herramientas (−8,4; 5,3): a 2 m entre sí y a 10 m del carro**, miel en un poste (6; −8) a 1,95 m de altura, piña en el suelo (−8; −9), escape a 2,75 m, jaula (9; 7).

## 2. Bugs encontrados en la prueba

1. **El campista no termina nunca (bloqueo total).** `CampistaBot.DoFireErrand()` (`CampistaBot.Rage.cs:285`): con la fogata apagada y sin leña en la escena (0/5), cuando el bot agarra la lata, el recado de la fogata la suelta (`KeepOnly<FireplaceWood>`); al soltarla ya no hay recado y vuelve a por la lata. Bucle infinito; la lata acaba arrastrada hacia la fogata. Quitando la fogata en memoria, la rutina se completó.
2. **Demasiado rápido.** Sin bloqueo, la reparación completa duró **60–90 s** (el diseño pide ~8 min sin molestias). El motor llegó a la mesa en ~10 s: `_carrySpeed` 2,8 frente a `_walkSpeed` 3 apenas se nota.
3. **Los gnomos bot no hacen ninguna travesura.** La miel está en un poste y el escape en alto (las dos necesitan torre, y los bots no la arman para trampas); la bocina no la usa ningún bot. Hoy solo un humano puede provocar un Desastre.
4. **Abrir AlturasRed directamente no carga la partida.** El `ConnectionManager` de AlturasRed apunta `_gameplayScene` a `_Archive/Scenes/CampBryan.unity` (guid `9cb0fdcb…`), que no está en Build Settings. Desde MainMenu sí funciona (apunta a AlturasRed). Hay que cambiar ese campo en la escena.
5. **HUD viejo en el lobby:** tarjeta V1 «Hito 1: Arma la fogata / leños / salchicha».
6. Al terminar la partida empieza otra sola y la puerta ya está abierta (el campista arranca sin esperar a los gnomos). Falta confirmar si es intencionado.

## 3. Propuesta: rutina legible con ventanas para sabotear

Referencias: **Untitled Goose Game** (cada NPC tiene una rutina corta y visible; la gracia es interrumpirla), **Hello Neighbor / Granny** (el NPC patrulla zonas conocidas y vuelve a puntos clave), **Hitman** (rutinas en bucle con pausas largas en puntos concretos = ventanas), **Alien: Isolation** (el NPC busca por zonas, no va directo a lo que no sabe).

Principio: **el campista nunca va directo y rápido**. Cada paso tiene *anticipación* (dice y mira lo que va a hacer), *viaje* legible y *acción con pausa*. Las pausas largas lejos del carro o de la mesa son las ventanas de los gnomos.

| # | Paso | Duración objetivo | Ventana que abre |
| --- | --- | --- | --- |
| 1 | Abrir el capó y **sacar el motor** (forcejeo 3 s, «¡uf!») | 5 s | — |
| 2 | **Llevarlo a la mesa** a 1,4 m/s, encorvado, pasos pesados con polvo, 1–2 paradas a recuperar el aire | 12–15 s | El capó queda abierto y solo (piña en el escape). |
| 3 | **Soltarlo en la mesa**: golpe, la mesa se hunde, polvo, punch de cámara cercano | 2 s | — |
| 4 | **Ir por el aceite al otro extremo del mapa** (mover `LataAceite` a ~35–40 m de la mesa) y volver | 40–60 s | Motor solo en la mesa: **miel**. |
| 5 | **Buscar las herramientas**: sabe la *zona* (p. ej. «el cobertizo» o «junto a la tienda»), no el punto; recorre 3–4 puntos de búsqueda en orden aleatorio, en cada uno se agacha y revisa 2–3 s («¿dónde las dejé?»); la caja está en uno de ellos (al azar por partida) | 30–60 s | Ventana larga para miel, piña y molestias. |
| 6 | **Reparar** en la mesa (aceite + llave en bucle, chispas y golpes) | 10 s | Si hay miel: estalla aquí. |
| 7 | **Llevar el motor al carro** (lento, igual que el 2) y **montarlo** | 15 s | — |
| 8 | **Arrancar**: tos del motor 2–3 veces y luego arranca | 5 s | Si hay piña: estalla aquí. |

Total sin molestias: ~3–4 min de rutina pura; con persecuciones, furia y los 2 Desastres sube a 8–12 min. Si se queda corto, se alarga el paso 5 (más puntos de búsqueda), no la velocidad.

### Gnomos bot: que hagan las travesuras

- **Bocina** (la más barata): un bot libre la toca cuando el campista está lejos (> 15 m) del carro, una vez por partida, y se va corriendo. Ya existe el verbo (`CarRepair.CanHonk`); falta la meta en `GnomeBotBrain`.
- **Miel**: bajar el tarro a una altura que un gnomo alcance sin torre, o dejar que el bot arme la torre con el coordinador (`BotCoordinator.Tower3` ya existe). Recomiendo primero lo barato: el tarro cae del panal si un gnomo patea el poste.
- **Piña en el escape**: el mismo patrón de torre en el escape (2 bots) con el campista lejos (paso 4 o 5).
- **Balizas para gnomos**: hoy solo se ve la baliza si llevas el ingrediente. Propuesta: una baliza por travesura disponible (miel, piña, bocina) con icono propio, que se enciende cuando su ventana está abierta y se apaga al usarla.

### Fases (una por sesión, con prueba en Play y hoja de capturas)

1. **Desbloquear (P0) — hecha 2026-12-15, probada en Play:** el recado de la fogata ya no suelta objetos de la reparación y no se activa sin leña (`CampistaBot.Rage.cs` `DoFireErrand`, `CampistaBot.IsRepairItem`); `_gameplayScene` de AlturasRed apunta a AlturasRed; `MatchHUD` oculta la tarjeta V1 en escenas con `CarRepair`, también en el lobby. Prueba: entrando directo a AlturasRed, la rutina llegó sola a «Gone» (~1 min: el ritmo es la fase 2).
2. **Ritmo:** velocidades y pausas del campista en el Inspector (cargando 1,4 m/s, paradas a respirar, anticipaciones); mover la lata de aceite lejos; búsqueda de herramientas por puntos (`RepairSearchPoint` nuevos en la escena, uno con la caja al azar).
3. **Travesuras de los bots:** bocina → piña → miel; balizas por travesura para los gnomos.
4. **Juice:** lo de la lista del revisor, empezando por cargar/soltar el motor, reparar y arrancar.
