# Imperio Animal: hoja de ruta

**Fase actual:** 1. Fundamentos del mundo
**Estado:** terminada y comprobada el 30/12/2026; pendiente de la revisión del responsable
**Siguiente tarea:** revisión de la Fase 1 por el responsable del proyecto. La Fase 2 **no empieza sin su autorización**.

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
- Letras ausentes de forma intermitente en el juego compilado: se usa una fuente preparada de antemano. 9 de 9 arranques correctos tras el cambio.
- Velo y puntos blancos en el terreno: Unity 6.7 tomaba el brillo del alfa de la textura.
- Compilación de más de 10 minutos: solo se genera para DirectX 12. Ahora tarda unos 20 s (unos 5 minutos la primera vez en un equipo nuevo).

### Limitaciones y errores conocidos
- Árboles, hierba, rocas y texturas son **provisionales**, creados por código. De cerca los árboles se ven estilizados; se sustituirán por modelos definitivos (Fase 10, o antes si se adquieren).
- La roca se estira en las paredes más verticales.
- Las matas de hierba dejan de verse a 170 m; el cambio puede notarse a ras de suelo.
- El tacto de la cámara no lo ha valorado todavía una persona; se ajusta en `Settings/CameraRigSettings`.
- El modo de fuente estática está marcado como obsoleto por Unity: habrá que revisarlo al cambiar de versión.
- Requiere DirectX 12.
- No hay sonido, ciclo de día ni guardado: no pertenecen a esta fase.

---

## Fase 2. Sistema de construcción
- [ ] Modo construcción y comandos con deshacer
- [ ] Colocación con vista previa y validación (pendiente, agua, solapamiento)
- [ ] Rotación, cuadrícula opcional y colocación libre
- [ ] Vallas por tramos que se adaptan al terreno, con puertas
- [ ] Caminos
- [ ] Primeros edificios: establo, granero, refugio, comedero y bebedero
- [ ] Selección y eliminación
- [ ] Retirada de árboles al construir
- [ ] Guardado y carga de lo construido

**Resultado esperado:** construir una pequeña granja sobre el terreno.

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
| Compilar | `Imperio Animal > Compilar para Windows` → `Builds/Windows/ImperioAnimal.exe` |
| Pasar las pruebas | `Window > General > Test Runner` |
| Capturas y rendimiento | `ImperioAnimal.exe -ia-tour "C:\carpeta"` |

> Regenerar el mundo **sobrescribe** `Generated/` y la escena `World.unity`.
