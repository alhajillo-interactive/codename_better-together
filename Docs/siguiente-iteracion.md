# Siguiente iteración: logros, trajes, vestidor y métricas de fin de partida

Ideas de Bryan (2026-12-18, por voz). Estado: **propuesta, sin implementar.** Contexto del juego en `Docs/estado-del-juego.md`.

Orden recomendado: **4 → 1 → 2 → 3**. Las métricas no dependen de Steam y alimentan los logros; los trajes necesitan que
los logros existan; el vestidor es donde se ven.

---

## 1. Logros de Steam

**Qué:** logros en Steam por cosas que se hacen jugando, no por tiempo jugado.

Primera lista (a ajustar con Bryan):

| Logro | Cómo se consigue | Traje que da (§2) |
| --- | --- | --- |
| ¡Enmielado! | Ganar con la miel en el motor por primera vez. | Gorro de panal |
| Sin barreras | Romper todas las barreras de ira en una partida. | Barba trenzada |
| Puntería de jardín | Acertarle 10 lanzamientos al campista en una partida. | Guantes de jardinero |
| Torre de tres | Hacer una torre de 3 gnomos. | Gorro extra largo |
| Nadie se queda atrás | Rescatar a 5 compañeros de la jaula o de la piedra (acumulado). | Bufanda de musgo |
| Adorno perfecto | Que el campista pase a menos de 2 m de tu estatua sin verte. | Traje de cerámica |
| Relámpago | Ganar en Alturas por debajo de un tiempo objetivo (valor en el Inspector). | Gafas de aviador |
| Tres estrellas | Sacar 3 estrellas en un nivel (§4). | Medalla en la barriga |
| Solo con bots | Ganar sin otros humanos. | — |

**Cómo (técnico):**
- Integración: **Steamworks.NET** (envoltorio fino del SDK oficial) o **Facepunch.Steamworks** (más cómodo). Recomiendo
  Steamworks.NET por estar más mantenido; decidir al empezar. Hace falta **App ID** de Steam (sin él se prueba con 480, Spacewar).
- Un servicio propio `Scripts/Progress/AchievementService` con una interfaz (`IAchievementBackend`): backend de Steam en builds
  con Steam y backend local (archivo JSON) en el editor y sin Steam. El juego nunca llama a Steam directamente.
- Cada logro se decide **en el cliente del jugador que lo gana**, leyendo estado replicado o eventos que ya existen
  (`OnPrankCinematicFinished`, golpe de lanzamiento `ThrowHitSeen`, rescates). Nada de esto se replica: es progreso personal.
- Los logros acumulados usan **Steam Stats** (contadores) y se desbloquean al llegar al número.
- Red: no cambia nada. Late joiner, cambio de master y salida de jugadores no afectan, porque cada cliente solo cuenta lo suyo;
  quien entra tarde no puede ganar «Relámpago» ni «Tres estrellas» de esa partida (se marca la partida como incompleta para él).

## 2. Trajes que se ganan con logros (como en Peak)

**Qué:** cada logro desbloquea un traje o accesorio para tu gnomo. Se ven en la partida, así los demás saben lo que lograste.

- Ranuras: **cabeza** (gorro), **cara** (barba, gafas), **cuerpo** (traje, bufanda), **manos**. Una pieza por ranura.
- Algunos trajes vienen desbloqueados desde el principio (colores básicos de gorro), para que el vestidor nunca esté vacío.
- Estilo: los modela el agente `modelador-estilo` (boceto → aprobación de Bryan → modelo), con la paleta de los gnomos y la
  línea de naturaleza (musgo, panal, cerámica de jardín), nunca de ciudad.

**Cómo (técnico):**
- Catálogo `ScriptableObject` (`CosmeticCatalog`): id (`byte`), ranura, prefab, logro que lo desbloquea.
- Lo que lleva puesto cada gnomo: **un `[Networked]` por ranura (`byte`) en el propio jugador**, escrito por su dueño
  (autoridad sobre su personaje). Cuatro bytes por jugador, nada por tick.
- Presentación: un componente en el gnomo instancia o activa la pieza al detectar el cambio (`OnChangedRender`), con las piezas
  cacheadas en `Spawned` (cero asignaciones por frame).
- Late joiner: lee los bytes y viste a todos al entrar. Cambio de master: no le afecta (el estado vive en cada jugador).
  Jugador que se va: se lleva su traje. Gnomo bot: traje al azar de los básicos, elegido por el master con la semilla.
- Lo desbloqueado se guarda localmente (y en Steam, que es la fuente de verdad cuando existe). Nadie valida trajes ajenos:
  es cosmético, no hay ventaja que proteger.

## 3. Vestidor en la madriguera

**Qué:** una zona dentro de la casa-champiñón donde te cambias de ropa antes de salir, mientras los otros gnomos esperan
o se ríen de tu traje.

- Un **armario/espejo** dentro de la madriguera. Clic sobre él: la cámara se acerca a tu gnomo de frente, aparece un panel
  con las ranuras y las piezas (las bloqueadas, en silueta con el nombre del logro que las da). Te ves con el traje al momento.
- Los demás te ven cambiarte en vivo (el byte replicado cambia), así que es un momento social del lobby.
- Solo mientras se espera en la madriguera, antes de salir. Durante la partida, no.

**Cómo (técnico):** mismo patrón que el perchero del campista (`Match/CamperCoatRack`): objeto de presentación local, no
de red, que cada cliente coloca en su copia; al elegir, el dueño escribe sus bytes de traje. Se reutiliza `IInteractable`,
`CameraFocus` para el acercamiento y el marco de piedra y pergamino de la UI (`Resources/TableroMisiones`).

## 4. Métricas de fin de partida y estrellas

**Qué:** al terminar, una pantalla que cuenta cómo fue la travesura y da **1 a 3 estrellas** por nivel.

Métricas propuestas:
- **Tiempo hasta la broma grande** (de que se abre la puerta de la madriguera a que estalla la miel en el motor).
- **Bromas extra**: travesuras opcionales hechas además de la que gana (robar la miel, cono en el escape, bocina, fogata).
- Enojo máximo y barreras rotas.
- Por jugador (momentos de gloria, para la foto final): más lanzamientos acertados, más rescates, más veces atrapado,
  quién puso la miel en el motor.

**Cambio en el enojo (Bryan, 2026-12-18):** las bromas grandes (robar la miel, miel en el motor) **solo abren su candado**
(rompen su barrera) y suben el enojo un poco. Lo que lleva el medidor **al máximo** son las **travesuras extra** (lanzar
cosas, bocina, fogata, bailarle, cono en el escape…). Hoy la broma grande suma 20 y sube la ira hasta la barrera
(`CampistaBot`: `_rageBigPrankPoints`, Rage barriers): habría que bajar esos puntos y quitar el salto hasta la barrera,
todo desde el Inspector. Así el medidor mide lo traviesos que fueron, y de ahí salen las estrellas.

**Decidido (Bryan, 2026-12-18):** la partida **termina con la miel en el motor**, como hoy. El enojo no decide quién gana: es la **calificación** que da las estrellas.

Estrellas (valores en el Inspector del nivel, nunca constantes), propuesta a confirmar:
- ★ Ganar (hacer la broma grande final).
- ★★ Ganar con el enojo por encima de un umbral (p. ej. 70 %).
- ★★★ Ganar con el enojo **al máximo**. El tiempo queda como récord personal y como logro «Relámpago», no como estrella.

**Cómo (técnico):**
- El **master** lleva la cuenta del equipo en el `MatchManager`: tick de inicio (ancla) y tick de la broma grande, y una
  máscara de bromas extra (`byte`). El tiempo se deriva de los ticks en cada cliente; nada cambia cada tick.
- Las cifras por jugador las cuenta cada dueño en su propio jugador (contadores `byte`/`ushort` en su objeto de red, escritos
  por él) para que la pantalla final las vea todos.
- Late joiner: ve los totales del equipo y sus propias cifras desde que entró. Cambio de master: todo es `[Networked]` y migra.
  Jugador que se va: sus cifras se pierden de la pantalla final (se puede guardar una copia en el master si hace falta).
- La pantalla reutiliza el marco de la UI actual; las estrellas entran una por una con juice (sonido, rebote, vibración).
- Mejor marca por nivel guardada en local (y en Steam Stats si existe), para el «¡nuevo récord!».
- Encaja con `PostMatchSurvey` y la telemetría de desarrollo, que siguen aparte.

---

## Preguntas abiertas para Bryan

1. ¿La lista de logros va bien, o hay otros que quieras sí o sí?
2. ¿Steamworks.NET o Facepunch.Steamworks? ¿Ya existe el App ID?
3. ¿Los trajes se ganan **solo** con logros, o también con estrellas acumuladas?
4. Umbrales de las estrellas en Alturas (¿70 % y 100 %?) y si el tiempo cuenta para alguna.
