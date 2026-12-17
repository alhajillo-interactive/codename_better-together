# Cinemática de la travesura del motor (miel + abejas)

Pedido de Bryan (17 dic 2026, por voz): rehacer de cero la cinemática. "Un primer plano del rostro de él donde se vea que le salpica la miel a la cara, llegan las abejas en un plano un poco más abierto, y ahí le empiezan a seguir, se abre un poco más el plano y él corre de lado a lado mientras las abejas le siguen. Trata de que sea limpio. Ten cuidado con la cámara y con los otros elementos que están en el juego."

Código: `Scripts/Cinematics/PrankCinematic.cs` (planos), `PrankCinematic.Stage.cs` (cuadro limpio), `PrankCinematic.HoneyShow.cs` (miel y abejas), `Scripts/Bot/CampistaBot.BeeFlee.cs` (la carrera de lado a lado), `Scripts/Bot/Logic/PrankCinematicPlan.cs` (tiempos, con pruebas).

## Guion de planos

Tiempos desde que explota el motor. Todos los planos van del mismo lado del campista (a su derecha, de frente), así el corte nunca invierte izquierda y derecha. "Frente" = hacia donde mira su cuerpo al explotar.

| # | Plano | Tiempo | Encuadre | Lente | Movimiento |
|---|-------|--------|----------|-------|------------|
| 0 | Entrada | 0 – 0,3 s | Fundido desde negro al plano 1 (nunca vuela la cámara desde el jugador) y entran las barras de cine | | Corte bajo el negro |
| 1 | Miel en la cara (primer plano) | 0 – 1,8 s | Su cara llena el cuadro, tres cuartos (30° a su derecha), cámara un poco bajo los ojos. Se ve el chorro salir del motor y salpicarle la cara a los 0,6 s | FOV 30 (tele) | Acercamiento lento de 1,1 m a 0,85 m, con entrada y salida suaves. Un solo golpe suave de cámara cuando le pega la miel |
| 1→2 | Transición | 1,8 – 2,6 s | | | Retroceso con aceleración y frenado suaves (0,8 s) |
| 2 | Llegan las abejas (plano medio) | 1,8 – 3,7 s | Cabeza y hombros, a 2 m, con aire arriba: la cara queda en el tercio alto. Él quieto con la miel; las abejas entran por detrás y arriba de él y le rodean la cabeza (de 2,7 a 3,3 s) | FOV 40 | Arco lento de 38° a 50° alrededor de él |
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
