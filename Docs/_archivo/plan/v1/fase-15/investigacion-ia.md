# Investigación: IA del bot campista (GnoMore Campers)

Documento local de investigación (2026-10-31). No toca código.

Convención de honestidad: **[LEÍDO]** = lo vi en una fuente que abrí o cuyo resumen devolvió la búsqueda; **[INFERIDO]** = conclusión mía para este juego; **[NO VERIFICADO]** = lo recuerdo o lo dicen fuentes secundarias, no pude abrir la fuente primaria. No hay citas textuales; todo está parafraseado.

---

## 1. Referentes

| Juego / autor | Qué aporta | Estado de la fuente |
| --- | --- | --- |
| Alien: Isolation (Creative Assembly) | Dos cerebros: director (macro) y alien (micro). Medidor de «menace». | [LEÍDO] [The Perfect Organism: The AI of Alien: Isolation](https://www.gamedeveloper.com/design/the-perfect-organism-the-ai-of-alien-isolation) y [Revisiting the AI of Alien: Isolation](https://www.gamedeveloper.com/design/revisiting-the-ai-of-alien-isolation) (Tommy Thompson, 2020) |
| Left 4 Dead (Mike Booth, Valve) | AI Director que modula intensidad en ciclos de tensión y relajación. | [NO VERIFICADO]. No pude abrir el PDF de Booth; la terminología «Relax / Build Up / Peak» viene de una guía de fans. Slides de Valve: [GDC2009 Replayable Cooperative Game Design](https://cdn.fastly.steamstatic.com/apps/valve/2009/GDC2009_ReplayableCooperativeGameDesign_Left4Dead.pdf) (existe, no leída). Un artículo de terceros dice que su propio sistema de intensidad está «muy inspirado» en el director de L4D: [Using Intensity to Drive Player Engagement](https://www.gamedeveloper.com/design/using-intensity-to-drive-player-engagement) |
| F.E.A.R. (Jeff Orkin) | GOAP: una FSM de 3 estados (Goto, Animate, UseSmartObject) y un planificador A* que encadena acciones con precondiciones y efectos. | [LEÍDO] solo a través de resúmenes de búsqueda; el PDF no era legible. Fuente: [Three States and a Plan (GDC Vault)](https://gdcvault.com/play/1013459/Three-States-and-a-Plan), [PDF](https://pages.cs.wisc.edu/~dyer/cs540/handouts/gdc2006_orkin_jeff_fear.pdf) |
| Halo 2 (Damian Isla) | Árboles de comportamiento: jerarquía de prioridades, «impulsos» para condiciones de disparo alternativas. | [NO VERIFICADO] solo por resúmenes de terceros (profundidad máxima 4, lista priorizada). Charla «Handling Complexity in the Halo 2 AI», GDC 2005. |
| Dave Mark (IAUS, utility AI) | Cada comportamiento se puntúa con consideraciones y curvas de respuesta; gana el de mayor puntuación. Data-driven. | [LEÍDO] parcial: [gameai.com/iaus](https://gameai.com/iaus.php) (descripción general, sin detalle de curvas); [GDC Vault «Architecture Tricks» 2013](https://www.gdcvault.com/play/1018040/Architecture-Tricks-Managing-Behaviors) (solo resumen, tras login). Detalles de curvas y momentum: conocimiento general, no leído aquí. |
| Splinter Cell: Blacklist (Martin Walsh, GDC 2014) | Percepción: varios conos de visión, detección acumulativa, sonido medido por «chokepoints», memoria de estados de objetos (luces, puertas), barks por niveles; meta de «plausible» antes que «listo». | [LEÍDO] vía el artículo [Bringing Balance to Stealth AI in Splinter Cell: Blacklist](https://gamedeveloper.com/design/bringing-balance-to-stealth-ai-in-splinter-cell-blacklist); charla: [GDC Vault](https://www.gdcvault.com/play/1020436/Modeling-AI-Perception-and-Awareness) |
| Thief | Estados de alerta graduales (inactivo, sospecha vaga, alerta) con descenso gradual si se pierde al jugador; murmullos y barks. | [LEÍDO] solo fuentes secundarias (retrospectivas y fan wikis). Sin fuente primaria. |
| Hitman | Disfraces con «enforcers» que los atraviesan, trespass, medidor de sospecha visible. | [LEÍDO] solo fuentes secundarias ([Wikipedia Hitman 3](https://en.wikipedia.org/wiki/Hitman_3)). Sin postmortem primario encontrado. |
| Untitled Goose Game (House House) | Aldeanos con visión muy limitada y estados discretos; ver qué falta o qué hizo el ganso; reacciones pensadas para que sean graciosas; pensamientos visibles sobre la cabeza. | [LEÍDO] entrevista: [Road to the IGF](https://www.gamedeveloper.com/game-platforms/road-to-the-igf-house-house-s-i-untitled-goose-game-i-); reseñas para el resto. Sin charla técnica. |
| The Sims / Dave Mark | Utility AI por necesidades con curvas. | [INFERIDO] por el resumen de utility AI; sin fuente leída aquí. |
| Granny / Dead by Daylight | No investigué fuentes; no aportan nada que justifique citarlas. | No usado |

### Hechos concretos leídos de Alien: Isolation (los más útiles)

- El director **siempre sabe dónde está el jugador**, pero **nunca le da la posición exacta al alien**: le da un área general («migas de pan»), y el alien debe buscar por sus sentidos. [LEÍDO]
- El medidor de menace sube por **cercanía, línea de visión y alcanzabilidad rápida**; no sube por atacar. Al llegar al pico, el director **retira al alien** (zonas contiguas o conductos). Hay parámetros: tiempo de pico, enfriamiento, número máximo de picos por secuencia. [LEÍDO]
- Los sensores tienen **decaimiento**: el alien olvida. Detección acumulativa por tiempo en el cono; la linterna dispara detección casi inmediata. [LEÍDO]
- Búsqueda: visita puntos cercanos en **orden subóptimo** (a veces retrocede) y eso lo hace parecer incierto; puntos de «búsqueda» (se mueve) y de «observación» (se queda quieto mirando). Las búsquedas repetidas **reducen su radio** y evitan pisar el punto exacto (forma de dona). Los diseñadores pueden marcar zonas que el alien nunca mira, para evitar detecciones injustas. [LEÍDO]
- Dificultad: novato reduce visión y respuesta al sonido de movimiento en más de un tercio; dificultad alta reduce el tiempo «backstage» y alarga los picos de menace. Existen al menos 12 configuraciones del alien. [LEÍDO]
- Los desbloqueos de comportamiento **nunca dependen de las muertes del jugador**, para no castigar con una regla invisible. [LEÍDO]
- Cerebro del alien: árbol de comportamiento (la fuente dice «más de 100 nodos» en un artículo y «36 ramas en la raíz» en otro; las cifras no coinciden, no las uso). Director: un sistema de utilidad/trabajos con prioridad que decide si el alien termina, mezcla o interrumpe su acción. [LEÍDO]

---

## 2. Comparación de arquitecturas para este caso

| Opción | Pros | Contras en este juego | Depurable por 1 dev |
| --- | --- | --- | --- |
| **FSM plana** | Predecible, fácil de ver. | Con ~12 estados y transiciones cruzadas explota; difícil mezclar «cocinar» con «sospechar». | Alta al inicio, baja al crecer |
| **Árbol de comportamiento (BT)** | Prioridades claras, subárboles reutilizables, ya se vio en Halo y en el alien. | La prioridad es fija; «cuándo dejar de cocinar para perseguir» obliga a muchos decoradores. Se vuelve espagueti si hace todo. | Media-alta (con visor de nodos) |
| **GOAP** | Plan emergente, reacciona al mundo. | El plan de cocina es lineal (leños, fósforos, salchicha, comer); planificar es sobreingeniería. F.E.A.R. lo usó con pocos estados de ejecución, pero su mayor ventaja era autoría de muchas acciones combinables, que aquí no hay. Planificar con A* en cada tick en el master cuesta CPU y es difícil de depurar. | Baja |
| **Utility AI** | Mezcla objetivos que compiten (hambre de salchicha vs. rescatar gnomo vs. investigar estatua); fácil de afinar con curvas; comportamiento «plausible» sin guionizar. | Puede oscilar (flip-flop) sin histéresis; con muchas consideraciones es difícil predecir. [Secundario] La mitigación habitual es acotarla y combinarla con una FSM para fases gruesas. | Media (si se registra cada puntuación) |

### Recomendación [INFERIDO]: híbrido en capas, con cada técnica donde es fuerte

```
CAPA 1  Director (ritmo)      -> modula parámetros, no controla al bot
CAPA 2  Selector de Objetivos -> Utility AI con histéresis (qué quiero hacer ahora)
CAPA 3  Vigilancia            -> Percepción + SuspicionTracker por gnomo (FSM pequeña por contacto)
CAPA 4  Ejecutores            -> cada objetivo es un script lineal / mini-BT (cocinar, perseguir, investigar, cargar a jaula)
CAPA 5  Locomoción/Acciones   -> el MISMO control del Camper (CharacterController, NavMesh solo para ruta)
```

Por qué:

1. **Objetivos con utility AI** porque la pregunta «qué hago ahora» es una competencia entre necesidades con peso cambiante (progreso de la comida, amenaza de travesuras, gnomos paralizados esperando rescate).
2. **Ejecutores como scripts/BT pequeños** porque cocinar es una secuencia con reintentos; ahí la utilidad no aporta y un BT lineal se lee como código.
3. **Sospecha como FSM por gnomo** porque necesita estados discretos legibles para el jugador (el patrón de Thief, Goose Game y Blacklist: pocos estados claros que se comunican con barks y animación).
4. **Director delgado** (inspirado en Alien: Isolation y L4D) porque el bot por sí solo se convierte en «una sola cosa»: o ignora a los gnomos o los persigue siempre. El director sube/baja la presión.
5. Depuración: un único overlay con tabla de puntuaciones de objetivos + lista de contactos con su sospecha + estado del ejecutor. Sin eso, no se afina.

No se recomienda GOAP ahora. Si más adelante el bot tiene muchas acciones combinables (usar objetos nuevos), se puede añadir un planificador solo dentro del ejecutor de «cocinar».

---

## 3. Componentes concretos

Todos bajo `BetterTogether.Bot` (namespace propuesto).

### 3.1 `BotBrain` (orquestador, un `NetworkBehaviour`, vive en el mismo prefab que el Camper bot)
Corre solo con `HasStateAuthority` en `FixedUpdateNetwork`. Cada **0,2 s** (no cada tick) reevalúa objetivos; cada tick ejecuta el ejecutor activo. Produce una `BotInput` (move, look, acciones) que alimenta el control del Camper por la misma ruta que un jugador.

### 3.2 `BotDirector` (ritmo)
Mantiene `Pressure` 0..1 y una fase: **Cocina → Alerta → Persecución → Recuperación** (inspirado en el medidor de menace de Alien: Isolation, [INFERIDO] para valores).

- Sube por: travesuras completadas recientemente, gnomos vistos cerca de la fogata, tiempo sin progreso en la comida.
- Baja por: gnomo capturado, ausencia de contacto, tiempo.
- Efecto: ajusta **pesos** del selector (no los salta) y el **alcance de visión/oído** dentro de un rango pequeño. En fase Recuperación, el bot **tiene que** volver a lo suyo un mínimo de tiempo (ventana para que los gnomos respiren). Esto cumple «ventanas para reaccionar».
- No da al bot posiciones exactas. Solo puede pasarle una **zona** (como las migas de pan de Alien: Isolation): «hubo travesura en el cuadrante NE», y el bot lo oye como pista (ver 4.3).

### 3.3 `GoalSelector` (utility AI)
Objetivos iniciales:

| Objetivo | Cuándo es atractivo |
| --- | --- |
| `Cook` | Siempre base alta; sube cuando falta poco para ganar (más leños = más ganas). |
| `Investigate` | Sube con sospecha acumulada en cualquier estatua/zona. |
| `Chase` | Sube cuando hay gnomo visto y alcanzable para paralizar. |
| `Carry` | Sube cuando hay gnomo paralizado cercano; domina si hay otro gnomo cerca intentando rescatarlo. |
| `DefendFire` | Sube cuando hay gnomo cerca de la fogata/leños/salchicha. |
| `Eat` | Muy alto si la salchicha está lista y no hay gnomos a menos de X (una burla de bomba de agua lo apaga). |
| `Recover` | Tras mojarse o bailar-burla: el bot reacciona, se sacude, mira alrededor. Gracioso. |
| `Idle/Wander` | Fallback bajo; patrulla de puntos de observación. |

Reglas de selección:
- Puntuación = peso base × producto de curvas por consideración (distancia, progreso, sospecha, presión del director, estado de cooldown propio). [INFERIDO] a partir de IAUS (gameai.com).
- **Histéresis/momentum:** el objetivo actual recibe un bonus de **+0,15** y no se cambia a menos que el nuevo supere al actual por **0,10** durante **0,5 s**. Cada objetivo tiene un tiempo mínimo de permanencia (por ejemplo `Chase` 2 s, `Cook` subtarea completa). Evita oscilación.
- **Cooldown por objetivo** y **penalización por repetición** (`-0,05` por ejecución consecutiva, se recupera) para evitar que haga una sola cosa.
- Todas las puntuaciones se escriben en un buffer de depuración (sin asignaciones por frame: array fijo).

### 3.4 `BotPerception` (sentidos con memoria)
- **Visión:** dos conos (largo-estrecho y corto-ancho) más un círculo cercano de «presencia». Detección **acumulativa**: ganancia por segundo según distancia, ángulo, si el gnomo se mueve y si es el campista que ve. Un solo raycast de línea de visión a cabeza y a pecho del gnomo (no a todos los huesos; para este juego no se justifica).
- **Oído:** eventos con radio y prioridad: pasos al correr, travesuras (cada una emite un «ruido» con su radio), bomba de agua, baile (burla), rescate. Distancia por ruta de NavMesh o aproximada (inspirado en Blacklist, [LEÍDO]).
- **Memoria:** lista fija (máx. 8 contactos): `{gnomeId, lastKnownPos, lastSeenTime, suspicion, status}`; decae. Sin LINQ.
- Los sentidos **no** leen directamente `IsStatue` ni ningún flag de disfraz del gnomo (ver 4.2).

### 3.5 `SuspicionTracker` (FSM por contacto, ver §4)
### 3.6 `BotExecutors`
`CookExecutor` (subestados: Wood x5 → Matches → Light → Sausage → Eat, con reintento), `InvestigateExecutor`, `ChaseExecutor`, `CarryExecutor`, `RecoverExecutor`. Cada uno es una mini-secuencia con timeout propio (anti-atasco).
### 3.7 `BotBarks` / `BotTelegraph` (expresión; ver 4.5)
### 3.8 `BotDebugOverlay` (gizmos y OnGUI en editor/development)

---

## 4. Percepción y sospecha

### 4.1 Medidor de sospecha por estados (inspirado en Thief / Blacklist / Hitman; los estados concretos son [INFERIDO])

| Estado | Rango de sospecha | Qué hace el bot | Telegráfico al jugador |
| --- | --- | --- | --- |
| `Unaware` | 0 – 0,25 | Sigue con su objetivo. | Normal. |
| `Curious` | 0,25 – 0,6 | Gira la cabeza, aminora, frunce el ceño. Aún cocina. | Signo «?» pequeño, orejas hacia el estímulo. |
| `Suspicious` | 0,6 – 1,0 | Deja el objetivo si `Investigate` gana; se acerca despacio a 3 m. | «?» grande, murmullo («qué raro…»), mirada fija. |
| `Confirmed` | 1,0 | Persigue/paraliza. | «!» y grito, cámara clic. |
| `Searching` | decae desde 1,0 | Tras perder al gnomo: va a última posición, hace donut de búsqueda. | Rascar cabeza, mirar a los lados. |

- Subida: `dS/dt = base × f(distancia) × f(ángulo) × f(sigilo del gnomo) × f(novedad)`.
- Bajada: decae **0,08/s** sin estímulo. Pasa de `Confirmed` a `Searching` y de ahí desciende por niveles (como Thief, [LEÍDO] secundario), no salta a normal.
- Histéresis en los umbrales (sube a 0,6, baja a 0,5) para que no parpadee el signo.
- **Nunca** pasa de `Unaware` a `Confirmed` sin pasar por `Curious` el tiempo mínimo (**0,6 s**), salvo contacto físico (ventana de reacción justa).

### 4.2 Disfraz de estatua sin trampa
Idea central [INFERIDO]: el bot **no consulta** el flag de disfraz. Aprende de **lo que un jugador humano también podría notar**:

1. **Registro de estatuas conocidas:** el bot tiene (o construye al inicio) la lista de estatuas de nivel con posición y orientación; igual que un jugador las memoriza. Una «estatua» en un sitio sin registro, o que **no estaba en la última pasada** (memoria de estados, patrón de Blacklist con luces y puertas, [LEÍDO]), gana **novedad** y sube sospecha. Estatuas falsas dejadas por los gnomos se registran como conocidas tras primer escaneo (el truco de las falsas funciona: confunden al bot igual que a un humano).
2. **Tells observables:** movimiento al agacharse, posición agachada vs. pose de estatua real, animación de transición, ruido de agacharse. Tienen que existir también para el humano.
3. **Observación activa:** a distancia corta (<4 m) y tiempo (>1,2 s de mirada) puede hacer una «prueba de golpecito» (se acerca y la empuja o pita), que tiene un coste (se queda quieto, vulnerable a ser engañado y se ve gracioso).
4. **Estatua explosiva:** el bot no sabe cuál es; si investiga una novedosa, tiene riesgo real. Se puede dar al bot una **aversión** pequeña (peso `-0,1` en `Investigate` para estatuas novedosas con otra estatua cerca) en vez de omnisciencia.
5. **Ruido de decisión:** pequeño ruido gaussiano en la puntuación de sospecha (±0,05) para que no sea mecánico ni explotable sin falla.

### 4.3 Hacer que parezca listo sin ser injusto
- **Plausible antes que listo** (principio expresado por Martin Walsh sobre Blacklist, [LEÍDO] vía Thompson): predecible para que el jugador aprenda, con variación para que no se vuelva aburrido.
- Pistas de zona del director (migas de pan) en vez de coordenadas.
- Búsqueda subóptima y retrocesos (Alien: Isolation, [LEÍDO]).
- Sin teletransporte ni lectura de datos privados de gnomos. Los mismos límites que un jugador.
- Un 10% de «errores» graciosos programados: se equivoca de estatua, corre al sitio equivocado, se pasa de largo.

### 4.4 Qué es prioritario cerca de gnomos (orden de decisión)
1. Gnomo rescatando a otro en la jaula → alta prioridad (`Carry`/`Chase` hacia la jaula).
2. Gnomo cerca de la fogata o la salchicha → `DefendFire`.
3. Gnomo `Confirmed` en rango de la cámara → `Chase` (paralizar).
4. Estatua `Suspicious` → `Investigate`.
5. Travesura en curso detectada por oído → `Investigate` en la zona.
6. Resto → `Cook`.
(Esto es la tabla de pesos inicial, no un orden fijo; los pesos reales viven en `[SerializeField]`.)

### 4.5 Expresar el estado al jugador (Walsh: barks, animaciones y conversaciones para que se entienda qué percibe el NPC, [LEÍDO]; Goose Game: pensamientos sobre la cabeza, [LEÍDO] en reseñas)
- Icono sobre la cabeza del zorro (`?`, `!`, fogata, salchicha) con tween (PrimeTween).
- Barks cortos en español, reutilizando `SoundCue` + `AudioManager`.
- Animaciones: giro de cuello, olfateo, orejas, rascarse. Reacciones exageradas tipo dibujos (la salchicha mojada, la caída tras la bomba de agua).
- Medidor de sospecha opcional por contacto (barra fina sobre el gnomo sospechoso) solo en dificultades bajas.

---

## 5. Equilibrio y dificultad

- **Ventanas de reacción** (mínimos, tunables): 0,6 s de `Curious` antes de `Confirmed`; 1,0 s tras ser mojado; 1,5 s de ceguera tras bomba; al cargar un gnomo, ralentización de 20%.
- **Anti-bucle:** timeout por ejecutor (por ejemplo 12 s sin progreso → marca el objetivo como «bloqueado» 8 s y elige otro); un **watchdog** global: si el progreso de comida no avanza en 45 s, el director aumenta el peso de `Cook` y reduce `Investigate`.
- **Anti-obsesión:** `Chase` tiene perseverancia máxima (6 s sin visión) y luego pasa a `Searching`.
- **Anti-spam:** el bot no vuelve a investigar la misma estatua durante 20 s tras comprobarla.
- **Dificultad (3 niveles)** [INFERIDO], en línea con cómo Alien: Isolation varía alcance de sentidos, backstage y duración de los picos [LEÍDO]:

| Parámetro | Fácil | Normal | Difícil |
| --- | --- | --- | --- |
| Alcance de visión (m) | 9 | 12 | 15 |
| Velocidad de subida de sospecha | ×0,7 | ×1,0 | ×1,3 |
| Decaimiento de sospecha (1/s) | 0,12 | 0,08 | 0,05 |
| Radio de oído de pasos corriendo (m) | 6 | 9 | 12 |
| Tiempo mínimo de Recuperación (s) | 12 | 8 | 5 |
| Ruido de errores graciosos | 15% | 10% | 5% |

- Los desbloqueos de comportamiento no deben depender de las muertes del jugador (regla de Alien: Isolation, [LEÍDO]); si se usa dificultad adaptativa, que sea por tiempo de partida, visible y documentada.

---

## 6. Multijugador (Fusion 2, Shared)

Reglas de la guía del repo aplicadas [INFERIDO]:

- **El bot es un `NetworkObject` con State Authority en el master client** (`MasterClientObject`). `BotBrain` simula **solo** con `HasStateAuthority` en `FixedUpdateNetwork`. Los demás peers solo presentan (animación, iconos, audio) en `Render`.
- **Acciones sobre objetos ajenos**: paralizar a un gnomo, cargarlo, tocar una estatua: **RPC a la `StateAuthority`** del objeto afectado con `NetworkBehaviourId`, validado con el mismo predicado `CanX(...)` (patrón espejo ya usado).
- **Estado replicado mínimo** (nada que cambie cada tick):
  - `Goal` (byte), `SuspicionState` del contacto principal (byte), `TargetId` (id), `Pressure` cuantizada a byte, `Phase` (byte), y un `TickTimer` para fases.
  - Todo lo demás (puntuaciones, memoria, rutas) es **local del master**.
  - Los iconos y barks de otros peers salen de cambios en esos campos (`OnChangedRender`), sin RPC de presentación, salvo eventos sin estado (grito de «!»).
- **Cuando el master cambia (migración):** el nuevo master recibe la autoridad del bot, **reconstruye** el estado desde lo replicado (`Goal`, `Phase`, `Pressure`) y su memoria local arranca vacía. Para que no se note como un salto, entra en `Recover` durante ~1,5 s (el bot «se rasca la cabeza») y repasa. Se recalcula el estado kinemático del Rigidbody si lo hubiera (regla 5). La pérdida de memoria es aceptable y justa.
- **Late joiner:** ve el bot con los campos replicados ya actuales; nada depende de eventos pasados (cumple regla 6). Los iconos se derivan del estado, no de un RPC perdido.
- **Jugador se va a mitad de partida:** si es un gnomo que estaba en la memoria del bot, el contacto se invalida con comprobación de `Object.IsValid`/id vivo; si era el master, aplica el caso de migración. Si el campista humano se va, el bot puede ocupar su puesto (`CampBot` activo) o puede mantenerse inactivo según diseño. [Decisión abierta].
- **Quién ve qué:** los gnomos son simulados por sus dueños; el bot consume su estado replicado (posición, si está agachado, etc.). Atención a la regla 4 (límite del patrón): cualquier decisión que depende de un valor derivado del tick local y que afecte a otro peer debe llevar un bool/evento replicado por quien lo decide. El «quedarse paralizado» de un gnomo lo decide la autoridad del gnomo tras un RPC del bot, no el bot.
- **Presupuesto de rendimiento:** `GoalSelector` cada 0,2 s, percepción de gnomos cada 0,1 s con raycasts acotados; buffers fijos; sin LINQ ni `new` por frame (regla 7). Un solo bot, no hay problema de escala.
- **Determinismo:** no es necesario (la simulación es del master). Evita usar `Random` global sin semilla en las decisiones si luego quieres reproducir partidas con la semilla del log.

---

## 7. Valores iniciales (todo en `[SerializeField]` con tooltip)

```
Reevaluación de objetivos: 0.2 s
Bonus de momentum objetivo actual: 0.15
Margen para cambiar de objetivo: 0.10 durante 0.5 s
Permanencia mínima: Chase 2 s, Investigate 3 s, Carry hasta jaula, Cook por subtarea
Cooldown Investigate misma estatua: 20 s
Penalización por repetición: -0.05 por ejecución, recupera 0.02/s

Visión (Normal): largo 12 m / 40°, corto 4 m / 120°, presencia 1.5 m
Sospecha: base 0.35/s a 4 m, cae con la distancia; ×1.5 si se mueve; ×0.5 si está agachado quieto
Novedad de estatua: +0.25 inmediata, +0.15/s si hay línea de visión <6 m
Umbrales: Curious 0.25, Suspicious 0.6, Confirmed 1.0; histéresis 0.1
Decaimiento: 0.08/s; Searching dura 8 s con donut de 3 m
Mínimo Curious antes de Confirmed: 0.6 s

Oído: pasos corriendo 9 m, agachado 3 m, travesura 12–20 m según tipo, bomba 15 m, baile 10 m
Memoria: 8 contactos, olvido total a 25 s sin estímulo

Director: Pressure sube 0.12 por travesura, 0.05/s con gnomo cerca de la fogata; baja 0.04/s
  Alerta >0.4, Persecución >0.7; Recuperación mínima 8 s (Normal)
  Máximo 2 Persecuciones seguidas antes de Recuperación forzada

Anti-atasco: timeout ejecutor 12 s, bloqueo de objetivo 8 s, watchdog de progreso 45 s
Migración de master: 1.5 s de Recover
```

Son valores iniciales de partida, no medidos; afinar con el overlay.

---

## 8. Lista de pruebas

**Unitarias (Test Framework, modo edit):**
1. `GoalSelector`: con entradas fijas elige el objetivo esperado; con puntuaciones casi iguales **no oscila** (momentum).
2. `SuspicionTracker`: sube/baja, histéresis, nunca salta de `Unaware` a `Confirmed` sin el tiempo mínimo de `Curious`.
3. Memoria: capacidad fija, olvido, sin asignaciones (medir con Profiler).

**Escena de prueba (V2, Multiplayer Play Mode, 1 editor + 3 virtuales):**
4. Cocinar sin gnomos: el bot completa los 5 leños, fósforos, salchicha y gana en tiempo razonable.
5. Un gnomo corre cerca: el bot reacciona (`Curious` → `Suspicious`) y se nota en pantalla.
6. Estatua nueva en zona conocida: el bot sospecha y la investiga; una estatua de nivel conocida se ignora.
7. Estatua falsa: se engaña al menos algunas veces; estatua explosiva: lo alcanza el efecto.
8. Gnomo agachado quieto a 10 m: el bot **no** lo detecta; a 2 m con movimiento previo, sí.
9. Varias travesuras seguidas: sube `Pressure`, entra `Recover`, deja a los gnomos respirar (ventana medible).
10. Gnomo capturado y rescate: el bot no abandona la jaula sin razón, y no se queda para siempre.
11. Anti-atasco: bloquear el camino con un obstáculo; el bot cambia de objetivo sin quedarse parado.
12. **Migración de master:** matar el master mid-partida; el bot sigue con estado coherente y la animación no salta.
13. **Late joiner:** unirse a mitad; ve el icono y el estado correctos.
14. **Salida de jugador** que el bot estaba persiguiendo: sin NullRef, pasa a `Searching`.
15. Rendimiento: FPS y bytes/s con `PerfProbe`; tiempo del cerebro por tick < 0,3 ms.
16. Dificultad: los tres niveles se sienten distintos (sesión de playtest con las 3 tablas de §5).
17. Diversión: el 80% de las reacciones graciosas se notan (barks, iconos); registrar con 5 playtesters. Mínimo 2 iteraciones de playtest (regla de tarjetas `game feel`).

**Auditoría estática (V1):** `_isSpawned` en `BotBrain`, nada escrito `[Networked]` en `Update`, sin asignaciones por frame, capas/máscaras de los raycasts de percepción (excluir al propio bot, incluir terreno y obstáculos).

---

## 9. Riesgos

| Riesgo | Mitigación |
| --- | --- |
| El bot se siente tramposo (sabe quién es estatua) | Percepción sin flags de disfraz; novedad+tells; registro de estatuas; pruebas 6–8 |
| Oscilación entre objetivos | Momentum, permanencia mínima, margen de cambio, pruebas 1 |
| Bot demasiado fuerte y no gracioso | Ventanas de reacción, errores graciosos 10%, telegráficos exagerados, director con Recuperación forzada |
| Bot demasiado tonto | Sospecha acumulativa, memoria, pistas de zona del director |
| Una sola conducta (siempre cocina o siempre persigue) | Penalización por repetición, watchdog de progreso, director |
| Difícil de depurar | Overlay con puntuaciones, contactos y ejecutor desde el primer día; registro de decisiones en buffer circular |
| Utility AI crece con demasiadas consideraciones | Máximo 5 consideraciones por objetivo; si una no cambia nada, se elimina |
| Master migra y el bot hace un salto raro | Estado mínimo replicado, `Recover` de 1,5 s, prueba 12 |
| Coste de red | Solo 5 campos pequeños replicados, nada por tick |
| Raycasts de visión caros o atravesando huecos de conejo/estatuas | Raycast acotado cada 0,1 s, buffers NonAlloc, capas correctas; huecos de conejo bloquean visión por diseño |
| Un campista humano también juega (modo mixto) | Decisión abierta: el bot es solo para huecos; si hay humano, el bot no se activa. Requiere decisión de diseño |
| Hay fuentes primarias no leídas (L4D, Halo, Thief, Hitman, Goose, Orkin) | Las partes que dependen de ellas están marcadas; no se han tomado números de esas fuentes |

---

## 10. Fuentes leídas o consultadas

- [The Perfect Organism: The AI of Alien: Isolation](https://www.gamedeveloper.com/design/the-perfect-organism-the-ai-of-alien-isolation)
- [Revisiting the AI of Alien: Isolation](https://www.gamedeveloper.com/design/revisiting-the-ai-of-alien-isolation)
- [Bringing Balance to Stealth AI in Splinter Cell: Blacklist](https://gamedeveloper.com/design/bringing-balance-to-stealth-ai-in-splinter-cell-blacklist)
- [Modeling AI Perception and Awareness (GDC Vault, Blacklist)](https://www.gdcvault.com/play/1020436/Modeling-AI-Perception-and-Awareness)
- [Three States and a Plan: The AI of F.E.A.R. (GDC Vault)](https://gdcvault.com/play/1013459/Three-States-and-a-Plan)
- [Architecture Tricks: Managing Behaviors (GDC Vault)](https://www.gdcvault.com/play/1018040/Architecture-Tricks-Managing-Behaviors)
- [Infinite Axis Utility System (gameai.com)](https://gameai.com/iaus.php)
- [Left 4 Dead GDC 2009 (Valve)](https://cdn.fastly.steamstatic.com/apps/valve/2009/GDC2009_ReplayableCooperativeGameDesign_Left4Dead.pdf)
- [Using Intensity to Drive Player Engagement](https://www.gamedeveloper.com/design/using-intensity-to-drive-player-engagement)
- [Road to the IGF: Untitled Goose Game](https://www.gamedeveloper.com/game-platforms/road-to-the-igf-house-house-s-i-untitled-goose-game-i-)
- [Hitman 3 (Wikipedia)](https://en.wikipedia.org/wiki/Hitman_3)
