# Traspaso: video pitch de GnoMore Campers para Game Jam Plus 26/27

Estado al 18 de diciembre de 2026. Este paquete sirve para retomar el video desde otra cuenta u otro equipo sin perder nada.

## Qué es

- **Pieza:** video pitch de 3 a 5 minutos para el jurado de Game Jam Plus, categoría **Ready to Launch**, con finales hacia abril de 2027.
- **Estudio:** Alhajillo (Quito), 14 personas.
- **El juego hoy:** un cooperativo de travesuras. Hasta 4 gnomos (los bots llenan los huecos) contra un campista que maneja la máquina. Ganan llenándole la barra de ira: le lanzan cosas, le roban la miel y le echan miel en el motor. Tiene una campaña por niveles.
- **Herramientas:**
  - **HyperFrames 0.10.46**, que monta el video en HTML con GSAP y lo renderiza a MP4;
  - **Fish Audio** para las voces;
  - **FFmpeg**.
- **Idea del video:**
  - Las tomas grabadas van **sin su audio original**: todo se dobla con IA, y que se note el doblaje es parte del gag.
  - La voz cuenta la historia; los datos van en pantalla, con motion graphics.

## Qué hay en el paquete

| Ruta | Qué es |
| --- | --- |
| `TRASPASO.md` | Este documento |
| `escaleta.md` | Escaleta v2: 9 bloques con lo que se oye y lo que se ve, las decisiones tomadas (A–E) y lo que falta |
| `guion.md` | Guion v2 por bloques: texto en español e inglés (para los subtítulos), voz de cada línea y duración |
| `voces/lineas_es.json` | Las líneas de cada personaje, listas para Fish Audio |
| `voces/fish_tts.py` | Script que genera las voces con la API de Fish Audio (la clave **no** va en el paquete) |
| `voces/pruebas_narrador/` | 4 pruebas de voz para el narrador |
| `motion/` | Proyecto HyperFrames con los 13 motion graphics |
| `motion/README.md` | Inventario de los gráficos (duración, qué muestran, datos y fuentes), línea gráfica, marcos y retícula, cómo se trabaja |
| `motion/renders/` | Los 13 clips en MP4 y `reel_motion.mp4` (88 s, todos seguidos) |
| `motion/revision/` | Capturas fijas de cada gráfico y hojas de revisión de 4 en 4 |
| `fuentes/` | Estudio de mercado y anexo de negocio en PDF (13 dic 2026), de donde salen los datos |

`node_modules/` no va en el paquete: se reinstala con `npm install`.

## Cómo retomarlo

1. Descomprimir en cualquier carpeta.
2. Instalar **Node.js 18 o más nuevo** y **FFmpeg**. FFmpeg tiene que estar en el PATH (`ffmpeg -version` debe responder).
3. Dentro de `motion/`, ejecutar `npm install`.
4. Comandos, desde `motion/` (en Windows, con Git Bash):
   - `./capturas.sh` captura todos los gráficos en `revision/` y arma las hojas `hoja1.jpg` a `hoja4.jpg`;
   - `./capturas.sh mg04a_mercado:7.5` captura uno solo, en el segundo indicado;
   - `./renderizar.sh` renderiza todo a `renders/` y une el reel;
   - `npx -y hyperframes@0.10.46 preview` abre la vista previa en el navegador.
5. Voces (solo si se generan por API; Bryan las ha hecho a mano en la web de Fish Audio):
   - crear la variable `FISH_AUDIO_API_KEY` con la clave de la cuenta nueva;
   - `python voces/fish_tts.py voices` lista voces en español;
   - poner el id de cada voz en `voices` de `voces/lineas_es.json` (hoy están en `PENDIENTE`);
   - `python voces/fish_tts.py batch voces/lineas_es.json` genera cada línea en `voces/es/`.
   - Con el plan gratuito solo está el modelo `s2.1-pro-free`.

## Reglas del proyecto que no hay que romper

- Los gráficos `mg*.html` van en la **raíz** de `motion/`, con rutas `assets/...`. Dentro de `compositions/` no cargan ni el CSS ni la fuente.
- Cada elemento con tiempo lleva `class="clip"`, `data-start` y `data-duration`. Hay una sola línea de tiempo GSAP en pausa, registrada en `window.__timelines["<id>"]`. Nada de `Math.random()` ni `Date.now()`.
- **Línea gráfica del juego** (Bryan rechazó una versión genérica):
  - solo la fuente Lilita One;
  - los colores de la UI del juego;
  - los marcos de piedra, pergamino y tablero, el logo, los gnomos y las caras del campista, todo en `motion/assets/ui/`.
  - Detalle en `motion/README.md`.
- **Los marcos nunca se estiran:** se escalan enteros y el texto va dentro de `.dentro`, la zona segura. Tampoco llevan `filter` de CSS: hace desaparecer líneas de texto en las capturas.
- La caída de jugadores al 10 % **no se presenta como un problema**: es el ciclo normal del género, y cada nivel nuevo trae al grupo de vuelta.

## Decisiones ya tomadas (no reabrir)

- **Diferencial:** «Untitled Goose Game en cooperativo online, con el caos físico de los friendslop».
- **Presupuesto:** ≈ US$19.500 / 35.800 / 65.100. El punto de equilibrio está en 6.500 / 11.900 / 21.700 copias, a unos US$3 netos por copia. La inversión es propia.
- **Publisher:** se busca solo para distribución. Primero Kinetic Publishing y Aggro Crab Presents.
- **Lanzamiento:** en Steam en abril de 2027, con 3–4 niveles. El resto del Capítulo 1 (~10 niveles) llega en actualizaciones. Consolas después, gracias a Unity.
- **Precio:** US$9,99 con pase de amigo.

## Qué falta

1. **Voces:** Bryan las genera en Fish Audio, un solo archivo por personaje (Narrador, Campista, Gnoma rosa, Gnomo morado, Equipo). Después hay que cortarlas en sus líneas y ajustar la duración de cada gráfico a la voz.
   - La línea `04b_morado_moda` cambió («¡Y es normal! Todos bajan al diez por ciento…»). Si ya estaba grabada, hay que regenerarla.
2. **Foto del equipo** para `mg08_equipo`, que hoy tiene un hueco.
3. **Confirmar los datos de contacto** (teléfono +593 999 709 957, sacado del pitch anterior) y los nombres y roles del equipo en `mg08`.
4. **Tomas:** la ruta de la carpeta de rodaje y cuáles son las buenas. Además, grabar en Unity capturas del juego actual: lanzar cosas, robar la miel, sabotear el motor y la barra de ira.
5. **Datos pendientes:**
   - partidas registradas y diversión media de la encuesta del prototipo;
   - verificar el dato de Photon y PEAK (ver `escaleta.md`, «Lo que falta»).
6. **Montaje final:** el video completo en HyperFrames, con las tomas dobladas, los gráficos, música, efectos y **subtítulos en inglés** (las bases los exigen). El texto en inglés ya está en `guion.md`.
7. **Ojo con las voces de IA:** GJ+ no las prohíbe, pero Evil Landfall rechaza los pitches hechos con IA y Aggro Crab no acepta IA generativa. Para enseñarles el video a ellos, mejor voces grabadas por el equipo.

## Mensaje para arrancar en la cuenta nueva

> Retomamos el video pitch de GnoMore Campers para Game Jam Plus. Lee `TRASPASO.md`, después `escaleta.md`, `guion.md` y `motion/README.md`. Trabaja en español, con datos concisos. Cualquier cambio visual sigue la línea gráfica del juego; antes de entregar, captura los gráficos con `./capturas.sh` y revísalos. Lo siguiente es: [lo que toque de «Qué falta»].
