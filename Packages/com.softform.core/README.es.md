<div align="center">

<img src="https://raw.githubusercontent.com/zillazh3/Softform/main/assets/icon/softform_logo_oscuro.png" alt="Logo de Softform" width="140">

# Softform

**Física de cuerpo blando para avatares de VRChat (pechos y glúteos).**

### [**Página de instalación &rarr; zillazh3.github.io/Softform**](https://zillazh3.github.io/Softform/)

[Instalación](#instalación) &nbsp;&middot;&nbsp; [Inicio rápido](#inicio-rápido) &nbsp;&middot;&nbsp; [Cómo se usa](#cómo-se-usa) &nbsp;&middot;&nbsp; [Costo](#costo-y-presupuesto) &nbsp;&middot;&nbsp; [Preguntas frecuentes](#preguntas-frecuentes) &nbsp;&middot;&nbsp; [English](README.md)

</div>

---

Softform construye las cadenas de PhysBones, los constraints, una capa de FX y un submenú radial al momento de armar el avatar (NDMF + Modular Avatar). El avatar original nunca se modifica.

Requisitos: Unity 2022.3, VRChat Avatars SDK >= 3.10.6, NDMF >= 1.15.0, Modular Avatar >= 1.19.0. La versión en inglés es más detallada.

## Instalación

**Con el VRChat Creator Companion (recomendado)**

1. Abre la **[página de instalación](https://zillazh3.github.io/Softform/)** y pulsa **Add to VCC**. O abre **VCC > Settings > Packages > Add Repository** y pega `https://zillazh3.github.io/Softform/index.json`.
2. En tu proyecto agrega **Softform** desde la lista de paquetes. VCC también instala NDMF y Modular Avatar si faltan.

**Con el .unitypackage** (de los [releases de GitHub](https://github.com/zillazh3/Softform/releases) o de Booth): instala primero el VRChat Avatars SDK, NDMF y Modular Avatar (con VCC) y luego importa el `.unitypackage`.

## Inicio rápido

1. Abre **Tools > Softform > Setup** y elige tu avatar (usa el que tengas seleccionado, o el único de la escena).
2. Softform muestra los huesos de pecho y de glúteo, la malla del cuerpo y los blendshapes de tamaño que encontró por nombre. Corrige lo que esté mal y pulsa **Agregar Softform Breast** y / o **Agregar Softform Glutes**. Un solo deshacer lo quita. Crea un objeto **Softform** bajo el avatar y lo selecciona.
3. Elige un preset en el componente, y sube el avatar o usa Build & Test. Todo se genera al armar el avatar y el componente se elimina del avatar final.

También puedes agregar los componentes a mano: **Softform > Softform Breast** / **Softform > Softform Glutes** en cualquier objeto bajo el avatar, y **Suggest bones by name** en el inspector. Los PhysBones y los contactos sí se simulan en Play; instala Gesture Manager para probar el menú radial.

## Cómo se usa

- El inspector tiene cuatro pestañas: **Setup** (huesos, mesh, tamaño y ajuste), **Physics** (preset, enlace izquierda/derecha, ajuste fino, colisión), **Interaction** (gravedad, tacto, slap, agarre; volumen en los glúteos) e **Info** (qué se va a construir, costo y rank, idioma). Las secciones avanzadas recuerdan cómo las dejaste. Los problemas aparecen arriba de todas las pestañas y muchos tienen un botón para arreglarlos; bajo cada toggle costoso una línea dice qué agrega. El idioma (Auto / English / Español México) se cambia en la pestaña Info.
- **Presets:** 16 presets listos (Natural, Sport, Firm, Perky, Soft, Heavy, Jelly y la familia bouncy). Cada preset puede usar la integración nativa **Simplified** (Pull, Spring) o **Advanced** (Pull, Momentum, Stiffness; la predeterminada) del PhysBone: cada modo conserva sus propios valores y al elegir un preset se respeta tu modo. Puedes editar los valores, **guardar el actual como preset nuevo**, o **importar / exportar JSON** para compartirlos (hay ejemplos en la carpeta `Presets` del paquete). Solo se construye el preset elegido, así que el conteo de PhysBones se mantiene bajo. Con **Mirror L/R**, el lado derecho recibe una pequeña variación fija (**Variación izquierda/derecha**, en porcentaje) para que no se muevan como espejo perfecto. El menú de presets está agrupado de soportado a rebotón y, tras editar, dice «Personalizado, basado en ...» con un botón para volver a ese preset.
- **Glúteos:** los huesos del glúteo ya deben existir y tener pesos en tu avatar (créalos en Blender; Softform no los crea ni los pesa). Hay tres presets (*Glute Natural* por defecto, *Glute Firm*, *Glute Bouncy*), colliders de muslo para sentarse, plano de piso opcional, volumen (aplastar y ensanchar), tacto y nalgada con sonido, partículas y rebote exagerado, y seguimiento del tamaño con tus blendshapes. Los valores son un punto de partida: afínalos en Play.
- **Tacto:** las manos de otros jugadores (y las tuyas) aplastan el pecho o el glúteo al acercarse. *Touch Others* y *Touch Self* pueden estar en **Off** (no se construye), **En el menú** (un toggle) o **Siempre activo** (sin entrada de menú ni bit sincronizado). *Allow Others Grab* agrega un toggle y un segundo juego de PhysBones que otros pueden agarrar (duplica PhysBones y transforms).
- **Tamaño:** si el control de tamaño de tu avatar es un blend tree 1D que anima blendshapes, enuméralos en *Setup > Tamaño y ajuste* y Softform lo sigue. Si lo hacen toggles de VRCFury u otra cosa, activa *Manual size source* y da el parámetro y los pesos.
- **Colisión (pechos y glúteos, igual en los dos):** *Physics > Collision > Avanzado* e *Interaction > Volúmenes de contacto* muestran por lado el **radio del PhysBone** (en metros del mundo, sin importar la escala del rig; *Seguir al collider* o *Manual*, con una curva de radio opcional), el **collider asignado** (cápsula o esfera, radio, estiramiento, offset, rotación y tamaño) y el **contacto de touch** (offset y **radio propio del Touch**, 0 = automático) y el **volumen de detección del slap** (offset y **radio propio del Hit** en metros, 0 = automático; el Hit es independiente del collider, del Contact size y del límite al vecino, y también varía con cada blendshape de tamaño; el slap es un Contact Receiver de VRChat y el empujón físico lo dan los PhysBoneColliders de tus manos). Las unidades son metros (pasos de 1 mm) y grados (pasos de 0.1). **Espejo de colisión** deja los dos lados iguales; los botones *Copiar izquierdo → derecho* / *derecho → izquierdo* copian un lado al otro (por los ejes del avatar, así que huesos con distinto roll también se espejan bien) y dejan ambos libres para ajustar. El radio del PhysBone sigue el tamaño solo en Glúteos (VRChat no puede animar el radio de un PhysBone, así que en Pechos queda siempre en el valor base).
- **Edición en el tamaño de la vista previa:** la barra de tamaño de la vista previa es el estado que editas. Con todos los blendshapes de tamaño en 0, los campos de Collision y los handles de la Scene View cambian los valores base. Con un blendshape mostrándose (al 100 % o en cualquier punto intermedio), los mismos campos y handles cambian el ajuste de ese blendshape, calculado para que con el peso actual veas exactamente lo que pusiste; el grupo Collision indica qué estado estás editando. Ya no hay un panel aparte por blendshape: la lista bajo la barra solo resume los ajustes y deja resetear cada uno.
- **Scene View:** cada volumen del componente seleccionado se dibuja con un trazo oscuro por fuera para que se lea sobre avatares blancos y oscuros: radio del PhysBone con rayas (amarillo), colliders con línea continua (verde), receptores de touch y slap punteados (naranja / magenta), con etiquetas PB / COL / TOUCH / HIT. Lo que queda dentro de la malla se dibuja delgado y tenue, **Rayos X** lo muestra todo a máxima intensidad y **Solo el volumen seleccionado** oculta el resto. Haz clic en un punto (o en una fila de la lista *Volúmenes*) para seleccionar, y usa **Mover / Rotar / Tamaño** en el panel de arriba a la izquierda; los cambios se ven al instante en el inspector y Undo funciona. La **sonda de prueba** (*Collision > Sonda de prueba*) es una esfera que colocas para ver qué volúmenes toca, con *Golpe centrado*, *Casi fallo* y *Lado opuesto*. Es solo una vista geométrica: el slap real se verifica en VRChat.
- **Radio en rigs escalados:** el radio del PhysBone ahora se escribe para que el volumen construido mida lo mismo que la vista previa, incluso con el avatar o las caderas escaladas (VRChat multiplica el radio por la escala de sus transforms). Con escala 1 nada cambia; en un rig escalado el volumen ahora coincide con el valor que pusiste.
- **Menú radial:** cada módulo agrega un submenú; con dos módulos aparece además **All** (`SF/On`, 1 bit) que apaga todo.

| Entrada | Significado | Bit sincronizado |
|---|---|---|
| On | Interruptor general del módulo | sí |
| Gravity | Estirar / aplastar / abrir según la postura | sí |
| Touch Others | Las manos de otros aplastan (si está "En el menú") | sí |
| Touch Self | Tus propias manos aplastan (si está "En el menú") | sí |
| Allow Grab | Otros pueden agarrar (solo si Allow Others Grab está activo) | sí |

## Costo y presupuesto

Build por defecto del módulo de pechos: 3 PhysBones, 6 transforms afectados, 7 contactos y 4 bits sincronizados. El panel de rendimiento muestra el conteo en vivo y el rank en PC / Quest.

**Modos de gravedad.** *Angle* (el predeterminado) lee la postura de dos PhysBones plumb con sus parámetros de ángulo y **no construye contactos de gravedad**: agrega 1-2 PhysBones (2-4 transforms) y deja el build de pechos en 2 contactos. *Plumb* usa un PhysBone plumb y 5 contactos (un sender y Front, Back, Side_L, Side_R). *Solo Upright* usa el parámetro integrado Upright y no necesita nada. *Apagado* quita la gravedad.

| Límite "Excellent" de VRChat (PC) | Valor |
|---|---|
| Componentes PhysBone | 4 |
| Transforms afectados | 16 |
| Colliders | 4 |
| Colisiones por revisar | 32 |
| Contactos | 7 |

Parámetros sincronizados: todos los módulos de Softform juntos usan como máximo 8 bits; el módulo de pechos solo, 5. La pareja por defecto (pechos + glúteos) usa 6.

## Preguntas frecuentes

- **¿Funciona en Quest?** Todavía no: no hay variante para Quest. Cualquier AudioSource (el sonido de la nalgada) deja el avatar en Very Poor en Quest.
- **"No hand PhysBoneColliders found":** agrega VRCPhysBoneColliders a tus manos (se detectan solos en rigs humanoides) o asígnalos en *Hand colliders*.
- **"Base bones are not X-symmetric":** las bases izquierda y derecha están a más de 5 mm de ser espejo; corrige el rig o ignora el aviso.
- **"Existing PhysBone ... will be disabled":** los PhysBones que ya mueven esos huesos se desactivan al armar para que no peleen con Softform.
- **Los colliders no siguen el tamaño cuando lo cambian toggles de VRCFury:** activa *Manual size source* y da el parámetro y los pesos por blendshape.
- **Parámetros sincronizados sobre el presupuesto:** apaga *Allow Others Grab* (el botón de arreglo lo hace), pon un toggle de tacto en *Siempre activo*, o libera memoria de parámetros en otro lado.
- **Seated / AFK:** Softform usa los parámetros Bool integrados de VRChat `Seated` y `AFK`; Softform no los sincroniza.
- **Compatibilidad con Avatar Optimizer (AAO):** Softform elimina su componente antes de Trace and Optimize y solo genera componentes estándar de VRChat y Modular Avatar. No necesitas configurar nada.

El texto en español del inspector está escrito a mano; las correcciones son bienvenidas.

## Créditos y licencia

- Logo de **Lord_Aspen**, usado con su permiso. El logo no está cubierto por la licencia de abajo.
- Los sonidos de nalgada (`Audio/SF_Slap_1..5.wav`) fueron grabados por el autor para Softform y están cubiertos por la licencia.
- Código, presets, sonidos y documentación: MIT, ver [LICENSE.md](LICENSE.md).
