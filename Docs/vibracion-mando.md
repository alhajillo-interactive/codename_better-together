# Vibración del mando

`Scripts/UI/Rumble.cs`: `Rumble.Pulse(pesado, ligero, segundos)` hace vibrar solo el mando que usa el jugador local
(`InputDeviceWatcher`). Con teclado y ratón no pasa nada. Si dos pulsos se cruzan, queda el más fuerte y el final más tardío.
Se detiene sola al terminar, al perder el foco la ventana y al salir del juego. Es solo local; nada va por red.
`Rumble.Enabled = false` la apaga (para un ajuste de opciones futuro).

| Momento | Quién la siente | Dónde | Valores (pesado, ligero, s) |
|---|---|---|---|
| Lanzar un objeto | quien lanza | ThrowJuice `_throwRumble` | 0.1, 0.3, 0.08 |
| El lanzamiento golpea | quien lanzó | ThrowJuice `_confirmRumble` | 0.35, 0.55, 0.12 |
| Te golpea un objeto lanzado | quien recibe | ThrowJuice `_victimRumble` | 0.7, 0.8, 0.22 |
| Te patea el campista | el gnomo | Kickable `_kickRumble` | 0.8, 0.9, 0.3 |
| La patada acierta / falla | el campista | CamperKick `_hitRumble` / `_missRumble` | 0.55, 0.75, 0.16 / 0.05, 0.25, 0.06 |
| La foto acierta | el campista | PhotoHitFeel `_hitRumble` | 0.25, 0.6, 0.12 |
| Te vuelves piedra / rompes la piedra | el gnomo | PetrifyFeel `_stoneRumble` / `_freeRumble` | 0.7, 0.2, 0.3 / 0.3, 0.75, 0.15 |
| Te atrapan / te meten en la jaula | el gnomo | GnomeCapture `_caughtRumble` / `_cagedRumble` | 0.5, 0.35, 0.2 / 0.75, 0.4, 0.35 |
| El gnomo se te escapa de las manos | el campista | GnomeCapture `_escapeRumble` | 0.35, 0.6, 0.15 |
| Pulsación de la aguja (piedra y jaula) | el gnomo | GazeFeedbackHUD | fuera del verde 0.45, 0.15, 0.12; en el verde 0.15, 0.5, 0.07 |
| Fogata encendida / apagada | todos | MatchHUD | 0.35, 0.45, 0.25 / 0.2, 0.45, 0.2 |
| Fin de la partida | todos | MatchHUD | victoria 0.4, 0.9, 0.45; derrota 0.6, 0.15, 0.6 |
| Estalla una travesura principal (miel, piña) | todos los que la ven | PrankCinematic.OnPrankBurst | 0.75, 0.8, 0.4 |
| Revienta un medallón (travesura hecha ahí) | el gnomo cerca | CampistaRageView | normal 0.15, 0.45, 0.1; principal 0.3, 0.6, 0.15 |
| Berrinche del campista | todos | CampistaRageView | 0.25, 0.35, 0.2 |

Los que tienen campo (`_xxxRumble`, un Vector3) se ajustan en el inspector. Un gnomo bot nunca hace vibrar el mando del
anfitrión: Kickable y GnomeCapture comprueban `PlayerCharacter.IsLocalHumanObject`.
