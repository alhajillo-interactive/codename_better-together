# Fase 12: investigación de game design para repensar GnoMore Campers

Fecha: 2026-10-31. Autor: agente investigador (a debatir con el orquestador).

## 0. Cómo leer este documento

Cada afirmación lleva una etiqueta de fiabilidad:

- **[L]** leí la página completa o su extracto útil con WebFetch.
- **[B]** solo vi el resumen del buscador (el titular o un fragmento). Es evidencia más débil.
- **[INF]** inferencia mía, no un dato de la fuente.

Límites honestos: no encontré charlas GDC completas sobre Big Walk ni sobre DbD (la sesión «Object of Obsession» de GDC 2018 existe en GDC Vault, pero está tras membresía, [B]). Reddit casi no apareció en el buscador; la voz de jugadores viene de Steam Community y de los foros oficiales de Behaviour. Para Prop Hunt solo hay material SEO flojo y lo trato como anecdótico. No cito nada textual que no haya visto.

---

## 1. Referentes

### 1.1 Big Walk (House House / Panic)

El título exacto es **Big Walk** (en las fuentes aparece como «big walk», sin «A»). Lo desarrolla House House (Untitled Goose Game) y lo publica Panic; salió el 4 de agosto de 2026 para PC, Mac, PS5 y Switch 2. Es un aventura cooperativa en un mundo abierto basado en el Wilsons Promontory, para 2 a 12 jugadores. [L: [nota de prensa](https://www.gamedeveloper.com/press-release/it-s-time-for-a-big-walk-out-now-on-pc-mac-ps5-and-nintendo-switch-2)]

**Qué funciona**
- Voz de proximidad como sistema de juego, no como extra: la voz se atenúa con la distancia, hace eco en pasillos, se amortigua tras paredes y crepita por walkie-talkie. [L: nota de prensa]
- Herramientas de comunicación como objetos con valor propio: walkie-talkies, punteros láser, binoculares, megáfonos, bengalas, pizarras, cencerros, gestos (señalar, saludar). El chat de texto sigue las mismas reglas de distancia y paredes. [L: nota de prensa, [guía de player.one](https://www.player.one/big-walk-multiplayer-guide-crossplay-player-limits-voice-chat-explained-163936)]
- Los puzles se construyen alrededor de la restricción comunicativa: habitaciones insonorizadas que obligan a coordinarse sin voz; el grupo del crítico desarrolló una jerga propia. [L: [Game Informer](https://gameinformer.com/review/big-walk/a-walk-to-remember)]
- Objetivos concretos y legibles: pequeñas «calabazas» rojas que se colocan resolviendo puzles ambientales, y cada una desbloquea una forma nueva de moverse por la isla. [L: Game Informer]
- Los tiempos muertos producen buenos momentos: el crítico dice que sintieron «un viaje real juntos». [L: Game Informer]
- Los puzles se describen como creativos (un jugador pulsa un botón para otro; una contraseña repartida entre varios) y el juego invita a hacer bromas entre amigos. [L: [Gamers Heroes](https://www.gamersheroes.com/honest-game-reviews/big-walk-review/)]
- Waxy cuenta que la idea nació de la distancia de los confinamientos y que la voz de proximidad «reconecta» de forma natural; lo sitúa en el linaje de Lethal Company, PEAK y R.E.P.O. [L: [Waxy](https://waxy.org/2026/06/big-walk-and-the-magic-of-proximity-chat/)]
- Postura de diseño explícita: el estudio dice que considera parte importante del diseño que solo oigas a quien está cerca, y respondió a las quejas de volumen sin renunciar a eso. [B: titular de [PC Gamer](https://www.pcgamer.com/games/puzzle/big-walk-patch-addresses-voice-volume-complaints-with-restraint-we-consider-it-an-important-part-of-the-games-design-that-you-can-only-hear-players-who-are-close-to-you/); el cuerpo no cargó]
- Recepción crítica muy alta (alrededor de 93-94 en Metacritic según la prensa). [B]

**Qué falla según críticos y jugadores**
- Retroceder a pie y el ritmo: «el retroceso gratuito» cansa; el crítico de Gamers Heroes (75 %) cree que la mayoría se quemará con el retroceso y el sistema de voz. [L: Gamers Heroes]
- Voz de proximidad a veces demasiado baja con ciertos micrófonos (hubo parche). [B: resumen de búsqueda]
- Noche oscura frustrante, que alguna reseña ve como relleno. [B: Gamereactor vía buscador]
- Escalar y los salientes «caprichosos»; un solo objeto en mano al inicio limita herramientas creativas; la coop obligatoria hace que organizar una sesión sea «como una noche de juegos de mesa»; no hay modo solitario. [L: Game Informer, Gamers Heroes]

**Lección para nosotros [INF]:** House House no resolvió «comunicación» con un chat bonito, sino creando restricciones espaciales y verbos concretos (señalar, lanzar bengala, hablar por radio) para que los jugadores inventen sus propias jugadas. Eso es lo contrario de «esconde cosas en cualquier sitio».

### 1.2 Untitled Goose Game (House House)

**Qué funciona**
- Lista de tareas concreta por zona (robar un objeto, hacer que alguien haga algo), con una lista oculta opcional para una corona. Completar suficientes tareas desbloquea la siguiente zona. [L: [Wikipedia](https://en.wikipedia.org/wiki/Untitled_Goose_Game)]
- Las misiones con objetivo específico se inspiraron en Hitman; el estudio quitó la violencia para que las situaciones fueran chistes. [L: Wikipedia]
- Los NPC reaccionan al ganso (por ejemplo, ordenan lo que movió) y el objetivo no es esconderse sino ser notado sin ser atrapado. [L: Wikipedia]
- Del lado de los desarrolladores: una «gran lista de gags» a la que volvían cada vez que añadían contenido («Whenever it came time to add more things to the game, we'd go back to the list»), un foco por zona (por ejemplo enfrentar a dos bandos, como en Yojimbo), y acciones elegidas para que el control se sintiera «performativo», como un titiritero ante un público. [L: [Road to the IGF](https://www.gamedeveloper.com/game-platforms/road-to-the-igf-house-house-s-i-untitled-goose-game-i-)]

**Qué falla:** Game Informer lo vio repetitivo y corto; The Atlantic sostuvo que el diseño por tareas se sentía más como tareas domésticas que como travesura. [L: Wikipedia]

**Lección [INF]:** la travesura funciona cuando el objetivo es concreto y legible (el jugador sabe qué hacer y ve el resultado), y se vuelve tarea cuando es una lista a tachar. «Esconder cosas» en GnoMore falla en lo primero: no tiene objetivo concreto, ni público que reaccione, ni resultado visible.

### 1.3 Dead by Daylight, Friday the 13th, Evolve, Secret Neighbor, Witch It, Texas Chain Saw Massacre, Prop Hunt (asimetría 1 contra N)

**Dead by Daylight**
- El jugador que cuelga a un superviviente lo deja sin agencia: en el foro oficial, usuarios dicen que camping y tunneling «quitan» persecuciones, altruismo y generadores al superviviente cogido, lo dejan sin agencia real, y a menudo sale en unos dos minutos con muy poca recompensa. Tunneling: «tres supervivientes con solo generadores y uno solo con persecuciones». [L: [foro BHVR](https://forums.bhvr.com/dead-by-daylight/discussion/comment/3440081)]
- El otro lado también tiene argumento: los asesinos dicen que la velocidad de generadores y los supervivientes coordinados los empujan a ello, y que «el trabajo del asesino es matar». [L: foro BHVR]
- El mecanismo oficial es suave: no hay prohibición; solo se pierden algunos puntos por acampar sin que haya otros supervivientes cerca. El enganchado tarda unos 120 segundos en morir y casi no participa. El rescate arriesgado exige comunicación. [L: [mein-mmo](https://mein-mmo.de/en/dead-by-daylight-brings-the-perfect-solution-against-campers,862921)]
- El director del juego admite que equilibrar el poder del asesino frente a su estrés es «una lucha constante» y que el contenido creciente abruma a los novatos. [L: [entrevista mein-mmo](https://mein-mmo.de/en/interview-with-the-head-of-dead-by-daylight-we-were-quite-naive,902173)]
- Un análisis de diseño señala que contra jugadores nuevos el asesino es fuerte y los supervivientes expertos con perks lo tienen más fácil: la asimetría completa es difícil de afinar. [L: [Game Developer](https://www.gamedeveloper.com/design/the-never-ending-challenge-of-asymmetrical-design)]

**Friday the 13th: The Game**
- Los consejeros pueden escapar por varias vías; los objetivos secundarios aceleran el escape o permiten sobrevivir hasta que acabe el temporizador. Jason tiene habilidades limitadas en el tiempo (sentir cerca, teletransportarse). [L: [Wikipedia](https://en.wikipedia.org/wiki/Friday_the_13th:_The_Game)]
- Críticas: IGN habló de «juego desequilibrado y errores graves»; GameSpot, de poco contenido. [L: Wikipedia]
- Se cerró por un conflicto de licencias (servidores apagados el 31-12-2024). [B: [esports.gg](https://esports.gg/news/gaming/friday-the-13th-the-game-shuts-down-after-license-expiration)]
- Lección [INF]: el escape no depende de un único objeto; hay varias rutas hacia la victoria, así que un bloqueo no mata la partida.

**Evolve**
- El guionista Matt Colville dijo que el juego solo funciona bien con amigos, y que el 4v1 se eligió como gancho para vender el proyecto. [B: [Prima Games](https://primagames.com/news/evolve-failed-because-4v1-didnt-work-pricing-and-more); [PC Gamer](https://www.pcgamer.com/au/evolve-dev-says-4v1-caused-more-problems-than-we-ever-imagined) solo cargó el titular]
- Un análisis de 2015 afirma que con 25 personajes pero 4 de 5 roles de cazador, el rol de monstruo suele ser el menos deseado y que «cuando los personajes salen como quieres, el juego es magia». El mismo texto reconoce que no es una condena de la asimetría. [L: [Game Developer](https://www.gamedeveloper.com/design/why-evolve-is-dead)]
- Lección [INF]: el rol «solitario» necesita un fantasía de poder propia y rápida; si nadie lo quiere, el diseño está mal.

**Secret Neighbor**
- Los desarrolladores buscaron el bucle de Werewolf (rol oculto + voz) y dicen que en una playtest convencer al grupo de eliminar a un inocente fue lo que mostró que el bucle era especial. [L: [Xbox Wire](https://news.xbox.com/en-us/2019/10/24/social-horror-secret-neighbor-available-today-xbox-game-pass/)]
- Problema de equilibrio: tras 4-5 partidas los jugadores encontraban la ruta óptima de recolección, dejando al Vecino poco margen. Añadieron paredes aleatorias, más objetos para el Vecino y progresión por niveles. [L: Xbox Wire]
- Primeras impresiones: con los valores por defecto los niños «nunca ganaban» y el vecino atrapaba rápido a todos; las mejores partidas fueron con menos llaves. [L: [GameTyrant](https://gametyrant.com/news/secret-neighbor-first-impressions-a-fun-multiplayer-with-balancing-issues)]
- Lección [INF]: un objetivo de «recoger N objetos» pierde interés cuando se descubre la ruta óptima; y el equilibrio se rompe por el lado donde el objetivo es más frágil.

**Texas Chain Saw Massacre**
- Críticas de jugadores: objetivos repetitivos de la víctima (todos acaban en huir por puertas), mapas con muchos callejones sin salida, víctimas «como bots» sin cola solitaria. [L: [hilo de Steam](https://steamcommunity.com/app/1433140/discussions/0/3816291531976329466)]
- Camping a la salida: debatido; los desarrolladores vigilaron un posible cambio. [B: [Comicbook](https://comicbook.com/gaming/news/texas-chain-saw-massacre-tcm-potential-leatherface-camping-change/)]
- Una reseña elogia que no se pueda «secuestrar la partida» acampando en un armario. [B]

**Witch It / Prop Hunt**
- Lo que gusta: provocar a los cazadores con señuelos y bromas. [L: [hilo de Steam de Witch It](https://steamcommunity.com/app/559650/discussions/0/1770385542774509798)]
- Frustración: cazadores con habilidades muy fuertes hacen la cacería caótica; en Prop Hunt de GMod los escondidos son encontrados pronto y se frustran. [L/B: Steam; búsqueda SEO, evidencia débil]

**Lección transversal de este grupo [INF]:** en todos los juegos de persecución que perduran, el perseguido tiene verbos activos mientras es perseguido (correr, saltar vallas, estorbar, rescatar) y el perseguidor tiene una fantasía de poder inmediata. Los quejas se concentran donde un jugador queda sin agencia (enganchado, muerto, bloqueado) o donde una estrategia ganadora es repetible y sin respuesta (camping, tunneling, ruta óptima).

### 1.4 Cooperativos sociales recientes

**Lethal Company**
- Voz de proximidad limitada por defecto; los walkie-talkies amplían el alcance y los vuelven un objeto con valor. Al aparecer una amenaza, los grupos se dispersan y la voz convierte esos momentos en historias. [L: [Push to Talk](https://www.pushtotalk.gg/p/how-lethal-company-sold-10-million-copies)]
- El fallo está diseñado para ser gracioso: Zeekerss lo describe como «un juego sobre reírse de la muerte»; los jugadores hacen duelo de mentira y la tensión se reinicia con risas. [L: Push to Talk]
- Genera historias contables (máscara que posee a un jugador, borracho que lleva al equipo): «un sistema interactivo que genera historias». Un coautor de Innersloth defiende que un poco de imperfección ayuda. [L: Push to Talk]
- Un hilo de Steam muestra la otra cara: la penalización por morir (pierdes todo el botín) hace que jugar con pocos sea duro: «es como empezar con la mitad del equipo muerto». [L: [hilo de Steam](https://steamcommunity.com/app/1966720/discussions/0/3978428732561653054)]
- Que morir pronto sea aburrido aparece en otro hilo de Steam de nov-2023 que vi solo vía buscador. [B]

**PEAK**
- La cooperación es central; el humor viene de caídas y agotamiento; la voz de proximidad amplifica la comedia (el crítico disfruta oír cómo se apaga el grito de un amigo al caer). Cada día genera una montaña nueva. [L: [Game Informer](https://gameinformer.com/review/peak/a-brilliant-co-op-climbing-adventure)]
- Los amigos pueden revivir a un caído en el santuario de la cumbre, y envenenar a un compañero provoca venganza simpática. [L: Game Informer]
- Fallos citados: glitches que cuestan un objeto o a un compañero; el veneno de los compañeros a veces frustra. [L: Game Informer]

**Content Warning**
- Cortas partidas de tres días en el juego; hay que filmar monstruos para ganar visualizaciones, y se debe decidir entre seguir filmando o salir, lo que crea drama. La difusión vino también de ser gratuito el primer día y de los clips. [B: [Know Your Meme](https://knowyourmeme.com/memes/subcultures/content-warning-video-game), [Xbox Hub](https://www.thexboxhub.com/content-warning-goes-viral-on-xbox-and-play-anywhere/)]
- Observación [INF]: el objetivo (filmar) crea clips; el juego fabrica su propio contenido para compartir.

**R.E.P.O.**
- Fragilidad por física: golpear los objetos contra paredes, monstruos o jugadores reduce su valor. Los monstruos también son afectados por la física. [B: resumen de búsqueda; [Wikipedia](https://en.wikipedia.org/wiki/R.E.P.O.)]
- Lección [INF]: manipular objetos con cuidado bajo presión crea tensión cooperativa sin necesidad de reglas extra.

**Phasmophobia**
- El fantasma reacciona al volumen del micrófono: susurrar durante una caza es una táctica. [B: [Voicebot](https://voicebot.ai/?p=21407) y [Twinfinite](https://twinfinite.net/news/new-phasmophobia-update-lets-ghosts-listen-out-for-player-voices/)]
- Problema de muerte: en un hilo de Steam, jugadores dicen «morir pronto y esperar 20 minutos es muy aburrido» y que el «trello» de los desarrolladores quería encontrar algo que hacer para los muertos; hay debate entre dejar que interactúen y el riesgo de sabotaje. Propuestas intermedias: que su voz se oiga solo por la caja de espíritus o que tengan efectos limitados. [L: [hilo de Steam](https://steamcommunity.com/app/739630/discussions/0/4477100383815275188)]

**Among Us**
- Nació de un juego tipo Mafia y de «La Cosa»; las tareas se añadieron para evitar el deambular sin rumbo, y la versión original con crisis constante y sabotaje se cambió porque era «demasiado estresante» y no dejaba tiempo para detective. [L: [Nintendo](https://nintendo.com/whatsnew/among-us-dev-recounts-how-the-game-took-flight)]
- Lección [INF]: las tareas le dan a todos algo que hacer entre momentos sociales; la presión debe dejar espacio para hablar.

### 1.5 Caos físico y peleas entre amigos

- **Gang Beasts:** la física del ragdoll y el diseño de los personajes se decidieron juntos, desde el inicio; el equipo pretendía hacer un clon de Final Fight y el humor surgió de ahí. [B: [bit-tech](https://bit-tech.net/reviews/gaming/pc/interview-gang-beasts/1/), MCV]. Críticas: contra desconocidos por internet la frustración integrada supera la comedia. [B: reseñas]
- **Party Animals:** se considera una versión más refinada, más basada en habilidad y con más modos, aunque con irregularidades entre modos. [B: [Gfinity](https://www.gfinityesports.com/article/party-animals-review), GamesRadar]
- **Human Fall Flat:** el fundador dice «Haces sistemas, y de esos sistemas emergen buenos comportamientos», y que la secuela se reconstruyó porque era «demasiado rígida y pulida»; la gracia original era la soltura física. [L: [Game Developer](https://www.gamedeveloper.com/production/-human-fall-flat-2-is-cancelled-we-are-making-human-fall-flat-3-no-brakes-games-founder-looks-back-on-a-defining-decade)]. Su lema de diseño: los jugadores no deben dudar si pueden resolverlo, sino cómo. [B]
- **Untitled Goose Game:** ver 1.2. La travesura necesita objetivos concretos.

**Lección [INF]:** la comedia física funciona cuando el torpe es el jugador, no el sistema roto; y cuando el resultado de una acción es visible y reaccionable por otros. GnoMore ya tiene torre de gnomos, agua, y jaula: es material de caos físico sin usar a fondo.

### 1.6 Patrones anti-diversión

- **Rol sin agencia (colgado, muerto, capturado):** DbD (ver 1.3), Phasmophobia (ver 1.4). Evidencia directa en foros.
- **Estrategia ganadora sin respuesta:** camping y tunneling en DbD; el análisis de Game Developer dice que una táctica fácil que siempre gana indica desequilibrio y que no se equilibra solo con números: «hay que dar respuestas» (en L4D el infectado no tenía respuesta contra un grupo parapetado, y L4D2 añadió especiales para romper grupos). [L: Game Developer, asimetría]
- **Ruta óptima descubierta:** Secret Neighbor (ver 1.3).
- **Un único objeto crítico / objetivos bloqueables:** no encontré una fuente formal sobre «softlock» en multijugador; es una inferencia mía respaldada por los casos de arriba: Friday the 13th ofrece varias vías de escape; Secret Neighbor reduce llaves para evitar partidas decididas. [INF]
- **Partida decidida pronto / recuperación:** Riot explica que los mecanismos de remontada deben dar a quien va perdiendo un camino alcanzable pero difícil, y que si son demasiado fuertes las ventajas iniciales no importan. [B: [Riot](https://www.leagueoflegends.com/en-us/news/dev/quick-gameplay-thoughts-2-25-comeback-mechanics/)]
- **Espera del eliminado:** hilos de Phasmophobia y Lethal Company (ver 1.4); en DbD, 120 s en el gancho (ver 1.3).

---

## 2. Principios de diseño aplicables

| # | Principio | Evidencia | Aplicado a GnoMore |
| --- | --- | --- | --- |
| P1 | Todo rol necesita verbos activos y legibles, no solo una condición de victoria. | Foro BHVR: el colgado queda sin agencia; Phasmophobia: muertos aburridos [L]. | Gnomo: hoy su verbo principal es «esconder», ambiguo. |
| P2 | El objetivo debe ser concreto y con resultado visible (qué, dónde, cómo se ve que funcionó). | Goose: lista por zona, Hitman [L]; Big Walk: calabazas rojas que desbloquean movimiento [L]. | «Esconder en arbustos» no tiene objetivo ni público ni resultado. |
| P3 | Nunca un único punto de fallo para ganar. Varias vías o redundancia. | F13: varias vías de escape [L]; Secret Neighbor: llaves reducidas [L]. [INF en la generalización] | Fósforos únicos = bloqueo total del campista. |
| P4 | Toda táctica ganadora necesita una respuesta jugable del otro bando. | Game Developer asimetría: «no se equilibra solo con números» [L]; camping/tunneling [L]. | Esconder fósforos en un sitio inalcanzable no tiene respuesta. |
| P5 | La persecución física con consecuencias (atrapar, rescatar, escapar) es el motor emocional. | Creador: «lo más divertido fue atrapar»; DbD, F13 [L]. [INF] | Conservar y ampliar. |
| P6 | Evitar tiempos pasivos largos para el capturado o eliminado; darle un rol (rescate, señuelo, voz). | DbD 120 s [L]; Phasmophobia [L]; Lethal Company [B]. | La jaula debe ser un lugar con juego, no una sala de espera. |
| P7 | La voz de proximidad crea historias cuando hay restricciones espaciales y herramientas que las rodean. | Big Walk [L]; Lethal Company [L]; PEAK [L]. | Ya tienen Photon Voice; falta darle un propósito (el gnomo grita, la voz atrae...). |
| P8 | El fallo debe ser divertido, no solo castigador. | Lethal Company: «reírse de la muerte» [L]; PEAK: caídas [L]; Human Fall Flat: torpeza [L]. | Torre de gnomos, bombas de agua: usar la física torpe. |
| P9 | El estrés no debe aplastar el espacio social. | Among Us: sabotaje constante se redujo [L]. | Partida de 5 min: dosificar picos. |
| P10 | Rutas óptimas se descubren pronto; hace falta variación o randomización. | Secret Neighbor 4-5 partidas [L]. | Variación por partida (C11) bien orientada, pero no arregla lo de fondo. |
| P11 | El rol solitario necesita una fantasía propia; si no se desea, el diseño está mal. | Evolve [L: análisis con matices]. | El campista tiene la cámara; el gnomo carece de fantasía clara. |
| P12 | Remontada alcanzable pero ganada. | Riot [B]. | Campista sin fósforos: no hay camino. |

---

## 3. Diagnóstico de GnoMore Campers

**Causa raíz (lo que siente el creador).** El juego tiene un solo bucle realmente divertido (cazar con la cámara y encarcelar) y está **detrás** de otro bucle que no lo es (buscar objetos escondidos). Esa estructura produce los tres síntomas:

1. **El gnomo «no tiene nada que hacer»** [INF + creador]. Su verbo central, «esconder», no tiene objetivo ni respuesta visible (viola P1, P2). Los verbos divertidos del gnomo (agua, torre, rescate) existen pero son reactivos: dependen de que el campista ya esté cerca. Mientras tanto, la fantasía del gnomo (travesura con audiencia, como Goose) no está servida.
2. **El campista puede quedarse sin partida por un objeto pequeño** [creador]. Los fósforos son un punto único de fallo (viola P3) y esconderlos en lugares inaccesibles anula toda respuesta del campista (viola P4). Que los leños «importen poco» es consecuencia: la victoria exige el objeto más fácil de bloquear. Es el equivalente al camping de DbD: una táctica ganadora sin respuesta.
3. **Lo más divertido es atrapar** [creador]. Coincide con P5: es la única parte con persecución, física, consecuencias y feedback inmediato. [INF] Pero está limitada: solo el campista tiene verbos de persecución; el gnomo solo huye o se esconde.

**Observaciones adicionales [INF]:**
- Es un juego de objetivos para el campista y de obstrucción para el gnomo. En DbD, Evolve y Secret Neighbor el equipo «obstructor» tiene fantasía de poder (golpear, crecer, engañar). Aquí el gnomo obstruye escondiendo, que no es una fantasía.
- La jaula es el equivalente del gancho: hay que comprobar que el gnomo capturado tenga algo que hacer (P6). Sin esto, será el tiempo muerto del juego.
- Las misiones secundarias (fotos, mariposas) son el tipo de objetivo correcto (concreto, visible) pero están en la periferia. No resuelven el síntoma central.
- La voz de proximidad (Photon Voice) es el activo más barato y probado en este género (Lethal Company, PEAK, Big Walk) y hoy parece no jugar ningún papel de diseño [INF: no revisé el código].

---

## 4. Tres direcciones de rediseño

Todas conservan lo que funcionó: atrapar gnomos con la cámara. Ninguna depende de esconder objetos.

### Dirección A: «Se ve y se persigue» (cambio pequeño, parche estructural)

**Idea.** Eliminar lo ambiguo y el punto único de fallo sin cambiar el género.

- **Los objetos ya no se esconden: se roban.** El gnomo puede cargar un objeto (fósforo, leño, salchicha) y huir con él. El portador queda marcado (silueta o sonido) para el campista. Esconder deja de existir; ahora hay persecución con objetivo (P2, P5).
- **Fósforos redundantes.** 3 cajas repartidas, o una vía alternativa para encender (por ejemplo, golpear pedernal, que cuesta más tiempo). Se acaba el bloqueo total (P3).
- **Zona prohibida para el gnomo:** los objetos solo pueden depositarse en lugares accesibles al campista (verificado con la misma lógica de colocación que ya hay con `Carryable` / `IPinSpot`). [INF: depende de código que no leí]
- **Gnomo capturado juega:** en la jaula puede «gritar» para pedir rescate (la voz se oye cerca), o controlar un señuelo corto (P6).
- **Vía de remontada del campista:** si pasan 2 minutos sin fogata, aparece un objeto de ayuda (un fósforo mojado, un yesquero) con coste (P12).

**Reutiliza:** cámara, jaula, torre, agua, `Carryable`, mapa.
**Riesgos:** (1) puede seguir sintiéndose como «el campista hace cosas y los gnomos estorban» si el robo no es suficientemente divertido; (2) cargar un objeto lento puede volverse monótono (sin comedia); (3) no cambia la fantasía del gnomo más allá de «ladrón»; (4) hay que repensar la autoridad de red del objeto transportado (late joiner, master que cambia, jugador que se va con el objeto en la mano: debe soltarse).

### Dirección B: «Estatuas y travesuras» (cambio medio, simétrico en objetivos)

**Idea.** Dar a los gnomos una lista de travesuras concreta (Goose + Hitman) y convertir la cámara en un juego de «luz roja, luz verde» (los gnomos se mueven libremente, pero quedan petrificados si el campista los enfoca; ya existe la mecánica).

- **Lista de travesuras del gnomo, 6 o 7 por partida elegidas al azar entre 12, con ubicación concreta y resultado visible:** desinflar la colchoneta, tirar el cubo de agua en la fogata (ya existe), mover una tienda, tocar la campana, robar la salchicha y llevarla al árbol, apilar la torre para alcanzar el farol, soltar las mariposas. Cada una da puntos al equipo gnomo y se muestra en un marcador visible para todos (P2, P9).
- **El campista gana de dos formas:** comer la salchicha (se mantiene), o enjaular/petrificar a todos los gnomos. Los gnomos ganan al llegar a N puntos de travesura **o** al agotarse el tiempo. Así ninguna vía depende de un solo objeto (P3).
- **Fogata con redundancia y límite de tiempo:** el campista debe encenderla dos veces como máximo; los fósforos aparecen visibles en un puesto fijo (no ocultables).
- **Voz de proximidad como arma:** la voz de los gnomos se oye cerca; una travesura ruidosa (campana) atrae al campista. Un gnomo puede gritar como señuelo (P7).
- **Rescate activo:** el compañero libera con una micro-tarea de 3-4 segundos; el capturado puede lanzar ping a su rescatador (P6).
- **Control de ritmo:** los gnomos más puntuados tienen un efecto visible (brillo) que los hace más cazables (remontada del campista, P12).

**Reutiliza:** cámara, jaula, torre, agua, misiones secundarias (se vuelven la espina dorsal), mapa. **Se descarta:** el sistema de esconder objetos.
**Riesgos:** (1) trabajo de contenido (12 travesuras con animaciones y estados de red); (2) riesgo de «lista de tareas» y no de travesura (la crítica de The Atlantic a Goose, [L: Wikipedia]); (3) equilibrar el marcador de puntos y la duración de 5 minutos; (4) la partida puede decidirse pronto si el campista atrapa a dos gnomos al inicio: necesita rescate rápido y fuerte; (5) cada travesura es un nuevo objeto con autoridad de red (reglas 1-8 del CLAUDE.md).

### Dirección C: «La Gran Caminata gnoma» (reimaginación total)

**Idea.** Invertir el centro de gravedad: el juego principal es cooperativo entre los tres gnomos (estilo Big Walk, Lethal Company, PEAK) y el campista es la amenaza de persecución. El humor sale de la torpeza física y de la voz de proximidad.

- **Los gnomos son una expedición:** deben llevar un objeto grande y torpe (un champiñón gigante, un tronco, el «Gnomo Dorado») desde un extremo del mapa hasta el árbol central, usando torres, túneles estrechos y palancas. El objeto pesado requiere dos o tres jugadores y es físico (PEAK, Human Fall Flat, R.E.P.O.) (P8).
- **Voz de proximidad y herramientas** (silbato o megáfono de gnomo, linterna de señales, gestos): los gnomos no se oyen si se separan; el campista oye ruido cercano (P7). Inspiración directa: Big Walk y Phasmophobia (el fantasma oye el micrófono).
- **El campista es el depredador Jason/DbD:** busca con una linterna y una cámara; petrifica y enjaula. El campista gana si enjaula a los tres o si el cargamento se destruye; los gnomos ganan si lo llevan al árbol. La salchicha y la fogata se vuelven un **recurso del campista** (cocinar da buffs, p. ej. velocidad o cámara más rápida; si come, aparece la «hora del fuego» que revela a los gnomos) y no una condición de victoria única.
- **Capturado = pieza del puzle:** el gnomo enjaulado ve por cámaras o pings y puede guiar con voz de radio (solo cuando el campista no lo oye); el rescate es una acción en equipo (P6).
- **Escalable:** si faltan jugadores, la IA hace de campista (opcional).

**Reutiliza:** cámara, jaula, torre, túneles, agua, mapa, Photon Voice. **Cambia:** condición de victoria y el rol central del campista.
**Riesgos:** (1) es otro juego: puede invalidar lo que ya se montó (fogata, leños, fósforos) y desplazar la fantasía del campista de «cocinar» a «cazar»; (2) física cooperativa en red con Fusion Shared es difícil (autoridad del objeto pesado, migración de master con el objeto en movimiento) [INF]; (3) el campista puede sentirse sin objetivo si no atrapa pronto: necesita un objetivo secundario (la salchicha) para no aburrirse; (4) exige playtests largos de afinación; (5) riesgo de que un solo gnomo desconectado deje el objeto bloqueado (necesita redundancia, como P3); (6) Big Walk muestra que el retroceso y la noche pueden cansar: hay que probarlo en 5 minutos.

---

## 5. Mi criterio inicial (para el debate)

- **Mínimo no negociable en cualquier dirección [INF]:** (a) quitar «esconder» como verbo; (b) que ninguna condición de victoria dependa de un único objeto bloqueable; (c) que el capturado tenga algo que hacer.
- **Mi apuesta: B** como camino principal, con A como primer hito entregable (A es un subconjunto de B: robar visible + redundancia). Razón: arregla la causa raíz (gnomo sin verbos legibles y campista sin respuesta) reutilizando cámara, jaula, agua y torre, y reaprovecha las misiones secundarias, que ya van en la dirección correcta.
- **C** es la más prometedora a largo plazo como producto «friendslop» (Lethal Company, PEAK y Big Walk muestran el mercado y el patrón) [INF], pero es la más cara y la que más arriesga lo que ya funciona. Mi sugerencia: prototipar solo el núcleo (cargar un objeto pesado entre 3 gnomos con voz de proximidad mientras el campista los persigue) en un sandbox corto antes de decidir.
- **Qué probaría primero** (barato, V2 con Multiplayer Play Mode): una partida con A (robo visible + 3 cajas de fósforos) y observar si los gnomos persiguen o se aburren. Si el robo-persecución es divertido en sí mismo, B lo amplía; si no, C es la alternativa.

## 6. Qué no pude verificar

- Reseñas negativas de Big Walk en Steam y charlas GDC de House House.
- El cuerpo de la nota de PC Gamer sobre la voz y el texto completo de las declaraciones de Colville (Evolve).
- Hilos de Reddit (el buscador no los devolvió; usé Steam y foros oficiales).
- Estudios formales sobre «softlock» y el tiempo de espera del capturado en multijugador; mi conclusión viene de casos y es inferencia.
- Cualquier detalle del código de GnoMore (no lo revisé; las menciones de `Carryable` e `IPinSpot` vienen del CLAUDE.md del proyecto).

---

## 7. Ronda 1 del debate: «D, El Gran Atraco» (captura de la bandera asimétrica)

Etiquetas como en la sección 0. Los parámetros son hipótesis mías [INF], no datos.

### 7.1 Evidencia nueva

- **Estancamiento por defensa de base.** En el CTF de Overwatch (Lijiang Tower) muchas partidas acaban en empate porque un equipo defiende solo en la bandera; el chat anticipa «otro empate». [L: [mein-mmo](https://mein-mmo.de/en/overwatch-too-many-draws-in-the-capture-the-flag,136210/)]
- **Spawn camping alrededor del objetivo.** En el mismo modo la bandera está frente al spawn, lo que crea una «rotación de muertes» donde 2 o 3 compañeros están siempre caídos. [L: mein-mmo]
- **Esperar en la base es aburrido.** En el foro de Hive, un jugador dice que mantener la bandera y esperar es «dolorosamente aburrido»; otro defiende que el estancamiento es parte del reto. Propuestas: retraso de captura, más vida bajo el efecto de la bandera. [L: [foro Hive](https://forum.playhive.com/t/ideas-for-a-new-flag-contesting-system/77270)]
- **Xonotic:** el estancamiento aparece casi siempre que roban las dos banderas a la vez, porque no hay tiempo para organizar la caza del portador. [B: [merge request](https://gitlab.com/xonotic/xonotic-data.pk3dir/-/merge_requests/736)]
- **Precedentes de ladrones contra un guardián:** Cat & Mouse (PH7), Low Poly Mouse Game (ratones cooperativos contra un gato que oye), Thief vs. Ghost (4v4), Heist Night, Of Guards and Thieves. Solo vi fichas de tienda y resúmenes; no hay postmortem ni crítica larga. Quejas encontradas: mapas favorables a un bando en Of Guards and Thieves, y «el guardia se siente reactivo» en una reseña de un juego de mesa. [B: [búsqueda 1](https://rawg.io/games/of-guards-and-thieves), [Heist Night](https://giantbomb.com/wiki/Games/Heist_Night)]
- **1 contra N en vídeo:** Carnival Hunt (1 mago contra 5 conejos con voz de proximidad) es querido por su rol definido, pero se cita desequilibrio, novatos que pierden sin esperanza, ritmo lento y partidas largas. [L: [Vaporlens](https://vaporlens.app/app/1181550/carnival_hunt); es un resumen automático de reseñas de Steam]
- Ya en la sección 1: la presión de generadores empuja al asesino de DbD a hacer tunneling, y «no se equilibra solo con números» [L].

Límite: no hallé un caso publicado de «captura de bandera asimétrica 1 contra 3 con botín cargado» con análisis serio. Es un territorio con poca evidencia, no uno resuelto.

### 7.2 Ataques a D

1. **El reloj favorece al campista, así que acampar la madriguera es su jugada óptima.** Si gana por amanecer con menos de N, defender el único punto de entrega es la defensa de base de Overwatch/Hive: estancamiento sin contacto interesante. Es el mismo defecto que el creador critica (poco contacto), pero invertido. Mitigación: fogata/placas lejos de la madriguera para que acampar cueste poder; varias entradas o madriguera con 2 bocas.
2. **Bola de nieve del campista.** Enjaular uno pronto da 2 contra 1 y el enjaulado espera (DbD 120 s, Phasmophobia). Además, encender fogata → más placas → más capturas, y comer → sprint, es poder acumulativo para quien ya gana. Mitigación: tope de placas, buffs cortos, jaula con autoliberación o rescate muy rápido.
3. **Camping de la jaula** (rotación de muertes de Overwatch): el rescatador cae junto a la jaula. Mitigación: jaula lejos del camino del campista a la fogata; rescate ruidoso pero de 2-3 s; invulnerabilidad breve tras liberar.
4. **3 ladrones saturan al campista [INF]:** 3 botines y 3 portadores es más frente de lo que un jugador cubre; el campista terminará haciendo tunneling a un gnomo (como en DbD). Eso puede ser sano (persecución) o frustrante (el resto entrega gratis). La cámara con 3 placas es el límite real. Hay que medirlo.
5. **El guardián reactivo [INF]:** en D el campista espera a que robe alguien. Su verbo proactivo es la fogata; hay que asegurarse de que cazar sea más rentable que esperar.

### 7.3 Qué injertar y qué quitar

- **De B:** solo 2 o 3 «ruidos con propósito» (campana que atrae al campista, torre para alcanzar un botín alto) como herramientas, no como lista; las misiones secundarias existentes (fotos, mariposas) quedan como bonus. El marcador visible «entregadas X de N» y el gnomo cargado que brilla (remontada) sí. El rescate con micro-tarea también.
- **De C:** voz de proximidad como delator del portador, y la pieza grande que pide dos gnomos. No se injerta la expedición física larga.
- **Quitar de D:** (a) «enjaular a los 3 a la vez» como única victoria del campista: puede ser inalcanzable (Secret Neighbor: con valores por defecto los niños nunca ganaban [L]); mejor 2 en jaula + tercero atrapado en el tiempo, o simplemente el amanecer; (b) sprint por comer salchicha si se acumula; (c) bombas de agua que «apagan el poder» solo si el apagado es corto, o el gnomo no tendrá contra qué jugar.

### 7.4 Parámetros iniciales (hipótesis) y prueba barata

- 300 s. 12 piezas en 3 botines, las grandes cuentan 2 y exigen 2 gnomos; **N = 8**. Cargar: 70 % de velocidad, ruido audible a unos 15 m. Gnomo sin carga ≈ velocidad del campista sin buff. Petrificación de 5 s y suelta la pieza. 3 placas, +1 por minuto de fogata encendida, buff máximo 8 s. Fogata ≥ 35 m de la madriguera. Rescate 3 s, 25 m de ruido. Aviso: con estos números 3 gnomos podrían entregar muchísimo sin oposición; el freno real tiene que ser la intercepción del campista, así que N es la perilla principal.
- **Objetivo de equilibrio:** victoria de gnomos 40-60 %, al menos 4 fotos por partida.
- **Prueba más barata que falsaría D (grey-box, sin pulir):** piezas con `Carryable`, un trigger de entrega, un contador, la cámara actual, sin fogata ni buffs. Multiplayer Play Mode, 10 partidas. D falla si: (1) el campista pasa más del 50 % del tiempo a menos de 10 m de la madriguera y gana por tiempo en más del 70 %; (2) los gnomos ganan con menos de 3 contactos por partida; (3) los gnomos dicen en voz alta que no tienen nada que hacer durante la espera. Si pasa, entonces se añade fogata y poder.
