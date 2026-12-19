# Cinemática de la travesura del motor (miel + abejas)

Pedido de Bryan (17 dic 2026, por voz): rehacer de cero la cinemática. "Un primer plano del rostro de él donde se vea que le salpica la miel a la cara, llegan las abejas en un plano un poco más abierto, y ahí le empiezan a seguir, se abre un poco más el plano y él corre de lado a lado mientras las abejas le siguen. Trata de que sea limpio. Ten cuidado con la cámara y con los otros elementos que están en el juego."

Código: `Scripts/Cinematics/PrankCinematic.cs` (planos, golpe de zoom, sello), `PrankCinematic.Stage.cs` (cuadro limpio), `PrankCinematic.HoneyShow.cs` (miel, abejas, cámara lenta, squash, brazos), `PrankCinematicSounds.cs` (sonidos por defecto), `Scripts/Bot/CampistaBot.BeeFlee.cs` (la carrera de lado a lado), `Scripts/Bot/Logic/PrankCinematicPlan.cs` (tiempos, con pruebas).

## Guion paso a paso con juice (17 dic 2026, auditor de game feel)

Pedido de Bryan (por voz): revisar la cinemática, describirla paso a paso y darle game feel y juice, "que se vea graciosa y limpia, pero divertida". Regla que se mantiene: nada de sacudidas bruscas. Todo el juice es presentación local (no toca `Time.timeScale`, la red ni el reloj de la partida) y se ajusta en el Inspector del componente `PrankCinematic` (o en `Resources/PrankCinematicSounds` para los sonidos).

| Tiempo | Qué se ve | Qué se oye y se siente | Juice |
|--------|-----------|------------------------|-------|
| 0,00 | Negro. Explota el motor (fuera de cuadro) | Golpe del motor y vibración fuerte del mando (ya existía) | El negro tapa el corte de cámara |
| 0,00 – 0,30 | Fundido a su cara en primer plano, entran las barras de cine | | Acercamiento lento de la cámara (sin sacudidas) |
| 0,30 – 0,60 | **Anticipación**: él mira; el chorro de miel cruza el cuadro en arco, gotas estiradas como hilo de miel | | Gotas del chorro estiradas en la dirección del vuelo (stretch) |
| 0,60 | **SPLAT**: la miel le cubre la cara, del lado que ve la cámara | Splat (globo de agua) y vibración corta del mando | **Cámara lenta breve**: la miel, las gotas y su animación van al 15 % por 0,12 s y vuelven a velocidad normal en 0,22 s (lo que viene después de la miel va unas 0,2 s más tarde; la mirada y la carrera siguen el reloj real del bot). **Golpe de zoom**: el lente se cierra 3,5° en 0,05 s y vuelve en 0,45 s (se siente el impacto sin mover el cuadro). Su cuerpo se aplasta un 10 % y rebota 2,5 veces. Gotas de salpicadura (14) que caen con gravedad. Manchas de miel que se aplastan con rebote (squash) |
| 0,60 – 1,80 | **Pausa cómica**: él quieto con la cara llena de miel; le cuelgan hilos de la barbilla | Silencio cómico (solo lo que suene en la escena) | A los 1,75 s una gota se suelta de la barbilla y cae, estirándose (gancho para un "plip") |
| 1,80 – 2,60 | Retroceso suave al plano medio | Empieza un zumbido lejano y bajito | |
| 1,75 – 3,00 | Las abejas salen de lejos y llegan (de 2,55 a 3,00 s) por detrás y arriba de él, **en formación apretada**, una tras otra, y le rodean la cabeza | El zumbido crece con cada abeja que llega (crescendo) | |
| 3,05 – 3,47 | **La mirada**: las abejas casi dejan de girar y todas lo miran a él | El zumbido baja de tono ("uh-oh") y el mando vibra suave | Pausa cómica antes de la persecución |
| 3,50 | **Sale corriendo** | Grito corto (por ahora un quejido de esfuerzo) y vibración | El zumbido sube de tono (ataque) |
| 3,70 – 7,70 | Plano abierto fijo: corre de lado a lado **agitando los brazos sobre la cabeza**, con el enjambre detrás | Zumbido agudo siguiéndolo | Brazos: se suman a la animación de correr, sin tocar la red |
| 6,55 | **Sello cómico**: "¡ENMIELADO!" cae sobre la pantalla grande, se pasa un poco y se asienta, inclinado -8° | Golpe del sello y vibración corta | Escala con rebote (de 2,4× a su tamaño) |
| 7,70 – 8,35 | Fundido a negro, vuelve la cámara del jugador, fundido de vuelta | | |
| Fin | Pantalla de victoria de los gnomos (`OnPrankCinematicFinished`) | Sonido de victoria (ya existía) | |

Si se salta la cinemática, no sale el sello. La vibración solo se siente en quien está viendo la cinemática y usa mando.

### Ajustes en el Inspector (componente PrankCinematic)

- **Shot 1**: `Hit Shake` (bajado de 0,1 a 0,035: con el lente largo el golpe se veía brusco), `Hit Zoom` (grados del golpe de zoom), `Hit Zoom Timing` (entrada y salida), `Hit Rumble`.
- **Juice: the hit**: `Hit Stop Seconds`, `Hit Stop Recover`, `Hit Stop Rate` (cámara lenta), `Hit Stop Animation`, `Hit Squash`, `Hit Squash Seconds`, `Hit Squash Cycles`, `Drip Fall At`, `Drip Cue`.
- **Juice: the stare and the bolt**: `Stare At`, `Stare Seconds`, `Stare Spin`, `Yelp Cue`, `Flail Arms`, `Flail Raise`, `Flail Speed`, `Stare Rumble`, `Bolt Rumble`.
- **Bees**: `Bees After Hit` (1,1 → 0,95), `Bee Stagger` (0,7 → 0,45), `Bee Travel Seconds` (0,9 → 0,8), `Bee Arrive From` (dispersión 1,6 → 0,7 m: llegan como enjambre), `Buzz Pitch` (tono en la mirada y en la persecución).
- **Comic stamp at the end**: `Stamp` (activar), `Stamp Key` (texto en `Resources/Textos.txt`, clave `cinematica.sello_miel`), `Stamp Lead`, `Stamp Slam`, `Stamp From`, `Stamp Tilt`, `Stamp Size`, `Stamp Anchor`, `Stamp Cue`, `Stamp Rumble`.
- Sonidos por defecto: `Resources/PrankCinematicSounds`. Desde el 17 dic 2026 (pedido de Bryan: "le hacen falta efectos de sonido") son propios, sintetizados con `Tools/generate-sfx.py` (`python Tools/generate-sfx.py honey_splat honey_drip honey_squirt camper_yelp comic_stamp bee_buzz_loop`) y en 2D, para que suenen igual en todos los planos: Squirt = SFX_HoneySquirt (el chorro sale del motor), Splat = SFX_HoneySplat (golpe espeso y pegajoso), Drip = SFX_HoneyDrip ("plip"), Yelp = SFX_CamperYelp ("¡AAAH!" de caricatura), Stamp = SFX_ComicStamp ("¡tunk!" del sello), Buzz Loop = bee_buzz_loop.wav (2 s, loop sin corte, casi 2D). Un sonido puesto en el componente gana sobre estos. `GnoMore/Construir sonidos generados` los vuelve a importar.

### Cara cubierta de miel (17 dic 2026)

Pedido de Bryan: "quiero que la cara esté llena de miel ... cubierta por una capa delante de miel, así como medio naranja ... semi-transparentosa, casi no tanta transparencia". No cambia la cámara ni los planos.

- `PrankCinematic.HoneyCoat.cs` + shader `Resources/Shaders/HoneyCoat.shader` (GnoMore/HoneyCoat): desde el splat, los mismos meshes del campista se dibujan otra vez encima con una capa ámbar brillante, un poco separada de la piel, solo dentro de una bola alrededor de la cara que crece desde el splat y chorrea hacia abajo. No toca sus materiales.
- Se va (fundido) cuando termina la cinemática, así que si la partida sigue ya no la tiene. Las gotas sueltas de antes siguen encima.
- Inspector: ver la sección «Cara llena de miel, entrega 1 (19 dic 2026)» más abajo (los valores de este apartado ya no aplican).

### Lo que falta (assets)

- **Animaciones**: no hay clip de correr con los brazos arriba ni de ojos abiertos (el modelo no tiene blendshapes). Los brazos se agitan por código encima de la carrera; los ojos quedan pendientes de arte.

## Auditoría (17 dic 2026)

1. **No sonaba nada.** El componente se crea solo en tiempo de ejecución (no está en ninguna escena), así que el splat y el zumbido estaban vacíos. Arreglado con sonidos por defecto en `Resources/PrankCinematicSounds`.
2. **La miel podía quedar del lado de la cara que no se ve.** Las manchas se pegaban según el ángulo planeado (30°), pero si algo tapaba ese ángulo la cámara elegía otro (hasta 50° del otro lado). Arreglado: al elegir el ángulo real, la miel se recoloca de ese lado, antes del golpe.
3. **El golpe de cámara era fuerte para un lente largo** (FOV 30 a 0,85 m multiplica cualquier movimiento). Bajado a 0,035 y reemplazado por un golpe de zoom, que no mueve el cuadro.
4. **Cámara lenta sin riesgo de red.** No se usa `Time.timeScale` (Fusion y la partida siguen a su ritmo); solo se frena el reloj propio de la miel y la animación del campista en esa pantalla, y todo vuelve como estaba al terminar o si se corta.
5. **Desfase pequeño entre pantallas** (sin arreglar, aceptable): el campista empieza a correr con el reloj del master; en los clientes la cinemática empieza cuando llega el contador replicado, unas décimas después. Por eso él arranca 0,2 s antes del plano abierto.
6. **Victoria y cinemática** (sin cambios): el master termina la partida cuando su propia cinemática acaba; si el master la salta, los demás siguen viendo la suya y la tarjeta de victoria espera a que termine en cada pantalla (MatchHUD ya lo hace).
7. **El piñón en el escape usa los mismos tres planos** sin miel ni abejas ni carrera: casi 8 s de él parado. Pendiente decidir si esa travesura necesita su propia cinemática o planos más cortos.
8. **"Espacio: saltar" sale también con mando** (el texto no cambia con el dispositivo). Menor, sin tocar.
9. Revisado sin problemas: estados que se restauran (HUD, balizas, cuerpos ocultos, control del jugador, mezcla de Cinemachine) al terminar, al saltar y si se desactiva a mitad; la cámara nunca vuela por el nivel (cortes bajo negro); ángulos elegidos una sola vez por plano; NavMesh con franja más angosta o ida y vuelta si no hay espacio.

## Guion de planos

Tiempos desde que explota el motor. Todos los planos van del mismo lado del campista (a su derecha, de frente), así el corte nunca invierte izquierda y derecha. "Frente" = hacia donde mira su cuerpo al explotar.

| # | Plano | Tiempo | Encuadre | Lente | Movimiento |
|---|-------|--------|----------|-------|------------|
| 0 | Entrada | 0 – 0,3 s | Fundido desde negro al plano 1 (nunca vuela la cámara desde el jugador) y entran las barras de cine | | Corte bajo el negro |
| 1 | Miel en la cara (primer plano) | 0 – 1,8 s | Su cara llena el cuadro, tres cuartos (30° a su derecha), cámara un poco bajo los ojos. Se ve el chorro salir del motor y salpicarle la cara a los 0,6 s | FOV 30 (tele) | Acercamiento lento de 1,1 m a 0,85 m, con entrada y salida suaves. Golpe de zoom y cámara lenta breve cuando le pega la miel (sin mover el cuadro) |
| 1→2 | Transición | 1,8 – 2,6 s | | | Retroceso con aceleración y frenado suaves (0,8 s) |
| 2 | Llegan las abejas (plano medio) | 1,8 – 3,7 s | Cabeza y hombros, a 2 m, con aire arriba: la cara queda en el tercio alto. Él quieto con la miel; las abejas entran por detrás y arriba de él y le rodean la cabeza (de 2,55 a 3,0 s), y se quedan mirándolo hasta 3,47 s | FOV 40 | Arco lento de 38° a 50° alrededor de él |
| 2→3 | Transición | 3,7 – 4,7 s | | | Retroceso suave (1 s), o fundido corto a negro si el camino de la cámara cruza una pared |
| 3 | Persecución (plano abierto) | 3,7 – 7,7 s | Desde un punto fijo a 7 m, 1,9 m de alto (por encima de la mesa y el carro), casi de frente (18°). Él corre de lado a lado cruzando el cuadro, con el enjambre detrás | FOV 48 → 44 | Cámara quieta; solo gira para seguirlo, a medias y con retraso (0,45 s), para que el paneo sea tranquilo |
| 4 | Salida | 7,7 – 8,35 s | Fundido a negro, corte a la cámara del jugador bajo el negro, fundido de vuelta. Vuelven HUD y control | | Corte bajo el negro |

Saltar (Espacio, Enter, A o Start en mando) se permite desde 1,2 s: fundido corto a negro y de vuelta.

## El campista durante la cinemática (bot, en el master)

- Se queda quieto con la miel en la cara hasta los 3,5 s (`PrankCinematicPlan.ChaseStartSeconds`), mientras llegan las abejas.
- Desde ahí corre 4,5 s de lado a lado por una franja 1,8 m detrás de donde estaba, de 2,6 m a cada lado (su derecha y su izquierda al explotar, que es el eje que cruza el plano 3). Gira al llegar a cada punta. Si no hay NavMesh, la franja se angosta; si tampoco, corre de ida y vuelta hacia atrás.
- Después sigue el berrinche como antes.

## Cuadro limpio

- Cada plano elige su ángulo una sola vez, al empezar: prueba ángulos cercanos (del mismo lado primero) y usa el primero sin nada sólido entre él y la cámara. Si todos están tapados, la cámara se acerca delante del obstáculo, una vez. Nada de meterse y salir cuadro a cuadro.
- La cámara sigue puntos suavizados (su cara con 0,12 s de retraso para apuntar, 0,35 s para la posición), nunca el hueso de la cabeza en crudo: la animación no sacude el plano.
- Se ocultan todos los canvas (HUD, medallones, avisos de misión, indicaciones), la baliza de misión, su barra de enojo y el arco de lanzamiento. Se revisa varias veces por segundo por si aparece un aviso. Todo vuelve como estaba al terminar.
- Un gnomo o jugador que se pone entre la cámara y él, o pegado al lente, se oculta hasta el final (sin parpadeos). El cuerpo del gnomo local se muestra (normalmente está oculto por la primera persona).
- El jugador local no se mueve ni mira mientras tanto; los bots siguen jugando.

## Fin de la cinemática

`PrankCinematic.OnPrankCinematicFinished` (evento estático `Action<TrapKind>`): se lanza en cada peer cuando la cámara y el control ya volvieron al jugador, también si se saltó. Si en ese peer la cinemática no puede reproducirse, se lanza enseguida, para que nada se quede esperando. La pantalla de victoria de los gnomos se engancha aquí (la hace otro hilo).

## Todo naranja: miel en la pantalla, máscara y pulso ámbar (18 dic 2026)

Pedido de Bryan (por voz): "en vez de verse la cara, se vea todo naranja como de miel". Código: `PrankCinematic.HoneyMask.cs` y el shader `Resources/Shaders/HoneyLens.shader` (GnoMore/HoneyLens). Todo es presentación local; no toca la red ni el reloj, y no mueve la cámara.

Ajuste tras probarlo en Unity (Bryan, 18 dic): "la miel en la pantalla funciona bien, pero dura demasiado, quítale un segundito" → de 1,4 s a 0,5 s en el reloj de la miel (unos 0,7 s reales, porque la cámara lenta del golpe la estira). "Los ojos se ven superpuestos ... quita ese efecto" → quitados (código y shader `HoneyEyes`).

| Desde el splat (reloj de la miel) | Qué se ve |
|----------------|-----------|
| 0 – 0,08 s | La miel cae sobre la pantalla desde el centro y la cubre entera, con borde de salpicadura. A la vez, pulso ámbar (tinte cálido, viñeta, colores un poco separados y lente abombado) |
| 0,08 – 0,20 s | Pantalla toda naranja, con brillos y burbujas |
| 0,20 – 0,50 s | La miel chorrea hacia abajo, cada vez más rápido y en columnas desparejas, y deja ver su cara con la capa de miel. El pulso baja a un 25 % |
| 0,70 – 1,05 s | El pulso ámbar se va del todo |

- **Capa de la cara** (`PrankCinematic.HoneyCoat.cs`): opacidad 82 % → 100 %, radio 0,17 → 0,26 m, profundidad 0,06 → 0,04, sesgo atrás 0,6 → 0,35, grosor 0,006 → 0,012, color un poco más naranja. Bryan la probó y todavía no da la cara llena de miel: hay una propuesta aparte, pendiente de su ejemplo.
- **Miel en la pantalla**: una imagen a pantalla completa en el canvas de la cinemática, debajo de las barras, del sello y del fundido. Se apaga al saltar o al terminar.
- **Pulso ámbar**: un Volume global creado en tiempo de ejecución (prioridad 100). Con "Reducir destellos" la separación de colores y el abombado bajan al 35 %.
- **Inspector** (componente `PrankCinematic`, se crea en Play): secciones *Honey on the lens* y *Amber pulse (post-processing)*, además de *Honey coat on his face*.

### Zumbido de las abejas al terminar (18 dic 2026)

Bryan: "cuando termina la escena ... no se están quitando el sonido de las abejas". Las abejas siguen persiguiéndolo en el mundo hasta 14 s después del golpe (más de lo que dura la cinemática), y el zumbido es casi 2D, así que seguía sonando sobre la victoria de los gnomos. Ahora el zumbido es de la cinemática: cuando en esa pantalla termina, se salta (Espacio) o no se reproduce, baja a cero en 0,35 s y se detiene (`PrankCinematic.FadeBuzzOut`). Al saltar, baja junto con el fundido a negro. Las abejas se siguen viendo hasta irse.

## Cara llena de miel, entrega 1 (19 dic 2026)

Bryan mandó una imagen de referencia (en la carpeta del canal: `gnomore-codigo/referencia-cara-miel.png`; los ojos superpuestos de esa imagen son el efecto viejo y no van) y aprobó la propuesta (sección 12 del documento de implementación). Esta es la primera de tres entregas.

- **Shader nuevo** (`Resources/Shaders/HoneyCoat.shader`): miel casi opaca (0,9), de amarillo donde es fina a ámbar oscuro donde es gruesa, con luz del cielo (SampleSH) y un brillo propio para que no se apague con la luz morada del bosque. Brillos blancos fijos respecto a la cámara (no al sol), un borde ondulado y nítido con un labio más oscuro y más grueso, y superficie mojada (normal con ruido). Un pase previo de profundidad evita que se mezclen dos capas donde la malla se superpone.
- **Zona recortada**: ya no es una bola. Se mide al empezar sobre sus gafas (`lentes`): va del borde de arriba de las gafas + 3 cm (la gorra queda limpia) hasta 17 cm por debajo de los ojos (la barba), con goterones en el borde de abajo; de ancho, 1,2 veces las gafas; nada más de 6 cm detrás de las gafas (sin orejas ni nuca). El marco va en el espacio del hueso de la cabeza, así que sigue la cabeza al correr.
- **Gafas encima**: `lentes` y `RemolinoGafas` no se cubren.
- **Bolas del golpe**: las 8 esferas del splat se encogen cuando se va la miel de la pantalla, así no tapan la capa ni las gafas.
- **Inspector** (componente `PrankCinematic`, sección *Honey coat on his face*): `Coat Color Thin`, `Coat Color Thick`, `Coat Opacity`, `Coat Width`, `Coat Brow`, `Coat Chin`, `Coat Back`, `Coat Spread Seconds`, `Coat Drip`, `Coat Edge Noise`, `Coat Gloss`, `Coat Thickness`, `Coat Fade Seconds`.
- **Para compararlo con la referencia**: pulsar L en Play y luego la pausa del editor cuando llegan las abejas (plano medio, unos 2 a 3 s).
- **Pendiente (entregas 2 y 3)**: ríos de miel por la barba y goterones hasta el pecho; grumos (la nariz como bola); los dos hilos de miel con gotita sobre la frente (Bryan: "son restos de miel").
- **Riesgo conocido**: si una mano pasa delante de la cara (brazos agitados al correr) se pinta de miel mientras está dentro de la zona.
