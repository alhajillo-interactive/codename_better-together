# Pendientes de bots (2026-12-15)

- **Probar en Unity**: nada de esto se compiló ni se jugó en el editor (sí pasan la revisión de sintaxis y 16 pruebas de lógica fuera de Unity). Lista de prueba en `Docs/plan-bots-ia.md` §4.
- **Latas (+2 de furia)**: no existe un objeto lata para tirarle al campista. Falta el objeto, el golpe y llamar a `CamperRage.Add`.
- **Silla para descansar**: solo plan (§3 del plan).
- **Miel en su poste**: los bots todavía no arman torres para bajarla. Hoy un bot la lleva solo si un humano la deja en el suelo y nadie la toma en 10 s.
- **"Cambiar el aceite por la miel y regresar a dejarlo"**: no quedó claro. Hoy el bot planta la miel en el motor y se aleja del campista.
- **Código de cocina del campista** (salchicha, cerillos, parrilla): solo se usa en escenas sin auto. Se puede borrar si `Alturas`, `AlturasTutorial` y `Biblioteca` ya no se usan.
- **Ajustar en juego**: alcance e intensidad de la linterna, tamaño de la barra y de las caritas, +20 por desastre, 2,5 s de berrinche.
