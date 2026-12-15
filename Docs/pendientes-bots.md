# Pendientes de bots y controles (2026-12-15)

- **Probar en Unity**: nada de esto se compiló ni se jugó en el editor (sí pasan la revisión de sintaxis y 23 pruebas de lógica fuera de Unity). Lista de prueba en `Docs/plan-bots-ia.md` §4 y §5.
- **Animaciones del campista**: volver a correr *GnoMore/V2/Campista/V2: Generar animaciones del campista* (los ciclos ahora son más lentos y vuelve a medir las zancadas). Si los pies patinan, bajar `_walkSpeed` 3 / `_runSpeed` 4,5 del `CampistaBot`. Faltan capturas para revisarlas.
- **Latas**: correr *GnoMore/Pruebas/Crear lata de prueba* y *Colocar 3 latas*. Son modelos de prueba (cilindro rojo); se tiran con clic derecho y no vuelan con física (el vuelo es solo dibujo).
- **Bailar en la torre de gnomos**: no se hizo; el baile se apaga al montar la torre. Probar primero si la pose de arriba aguanta el baile.
- **Gnomo agarrado**: usa el estado de piedra mientras lo cargan, así que se ve teñido de piedra.
- **¿Te persigue?**: el campista solo te agarra si la meta Perseguir le gana a Reparar. Si casi nunca persigue, subir su peso.
- **Silla para descansar**: solo plan (§3 del plan).
- **Miel en su poste**: los bots todavía no arman torres para bajarla. Hoy un bot la lleva solo si un humano la deja en el suelo y nadie la toma en 10 s.
- **Miel en la lata de aceite** (`diseno-partida.md` §6 T1): no se hizo. Hoy se sigue `campista-bot-secuencia.md`: miel en el motor, estalla al reparar. Ponerla en la lata suelta necesita un sitio nuevo en la escena; falta la decisión de Bryan.
- **Código de cocina del campista** (salchicha, cerillos, parrilla): solo se usa en escenas sin auto. Se puede borrar si `Alturas`, `AlturasTutorial` y `Biblioteca` ya no se usan.
- **Ajustar en juego**: alcance e intensidad de la linterna, tamaño de la barra y de las caritas, +20 por desastre, 2,5 s de berrinche, velocidad de la aguja de la jaula, cuánto hay que machacar Space.
