# B5 — Compañeros que entienden al jugador (tarjetas)
Diseño: `Docs/v2/bots-gnomo.md` §16 (notas de Bryan) y §17 (acuerdo). Reglas de la fase en `README.md`. Auditor Opus en todas, salvo B5.6 (Sonnet). Sin commit hasta que Bryan lo pida.

## B5.1 — Bajar siempre y grafo de alturas
**Worker:** Sonnet · **Auditor:** Opus · **Depende de:** B4

1. **`BotNavigator`:** si el bot está en una isla sin ruta al destino, va al borde más cercano en dirección al destino y baja andando, con cualquier altura de caída que el juego permita sin daño. Esto sustituye al parche de `PathPartial`.
2. **Herramienta `Editor/V2/HeightGraphBuilder.cs`** (*GnoMore → V2 → Bots → Generar grafo de alturas*; el agente no la ejecuta):
   - detecta las islas del NavMesh Gnomo (unión de triángulos, como en `GnomeNavMeshBaker`);
   - por cada par de islas con borde cercano (≤ 1 m en horizontal), crea un `HeightLink` (asset o componente de escena) con origen, destino, altura y tipo: `Drop`, `Jump` (≤ 0,45), `Boost` (≤ 1,2), `Tower2` (≤ 0,85) o `PullUp` (≤ 0,85);
   - **valida cada enlace** simulando un `CharacterController` de gnomo con la física de `PlayerMovement` (o un muestreo de la trayectoria) y lo descarta si el gnomo no acaba apoyado (< 2 cm);
   - registra en la consola los enlaces aceptados y los descartados.
3. **`BotHeightGraph`** (en tiempo de ejecución): A* sobre las islas, con coste según el tipo y el número de gnomos que requiere el enlace.
   - `BotNavigator` lo usa cuando el NavMesh no da ruta.
   - Un enlace de 2 gnomos pide al coordinador un trabajo genérico, sin receta: `Boost`/`Tower2`/`PullUp` entre dos plazas construidas al vuelo a partir del enlace.
4. **Test EditMode:** todos los enlaces son alcanzables y su validación pasa.

## B5.2 — Verbo «tirar desde arriba»
**Worker:** Sonnet · **Auditor:** Opus · **Depende de:** B5.1 · **Pulido:** sí

1. **`GnomeAssist.TryPullUp(target)`** y **`RPC_PullUp`** en la autoridad del que es subido, con el mismo patrón que aupar:
   - predicado espejo `CanPullUp`: el que ayuda está en el borde de una isla más alta, el objetivo está abajo a ≤ 0,85 m de desnivel y ≤ 1 m en horizontal, los dos libres y con enfriamiento;
   - el subido se coloca encima del borde con una trayectoria corta (1 s), sin teletransporte visible.
2. **Humanos:** prompt «[R] Subir a {nombre}» cuando mira desde arriba a un gnomo que está abajo. Un humano abajo puede pedir que lo suban con `RPC_RequestPullUp`, igual que el aupar de B2.3.
3. **Bots:** el trabajo `PullUp` de B5.1 lo usa, de modo que el último gnomo sube y nadie se queda abajo.
4. **Animación:** pedir a la sesión de animación el gesto `PullUp` (esfuerzo arriba, colgado abajo). Hasta entonces, usar el de aupar.

## B5.3 — Lector de intención
**Worker:** Sonnet · **Auditor:** Opus · **Depende de:** B4

1. **`BotIntentReader`** (master, 5 Hz, una instancia por humano gnomo). Estados: `Mission` (con su punto), `Clowning`, `Fleeing`, `Idle` y `Free`.
   - **Solo señales replicadas o fuertes:**
     - ping (`GnomePing` `LastPing*`);
     - más de 2 s a ≤ 4 m de un punto activo;
     - uso de un punto;
     - burla o baile (`PlayCoopGesture(Taunt)` / `AnimationDancing`);
     - campista conocido a ≤ 8 m.
   - Histéresis de 2 s para entrar y 5 s para salir. Ante la duda, `Free`.
2. **Para el gesto del humano:** un evento local cuando su `RPC_PlayCoopGesture` llega al master. Hay que hacerlo con un hook o evento estático en `PlayerMovement` sin tocar la presentación; acordarlo con la sesión de animación si hace falta.
3. **Confirmación social** (`AskTeam`):
   - Tina pregunta «¿Vamos al {lugar}?» con un ping;
   - cuenta como sí: el humano camina hacia el punto (se acerca 3 m) o hace ping allí;
   - cuenta como no: lo ignora durante 8 s;
   - tras un no, no repite en 45 s.

## B5.4 — Director de equipo
**Worker:** Sonnet · **Auditor:** Opus · **Depende de:** B5.3 (y B5.1 para las alturas)

1. **`BotDirector`** (master, 1 Hz). Sustituye el arranque automático de `BotCoordinator.Pranks` (los 6–12 s) por modos y estrategias (§17 C).
   - **Inicio:** corro alrededor del humano durante 20–25 s, Tina hace ping a la primera travesura hacia los 10 s, y la calma se corta por señal del humano.
   - **Modos:** `Accompany`, `GoWithFlow`, `Initiative` (con las 3 condiciones y el anuncio) y `Defense`.
   - **Estrategias:** las 5 del §17. Cada una se traduce en trabajos del coordinador que son **interrumpibles**: al cambiar la intención o el modo, se cancelan limpio y se replanifica.
   - **Papeles por personalidad:** Tina guía (pings y ruta, «Por aquí»), Ramón distrae y sigue la corriente, Pipo se pega al más cercano.
2. **Varios humanos:** el director sigue al humano con más evidencia de misión y, si no hay ninguno, al más cercano a los bots.
3. **Telemetría:** `bot_director` (modo, estrategia y motivo del cambio).

## B5.5 — Imitar y reaccionar
**Worker:** Sonnet · **Auditor:** Sonnet · **Depende de:** B5.3

1. **Ante una burla o un baile del humano** (evento de B5.3), los bots se unen si están a ≤ 12 m y con línea de visión, con un retraso de 0,3–0,8 s y como mucho una ronda cada 20 s:
   - Ramón siempre (burla o baile);
   - Pipo con vergüenza (`CoverFace` y luego un baile corto);
   - Tina, según su arco.
2. **Arco de Tina:**
   - aguanta 15 s;
   - luego tira hacia la misión con «Venga, que se cena…» y un ping;
   - si el humano sigue con lo suyo 20 s más, se rinde con «Bueno…» y se une.
3. **Gestos y reacciones:** al hacer el humano algo gracioso, Ramón choca los cinco (`HighFive`); al fallar un salto, Pipo se ríe (`Taunt`).

## B5.6 — Depuración y visibilidad
**Worker:** Sonnet · **Auditor:** Sonnet · **Depende de:** B5.4

1. F8, F9 y F10 se adelantan a cualquier trabajo o modo (cancelan limpio y lanzan).
2. F7 muestra, por humano, la intención leída y su confianza; y, por bot, el modo, la estrategia y el papel.
3. Todo solo en editor y builds de desarrollo.

## V2 de B5 (resumen)
1. Súbete a un sitio alto y llama a los bots: se organizan (aupar o torre más «tirar desde arriba») y suben todos.
2. Bájalos o déjalos en una repisa: bajan solos.
3. Al empezar, corro y ping de Tina. Si te vas a explorar, te siguen; Tina pregunta «¿Vamos…?» y, si dices que no, respeta 45 s.
4. Haz el tonto: Ramón se une, Pipo con vergüenza y Tina tira de vosotros y acaba uniéndose.
5. Ve a la travesura: estrategia «contigo a la misión» (uno contigo y el otro vigila) y cebo si viene el campista.
6. Ignora las misiones 90 s con la partida retrasada: «¡Pues vamos nosotros!».
7. F8, F9 y F10 funcionan siempre.
8. Los gestos se ven en el corro y en las reacciones.
