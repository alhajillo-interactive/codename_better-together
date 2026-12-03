# Debate: reimaginar Campista contra Gnomos

Fase 13 · Primera etapa: debate y conclusiones, no un diseño definitivo.

**Participantes:** Perspectiva A, diversión y experiencia (Claude Opus, orquestador). Perspectiva B, sistemas y balance (Claude Sonnet, que antes hizo `../fase-12/investigacion.md`). B escribió su apertura sin ver la de A. Las intervenciones están resumidas, no transcritas.

**Límites:** ninguna idea se ha probado en partida; casi todo es inferencia razonada. No sabemos qué es exactamente «Mecha Camaleón» y no lo hemos asumido. «El Gran Atraco» quedó en pausa y no fue punto de partida.

---

## 1. Diagnóstico

1. **Falta un porqué.** Nada explica por qué pelean, y el campista no tiene nada que perder. Un perseguidor sin pérdida acaba vigilando.
2. **Separarse sale gratis.** La cámara actúa de uno en uno y el mapa es enorme. Estar juntos no da ventaja y reunirse cuesta tiempo.
3. **Son tres juegos pegados:** cooperación, escondite y persecución. Falta una regla que los conecte.
4. **Lo mejor no estaba en el guion.** Salir del hueco con torre, quedarse quieto entre estatuas y patear gnomos surgieron solos. El diseño debe crear situaciones, no más tareas.
5. **El escenario desaprovecha la escala.** Un patio doméstico daría verticalidad lógica y cooperación sin plataformas artificiales.

---

## 2. El debate

### Ronda 1: aperturas

**A:** las mejores historias del creador tienen algo en común: nadie las mandó hacer. Y sin lo que está en juego no hay comedia. Propone:
- **Prueba de vida:** el campista quiere demostrar que los gnomos están vivos. Una foto solo vale si captura a un gnomo moviéndose; quieto es un adorno. Gana con 3 pruebas en su álbum, y los gnomos lo destruyen trepando a la mesa con torre.
- **Tres gnomos en una gabardina:** apilados se hacen pasar por una persona; cada uno controla una parte del cuerpo.
- **Gulliver:** atar cordones, tirar del pantalón, arruinar fotos posando y, los tres juntos, derribar al zorro.

**B:** el lazo que falta es una sola regla: qué cuesta estar junto y qué cuesta estar separado. Propone:
- **La Cena del Campista:** un contador de desorden sube con acciones físicas en un patio, y las grandes exigen torre.
- **Gnomo Gigante:** los tres alternan entre un solo cuerpo y tres sueltos; patear desarma la torre.
- **Museo de Estatuas:** 30 estatuas, el campista debe fotografiar a los 3 reales.

B advierte: esconderse para siempre, un cono que caza a los tres, objetivos que exigen a los 3 y bloquean si uno cae, y bola de nieve.

### Ronda 2: críticas cruzadas

**A contra B:**
- Una barra de desorden es abstracta, y preparar una cena es un simulador de tareas: nadie lo cuenta después.
- Una barra de energía en el camuflaje mata la tensión; quedarse quieto ya cuesta porque no avanzas.
- El Museo pierde persecución y torre, lo que más gustó.

*B concede los tres puntos y retira la barra y el Museo.*

**B contra A:**
- **Acampar el álbum:** para robarlo hay que moverse, justo lo que da fotos válidas. El cebo trabaja para el campista.
- **Congelarse para siempre:** si el tiempo favorece a los gnomos, quedarse quieto gana.
- **Atrapar:** si la foto solo es evidencia, desaparece lo más divertido. Debe petrificar también.
- **Patear estatuas:** sin coste es fuerza bruta.
- **Gabardina:** con un solo cuerpo, dos jugadores notan latencia y quien mueve un brazo hace una sola cosa. Solo sirve como momento corto.
- **Gulliver:** derribos en cadena dejan sin agencia, como el peor Dead by Daylight.
- **Arruinar fotos posando:** bloqueo barato y repetible. Debe contar como prueba válida.

**Aporte técnico de B:** «moviéndose» no se puede juzgar con lo que el campista ve, por latencia. El dueño del gnomo publica `IsMoving` con histéresis y valida la foto con un margen de 250 ms.

**Mezcla de B:** la foto sale como **polaroid física** que hay que llevar a la mesa, y puede robarse en el camino.

### Ronda 3: defensa y modificación

**A concede:** el álbum premiaba acampar, la foto debe petrificar, la patada necesita coste, el derribo necesita inmunidad y la gabardina baja a momento corto.

**A defiende:** con algo en las manos el campista no puede usar la cámara (ya funciona así). Cada polaroid que lleva lo deja indefenso, y ahí los gnomos lo emboscan. Eso da motivo a Gulliver y premio a estar juntos. Propone el núcleo **«Cámara y manos»**:
- Moverse te expone a la **cámara**.
- Quedarse quieto te expone a las **manos**: el campista coge o patea estatuas sospechosas.
- Ir cargado expone al **campista** a los gnomos.
- Un aspersor o cortacésped obliga a cambiar de sitio.

A rechaza la madriguera como meta: es un cuello de botella y no es cómica. *B la retira.*

**B ataca:**
- Ganar por amanecer reabre la pasividad: los gnomos se quedan quietos gratis. Un aspersor fijo se aprende y uno aleatorio es suerte.
- Con 30 decoys hay que tocar unos 15 de media. Harían falta señales o unos 9.
- Sin cámara, emboscar al campista es seguro. Debe poder patear cargado, o el trayecto debe ser corto.
- Son demasiados verbos para 5 minutos; hay que quitar al menos tres.

### Desacuerdos que siguen abiertos

| Tema | A | B |
| --- | --- | --- |
| Eje del juego | Engañar y exponerse: «Cámara y manos» | Estar juntos haciendo algo: una medida que solo sube así |
| ¿Piedra-papel-tijera? | Sí, como idea de diseño | No: el gnomo ve las manos del campista; el campista no ve a cada gnomo. Hay que equilibrarlo con sonido |
| Tiempo | Amanecer como presión | Un reloj que decide por defecto premia la pasividad de un bando |
| Derribar al campista | Es el premio de estar juntos | Sin límites estrictos es ragdoll en cadena |
| Elección final | Prueba de vida | La Fiesta Secreta |

---

## 3. Nuevas direcciones de diseño

### Dirección 1: «Prueba de vida» (preferida por A)
**Fantasía:** cazador de lo paranormal contra criaturas que fingen ser adornos.
- El campista gana llevando 3 polaroids a la mesa. Una foto vale si el gnomo se mueve, y lo petrifica.
- Los gnomos ganan destrozando el álbum con torre.
- Es el concepto que mejor conecta foto, camuflaje y motivo.
- **Punto débil:** la pasividad gnoma si gana por tiempo.

### Dirección 2: «La Fiesta Secreta» (preferida por B)
**Fantasía:** gnomos gamberros que toman el jardín de noche.
- Una medida de fiesta sube solo mientras al menos 2 gnomos están juntos y activos: bailar, torre, bromas.
- Si llega al tope, el campista pierde el jardín. Gana enjaulando, o si la noche acaba antes.
- Es la que mejor hace estructural estar juntos; esconderse sirve para esquivar, no para ganar.
- **Punto débil:** el camuflaje pasa a segundo plano, y el campista puede limitarse a vigilar a quienes bailan.

### Dirección 3: «Prueba de vida con fiesta» (idea final de A, B no la revisó)
Une las dos y elimina el reloj como victoria.
- El campista gana con 3 polaroids.
- Los gnomos ganan llenando la fiesta, que solo sube con 2 o más juntos y activos.
- Quietos están a salvo de la cámara, pero no avanzan. Moverse para ganar es lo que los expone.
- **Sin revisar:** puede ser demasiado para 5 minutos.

### Módulo opcional: «La Gabardina»
No es un juego completo. Es un momento corto y de una sola vez, con cuerpos propios y enlace elástico, dentro de cualquier dirección.

---

## 4. Mecánicas prometedoras

**Conexión entre sistemas**
- La foto solo vale con el gnomo en movimiento.
- Polaroid física: cargarla deja al campista sin cámara.

**Camuflaje y engaño**
- Quedarse quieto entre unos 9 decoys, no 30.
- Coger o patear una estatua: un decoy hace quedar en ridículo al campista.
- Turnarse: uno se mueve mientras dos fingen.
- Burlarse en una foto: arruina la imagen, pero cuenta como prueba.

**Torre y escenario**
- Patio con mesa, sillas, estantes, macetas, barbacoa y tendedero.
- Lo fácil para el campista exige torre a los gnomos, y debe haber huecos que solo ellos puedan usar.
- Pedir «los presentes», nunca exactamente tres, para no bloquear la partida si uno cae.

**Humor físico**
- Atar cordones, tirar del pantalón y derribar entre varios, con inmunidad posterior.
- Aspersor o cortacésped que recorre el patio.

**Voz**
- Sonido y voz de proximidad como pista para el campista, que compensa lo que no ve.

---

## 5. Riesgos y preguntas abiertas

**Riesgos**
- Exceso de verbos para 5 minutos: hay que quitar al menos tres.
- Búsqueda de estatuas convertida en caza de píxeles.
- Un cono de foto que caza a los tres puede ser letal.
- Espera aburrida en la jaula.
- Bola de nieve si cae un gnomo pronto.
- Cambio de mapa: el patio es trabajo nuevo y el mapa actual se dejaría de usar.

**Preguntas para el creador**
1. ¿Qué es exactamente «Mecha Camaleón»?
2. ¿Atrapar es petrificar, enjaular o conseguir una prueba?
3. ¿Cuánto ridículo acepta para el campista?
4. ¿Los gnomos deben sentirse saboteadores o fiesteros?
5. ¿Los 5 minutos y los 4 jugadores son fijos?

**Solo un prototipo lo responde**
- Cuántos decoys y qué señales hacen divertida la búsqueda.
- Si un cono que caza a tres divierte o frustra.
- Si los eventos del escenario sacan a los gnomos de la pasividad.
- Cuánto tarda el campista en coger, cargar y entregar.
- Si la espera en la jaula es tolerable.

---

## 6. Respuestas del creador y nuevo enfoque

1. **Mecha Camaleón es Meccha Chameleon** (2026): escondite por equipos donde cada jugador pinta su cuerpo blanco para fundirse con el escenario. La gracia sale del lugar, la pose y el dibujo propio, y también del camuflaje que sale mal. El tiempo para pintarse es configurable. Fuentes: [GamingOnLinux](https://www.gamingonlinux.com/2026/06/meccha-chameleon-is-a-hide-and-seek-body-painting-game-taking-over-steam) y resúmenes de búsqueda; la reseña de PC Gamer no cargó completa.
2. **Los gnomos deben ganar con gamberradas en grupo.** Pesa más que ganar engañando.
3. **Atrapar es enjaular.** La foto no es la victoria.
4. **Pendiente:** cuánto ridículo se acepta para el campista.
5. **Tiempo y jugadores son flexibles.**

### Propuesta sin debatir: «La Noche de las Gamberradas»
Idea del orquestador. La Perspectiva B no la ha revisado.

- **Gnomos:** ganan completando gamberradas que exigen a 2 o más presentes, con resultado físico y visible.
- **Campista:** gana enjaulando a todos.
- **Cámara:** detiene a un gnomo; no lo atrapa.
- **Enjaular:** hay que cargar al gnomo hasta la jaula. Con las manos llenas no hay cámara, así que los compañeros pueden emboscar y rescatar.
- **Camuflaje:** defensa personal y de lugar, con pose o pintura.
- **Motivo del campista:** cada gamberrada le destroza algo suyo.
- **Fuera:** polaroids y álbum como victoria.

**Riesgo técnico:** la pintura libre de Meccha Chameleon implica replicar texturas. Conviene probar antes colores y parches simples.
