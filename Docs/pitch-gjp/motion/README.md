# Motion graphics del pitch (Game Jam Plus 26/27)

Gráficos de datos del video pitch de GnoMore Campers. Están hechos con **HyperFrames 0.10.46** (HTML + CSS + GSAP renderizado a video). Cada archivo `mgXX_*.html` es una composición independiente de 1920×1080 a 30 fps, sin audio. Se exporta a MP4 y se monta en el editor de video sobre la voz y las tomas.

Guion y escaleta: `../guion.md` y `../escaleta.md`. Textos de las voces: `../voces/lineas_es.json`.

## Inventario

| Archivo | Bloque del guion | Dura | Qué cuenta | Datos y fuente |
| --- | --- | --- | --- | --- |
| `mg01_titulo` | 1 · Por qué | 3,5 s | Logo oficial sobre su piedra; los gnomos rojo y azul saltan; lema «Un juego cooperativo de travesuras» | — |
| `mg02_reglas` | 2 · Qué es | 7 s | La barra de ira se llena en 3 golpes (lanzar cosas, robar la miel, miel en el motor); la cara del campista pasa de molesto a enojado a furioso; «¡ESTALLA!»; 4 reglas | US$9,99 con pase de amigo; 4 jugadores; bots |
| `mg02b_diferencial` | 2 · Qué es | 4,5 s | Sello: «Untitled Goose Game en cooperativo online, con el caos físico de los friendslop» | Diferencial aprobado el 18 dic |
| `mg02c_nivel` | 2 · Qué es | 9 s | Cómo se juega un nivel: explorar → coordinar → esquivar → ¡estalla! | Diseño de la campaña |
| `mg03_traccion` | 3 · Probado | 7 s | Contadores 150 / 37 / 100 %, redes y el giro «1 contra 3 → cooperativo contra la máquina» | itch.io, Metricool, registros del equipo (dic 2026) |
| `mg04a_mercado` | 4 · Mercado | 8 s | 280.000 → 366.000 jugadores (+31 % en 15 meses) y el ciclo: bajar al 10 % es lo normal; cada nivel nuevo es un pico | Zukowski, jul 2026; la curva roja es **plan**, no dato |
| `mg04b_posicion` | 4 · Mercado | 8 s | Tabla de 3 checks contra Burglin' Gnomes/R.E.P.O./PEAK, Overcooked! 2 y Untitled Goose Game; bots contra salas vacías (11 de 23) | Reseñas de Steam, estudio de mercado |
| `mg04c_publico` | 4 · Mercado | 11 s | Quién lo juega (4 amigos, 26–28 años, 37 % mismo grupo, streamers) y qué piden las reseñas | Estudio de mercado |
| `mg04d_competidores` | 4 · Mercado | 12 s | Torres: Burglin' Gnomes ~770.000, Worst Class Ever 600.000, típico 8.664 / 31.388; Gnaughty Gnomes ~US$16.000 | Gamalytic, SteamDB, nota de prensa |
| `mg05a_cascada` | 5 · Dinero | 7 s | Cascada de US$9,99 a US$2,99 netos (Steam, regionales/devoluciones/impuestos, publisher, Photon) | Anexo de negocio; PC Gamer; SteamDB |
| `mg05b_publisher` | 5 · Dinero | 7 s | 31.388 contra 5.267 copias (×6) y a quién buscamos para distribuir | Gamalytic, 339 juegos |
| `mg06_presupuesto` | 6 · Presupuesto | 7 s | Tres tarros de miel: US$19.500 / 35.800 / 65.100 con su punto de equilibrio | Núcleo de 5 a US$500/mes + 9 por obra + 10 % |
| `mg07_roadmap` | 7 · Roadmap | 9 s | 8 anillos que se llenan, uno por hito, hasta abril de 2027 y consolas | Fechas de GJ+, GDC (ICCA), gamescom latam |
| `mg07b_metricas` | 7 · Roadmap | 12 s | Wishlists ~5.000 contra la meta de 13.100; indicadores de éxito | Anexo de negocio |
| `mg07c_riesgos` | 7 · Roadmap | 13 s | 4 riesgos y cómo los cubrimos (niveles, salas vacías, visibilidad, servidores) | Anexo de negocio |
| `mg08_equipo` | 8 · Equipo | 7 s | Foto del equipo (pendiente), nombres por área y premios | — |
| `mg08b_logros` | 8 · Equipo | 10 s | Rongú (4 premios en la final de GJ+), Pixelatl, ICCA, Google Play | Resultados oficiales |
| `mg09a_tarjeta` | 9 · Cierre | 8 s | Los 5 números para decidir y lo que pedimos | Resumen de los anteriores |
| `mg09b_contacto` | 9 · Cierre | 5 s | Logo, ¡Gracias!, contacto y QR al prototipo | toka404.itch.io/gnomore-campers |

Total: 88 s. Los MP4 quedan en `renders/` y el reel con todos seguidos en `renders/reel_motion.mp4`.

## Línea gráfica

Todo sale de la UI del juego (piezas copiadas de `Assets/_Project/Sprites/UI` y `Resources` a `assets/ui/`):

- **Fondo:** `LobbyBG.png` desenfocado y oscurecido, con viñeta.
- **Logo:** `Logo.png` y su piedra `LogoBG.png`.
- **Marcos:** piedra morada con musgo y pergamino (`MisionsBG.png`); placas de pergamino (`normal.png`), lila (`Selected.png`) y dorada (`Continue.png`); cinta morada (`CountBanner.png`).
- **Personajes:** `RedGnome.png`, `BlueGnome.png`, `CampistaMolesto/Enojado/Furioso.png`; barra de ira `CamperRageFill.png`.
- **Colores:** los de `Resources/UiTheme.asset` (tinta café #5E2C12, pergamino #F9EAC8, gorro #B8423A, gnomo azul #3D6FA8, hoja #6BA539, brasa #F6C343), más el morado de la piedra y el lila de los champiñones. Las variables están en `assets/estilo.css`.
- **Letra:** Lilita One, la del juego.

## Marcos, retícula y tipografía (v3)

- **Los marcos nunca se estiran.** Cada marco del juego conserva la proporción de su sprite (`aspect-ratio`) y solo se escala entero, dándole un `width`. El texto va dentro de `.dentro`, que es la zona segura medida en porcentajes:

| Clase | Sprite | Proporción | Zona segura (`.dentro`) | Uso |
| --- | --- | --- | --- | --- |
| `.marco.piedra` | `MisionsBG.png` | 1733 × 1315 | izq 17,5 % · der 16,5 % · arr 24 % · abajo 13 % | dato destacado, sello, QR, foto |
| `.marco.pergamino` | `TutoBG.png` | 1810 × 916 | izq 12 % · der 7,5 % · arr 16 % · abajo 10 % | gráficos, tablas, listas |
| `.marco.tablero` | `PanelBG.png` | 1 × 1 | izq 18,5 % · der 16 % · arr 19 % · abajo 19 % | llamada a la acción (texto crema) |

- **Nada de `filter` en el marco.** En las capturas de HyperFrames un antepasado con `filter` puede hacer desaparecer líneas de texto. Por eso el sprite y su sombra plana van en `::after` y `::before`, detrás del contenido.
- **Retícula 1920 × 1080:**
  - márgenes laterales de 96 px;
  - cabecera `.cab` en `top: 56px` (`.kicker` + `.titulo`);
  - contenido entre y = 220 y 960;
  - fuente `.fuente` a 30 px del borde inferior.
- **Escala tipográfica** (solo Lilita One): 20 fuente · 24–28 etiqueta `.et` · 34 cuerpo · 44 `.lead` · 56 cifra · 76 título · 120+ cifra protagonista.
- **Texto sobre el fondo:** clase `.sobre`, crema con trazo de tinta y `<b>` en miel.

## Cómo se trabaja

```bash
./capturas.sh                     # una captura del final de cada gráfico y hojas 4×4 en revision/
./capturas.sh mg04a_mercado:7.5   # solo algunos, con el segundo de la captura
./renderizar.sh                   # MP4 de cada gráfico y el reel
```

Las dos herramientas exportan la ruta de FFmpeg (instalado con winget) porque la sesión no la ve en el PATH.

Reglas de HyperFrames que hay que respetar: cada elemento con tiempo lleva `class="clip"`, `data-start` y `data-duration`; una sola línea de tiempo GSAP en pausa registrada en `window.__timelines[id]`; nada aleatorio ni dependiente de la hora. Los gráficos van en la raíz del proyecto con rutas `assets/...`: dentro de `compositions/` no cargaban ni el CSS ni la fuente.

## Pendiente

- Foto del equipo para `mg08_equipo` y confirmar nombres y roles.
- Confirmar el teléfono del cierre.
- Ajustar la duración de cada gráfico a la voz cuando lleguen los audios de Fish Audio.
- Subtítulos en inglés (los pide GJ+); van en el montaje, no en estos gráficos.
