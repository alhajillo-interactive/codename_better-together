# Área de los gnomos: nada se lanza ni aparece fuera

Pedido de Bryan (2026-12-17): «No quiero que se puedan lanzar cosas fuera del espacio que pueden acceder los gnomos, ni que spawnen cosas fuera de ese espacio».

El área es el NavMesh horneado para el agente **Gnomo** (si no está horneado, cualquier NavMesh, igual que `BotNavigator`). Código: `Interaction/GnomeArea.cs` y `Interaction/Carryable.GnomeArea.cs`. Solo afecta a objetos con **Throwable** activo; se apaga por objeto con **Keep In Gnome Area**.

## Qué hace
- **En el aire:** si un objeto lanzado (por jugador o bot) pasa más de **Gnome Wall Margin** (2,5 m) del borde del NavMesh, choca con una pared invisible: vuelve sobre el último punto de dentro y cae ahí. El margen deja pasar por encima de un carro o una carpa.
- **Al quedar quieto** (**Gnome Area Rest Seconds**, 0,5 s): si ningún gnomo lo alcanza (a más de **Gnome Area Margin**, 1,5 m, del NavMesh, o más de **Gnome Reach Height**, 2 m, por encima, como un techo), reaparece con el sonido de respawn en el punto de NavMesh más cercano.
- **Al aparecer:** un punto de inicio (escena, `MissionLayout` o escondite de herramientas) que no está sobre el NavMesh se mueve al punto más cercano, con aviso en la consola. Solo cuenta el plano del suelo, así que un objeto puesto alto a propósito (la miel del poste) se queda.
- El menú **GnoMore/V2/Lanzables/Repartir objetos lanzables en AlturasRed** ahora coloca sobre el NavMesh de los gnomos y avisa si mueve un punto.

## Probar
1. Hornear el NavMesh del agente Gnomo en AlturasRed si cambió la escena.
2. Volver a correr el menú de lanzables y guardar la escena.
3. En Play, lanzar objetos hacia los bordes, al techo de la camper y por encima del carro.

## Tecla L (solo editor)
En Play Mode, **L** reproduce la cinemática de la miel sobre el motor y el campista corre de las abejas. No cambia la ira, las barreras ni la partida, y no da la victoria. No existe en builds. Antes era la M, que también es la tecla del micrófono (`PlayerVoice`); en partidas la L no la usa nada más (solo `HeightTestWalker`, de look-dev, para la risa).
