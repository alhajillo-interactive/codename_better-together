# Barreras del termómetro de ira y victoria por broma grande

Pedido de Bryan (2026-12-17): «que la miel sea la primera barrera y el motor la segunda, pero que esto después lo podamos cambiar. Y ya si es que hago lo del motor, que ya después de la cinemática, que ya salga que ganamos los gnomos».

## Barreras (`CampistaBot` → Rage barriers)

- Lista `_rageBarriers`: cada barrera tiene su valor de ira (`Rage`, 1–99) y la broma grande que la rompe (`BrokenBy`: `HoneyStolen`, `HoneyOnEngine`, `ConeInExhaust`). Se puede agregar, quitar o reordenar en el Inspector; se ordenan por valor al iniciar. Máximo 8. Lista vacía = sin barreras.
- Por defecto: 40 la rompe robarle la miel; 70 la rompe la miel en el motor.
- Las molestias (lanzar cosas, latas, baile, bocina, fogata) se quedan en la barrera más baja que siga en pie. Su broma la rompe, junto con todas las de abajo, sube la ira hasta ella y luego suma sus propios puntos.
- La ira nunca baja de una barrera rota. La ira sigue sin bajar (`_rageCalms` apagado).
- En el medidor: un candado por barrera, de color según la broma (ámbar la miel, lila el motor, verde el cono). El de la barrera activa tiembla cuando una molestia se pierde contra ella y respira cuando la ira se acerca; al romperse salta y la muesca se parte, con vibración del mando.
- Se replica como un byte (`NetRageBarriersBroken`). Solo existe con el campista bot.

## Victoria por broma grande (`MatchManager` → Win with a big prank)

- `_winOnBigPrank` (activado) y `_winPrank` (`HoneyOnEngine` por defecto).
- El master espera a que termine la cinemática de esa broma (`PrankCinematic.OnPrankCinematicFinished`) y termina la partida con `GnomesWin` y la pantalla de fin de siempre (causa `big_prank`). Espera al menos `_winPrankMinDelay` (1 s) y nunca más de `_winPrankMaxWait` (25 s). Una broma sin cinemática (la miel robada) gana tras la espera corta.
- Apagado, la partida termina por actos como antes (`ActRules`).
