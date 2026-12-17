# Avisos de misión, bots más proactivos y medidor de enojo (Dec 17 2026)

Pedido de Bryan: "que los bots sean un poco más proactivos en tratar de hacer las misiones" y "que haya un mensaje cuando
cualquiera esté haciendo algún paso de la misión, que todos sepamos. Menos el campista."

## Avisos de misión (`UI/MissionFeedHUD.cs`)
- Solo gnomos (el campista nunca los ve), arriba a la derecha bajo los compañeros, con el marco de piedra y pergamino
  (`Resources/TableroMisiones`, borde reducido con `pixelsPerUnitMultiplier` 5.5). Nombre del gnomo en verde.
- Máximo 3 a la vez, el más nuevo arriba. Los demás esperan en cola; el más viejo se va antes para darles lugar.
  Entran deslizándose desde la derecha con un pequeño rebote y salen con un desvanecido. 4.5 s cada uno.
- Pasos que avisa: golpe al campista (primera misión), miel robada (se repite si el campista la recupera), miel escondida,
  campista recuperó la miel, campista se comió la miel, un gnomo lleva la miel al motor ("¡distraigan al campista!"),
  miel en el motor, un gnomo lleva la piña, piña en el escape.
- Todo sale de estado replicado (CarRepair y quién sostiene la miel o la piña) y del RPC de golpe de lanzamiento
  (`Carryable.ThrowHitSeen`), así que lo ven igual todos los gnomos. Al jugador que hizo el paso no se le repite.
- Lo crea `BotFeedbackHUD` (el HUD del gnomo local). Canvas propio, orden 55 (bajo las burbujas de bots, 60).
- Textos: claves `aviso.*` al final de `Resources/Textos.txt`.

## Bots más proactivos
- Buscan el siguiente paso cada 2-5 s (antes 6-14), esperan 4 s a que un humano tome un ingrediente (antes 10),
  vuelven a intentar a los 20 s tras rendirse (antes 60) y piden cebo cada 4 s (antes 8).
- Primera misión ("Hazlo enojar"): un bot busca un objeto lanzable (hasta 30 m) y se lo lanza al campista bot desde fuera
  de su radio de miedo, sin esperar a nadie (reusa el lanzador de la miel, `GnomeBotBrain.Lure.cs`). Con un campista humano
  los bots aún no lanzan.

## Cuadro verde detrás de la cara del medidor de enojo
- `MatchHUD.prefab` apunta a dos sprites que no están en el repo (guid ac35e028… para el brillo "Calor" y las nubes de vapor,
  guid 98c3f564… para las burbujas). Una Image con sprite faltante dibuja un cuadrado del color: el brillo "Calor" es verde
  con poco enojo, de ahí el cuadro verde.
- `CamperRageView.Prepare` pone sprites redondos generados (`UI/SoftSprites.cs`) cuando faltan y avisa en consola. Cuando se
  suban las imágenes reales, el reemplazo deja de usarse solo.
