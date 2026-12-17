# Medidor de enojo del campista

Reemplaza al termómetro (arriba a la derecha). Código: `Assets/_Project/Scripts/Repair/RepairHUD.RageMeter.cs`; la lógica del enojo en `CampistaBot.Rage.cs` y `Bot/Logic/CamperRage.cs`. Vista previa: `figma-ref/09-medidor-enojo.png` en los archivos del proyecto.

## Cómo se ve

- Placa de piedra lila con pergamino (`Resources/TableroMisiones`, el mismo marco del tablero), con la cabeza ilustrada del campista saliendo por la izquierda.
- Barra brillante que va de verde a ámbar a rojo, con reflejo, burbujas y una punta que brilla. Dos muescas marcan los tramos de las travesuras grandes (35 y 70).
- Al subir, una parte clara muestra el nuevo nivel al instante y el líquido la alcanza justo después.
- Cada cosa que lo enoja muestra su palabra con los puntos sobre la barra ("+4 ¡Lata!"), sacude la placa y hace que la cabeza cabecee.
- Caras por tercios: molesto, enojado, furioso (`Resources/CampistaMolesto`, `CampistaEnojado`, `CampistaFurioso`), con fundido y sacudida al subir de cara. Furioso tiembla.
- Cerca de furioso la cabeza y la barra brillan en rojo y le sale vapor de las orejas. Cuando ganan los gnomos se sacude fuerte con vapor a tope.
- Etiqueta morada bajo la barra con el nivel: Tranquilo, Molesto, Enojado, ¡Furioso!

## Cuánto suma cada cosa (CampistaBot, inspector)

| Qué | Puntos (de 100) | Campo |
|---|---|---|
| Lata u objeto que le pega | 4 | `_rageThrowPoints` |
| Gnomo bailándole enfrente | 2 por segundo | `_rageDancePoints` |
| Bocina / apagar la fogata (una vez) | 6 / 6 | `_rageHornPoints`, `_rageCampfirePoints` |
| Le roban la miel (una vez) | 10 | `_rageHoneyPoints` |
| Travesura grande (desastre) | 20 | `_rageBigPrankPoints` |

- Las molestias chicas llegan hasta 90 (`_rageAnnoyanceCeiling`); solo las travesuras que ganan llevan a 100.
- Si pasan 20 s sin molestarlo (`_rageCalmAfter`) baja 1 por segundo (`_rageCalmPerSecond`), nunca por debajo de lo que dejaron las travesuras grandes (35 por cada una).
- Los campos tienen nombres nuevos a propósito: los valores viejos guardados en la escena o el prefab no los pisan.
- Al llegar a 35 y a 70 por molestias hace su berrinche, como antes. Con más enojo camina más rápido y patea más fuerte (eso no cambió), así que ahora eso pasa antes.

## Inspector de RepairHUD

Sección "Anger meter": `_rageMeterOn` (apagado = termómetro viejo), `_rageMeterFaces`, `_rageMeterFrame`, velocidad de llenado, retraso de la parte clara y duración de los avisos.

Con un campista humano (sin bot) no hay contador de enojo: el medidor solo sube con las travesuras grandes.
