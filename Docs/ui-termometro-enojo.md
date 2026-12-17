# Termómetro de enojo ilustrado

`RepairHUD.RageFaces.cs` viste el termómetro de enojo (arriba a la derecha) con la misma línea gráfica:

- **Marco:** el mismo `Resources/TableroMisiones` (piedra lila y pergamino) detrás del tubo, a escala 0.28. La caja crece a 330x360 y conserva su posición.
- **Cabeza ilustrada:** `Resources/CampistaMolesto`, `CampistaEnojado` y `CampistaFurioso` (las ilustraciones de Bryan, recortadas sin el fondo gris, 296x512, mismo encuadre las tres) reemplazan el retrato dibujado. Tranquilo usa la cara de molesto porque no hay dibujo propio.
- **Etiqueta del nivel:** una píldora berenjena con el nombre (`termometro.nivel0..3` en `Textos.txt`: Tranquilo, Molesto, Enojado, ¡Furioso!).
- **Animación:** fundido de 0.18 s entre caras; al subir de nivel, golpe de escala y sacudida que gira desde la barbilla (12° que se apagan en 0.55 s); en furioso tiembla un poco sin parar; cuando ganan los gnomos se sacude fuerte en lugar de que salga volando la gorra.
- **Tubo y marcas:** el tubo pasa al lado izquierdo del pergamino y los iconos de las marcas (miel, piña) a su derecha. La lógica del líquido, las marcas y el ¡Crac! no cambia.

En el inspector de RepairHUD, sección "Anger thermometer: illustrated look": `_rageIllustrated` (apagado = retrato dibujado de antes), `_rageFrame` (vacío = `Resources/TableroMisiones`), `_rageFaces` (vacío = las de Resources), y los tiempos y grados de la sacudida. Si faltan las imágenes, deja un aviso en consola y conserva el retrato dibujado.
