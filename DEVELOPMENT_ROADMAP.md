# Imperio Animal: hoja de ruta

**Fase actual:** 2. Sistema de construcción
**Estado:** terminada y comprobada el 30/12/2026; pendiente de la revisión del responsable
**Siguiente tarea:** revisión de la Fase 2 por el responsable del proyecto. La Fase 3 **no empieza sin su autorización**.

Leyenda: [x] hecho y comprobado · [ ] pendiente

---

## Fase 1. Fundamentos del mundo

- [x] Proyecto de Unity 6 con estructura modular
- [x] Ajustes gráficos (URP, sombras, oclusión ambiental, posprocesado)
- [x] Terreno 3D de 1536 × 1536 m en 9 teselas; zona recorrible de 1000 × 1000 m
- [x] Entorno natural: pradera, bosques, montañas, río, lago, hierba, flores, arbustos y rocas
- [x] Viento, agua con refracción y espuma, cielo con nubes
- [x] Cámara libre: desplazamiento, giro, inclinación, zoom hacia el cursor y suavizado
- [x] Teclado y ratón; desplazamiento opcional con el cursor en el borde
- [x] Ayuda de controles (F1) y menú (Esc)
- [x] Pruebas automáticas y versión compilada para Windows

Autorizada por el responsable el 30/12/2026 y guardada en git.

### Pruebas realizadas
- **22 pruebas automáticas superadas**: 16 de lógica (límites, suavizado y zoom de cámara; continuidad del terreno, río y pradera) y 6 sobre la escena real con teclado y ratón simulados.
- **Juego compilado** revisado con capturas en 7 puntos del mapa.
- **Rendimiento** a 1920 × 1080 en GTX 1660 Super e i5-10400F, sin límite de fotogramas:

| Vista | Media | p99 |
|---|---|---|
| Inicio | 149 fps | 14,0 ms |
| A ras de hierba | 124 fps | 10,2 ms |
| Lago | 124 fps | 14,1 ms |
| Río | 153 fps | 17,1 ms |
| Dentro del bosque | 98 fps | 16,2 ms |
| Aérea | 355 fps | 5,2 ms |
| Montaña | 126 fps | 14,8 ms |

**Errores encontrados y corregidos**
- Letras ausentes de forma intermitente en el juego compilado: se usa una fuente preparada de antemano. El primer arreglo no llegaba a aplicarse en el juego compilado; corregido en la Fase 2 y comprobado con 24 arranques idénticos (antes fallaban 7 de 24).
- Velo y puntos blancos en el terreno: Unity 6.7 tomaba el brillo del alfa de la textura.
- Compilación de más de 10 minutos: solo se genera para DirectX 12. Ahora tarda unos 20 s (unos 5 minutos la primera vez en un equipo nuevo).

### Limitaciones y errores conocidos
- Árboles, hierba, rocas y texturas son **provisionales**, creados por código. De cerca los árboles se ven estilizados; se sustituirán por modelos definitivos (Fase 10, o antes si se adquieren).
- La roca se estira en las paredes más verticales.
- Las matas de hierba dejan de verse a 170 m; el cambio puede notarse a ras de suelo.
- El tacto de la cámara no lo ha valorado todavía una persona; se ajusta en `Settings/CameraRigSettings`.
- La interfaz usa una fuente preparada (Inter, licencia OFL) con el generador de texto clásico. Unity marca ambos como obsoletos: habrá que revisarlos al cambiar de versión.
- Requiere DirectX 12.
- No hay sonido, ciclo de día ni animales: no pertenecen a esta fase.

---

## Fase 2. Sistema de construcción

- [x] Modo construcción (B) con panel, categorías e iconos
- [x] Colocación con vista previa verde o roja y motivo cuando no se puede
- [x] Validación: pendiente, agua, límites del terreno y solapamiento
- [x] Giro de 15° o libre; cuadrícula de 1 m opcional
- [x] Vallas de madera y alambre por tramos, adaptadas al terreno, con cierre automático del recinto
- [x] Puertas que parten de un poste o esquina, se orientan con el ratón y enlazan por el otro extremo; también pueden sustituir a un tramo
- [x] Las puertas se abren y se cierran
- [x] Caminos de tierra y de grava pegados al terreno
- [x] Granero, establo, refugio, comedero y bebedero
- [x] Selección, resalte, traslado y eliminación
- [x] Deshacer y rehacer (200 pasos)
- [x] Árboles y hierba se retiran al construir y vuelven al deshacer
- [x] Guardar (F5) y cargar (F9), con copia de la partida anterior

**Resultado esperado:** construir una pequeña granja sobre el terreno. **Conseguido.**

### Pruebas realizadas
- **49 pruebas automáticas superadas**: 35 de lógica y 14 en la escena real. Una abre el panel y construye con el ratón simulado un corral cerrado con puerta, bebedero y refugio.
- 400 órdenes aleatorias deshechas y rehechas, comparando el resultado paso a paso.
- Granja de muestra a 1920 × 1080: entre 127 y 224 fps.
- Prueba de carga con **7.708 piezas**: 244 fps en vista aérea; cargar esa partida cuesta 0,4 s.

### Ajustes tras la revisión del responsable
- 31/12/2026: las puertas ya no exigen una valla previa. Miden 3 m y se estiran entre 1,5 y 5 m para llegar a un poste cercano.

### Limitaciones y errores conocidos
- Los modelos son provisionales, creados por código.
- Los edificios se apoyan en el punto más alto y sus cimientos cubren el desnivel. **No hay herramientas para allanar o modelar el terreno**: están en la visión general, pero no en la lista de esta fase.
- No hay escalado de piezas, piezas sueltas de pared o tejado, decoración, iluminación ni lagos artificiales.
- Vallas y caminos no se trasladan: se eliminan y se vuelven a trazar. Los caminos son rectos entre dos puntos, sin curvas.
- El comedero, el bebedero y los edificios todavía no tienen función: la reciben con los animales en la Fase 3.
- Construir es gratis hasta la Fase 4.
- Hay una sola partida guardada, y se guarda a mano.
- Regenerar el mundo con otra semilla o tamaño invalida las partidas anteriores; el juego avisa y no las carga.

---

## Fase 3. Primeros animales (tres vacas)
- [ ] Núcleo de simulación separado de la presentación, con tres niveles de detalle
- [ ] Movimiento dentro del corral, evitando vallas y agua
- [ ] Animaciones, hambre, sed, descanso y salud
- [ ] Alimentación e interacción con el entorno
- [ ] Producción de leche

**Resultado esperado:** tres vacas funcionales en un corral construido por el jugador. **Aquí se completa el primer prototipo jugable.**

## Fase 4. Producción y economía
- [ ] Recogida, almacenes e inventario
- [ ] Dinero, ventas, primera tienda y gastos

## Fase 5. Animales avanzados
- [ ] Ovejas, gallinas, cabras y cerdos
- [ ] Reproducción, crías, genética, enfermedades y razas
- [ ] Nuevas especies de forma progresiva

## Fase 6. Trabajadores autónomos
- [ ] Personajes, tareas, desplazamiento, profesiones, contratación, salarios y zonas

## Fase 7. Vehículos
- [ ] Tractores, camiones, todoterrenos, remolques, maquinaria y transporte

## Fase 8. Visitantes y negocios
- [ ] Visitantes, restaurantes, tiendas, mercados, servicios, satisfacción e ingresos

## Fase 9. Expansión del mundo
- [ ] Compra de terrenos, carga progresiva de teselas, biomas, ecosistemas y zonas explorables

## Fase 10. Mejoras gráficas y ambientales
- [ ] Modelos y animaciones definitivos, vegetación, clima, estaciones, día y noche, sonido

## Fase 11. Optimización
- [ ] Grandes cantidades de animales y trabajadores, memoria y mapas grandes

## Fase 12. Multijugador
- [ ] Solo cuando el modo individual sea estable

---

## Cómo trabajar con el proyecto

| Tarea | Cómo |
|---|---|
| Jugar en el editor | Abrir `Assets/_Project/Scenes/World.unity` y pulsar Play |
| Cambiar el mundo | Editar `Settings/WorldDefinition` y usar `Imperio Animal > Regenerar mundo (sin texturas)` |
| Ajustar la cámara | Editar `Settings/CameraRigSettings` |
| Rehacer los modelos construibles | `Imperio Animal > Regenerar piezas construibles` |
| Añadir una pieza | Crear una `Pieza construible` en `Settings/Construction` y añadirla al catálogo |
| Compilar | `Imperio Animal > Compilar para Windows` → `Builds/Windows/ImperioAnimal.exe` |
| Pasar las pruebas | `Window > General > Test Runner` |
| Capturas y rendimiento | `ImperioAnimal.exe -ia-tour "C:\carpeta"`; con `-ia-farm`, sobre una granja de muestra |

> Regenerar el mundo **sobrescribe** `Generated/` y la escena `World.unity`.
