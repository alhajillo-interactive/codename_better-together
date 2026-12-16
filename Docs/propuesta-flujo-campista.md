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

- **Bocina** (la más barata): un bot libre la toca cuando el campista está lejos del carro, una vez por partida, y se va corriendo. Ya existe el verbo (`CarRepair.CanHonk`); falta la meta en `GnomeBotBrain`.
- **Miel**: bajar el tarro a una altura que un gnomo alcance sin torre, o dejar que el bot arme la torre con el coordinador (`BotCoordinator.Tower3` ya existe). Recomiendo primero lo barato: el tarro cae del panal si un gnomo patea el poste.
- **Piña en el escape**: el mismo patrón de torre en el escape (2 bots) con el campista lejos (paso 4 o 5).
- **Balizas para gnomos**: hoy solo se ve la baliza si llevas el ingrediente. Propuesta: una baliza por travesura disponible (miel, piña, bocina) con icono propio, que se enciende cuando su ventana está abierta y se apaga al usarla.

### Fases (una por sesión, con prueba en Play y hoja de capturas)

1. **Desbloquear (P0) — hecha 2026-12-15, probada en Play:** el recado de la fogata ya no suelta objetos de la reparación y no se activa sin leña (`CampistaBot.Rage.cs` `DoFireErrand`, `CampistaBot.IsRepairItem`); `_gameplayScene` de AlturasRed apunta a AlturasRed; `MatchHUD` oculta la tarjeta V1 en escenas con `CarRepair`, también en el lobby. Prueba: entrando directo a AlturasRed, la rutina llegó sola a «Gone» (~1 min: el ritmo es la fase 2).
2. **Ritmo — hecha 2026-12-15, probada en Play:** el campista bot anda a 2,2 m/s y a 1,4 m/s con el motor, se para a respirar cada 5 m cargándolo («¡Uf! Cómo pesa…»), anuncia cada paso con una frase y una pausa de 1,2 s (`CampistaBot.Routine.cs`, textos `campistabot.*`); holds más largos (`CarRepair`: dejar 2 s, reparar 12 s, montar 6 s, arrancar 5 s). Aceite en (9, 0, 8), lejos de la mesa. Herramientas: 4 escondites con cajón abierto (`Escondites`), la caja en uno al azar por partida (`CarRepair.ToolSpotIndex`, replicado); el bot los recorre en orden aleatorio, mira a los lados 2,5 s en cada uno y la ve a 3 m. Arreglos de atascos: cada `RepairSpot` tiene un punto en el suelo donde se coloca el campista (`StandPosition`), no avanza mientras mantiene la acción, el detector de atasco exige avance real, y el bot sube escalones de 0,55 m (las setas saltarinas de 0,5 m solo lanzan a humanos). Medido: rutina completa en ~2 min 45 s sin molestias, dos partidas seguidas sin atascos.
3. **Travesuras de los bots — hecha 2026-12-15, probada en Play:** claxon (`GnomeBotBrain.Horn.cs`: un bot lo toca cuando el campista lleva 8–20 s ocupado a más de 9 m del carro, una vez por partida, y huye); miel (colmena bajada a 1 m: el bot la coge sin torre); piña (escalón de cajas de 0,3 m detrás del carro, `EscalonEscape`, desde el que se alcanza el escape; la piña ya no impide saltar, sigue frenando al 55 %; `_exhaustMinFeet` 0,25). Balizas: cara enfadada sobre el motor (miel) y el escape (piña) mientras su ventana está abierta, además de la del claxon (`CampistaRageView`). Medido: piña a ~25 s de abrir la puerta, claxon a ~55 s, miel a ~105 s (y otra vez tras limpiarla); la rutina pasa a ~4 min 50 s. Pendiente de mirar con Bryan: iconos distintos por travesura (hoy las tres son la cara enfadada).
4. **Juice — primera tanda 2026-12-15, probada en Play:** `RepairJuice` (en `ReparacionCarro`, solo presentación desde estado replicado): el motor cae en la mesa o en el carro con golpe, polvo, chispas y sacudida de cámara para quien esté a menos de 12 m (T-J1); polvo y paso pesado cada 0,8 m mientras alguien lleva el motor (T-J4); chispas y golpes de llave en compases de 3 mientras el campista bot repara, y un estallido de chispas al terminar (T-J2); el motor tose dos veces (humo negro por el escape) antes de arrancar (T-J5). El bucle de reparar y la tos salen de la acción replicada del bot; con un campista humano solo hay caída, pasos y estallido final (su mantener no se replica). Arreglado de paso: los sistemas de partículas del montaje (también la salpicadura de aceite de la miel) no se veían nunca por el culling automático; ahora `AlwaysSimulate`. Capturas en `Docs/capturas/fase4-juice/`. Pendiente: T-J3 (hit stop y zoom en los Desastres), sonidos propios (hoy se reutilizan `SFX_LogDrop`, `SFX_CeramicClink`, `SFX_LandCamper`, `SFX_FireExtinguish`).
