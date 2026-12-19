> **Superado (2026-12-18):** el juego pasó a cooperativo de gnomos contra un campista bot. Estado vigente en `Docs/estado-del-juego.md`. Este documento se conserva por las piezas que se reutilizan (rutina del carro, trampas, piedra, controles).

# Diseño de la partida: «El carro no arranca»

Borrador 3 · 2026-12-14 · rama `unificado` · escenario Alturas.
Estado: **aprobado por Bryan el 2026-12-14; en implementación por fases (§15).**

Cambios desde el borrador 1 (decisiones de Bryan): partida de ~15 min **sin temporizador**; el ritmo lo marcan la presión de cada paso y de cada travesura; **ganan los gnomos con 3 Desastres**; se queda **solo la foto que petrifica** (1 foto, recarga 15 s); minijuego para salir de la piedra; final con una animación; todo se juega con **ratón + WASD + Shift**. Que las trampas estallen tarde se decide probando.

---

## 1. La historia y por qué encaja la derrota

El campista llega al bosque con su todoterreno de lujo, aplasta flores, tira basura y el carro se le rompe por el abuso: humea y no arranca. Quiere repararlo e irse.

**Los gnomos no quieren solo que se vaya: quieren que se vaya *sin su máquina*.** Si lo repara, se va contaminando por el camino y el fin de semana que viene vuelve con el mismo carro. Si lo destrozan, el campista tiene que irse **a pie**, humillado, y el carro se queda en el bosque, donde la naturaleza lo recupera y lo convierte en casa de gnomos.

- **Gana el campista:** el carro sale entre una nube de humo negro y las flores se marchitan a su paso. Es una victoria amarga, a propósito.
- **Ganan los gnomos (3 Desastres):** el carro da su último estertor y se apaga. El campista sale con la maleta, a pie y, si se los robaron, sin pantalones. Detrás, el musgo cubre el carro y los gnomos se asoman por las ventanas.

Así sabotear el carro no contradice el objetivo de los gnomos: es la manera de echar al campista **y** quitarle al bosque la máquina que lo contamina.

## 2. Reglas de victoria

| Bando | Gana si… |
| --- | --- |
| Campista | termina la reparación y sale con el carro. |
| Gnomos | estallan **3 Desastres** (cualquier combinación de trampas). |

No hay temporizador. Duración buscada: el campista tarda **~8 min** si nadie lo molesta y **~15 min** en una partida disputada. Cada Desastre cuesta 1,5–2 min de reparación extra, y ese tiempo es justo lo que los gnomos usan para preparar la siguiente trampa.

## 3. El mapa: tres puntos

Un triángulo en Alturas (posiciones a decidir sobre el mapa):

- **A · El carro.** Capó, escape en el snorkel del techo (2,6 m: **hace falta torre**) y 4 llantas.
- **B · Banco de trabajo**, a ~12 m del carro. Ahí reposa el motor.
- **C · Tienda del campista**, a ~40 m **y en lo alto**. Bidones de aceite, bomba de aire y llanta de repuesto. **Desde C se ven A y B**: el campista puede vigilar desde lejos con la cámara.

Recursos de la naturaleza para los gnomos:
- **Panal** en una rama alta: miel (torre de 2).
- **Piñas** al pie de los pinos, al otro lado del carro respecto a C.
- **Cardos** en el prado bajo, lejos del carro.

## 4. La reparación del campista

Una sola **baliza** a la vez, con un texto de 2–4 palabras: solo dice *dónde* y *qué*. Nunca dice si algo está saboteado.

Cada paso tiene una **presión**: lo que se estropea si el campista se distrae (persiguiendo gnomos, por ejemplo). La presión nunca es un Desastre: le hace **perder progreso**, no la partida. Es lo que sustituye al temporizador y lo devuelve a su objetivo.

| # | Paso | Dónde | Cómo | Espera | Presión si se distrae |
| --- | --- | --- | --- | --- | --- |
| 1 | **Sacar el motor** | A | Mantener clic izq. 4 s en el capó; el cabrestante lo lleva al banco. | Motor enfriándose 40 s. | — |
| 2 | **Traer aceite** | C → B | Coger un bidón y llevarlo al banco. | — | El motor frío **se agarrota** si pasan 90 s sin aceite: hay que golpearlo con la llave (3 s más). |
| 3 | **Echar aceite** | B | Mantener clic izq. 3 s. | Aceite asentándose 30 s. | — |
| 4 | **Montar el motor** | B → A | Mantener clic izq. 5 s. | — | Si pasan 90 s, el aceite **se va filtrando al suelo** (mancha negra, gag) y hay que rellenar (otro bidón). |
| 5 | **Arrancar** | A | Mantener clic izq. 2 s en la puerta. Nube enorme de humo negro (gag de contaminación). | Motor calentándose 30 s. | Si pasan 60 s, **se cala** y hay que volver a arrancar. |
| 6 | **Inflar llantas** | C → A | Traer la bomba; conectarla a una llanta, que se infla sola (15 s). Mover la bomba a la siguiente. | 4 × 15 s. | La bomba funcionando sola **se recalienta** a los 30 s y se apaga: hay que reiniciarla (2 s). |
| 7 | **Salir** | A | Subir al carro: cuenta de 5 s y animación de salida. | — | — |

Los viajes obligados a C son tres (aceite, aceite si se pierde, bomba). En esos viajes A y B se quedan solos: es la ventana natural de los gnomos.

## 5. Qué impide que los gnomos saboteen siempre

La pregunta clave: si el campista se va, ¿qué evita que los gnomos le hagan la travesura cada vez? La respuesta **no es vigilar el sitio**, porque un campista contra tres nunca puede vigilarlo todo. Son cinco frenos que se suman:

1. **El ingrediente es caro y se delata en el camino.** Cada trampa necesita algo de la naturaleza que hay que conseguir y transportar, y transportarlo se nota de lejos:
   - el tarro de miel lleva un **enjambre de abejas** encima del gnomo que lo carga (visible a 30 m);
   - la piña gigante es **pesada**: el gnomo va lento y no puede saltar;
   - el cardo **pincha**: el gnomo grita «¡ay!» cada 3 s (se oye a 20 m).
   Lo que hace el campista es **interceptar el ingrediente**, no custodiar el sitio. Si petrifica o patea al portador, el ingrediente cae y vuelve a su origen a los 20 s.
2. **Plantar tarda y hace ruido.** 3–4 s manteniendo clic, con un sonido que el campista oye con dirección a 25 m. Desde C no se oye: para eso está la vista.
3. **La vista desde C y la foto.** C está en lo alto y mira hacia A y B. Con la cámara (alcance 35 m) el campista petrifica desde allí a un gnomo que está plantando. Tiene 1 foto que tarda 15 s en recargar: si falla, los demás tienen 15 s libres.
4. **Ventanas por paso.** Cada trampa solo se puede plantar en ciertos pasos (tabla del §6). No hay ventana permanente.
5. **Una trampa por tipo a la vez, y cooperación obligatoria.** Para la miel y el escape hace falta una torre (2 gnomos fuera de juego un rato). Si dos gnomos están en torre y uno lleva un cardo, no queda nadie para rescatar a un petrificado.

El campista **inspecciona** cualquier sitio (mirar + mantener clic 2 s): si hay trampa la quita sin Desastre, y si no la hay pierde el tiempo. Como la presión de los pasos le cuesta progreso, inspeccionarlo todo siempre es la forma lenta de jugar, no la segura.

## 6. Las trampas

Estructura común: **ingrediente → transporte (se delata) → plantar (ruido) → pista visible → estalla en un paso posterior → Desastre (humillación + reparación)**.

Cada trampa tiene también una **presión sobre el campista**: algo que le obliga a reaccionar en vez de ignorarla.

### T1 · Miel en el aceite
- **Ingrediente:** tarro de miel del panal alto (torre de 2). Al cogerlo, las abejas siguen al portador.
- **Ventana:** pasos 1–3 (en el bidón de C, en el bidón suelto o en el motor del banco).
- **Pista:** abejas zumbando alrededor del motor o del bidón; una gota dorada.
- **Presión:** las abejas también se ven desde C. Si el campista no actúa, la trampa queda armada.
- **Estalla:** al **Arrancar**: el motor escupe miel y un enjambre persigue al campista 15 s (lo frena). Se lo quita **tirándose al agua** (`WaterBody`).
- **Reparación:** vaciar el motor y repetir pasos 2–3. **Desastre +1.**

### T2 · Piña en el escape
- **Ingrediente:** piña gigante (pesada, el portador va lento).
- **Ventana:** pasos 1–4 (con el motor fuera, el escape está frío y se puede meter).
- **Pista:** la piña asoma por el escape.
- **Presión:** la torre junto al carro se ve desde todas partes. Si el campista la ve, puede patear la base y la torre se cae.
- **Estalla:** al **Arrancar**: explosión hacia atrás, el carro salta y el campista acaba con la cara negra de hollín (mancha en pantalla 8 s).
- **Reparación:** subir por la escalera del carro y destapar (4 s); volver a arrancar. **Desastre +1.**

### T3 · Cardo bajo la llanta
- **Ingrediente:** cardo del prado (el portador grita al pincharse).
- **Ventana:** pasos 5–6.
- **Pista:** una flor morada asoma bajo la rueda.
- **Presión:** se planta durante el inflado, cuando el campista anda entre llantas; el que lo planta se juega una patada.
- **Estalla:** al **Salir**: la llanta revienta, el carro hace un trompo y cae a la cuneta. Es el Desastre más cruel porque llega cuando el campista ya cree que ganó.
- **Reparación:** traer la llanta de repuesto de C y cambiarla (5 s). **Desastre +1.**

Una trampa que ya estalló se puede volver a plantar cuando su ventana se abre de nuevo (p. ej. la miel después de vaciar el motor). Así 3 Desastres pueden salir de cualquier combinación.

### Molestias (no son Desastre)

Sirven para sacar al campista de su paso, de modo que la presión del paso le cueste progreso, y para humillarlo en persona:

- **Desinflar:** abrir la válvula de una llanta que se está inflando (silbido fuerte). Le quita progreso.
- **Señuelo:** tocar la bocina del carro. Ruido falso.
- **Los pantalones:** un gnomo que se lanza desde una torre sobre el campista lo derriba (`CamperKnockdown`) y le roba los pantalones. El campista va un 20 % más lento hasta recuperarlos; el gnomo los lleva como bandera.

## 7. Herramientas del campista

- **Patada** (existe): aparta y aturde a un gnomo 2 s; tira lo que llevaba y derriba torres si da en la base.
- **Cámara** (existe la foto, se reduce a 1 carga): petrifica a un gnomo hasta 35 m. **1 foto, recarga 15 s.**
- **Atrapar + jaula** (existe): solo se puede atrapar a un gnomo **petrificado o aturdido**. Se carga y se mete en la jaula. Otro gnomo lo rescata manteniendo clic 4 s en la jaula.
- **Inspeccionar:** ver §5.

Fuera del flujo, como acordamos: hoguera, salchicha, álbum de fotos, mariposas y el «jefe» de la lista de travesuras.

## 8. Petrificado: el minijuego de la piedra

Sustituye a «aplastar E». Cuando la foto le da, el gnomo queda de piedra y aparece un **medidor horizontal con una aguja que va y viene** y una **zona verde**.

- **Clic izquierdo** cuando la aguja está en verde = la piedra se agrieta (sonido y grieta visibles).
- **3 aciertos** = el gnomo se libera de un estallido (con un pequeño empujón alrededor: si el campista lo tenía en brazos, se le escapa).
- **Fallo** = la aguja va un poco más rápido. No se pierden aciertos, para que no sea frustrante.
- **Ayuda de un compañero:** otro gnomo que mantiene clic junto a la estatua **ensancha la zona verde**. Cooperación sin bloquear.
- **Sin minijuego, la piedra dura 20 s** y luego se rompe sola.

Ritmo buscado: un jugador hábil sale en ~3–4 s; uno torpe, en 6–8. El campista tiene esos segundos para llegar, cogerlo y llevarlo a la jaula. Es una carrera de los dos lados.

## 9. Controles

Solo **ratón + WASD + Shift**. Clic izquierdo = la acción principal del momento; clic derecho = la secundaria. La acción depende de a qué apuntas y en qué estado estás, y un **icono junto a la mira** lo dice siempre (p. ej. «🖱 Inspeccionar», «🖱 Patear»).

Teclas de sistema, fuera del juego: **Esc** (menú) y **M** (micrófono). Decisión de Bryan: voz siempre abierta con detección de actividad, **M la enciende y la apaga**; se quitan pulsar-para-hablar (V) y el «mimimi» que oía el campista en lugar de los gnomos.

Comunes: **WASD** moverse · **ratón** mirar · **Shift** correr · **Espacio** saltar.

### Campista

| Estado | Clic izquierdo | Clic derecho |
| --- | --- | --- |
| A pie, apuntando a un gnomo | Patada | Sacar cámara (mantener) |
| A pie, apuntando a un gnomo petrificado o aturdido | Atrapar (cargarlo) | Sacar cámara |
| A pie, apuntando a un objeto o un paso | Mantener: hacer el paso / inspeccionar | Sacar cámara |
| Con la cámara fuera (clic der. mantenido, camina lento) | Hacer la foto | Soltar = guardar cámara |
| Cargando bidón, bomba o llanta | Dejarlo (en su sitio lo coloca) | Lanzarlo |
| Cargando un gnomo | Meterlo en la jaula (junto a ella) / dejarlo | Lanzarlo lejos |
| Derribado (2 s) o en el carro (salida) | — | — |

### Gnomo

| Estado | Clic izquierdo | Clic derecho |
| --- | --- | --- |
| A pie | Coger ingrediente / mantener: plantar, rescatar, abrir válvula, tocar bocina | Saltar |
| A pie, apuntando a otro gnomo | Subirse encima (forma torre) | Saltar |
| Cargando ingrediente | Mantener en el sitio: plantar · fuera de un sitio: soltar | Pasárselo a un compañero (lanzamiento corto) |
| Base de la torre (WASD mueve a toda la torre) | — | Deshacer la torre |
| Arriba de la torre | Acción en alto (coger miel, plantar en el escape) | Lanzarse (salto largo; sobre el campista lo derriba y le roba los pantalones) |
| Medio de la torre | — | Bajarse de un salto |
| Petrificado | Minijuego (§8) | — |
| En la jaula | — (mira a los compañeros, puede hablar) | — |
| Llevando los pantalones | Mantener: tirarlos al barro (humillación final, desaparecen y el campista va lento el resto del paso) | Saltar |

**Saltar = barra espaciadora** (decisión de Bryan): es la única tecla fuera de ratón + WASD + Shift. Donde las tablas dicen «Saltar» en el clic derecho, va en la barra; el clic derecho del gnomo a pie queda libre.

Hoy el proyecto tiene acciones de Attack, Boost, Crouch, Dance, Emote, Focus, Interact, Jump, Map, Ping, PlaceBomb, PlaceStatue y Throw. Con este esquema se quedan en **Move, Look, Sprint, Primary, Secondary**. Bailar, emotes, mapa y ping dejan de tener tecla. El ping de los bots se haría apuntando con clic central, si hace falta.

## 10. Lo que ven los gnomos

Panel pequeño con las 3 trampas y su estado: **cerrada** (gris, su paso aún no llegó), **abierta** (blanco, se puede plantar ahora + dónde está el ingrediente), **ingrediente en mano** (de quién), **armada** (verde, en qué paso estallará), **descubierta** (rojo, 3 s). Y los **Desastres ●●○**. Las tres trampas las ven todos, sin «jefe».

## 11. Red (resumen para cuando se implemente)

- Un objeto de red del master (`CarRepair`): paso actual (`byte`), `TickTimer` de la espera y de la presión, máscara de trampas armadas (`byte`), Desastres (`byte`). Nada cambia cada tick.
- Pasos, inspeccionar, plantar y la ayuda en la piedra = RPC a la autoridad con predicado espejo (`CanDoStep`, `CanInspect`, `CanPlant`).
- Minijuego de la piedra: la aguja es local (presentación); cada acierto se manda como RPC y el dueño del gnomo lleva la cuenta (`byte`, autoridad sobre su propio jugador). La zona verde se calcula con «ancla + tick» para que el compañero que ayuda la vea igual.
- Abejas, hollín, trompo y humo = presentación local al detectar cambios en `Render`.
- **Late joiner:** lee paso, máscaras y timers y reconstruye todo. **Cambio de master:** todo está en `[Networked]` y migra. **Se va el campista:** lo sustituye `CampistaBot` en el mismo paso. **Se va un gnomo** con un ingrediente: el ingrediente vuelve a su origen.

## 12. Bots

- **Gnomo bot:** cada trampa es una receta *ingrediente → (torre) → sitio → plantar* y encaja con `BotCoordinator.Mischief` y `CoopRecipe`. Tiene que saber evitar la línea de visión de C.
- **Campista bot:** una **sospecha por sitio** (sube con ruido, abejas vistas, gritos de cardo y tiempo sin mirar) decide si sigue con su paso, intercepta o inspecciona. Es lo primero que se ajusta con bots.

## 13. Riesgos (notas honestas)

Estimación sobre el papel, sin haberlo jugado: **diversión 6,5/10 · claridad 7/10.** El listón es 8.

| Riesgo | Por qué puede pasar | Qué hacemos | Cómo lo medimos |
| --- | --- | --- | --- |
| **Las esperas se sienten muertas** | El campista mira una barra 30–40 s. | Cada espera coincide con un viaje obligado a C; nunca hay espera sin algo que hacer. | Bots: % del tiempo del campista quieto. Personas: ¿se aburre? |
| **Mantener clic todo el rato** | 7 pasos con «mantener» son repetitivos. | Variar: algunos pasos con carga física (llevar bidón y bomba) y el inflado automático. Si cansa, minijuego corto también para algunos pasos. | Prueba con personas. |
| **Partida estancada sin temporizador** | El campista podría jugar a no perder: inspeccionarlo todo. | La presión de los pasos castiga ir lento; si aun así se estanca, un último recurso: tras 3 min sin progreso, el carro empieza a perder aceite (el bosque se ensucia y la presión sube). | Bots: duración de partida, distribución, partidas >20 min. |
| **3 gnomos coordinados arrasan** | Con voz, los viajes a C pueden bastar para todo. | Vista y foto desde C, ingredientes que se delatan, torre obligatoria. Si hace falta, el plantado tarda más. | Bots en dificultad alta + 1 prueba humana; % de victorias por bando. |
| **El campista no entiende por qué estalló algo** | La trampa se plantó minutos antes. | Al estallar, una repetición de 2 s del momento en que se plantó («¡te pusieron miel cuando fuiste por la bomba!»). | Prueba con personas: ¿sabe explicarlo? |
| **Estallar tarde no da risa** | La sorpresa diferida puede sentirse injusta. | Bryan prefiere probar: hacer las dos variantes (inmediato / diferido) para T1 y comparar. | Prueba A/B con personas. |
| **Clic derecho para saltar** | En Alturas se salta mucho. | Probar primero; si molesta, barra espaciadora como única excepción. | Personas. |
| **Repetición** | Secuencia lineal: tras 2–3 partidas el campista sabrá cuándo vigilar. | Más adelante se arman **niveles** (como acordamos); para este prototipo, la semilla varía la posición de B, C, el panal y los cardos. | — |
| **Humano vs bot** | Los bots miden tiempos y equilibrio, no si da risa ni si se entiende. | Separar en cada ciclo lo que dicen los bots de lo que necesita personas. | — |

## 14. Decisiones de Bryan (2026-12-14)

1. La derrota «se va a pie y derrotado, el carro se queda para el bosque»: **aprobada**.
2. Saltar: **barra espaciadora**.
3. Voz: **abierta; M la enciende y la apaga**; sin «mimimi» ni pulsar-para-hablar.

## 15. Orden de implementación

1. **Fase 1 (hecha, 2026-12-14):** reparación del campista: pasos, balizas, esperas, presiones, victoria del campista y fin de la partida. Voz.
   Código en `Scripts/Repair/` (`CarRepair`, `RepairSpot`, `RepairItem`, `CarRepairView`, `RepairHUD`); se monta en `AlturasRed` con
   *GnoMore > V2 > Reparación > Montar la reparación del carro en AlturasRed* (posiciones al inicio de `Editor/V2/CarRepairBuilder.cs`).
   Diferencia con §4: las llantas son una tarea en paralelo (se pueden inflar desde el principio y hay que terminarlas antes de arrancar),
   para que la presión de «se cala» no castigue el inflado. Capturas en `Docs/capturas/reparacion/`.
2. **Fase 2 (hecha, 2026-12-14):** T1 miel + foto con 1 carga y recarga de 15 s (cono 10°/13°, 35 m, en primera persona) + minijuego de la piedra (`Petrifiable`: aguja, 3 clics en verde, un fallo acelera la aguja, se rompe sola a los 20 s, la ayuda de un compañero ensancha la zona verde; a un bot le suma una grieta).
3. **Fase 3 (hecha y probada en Play, 2026-12-14: los tres Desastres y la victoria de los gnomos a los 3):** T2 escape (piña pesada: 55 % de velocidad, sin salto; hace falta torre) y T3 cardo + llanta de repuesto; Desastres (`CarRepair`: `ArmedMask`, `BurstSeq`) y victoria de los gnomos a los 3. Pistas visibles en `CarRepairView`; contador, hollín y guía de trampas en `RepairHUD`.
4. **Fase 4:** molestias **hechas y probadas en Play** (válvula: la llanta vuelve a empezar; bocina con 10 s de espera; pantalones: el derribo de un gnomo bala los tira donde cae el campista, va al 80 % hasta recogerlos; un gnomo puede llevárselos). Falta: tirarlos al barro.
   **Controles reducidos (2026-12-14, código hecho, Play sin terminar):** acciones Move, Look, Sprint, Jump, Primary y Secondary; un árbitro local (`Player/ClickIntent.cs`) decide qué hace cada clic según el estado y la mira, y el prompt de la mira (`InteractionPrompt`) lee lo mismo. Probado en Play: cámara con clic derecho mantenido + foto, y patada. Sin probar aún: atrapar, cargar y soltar, torre, lanzamiento y piedra. Fuera de flujo y sin tecla: disfraz de jardín, estatuas/bomba, globo, ping, emote, baile, mapa. **Lanzar lo que se carga (2026-12-16, probado en Play):** solo los gnomos lanzan; un gnomo a pie que carga un objeto solo lo lanza con clic derecho hacia donde mira (`Carryable.RequestThrow`, valores en el inspector del objeto). Si el objeto le da a otro gnomo, lo noquea igual que la patada del campista; si le da al campista bot, le sube un poco el enojo (+2, como la lata) y va a buscar hacia donde lo lanzaron, y si no encuentra a nadie vuelve a su trabajo (`Carryable.Throw.cs`, `CampistaBot.HitByThrow`). Al campista humano solo lo frena. Objetos pequeños para lanzar repartidos por el mapa con «GnoMore > V2 > Lanzables > Repartir objetos lanzables en AlturasRed». La lata con el campista en la mira sigue teniendo su lanzamiento propio. **Sensación del lanzamiento (2026-12-16, código hecho, sin probar en Play):** `Interaction/ThrowJuice.cs`, un componente de escena (hijo «JuiceLanzables» que crea el mismo menú) solo de presentación. Al lanzar: golpe de FOV y giro de cámara y silbido para quien lanza, estela en vuelo para todos. Al acertar: estrella, polvo, chispas, «¡PUM!» (gnomo) o «¡TOC!» (campista), el objeto se aplasta, pausa de impacto en la víctima, confirmación para quien lanzó, sacudida para el campista humano golpeado y un pequeño golpe de cámara a quien está cerca. Todos los valores en el inspector de JuiceLanzables. **Apuntar el lanzamiento (2026-12-16, código hecho, sin probar en Play):** con el objeto en las manos, mantener clic derecho apunta: el gnomo se puede mover, mucho más lento y sin correr (30 % de la velocidad al caminar, `PlayerMovement._aimMoveMultiplier`; pedido de Bryan 2026-12-17), gira con la vista y puede saltar, se ve la curva punteada del vuelo y un aro donde caería (rojo si acaba en otro gnomo o en el campista); soltar lanza y saltar cancela. Un clic rápido sigue lanzando al momento. `PlayerInteractor` (apuntado), `PlayerMovement.AimHold`, `Interaction/ThrowAim.cs` y los shaders `GnoMore/ThrowArc` y `GnoMore/ThrowTarget`; el mismo menú crea sus materiales en Prefabs/Items/Lanzables. **Ajustes del lanzamiento (2026-12-16, código hecho, sin probar en Play):** un objeto lanzado que le da al campista bot ahora siempre se nota: se detiene asustado un momento mirando hacia quien lo lanzó, suelta lo ligero que llevaba, dice «¡Eh! ¿Quién me tiró eso?» y deja su trabajo para ir hasta ese punto (hasta 10 s); allí mira y vuelve a lo suyo, y si ve a un gnomo por el camino lo puede perseguir (`CampistaBot.HitByThrow`, `BotSituation.Alerted`, valores en el inspector del bot y en `AlertOverWork` de su cerebro). La lata no cambia. Los objetos para lanzar son 1,5 veces más grandes, hay dos tipos más (coco y mazorca) y 20 en el mapa (volver a correr el menú). Cargar cualquier objeto frena un poco al gnomo y no lo deja correr (`PlayerMovement._carrySpeedMultiplier`, 0,85; cargar entre dos o algo pesado sigue con su velocidad, más lenta). Un gnomo hecho piedra por la foto, atrapado, cargado o enjaulado por el campista suelta lo que llevaba (`Carryable.DropCaughtHolders`). Pendiente aparte: pasar el ingrediente fuera de la torre. **Estatua (2026-12-16, código hecho, sin probar en Play):** el disfraz de jardín vuelve a tener entrada: «Estatua» en la rueda de emotes (F, clic central o cruceta arriba) agacha al gnomo y, quieto 0,3 s, se vuelve adorno de cerámica (`GardenDisguise`, `PlayerMovement.StatueLatched`); la mirada del campista no lo elige como objetivo nuevo y el campista bot apenas lo nota (nada si está donde ya había un adorno). Moverse, saltar, E, cargar, una patada o la foto lo despiertan; en la rueda la opción pasa a «Despertar». Agachado en hierba alta también se esconde. **Lista de objetivo y flecha (2026-12-16, código hecho, sin probar en Play):** cada jugador ve su propio objetivo en tres sitios que siempre dicen lo mismo (`RepairHUD.Objectives.cs`): arriba, qué hacer ahora; arriba a la izquierda, la lista «Objetivo» con la meta del bando y la línea actual marcada con una flecha naranja; y en el mundo, la flecha con la distancia y el nombre del sitio. Campista: los cuatro pasos de la reparación (los hechos tachados). Gnomos: miel en el motor, piña en el escape y bocina, cada una con su estado (aún no, ¡ahora!, puesta), y al final lo que hace el campista. Orden del objetivo del gnomo: salir de la casa, abrir la madriguera si el nivel la tiene, plantar lo que lleva, rescatar a un compañero enjaulado, ir por el ingrediente más cercano de una trampa abierta (o hacer de base para la piña de otro), tocar la bocina y, si no queda nada, estorbar al campista. Los textos están en `Textos.txt` (claves `objetivo.*`, también en inglés y portugués).
5. **Fase 5 (probada en Play):** bots para las trampas. Gnomos (`GnomeBotBrain.Trap.cs`): plantan el cardo; la miel y la piña necesitan torre y las dejan a los humanos (probado: un bot junto a la colmena no alcanza el tarro). Un bot atascado suelta la trampa a los 40 s para que la coja otro. La partida entera con el campista bot llega a «CamperWins». Campista (`CampistaBot`): arregla escape y llanta, y mira cada sitio con trampa una vez (50 % de verla).
