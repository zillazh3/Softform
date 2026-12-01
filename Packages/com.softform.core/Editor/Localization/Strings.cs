using System.Collections.Generic;

namespace Softform
{
    /// <summary>
    /// The text table: key -> (English, Spanish). Keys: "s." sections, "ui." interface, "dlg." dialogs, "pv." preview, "pf." performance,
    /// "v." validation messages, "fix." fix buttons, "e." enum values, "f." field labels, "t." field tooltips (English optional: the
    /// field's [Tooltip] attribute is the English source). Placeholders are {0}, {1}...; the Spanish text must use the same ones.
    /// </summary>
    public static class Strings
    {
        public static readonly Dictionary<string, (string en, string es)> Table = Build();

        static Dictionary<string, (string en, string es)> Build()
        {
            var d = new Dictionary<string, (string en, string es)>();
            void A(string key, string en, string es) => d[key] = (en, es);

            // ---- sections
            A("s.setup", "Setup", "Configuración");
            A("s.physics", "Physics (preset)", "Física (preset)");
            A("s.gravity", "Gravity and posture", "Gravedad y postura");
            A("s.touch", "Touch", "Touch (contacto)");
            A("s.autofit", "Auto-fit (colliders and size)", "Ajuste automático (colliders y tamaño)");
            A("s.extras", "Extras (intensity)", "Extras (intensidad)");
            A("s.perf", "Performance", "Rendimiento");

            // ---- interface
            A("ui.language", "Language / Idioma", "Language / Idioma");
            A("ui.intro", "Softform adds nothing to your scene. When you build or upload, it adds the breast physics, the touch effects and the menu to a copy of the avatar (through NDMF); the avatar in your scene is not modified.",
                "Softform no agrega nada a tu escena. Al compilar o subir, agrega la física de los pechos, los efectos de touch y el menú a una copia del avatar (con NDMF); el avatar de tu escena no se modifica.");
            A("ui.status", "{0} error(s), {1} warning(s)   |   PC {2}, Quest {3} (this module only)", "{0} error(es), {1} advertencia(s)   |   PC {2}, Quest {3} (solo este módulo)");
            A("ui.statusOk", "Ready   |   PC {0}, Quest {1} (this module only)", "Listo   |   PC {0}, Quest {1} (solo este módulo)");
            A("ui.notes", "Notes ({0})", "Notas ({0})");
            A("ui.needBones", "Assign the base bones in Setup first: nothing is built until then and the previews have nothing to show.",
                "Primero asigna los huesos base en Configuración: hasta entonces no se construye nada y las vistas previas no tienen qué mostrar.");
            A("ui.leftValues", "Left side values", "Valores del lado izquierdo");
            A("ui.basedOn", "Custom, based on '{0}'", "Personalizado, basado en '{0}'");
            A("ui.resetTo", "Reset to '{0}'", "Restablecer a '{0}'");
            A("pg.firm", "Supported and firm", "Soportado y firme");
            A("pg.soft", "Natural to soft", "De natural a suave");
            A("pg.bouncy", "Bouncy", "Con rebote");
            A("pg.saved", "Saved", "Guardados");
            A("pb.motion", "Motion", "Movimiento");
            A("pb.weight", "Weight", "Peso");
            A("pb.limits", "Limits", "Límites");
            A("hands.info", "{0} hand collider(s) found (your own list, or the ones auto-detected under your hands). Every bone of every PhysBone Softform builds is checked against each of them: {1} collision checks for this module. Fewer colliders (just the palms and fingertips) means a better PC rank.",
                "{0} collider(s) de mano encontrado(s) (tu lista, o los que se detectan solos bajo tus manos). Cada hueso de cada PhysBone que construye Softform se revisa contra cada uno: {1} chequeos de colisión en este módulo. Menos colliders (solo palmas y puntas de los dedos) da un mejor rank en PC.");
            A("info.willBuild", "What Softform will build", "Qué va a construir Softform");
            A("info.menu", "Radial menu: Softform > {0}, with {1}.", "Menú radial: Softform > {0}, con {1}.");
            A("info.params", "{0} synced parameter(s): {1}. With two or more Softform modules one more (SF/On) switches them all.",
                "{0} parámetro(s) sincronizado(s): {1}. Con dos o más módulos de Softform, uno más (SF/On) los apaga todos.");
            A("cost.line", "Costs {0}", "Cuesta {0}");
            A("cost.pb", "PhysBone(s)", "PhysBone(s)");
            A("cost.tr", "transform(s)", "transform(s)");
            A("cost.col", "collider(s)", "collider(s)");
            A("cost.chk", "collision check(s)", "chequeo(s) de colisión");
            A("cost.con", "contact(s)", "contacto(s)");
            A("cost.bit", "synced bit(s)", "bit(s) sincronizado(s)");
            A("cost.aud", "audio source(s)", "fuente(s) de audio");
            A("cost.par", "particle system(s)", "sistema(s) de partículas");
            A("pf.noteModule", "These counts are for this module only. VRChat ranks the whole avatar, hair and tail PhysBones included.",
                "Estos conteos son solo de este módulo. VRChat califica el avatar completo, con los PhysBones del pelo y la cola incluidos.");
            A("pf.noteExtras", "These counts are for this module only. VRChat ranks the whole avatar. Audio sources and particle systems are listed but not part of the PC / Quest rank above: check the avatar's rank in the VRChat SDK Control Panel.",
                "Estos conteos son solo de este módulo. VRChat califica el avatar completo. Las fuentes de audio y los sistemas de partículas aparecen en la lista pero no cuentan en el rank de PC / Quest de arriba: revisa el rank del avatar en el VRChat SDK Control Panel.");
            A("ui.noIssues", "No issues.", "Sin problemas.");
            A("ui.suggestBones", "Suggest bones by name", "Sugerir huesos por nombre");
            A("ui.ccAdd", "Add Collider", "Agregar collider");
            A("ui.ccRemove", "Remove Collider", "Quitar collider");
            A("ui.ccPing", "Ping in Hierarchy", "Mostrar en la jerarquía");
            A("ui.ccSkipped", "Custom colliders: {0} already in the list, skipped.", "Colliders propios: {0} ya estaban en la lista, se omitieron.");

            // Tools > Softform > Setup
            A("ui.setup.title", "Softform Setup", "Configuración de Softform");
            A("ui.setup.intro", "Finds the bones, body mesh and size blendshapes by name and adds the Softform component for you. Check the fields, then press Add. Everything can be undone.",
                "Encuentra por nombre los huesos, la malla del cuerpo y los blendshapes de tamaño, y agrega el componente de Softform por ti. Revisa los campos y pulsa Agregar. Todo se puede deshacer.");
            A("ui.setup.avatar", "Avatar", "Avatar");
            A("ui.setup.noAvatar", "Select an avatar (or an object inside it) in the scene.", "Selecciona un avatar (o un objeto dentro de él) en la escena.");
            A("ui.setup.breasts", "Breasts", "Pechos");
            A("ui.setup.glutes", "Glutes", "Glúteos");
            A("ui.setup.compBreast", "Softform Breast", "Softform Breast");
            A("ui.setup.compGlutes", "Softform Glutes", "Softform Glutes");
            A("ui.setup.leftBone", "Left base bone", "Hueso base izquierdo");
            A("ui.setup.rightBone", "Right base bone", "Hueso base derecho");
            A("ui.setup.mesh", "Body mesh", "Malla del cuerpo");
            A("ui.setup.shapes", "Size blendshapes found: {0}", "Blendshapes de tamaño encontrados: {0}");
            A("ui.setup.noShapes", "Size blendshapes found: none", "Blendshapes de tamaño encontrados: ninguno");
            A("ui.setup.detect", "Detect again", "Detectar de nuevo");
            A("ui.setup.add", "Add {0}", "Agregar {0}");
            A("ui.setup.update", "Update {0}", "Actualizar {0}");
            A("ui.setup.exists", "{0} is already on this avatar. Update only fills in the values below; it changes nothing else.",
                "{0} ya está en este avatar. Actualizar solo llena los valores de abajo; no cambia nada más.");
            A("ui.setup.noneFound", "No bones were found by name. Assign them below, or add them to the avatar first.",
                "No se encontraron huesos por nombre. Asígnalos abajo o agrégalos primero al avatar.");
            A("ui.setup.outside", "Both base bones are needed, they must be different and inside this avatar.",
                "Se necesitan los dos huesos base, deben ser distintos y estar dentro de este avatar.");
            A("ui.setup.glutesNote", "The glute bones must already exist and have vertex weights (create them in Blender): Softform does not create or weight them.",
                "Los huesos del glúteo ya deben existir y tener pesos en los vértices (créalos en Blender): Softform no los crea ni los pesa.");
            A("ui.presetLibrary", "Preset library", "Biblioteca de presets");
            A("ui.preset", "Preset", "Preset");
            A("ui.custom", "Custom (edited values)", "Personalizado (valores editados)");
            A("ui.naturalDefault", "Natural (default)", "Natural (por defecto)");
            A("ui.saved", "{0} (saved)", "{0} (guardado)");
            A("ui.reset", "Reset to this preset", "Restablecer a este preset");
            A("ui.savePreset", "Save current as new preset...", "Guardar el actual como nuevo preset...");
            A("ui.importJson", "Import JSON...", "Importar JSON...");
            A("ui.exportJson", "Export JSON...", "Exportar JSON...");
            A("ui.presetValues", "Preset values", "Valores del preset");

            // ---- dialogs
            A("dlg.ok", "OK", "Aceptar");
            A("dlg.cancel", "Cancel", "Cancelar");
            A("dlg.assign", "Assign", "Asignar");
            A("dlg.use", "Use", "Usar");
            A("dlg.enable", "Enable", "Activar");
            A("dlg.none", "(none)", "(ninguno)");
            A("dlg.noAvatar", "Place this component inside an avatar first.", "Primero coloca este componente dentro de un avatar.");
            A("dlg.noBoneMatch", "No bone matched Breast, Bust, Chest_L/R, Mune or 胸.", "Ningún hueso coincide con Breast, Bust, Chest_L/R, Mune o 胸.");
            A("dlg.suggestedBonesTitle", "Softform: suggested bones", "Softform: huesos sugeridos");
            A("dlg.suggestedBones", "Left:  {0}\nRight: {1}\n\nAssign these base bones?", "Izquierdo:  {0}\nDerecho: {1}\n\n¿Asignar estos huesos base?");
            A("dlg.noShapeMatch", "No blendshape on the target mesh looks like a breast size (Breast, Boob, Bust, Chest, Mune or 胸).",
                "Ningún blendshape de la malla objetivo parece de tamaño de pecho (Breast, Boob, Bust, Chest, Mune o 胸).");
            A("dlg.suggestedShapesTitle", "Softform: suggested size blendshapes", "Softform: blendshapes de tamaño sugeridos");
            A("dlg.suggestedShapes", "{0}\n\nUse these as the size blendshapes?", "{0}\n\n¿Usar estos como blendshapes de tamaño?");
            A("dlg.importError", "Could not import the preset:\n{0}", "No se pudo importar el preset:\n{0}");
            A("dlg.importTitle", "Import preset", "Importar preset");
            A("dlg.exportTitle", "Export preset", "Exportar preset");
            A("dlg.saveTitle", "Save breast preset", "Guardar preset de pecho");
            A("dlg.newPreset", "New Breast Preset", "Nuevo preset de pecho");
            A("dlg.noBoneMatchGlute", "No bone matched Glute, Butt, Booty or Bum.", "Ningún hueso coincide con Glute, Butt, Booty o Bum.");
            A("dlg.noShapeMatchGlute", "No blendshape on the target mesh looks like a glute size (Glute, Butt, Booty or Bum).",
                "Ningún blendshape de la malla objetivo parece de tamaño de glúteo (Glute, Butt, Booty o Bum).");
            A("dlg.saveMessage", "Choose where to save the preset.", "Elige dónde guardar el preset.");
            A("dlg.readWrite", "This changes the import settings of\n{0}\nand reimports it. The mesh will use more memory in the build. Continue?",
                "Esto cambia la configuración de importación de\n{0}\ny lo reimporta. La malla usará más memoria en el build. ¿Continuar?");

            // ---- collision (shared by Breast and Glutes)
            A("g.collision", "Collision", "Colisión");
            A("cv.glutes", "Glutes", "Glúteos");
            A("cv.breasts", "Breasts", "Pechos");
            A("cv.left", "Left", "Izquierdo");
            A("cv.right", "Right", "Derecho");
            A("cv.empty", "No collision volumes to draw: assign the base bones, fix the setup errors, and leave Play Mode.", "No hay volúmenes de colisión que dibujar: asigna los huesos base, corrige los errores de configuración y sal de Play Mode.");
            A("cv.none","No volume selected", "Ningún volumen seleccionado");
            A("cv.tag.PhysBone", "PB", "PB");
            A("cv.tag.Collider", "COL", "COL");
            A("cv.tag.Hit", "HIT", "HIT");
            A("cv.tag.Touch", "TOUCH", "TOUCH");
            A("cv.tag.Thigh", "THIGH", "MUSLO");
            A("cv.tag.Floor", "FLOOR", "PISO");
            A("cv.tag.Custom", "CUSTOM", "PROPIO");
            A("cv.mirrorCustom", "Mirror L/R", "Espejo I/D");
            A("cv.mirrorTip", "Also edits the custom collider of the other side with the same name (Arm L / Arm R).", "Edita también el collider propio del otro lado con el mismo nombre (Arm L / Arm R).");
            A("cv.sharedWith","also used by {0}", "también lo usa {0}");
            A("cv.kind.PhysBone", "PhysBone radius", "Radio del PhysBone");
            A("cv.kind.Collider", "Collider", "Collider");
            A("cv.kind.Hit", "Slap detection (Hit)", "Detección de slap (Hit)");
            A("cv.kind.Touch", "Touch receiver", "Receptor de touch");
            A("cv.kind.Thigh", "Thigh capsule", "Cápsula de muslo");
            A("cv.kind.Floor", "Floor plane", "Plano de piso");
            A("cv.kind.Custom", "Custom collider", "Collider propio");
            A("cv.mirrorOn", "Mirror collision is on: the right side uses the left values, and any edit changes both. Use the buttons to copy one side onto the other and tune each separately.",
                "Espejo de colisión está activo: el lado derecho usa los valores del izquierdo y cualquier cambio afecta a los dos. Usa los botones para copiar un lado al otro y ajustar cada uno por separado.");
            A("cv.mirrorLR", "Copy left → right (and unlink)", "Copiar izquierdo → derecho (y separar)");
            A("cv.mirrorRL", "Copy right → left (and unlink)", "Copiar derecho → izquierdo (y separar)");
            A("cv.backToBase", "Back to base values", "Volver a los valores base");
            A("cv.shapeTitle", "Collision shape and size", "Forma y tamaño de la colisión");
            A("cv.sectionRadius", "PhysBone radius (what touches colliders and is grabbed)", "Radio del PhysBone (lo que toca colliders y se agarra)");
            A("cv.sectionCollider", "Assigned collider (what the other side's PhysBone collides with)", "Collider asignado (contra lo que choca el PhysBone del otro lado)");
            A("cv.sectionTouch", "Touch contact (Contact Receiver)", "Contacto de touch (Contact Receiver)");
            A("cv.touchInfo", "The contact that flattens the region when a hand presses it. Its place and size are its own: they do not depend on the collider, Contact size or the neighbour limit once you set a radius.", "El contacto que aplasta la región cuando una mano la presiona. Su lugar y tamaño son propios: ya no dependen del collider, del Contact size ni del tope del lado vecino cuando pones un radio.");
            A("cv.sectionHit", "Slap detection volume (Contact Receiver)", "Volumen de detección del slap (Contact Receiver)");
            A("cv.sectionVolumes", "Volumes (click to select in the Scene View)", "Volúmenes (clic para seleccionar en la Scene View)");
            A("cv.followInfo", "Follows the collider.", "Sigue al collider.");
            A("cv.radiusInfo", "World radius {0:0.000} m · proxy scale {1:0.000} · value sent to the PhysBone {2:0.000}. The preview and the built volume are the same size, whatever the rig's scale.",
                "Radio en el mundo {0:0.000} m · escala del proxy {1:0.000} · valor enviado al PhysBone {2:0.000}. La vista previa y el volumen construido miden lo mismo, sin importar la escala del rig.");
            A("cv.slapInfo", "The slap is a VRChat Contact Receiver, kept apart from the collider above (OnEnter, tags Hand and Finger, minimum speed {1:0.##} m/s) on the chain {0}. The physical push comes from your hand PhysBoneColliders: {2}.",
                "El slap es un Contact Receiver de VRChat, aparte del collider de arriba (OnEnter, tags Hand y Finger, velocidad mínima {1:0.##} m/s) en la cadena {0}. El empujón físico viene de tus PhysBoneColliders de las manos: {2}.");
            A("cv.noHands", "none found", "ninguno encontrado");
            A("cv.notBuilt", "not built", "no se construye");
            A("tool.move", "Move", "Mover");
            A("tool.rotate", "Rotate", "Rotar");
            A("tool.size", "Size", "Tamaño");
            A("tool.slap", "Slap", "Slap");
            A("tool.slapTip", "Select this side's slap (Hit) volume and size it. The radius is in meters at the size the preview bar shows: with a size blendshape showing, it is saved as that blendshape's adjustment.", "Selecciona el volumen del slap (Hit) de este lado y ajusta su tamaño. El radio es en metros al tamaño que muestra la barra de la vista previa: con un blendshape de tamaño visible, se guarda como el ajuste de ese blendshape.");
            A("tool.touch", "Touch", "Touch");
            A("tool.touchTip", "Select this side's touch contact and size it. The radius is in meters at the size the preview bar shows: with a size blendshape showing, it is saved as that blendshape's adjustment.", "Selecciona el contacto de touch de este lado y ajusta su tamaño. El radio es en metros al tamaño que muestra la barra de la vista previa: con un blendshape de tamaño visible, se guarda como el ajuste de ese blendshape.");
            A("tool.contactRadius", "Radius in meters of the selected contact (Touch or Slap), at the previewed size.", "Radio en metros del contacto seleccionado (Touch o Slap), al tamaño de la vista previa.");
            A("tool.bone", "Bone", "Hueso");
            A("tool.boneTip", "Highlight this volume's bone in the Hierarchy (the selection does not change).", "Resalta el hueso de este volumen en la Hierarchy (la selección no cambia).");
            A("probe.title", "Test probe (geometric preview)", "Sonda de prueba (vista previa geométrica)");
            A("probe.note", "A ball you place in the Scene View to see which volumes it overlaps. It only checks geometry: a real slap also needs a hand moving fast enough and VRChat's own contact rules, so check the actual response in VRChat.",
                "Una esfera que colocas en la Scene View para ver qué volúmenes toca. Solo revisa geometría: un slap real también necesita una mano con suficiente velocidad y las reglas de contactos de VRChat, así que verifica la respuesta real en VRChat.");
            A("probe.enable", "Show the probe", "Mostrar la sonda");
            A("probe.target", "Test against", "Probar contra");
            A("probe.thisModule", "This module", "Este módulo");
            A("probe.otherModule", "The other module", "El otro módulo");
            A("probe.both", "Both modules", "Ambos módulos");
            A("probe.radius", "Probe radius (m)", "Radio de la sonda (m)");
            A("probe.centered", "Centered hit", "Golpe centrado");
            A("probe.nearMiss", "Near miss", "Casi fallo");
            A("probe.opposite", "Opposite side?", "¿Lado opuesto?");
            A("probe.none", "Overlaps nothing", "No toca nada");
            A("probe.label", "Probe (geometric)", "Sonda (geométrica)");
            A("probe.noHit", "This side has no Hit receiver. Turn on Impact (slap) and Touch first.", "Este lado no tiene receptor Hit. Activa antes el Impacto (slap) y el Touch.");
            A("probe.oppositeYes", "A hit centered on the {0} side also reaches the opposite Hit receiver ({1:0.0} cm deep): the other side would trigger too. Reduce the Hit size or move it outward.",
                "Un golpe centrado en el lado {0} también alcanza el receptor Hit opuesto ({1:0.0} cm adentro): el otro lado también se activaría. Reduce el tamaño del Hit o muévelo hacia afuera.");
            A("probe.oppositeNo", "A hit centered on the {0} side does not reach the opposite Hit receiver.", "Un golpe centrado en el lado {0} no alcanza el receptor Hit opuesto.");
            A("e.PhysBoneRadiusMode.FollowCollider", "Follow collider", "Seguir al collider");
            A("e.PhysBoneRadiusMode.Manual", "Manual", "Manual");
            A("e.ColliderShape.Capsule", "Capsule", "Cápsula");
            A("e.ColliderShape.Sphere", "Sphere", "Esfera");
            A("f.mirrorCollision", "Mirror collision", "Espejo de colisión");
            A("t.mirrorCollision", null, "Activado: el lado derecho usa los valores de colisión del izquierdo. Desactivado: cada lado tiene los suyos (radio del PhysBone, collider, receptor de slap y cápsulas de muslo).");
            A("f.physBoneRadiusMode", "PhysBone radius from", "Radio del PhysBone desde");
            A("t.physBoneRadiusMode", null, "Seguir al collider: el radio sale de la forma del collider (por defecto en los pechos). Manual: usa el radio que pongas (por defecto en los glúteos).");
            A("f.colliderShape", "Collider shape", "Forma del collider");
            A("t.colliderShape", null, "Cápsula o esfera. La esfera ignora el estiramiento y la rotación.");
            A("f.colliderRotation", "Collider rotation (°)", "Rotación del collider (°)");
            A("t.colliderRotation", null, "Rotación del collider en grados, en el marco del avatar (X hacia afuera, Y arriba, Z adelante; espejada en el lado derecho). Solo cápsulas.");
            A("f.radiusCurve", "Radius curve", "Curva del radio");
            A("t.radiusCurve", null, "Escala el radio del PhysBone a lo largo de la cadena (0 = base, 1 = punta). Una curva plana en 1 deja el radio constante.");
            A("f.touchOffset", "Touch offset (m)", "Offset del Touch (m)");
            A("t.touchOffset", null, "Mueve el contacto de touch, en metros, desde su lugar por defecto: X hacia afuera (espejado en el derecho), Y arriba, Z adelante. Es independiente del collider.");
            A("f.touchRadius", "Touch radius (m, 0 = auto)", "Radio del Touch (m, 0 = auto)");
            A("t.touchRadius", "Radius of the touch contact in meters, on its own: it does not depend on the collider, Contact size or the neighbour limit. 0 = automatic (collider size x Contact size).", "Radio del contacto de touch en metros, por sí solo: no depende del collider, del Contact size ni del tope del lado vecino. 0 = automático (tamaño del collider x Contact size).");
            A("f.hitOffset", "Slap volume offset (m)", "Offset del volumen de slap (m)");
            A("t.hitOffset", null, "Mueve el volumen de detección del slap, en metros, desde su lugar por defecto: X hacia afuera (espejado en el derecho), Y arriba, Z adelante. Es independiente del collider.");
            A("f.hitRadius", "Slap volume radius (m, 0 = auto)", "Radio del volumen de slap (m, 0 = auto)");
            A("t.hitRadius", "Radius of the slap detection volume in meters, on its own: it does not depend on the collider, Contact size or the neighbour limit. 0 = automatic (the touch receiver size).", "Radio del volumen de detección del slap en metros, por sí solo: no depende del collider, del Contact size ni del tope del lado vecino. 0 = automático (el tamaño del receptor de touch).");
            A("f.hitSizeScale", "Slap volume size", "Tamaño del volumen de slap");
            A("t.hitSizeScale", null, "Multiplicador del tamaño del volumen de detección del slap. Es independiente del collider.");
            A("f.collisionRight", "Right side collision values", "Valores de colisión del lado derecho");
            A("t.collisionRight", "Collision values of the right side, used when Mirror collision is off.", "Valores de colisión del lado derecho, se usan cuando Espejo de colisión está desactivado.");

            // ---- preview
            A("pv.title", "Preview (scene view)", "Vista previa (escena)");
            A("pv.gluteColliders", "Thigh capsules (green; red = the size you asked for)", "Cápsulas de muslo (verde; rojo = el tamaño que pediste)");
            A("pv.colliders", "Colliders (green, solid) and thigh capsules (cyan)", "Colliders (verde, línea continua) y cápsulas de muslo (cian)");
            A("pv.touch", "Touch receivers (orange) and slap receivers (magenta), dotted", "Receptores de touch (naranja) y de slap (magenta), punteados");
            A("pv.physbone", "PhysBone radius (yellow, dashed)", "Radio del PhysBone (amarillo, rayas)");
            A("pv.selectedOnly", "Selected volume only", "Solo el volumen seleccionado");
            A("pv.xray", "X-ray (everything through the mesh)", "Rayos X (todo a través de la malla)");
            A("pv.selectedOnlyShort", "Selected only", "Solo selección");
            A("pv.xrayShort", "X-ray", "Rayos X");
            A("pv.keys", "Size keys (dim capsules, one per measured size)", "Tamaños medidos (cápsulas tenues, una por tamaño)");
            A("pv.noPlay", "The preview is not available in Play Mode.", "La vista previa no está disponible en Play Mode.");
            A("pv.fixErrors", "Fix the setup errors to preview the colliders.", "Corrige los errores de configuración para ver los colliders.");
            A("pv.needMesh", "Assign the target mesh (the body) to fit the colliders to it. Without it they are spheres sized from the bone chain.",
                "Asigna la malla objetivo (el cuerpo) para ajustar los colliders a ella. Sin malla son esferas del tamaño de la cadena de huesos.");
            A("pv.manualInfo", "Manual mode: set Manual radius, Manual stretch, Collider size scale and Collider offset in Physics > Collision (Advanced) and watch the green capsules in the scene view. Nothing is measured from the mesh.",
                "Modo manual: ajusta Radio manual, Estiramiento manual, Escala del collider y Offset del collider en Física > Colisión (Avanzado) y mira las cápsulas verdes en la escena. No se mide nada de la malla.");
            A("pv.autoOk", "AutoDetect (experimental): fitted to the body mesh. {0}", "AutoDetect (experimental): ajustado a la malla del cuerpo. {0}");
            A("pv.fail", "Could not measure the body ({0}): {1}\nUsing spheres from the bone chain.", "No se pudo medir el cuerpo ({0}): {1}\nSe usan esferas de la cadena de huesos.");
            A("pv.redetect", "Re-detect size curve", "Re-detectar curva de tamaño");
            A("pv.measure", "Measure now", "Medir ahora");
            A("pv.noCurve", "Size-based gravity is on but no size curve was detected (see Size blendshapes below), so gravity stays constant.",
                "La gravedad por tamaño está activa pero no se detectó una curva de tamaño (ver Blendshapes de tamaño), así que la gravedad queda constante.");
            A("pv.size", "Size", "Tamaño");
            A("pv.following", "Following the avatar: parameter '{0}' (keys {1}), loads at {2}.", "Siguiendo al avatar: parámetro '{0}' (valores {1}), carga en {2}.");
            A("pv.sizeShapes", "Size blendshapes", "Blendshapes de tamaño");
            A("pv.noTree", "No blend tree on this avatar drives these shapes, so the colliders are measured at the weights set here. VRCFury toggles are not parsed.",
                "Ningún blend tree de este avatar maneja estas formas, así que los colliders se miden con los pesos puestos aquí. Los toggles de VRCFury no se leen.");
            A("pv.gluteNeedMesh", "Assign the target mesh (the body) so Softform can see the size blendshapes and measure how the glutes change size.",
                "Asigna la malla objetivo (el cuerpo) para que Softform vea los blendshapes de tamaño y mida cómo cambian los glúteos.");
            A("pv.gluteNoTree", "No blend tree on this avatar drives these shapes, so nothing follows a size slider yet: the sliders below only preview the shapes on the body. If your slider is built another way (VRCFury toggles are not parsed), turn on Manual size source.",
                "Ningún blend tree de este avatar maneja estas formas, así que nada sigue un slider de tamaño todavía: los sliders de abajo solo muestran las formas en el cuerpo. Si tu slider está hecho de otra forma (los toggles de VRCFury no se leen), activa la fuente de tamaño manual.");
            A("pv.notFound", "not found on the target mesh", "no se encontró en la malla objetivo");
            A("pv.previewing", "Previewing: the body blendshapes are overridden. They are restored on Reset, when you select something else, before Play and before saving the scene.",
                "Vista previa activa: los blendshapes del cuerpo están modificados. Se restauran con Reiniciar, al seleccionar otra cosa, antes de Play y antes de guardar la escena.");
            A("pv.reset", "Reset preview", "Reiniciar vista previa");
            A("pv.enableRW", "Enable Read/Write on the model (fallback)", "Activar Read/Write en el modelo (alternativa)");
            A("ms.title", "Manual size source", "Fuente de tamaño manual");
            A("ms.needParam", "Set Size Parameter and at least one size blendshape (above), then the weights at the lowest, neutral and highest parameter value.",
                "Pon el Parámetro de tamaño y al menos un blendshape de tamaño (arriba), y luego los pesos en el valor más bajo, neutral y más alto del parámetro.");
            A("ms.help", "Weight (0-100) of each size blendshape when '{0}' is {1} (min), {2} (neutral, the value the avatar loads with) and {3} (max).",
                "Peso (0-100) de cada blendshape de tamaño cuando '{0}' vale {1} (mín), {2} (neutral, el valor con el que carga el avatar) y {3} (máx).");
            A("ms.row", "{0} (min / neutral / max)", "{0} (mín / neutral / máx)");
            A("adj.title", "Size adjustments (edited at the previewed size)", "Ajustes por tamaño (se editan en el tamaño de la vista previa)");
            A("adj.help", "Move the size bar above to a blendshape's extreme (or any point), then change the collider, the Hit volume or the PhysBone radius in the Collision group or with the Scene View handles: the change is saved as that blendshape's adjustment. With the bar at 0 you edit the base values.",
                "Mueve la barra de tamaño de arriba a un extremo del blendshape (o a cualquier punto) y cambia el collider, el volumen Hit o el radio del PhysBone en el grupo Collision o con los handles de la Scene View: el cambio se guarda como el ajuste de ese blendshape. Con la barra en 0 editas los valores base.");
            A("adj.none", "No adjustments yet.", "Todavía no hay ajustes.");
            A("adj.reset", "Reset", "Restablecer");
            A("adj.s.offset", "offset", "offset");
            A("adj.s.rotation", "rotation", "rotación");
            A("adj.s.size", "size", "tamaño");
            A("cv.stateBase", "Editing the base values: every size blendshape is at 0. To edit a size instead, move the size bar in Setup > Size and fit.",
                "Editando los valores base: todos los blendshapes de tamaño están en 0. Para editar un tamaño, mueve la barra de tamaño en Configuración > Tamaño y ajuste.");
            A("cv.stateShape", "Editing the adjustment of '{0}' (weight {1} %). What you change here only applies at this size. Use the button to go back to the base values.",
                "Editando el ajuste de '{0}' (peso {1} %). Lo que cambies aquí solo aplica a este tamaño. Usa el botón para volver a los valores base.");
            A("cv.pbBaseOnly", "The breast PhysBone radius is a base value: VRChat cannot change it with the size.", "El radio del PhysBone del pecho es un valor base: VRChat no lo puede cambiar con el tamaño.");

            // ---- performance
            A("pf.fixErrors", "Fix the setup errors to see the counts.", "Corrige los errores de configuración para ver los conteos.");
            A("pf.count", "Count", "Cantidad");
            A("pf.physBones", "PhysBone components", "Componentes PhysBone");
            A("pf.transforms", "Affected transforms", "Transforms afectados");
            A("pf.colliders", "Colliders", "Colliders");
            A("pf.checks", "Collision checks", "Chequeos de colisión");
            A("pf.contacts", "Contacts", "Contactos");
            A("pf.constraints", "Constraints", "Constraints");
            A("pf.audio", "Audio sources", "Fuentes de audio");
            A("pf.particles", "Particle systems", "Sistemas de partículas");
            A("pf.bits", "Synced bits", "Bits sincronizados");
            A("pf.overall", "Overall", "General");
            A("pf.title", "Performance   (PC {0} / Quest {1})", "Rendimiento   (PC {0} / Quest {1})");

            // ---- validation (the English text is also what the build log shows)
            A("v.noAvatar", "Place this component inside an avatar (a parent needs a VRCAvatarDescriptor).", "Coloca este componente dentro de un avatar (un padre necesita un VRCAvatarDescriptor).");
            A("v.noBase", "Assign at least one base bone.", "Asigna al menos un hueso base.");
            A("v.oneSide", "Only one side is assigned (allowed for testing).", "Solo hay un lado asignado (permitido para pruebas).");
            A("v.outside", "'{0}' is not inside the avatar.", "'{0}' no está dentro del avatar.");
            A("v.nested", "Left and right base bones must be separate, non-nested bones.", "Los huesos base izquierdo y derecho deben ser huesos distintos y no anidados.");
            A("v.parent", "Both base bones must share the same parent.", "Ambos huesos base deben tener el mismo padre.");
            A("v.symmetry", "Base bones are not X-symmetric: off by {0:0.0} mm (limit {1:0} mm).", "Los huesos base no son simétricos en X: diferencia de {0:0.0} mm (límite {1:0} mm).");
            A("v.chain", "{0}", "{0}");
            A("v.constraint", "'{0}' already has a VRCRotationConstraint; Softform needs to drive that bone.", "'{0}' ya tiene un VRCRotationConstraint; Softform necesita controlar ese hueso.");
            A("v.viewPosition", "Avatar ViewPosition is not set up: gravity sensors will use a fallback size.", "El ViewPosition del avatar no está configurado: los sensores de gravedad usarán un tamaño por defecto.");
            A("v.upright", "Upright only: squash from the built-in Upright parameter, no posture direction and no splay.", "Solo Upright: aplastamiento con el parámetro integrado Upright, sin dirección de postura y sin splay.");
            A("v.angle", "Angle mode: the posture comes from two PhysBone angle parameters, with no contacts. Test it in VRChat (standing, face down, on the back, on each side) before you rely on it.", "Modo Angle: la postura sale de dos parámetros de ángulo de PhysBone, sin contactos. Pruébalo en VRChat (de pie, boca abajo, boca arriba y de cada lado) antes de depender de él.");
            A("v.noShape", "Blendshape '{0}' not found on '{1}': it will not be driven. The bones still do the deformation.", "No se encontró el blendshape '{0}' en '{1}': no se va a manejar. Los huesos igual hacen la deformación.");
            A("v.noWeights", "'{0}' and the bones below it have no vertex weights in '{1}'.", "'{0}' y los huesos debajo de él no tienen pesos de vértices en '{1}'.");
            A("v.existingPb", "Existing PhysBone on '{0}' targets the base bones and will be disabled at build.", "Hay un PhysBone en '{0}' que apunta a los huesos base; se va a desactivar al compilar.");
            A("v.ccEmpty", "Custom colliders: {0} empty slot(s) will be ignored at build.", "Colliders propios: {0} espacio(s) vacío(s) se van a ignorar al construir.");
            A("v.ccOutside", "Custom collider '{0}' is not under this avatar: it will be ignored at build.", "El collider propio '{0}' no está dentro de este avatar: se va a ignorar al construir.");
            A("v.noHands","No hand PhysBoneColliders found: your own hands will not push the breasts or glutes. Add VRCPhysBoneColliders to your hands (auto-detected on humanoid rigs) or assign them in Hand Colliders.",
                "No se encontraron PhysBoneColliders en las manos: tus propias manos no van a empujar los pechos ni los glúteos. Agrega VRCPhysBoneColliders a tus manos (se detectan solos en rigs humanoides) o asígnalos en Colliders de las manos.");
            A("v.bits", "Synced parameters use {0} bits in total across the Softform modules, over the budget of {1} (Allow Others Grab and the Menu touch toggles each add one). Turn some off if the avatar's parameter memory is tight.",
                "Los parámetros sincronizados usan {0} bits en total entre los módulos de Softform, por encima del presupuesto de {1} (Permitir que otros agarren y los toggles de toque en el menú agregan uno cada uno). Desactiva alguno si la memoria de parámetros del avatar está justa.");
            A("v.braMissing", "Bra parameter '{0}' was not found in the avatar's expression parameters or controllers. That is fine when another component (Modular Avatar, VRCFury) creates it at build; otherwise check the name.",
                "No se encontró el parámetro de bra '{0}' en los parámetros de expresión ni en los controllers del avatar. Está bien si otro componente (Modular Avatar, VRCFury) lo crea al compilar; si no, revisa el nombre.");
            A("v.sizeParamEmpty", "Manual size source is on but Size Parameter is empty: the colliders will not follow the size.",
                "La fuente de tamaño manual está activa pero el Parámetro de tamaño está vacío: los colliders no van a seguir el tamaño.");
            A("v.mutual", "Touch Mutual needs Touch Others (other avatars' chest senders): it is not built while Touch Others is Off.",
                "El aplastamiento mutuo necesita Touch de otros (los senders de pecho de otros avatares): no se construye con Touch de otros apagado.");
            A("v.extras", "Touch Top and Touch Impact need Touch Others or Touch Self: they are not built while both are Off.",
                "Touch desde arriba e Impacto necesitan Touch de otros o Touch propio: no se construyen con ambos apagados.");
            A("v.noMesh", "No target mesh is set. '{0}' looks like the body.", "No hay malla objetivo. '{0}' parece ser el cuerpo.");
            A("v.noShapesSet", "Size blendshapes are empty; '{0}' has {1} that look like breast size shapes.", "Los blendshapes de tamaño están vacíos; '{0}' tiene {1} que parecen de tamaño de pecho.");
            A("v.noShapesSetGlute", "Size blendshapes are empty; '{0}' has {1} that look like glute size shapes.", "Los blendshapes de tamaño están vacíos; '{0}' tiene {1} que parecen de tamaño de glúteo.");
            A("v.writeDefaults", "Write Defaults is {0} on this component, but every state of the avatar's FX controller ({2} states) uses {1}. Mixed Write Defaults can break animations. Match it, or change it in Setup > Build options.",
                "Write Defaults está en {0} en este componente, pero todos los estados del controller FX del avatar ({2} estados) usan {1}. Mezclar Write Defaults puede romper animaciones. Iguálalo, o cámbialo en Configuración > Opciones de build.");

            // ---- fix buttons
            A("fix.suggestBones", "Suggest bones by name", "Sugerir huesos por nombre");
            A("fix.useMesh", "Use '{0}'", "Usar '{0}'");
            A("fix.suggestShapes", "Suggest size blendshapes", "Sugerir blendshapes de tamaño");
            A("fix.grabOff", "Turn off Allow Others Grab", "Desactivar Permitir que otros agarren");
            A("fix.manualOff", "Turn off manual size source", "Desactivar la fuente de tamaño manual");
            A("fix.gravShapesOff", "Turn off the Grav_ blendshapes", "Desactivar los blendshapes Grav_");
            A("fix.writeDefaults", "Set Write Defaults to {0}", "Poner Write Defaults en {0}");

            // glutes module
            A("v.gluteNoBase", "Assign at least one glute base bone. The glute bones must already exist and be weighted in your avatar (create them in Blender); Softform does not create them.",
                "Asigna al menos un hueso base de glúteo. Los huesos de glúteo ya deben existir y tener pesos en tu avatar (créalos en Blender); Softform no los crea.");
            A("v.gluteNoWeights", "'{0}' and the bones below it have no vertex weights in any mesh of the avatar. Create and weight the glute bones in Blender first; Softform does not create them. This is only a warning: a mesh merged later (Merge Armature) is not seen here.",
                "'{0}' y los huesos debajo de él no tienen pesos de vértices en ninguna malla del avatar. Primero hay que crear los huesos de glúteo y asignarles pesos en Blender; Softform no los crea. Es solo un aviso: una malla que se une después (Merge Armature) no se ve aquí.");
            A("v.gluteNoThigh", "No thigh bone found for '{0}', so its thigh collider is not built. Assign it in the collider details, or use a humanoid avatar.",
                "No se encontró el hueso del muslo para '{0}', así que no se construye su collider de muslo. Asígnalo en los detalles de los colliders, o usa un avatar humanoide.");
            A("v.gluteThighNoRoom", "The thigh capsule would touch '{0}' at rest even at its smallest size, so it is not built (it would hold the glute displaced all the time). Move it with Thigh offset or turn Thigh colliders off.",
                "El capsule del muslo tocaría '{0}' en reposo incluso en su tamaño mínimo, así que no se construye (mantendría el glúteo desplazado todo el tiempo). Muévelo con el desplazamiento del muslo o desactiva los colliders de muslo.");
            A("v.gluteThighShrunk", "The thigh capsule for '{0}' was shrunk automatically to {1} m (asked: {2} m) so it does not touch the glute at rest.",
                "El capsule del muslo de '{0}' se redujo automáticamente a {1} m (pedido: {2} m) para que no toque el glúteo en reposo.");
            A("v.gluteThighForced", "'Respect my size' is on and the thigh capsule touches '{0}' at rest, so it will hold the glute displaced all the time. Lower the radius, move it with the offset, or turn 'Respect my size' off.",
                "«Respetar mi tamaño» está activado y el capsule del muslo toca '{0}' en reposo, así que mantendrá el glúteo desplazado todo el tiempo. Baja el radio, muévelo con el offset o desactiva «Respetar mi tamaño».");
            A("v.slapNoClip", "Slap sound is on but its clip could not be loaded (Custom with no clip assigned, or the packaged clip is missing), so no sound is built. The slap particles are still built.",
                "El sonido de nalgada está activo pero no se pudo cargar su clip (Personalizado sin clip asignado, o falta el clip del paquete), así que no se construye el sonido. Las partículas sí se construyen.");
            A("f.slapSound", "Slap sound", "Sonido de nalgada");
            A("t.slapSound", null, "Sonido que suena en cada nalgada. Requiere Impacto (golpes). Nalgada 1-5 son los clips incluidos con Softform; Personalizado usa el clip de abajo. Un AudioSource por glúteo, solo al subir el avatar: no hay toggle en el radial. En Quest cualquier AudioSource baja el rank a Very Poor.");
            A("f.slapClip", "Custom clip", "Clip personalizado");
            A("t.slapClip", null, "Tu propio sonido de nalgada, se usa cuando el sonido es Personalizado.");
            A("f.slapVolume", "Slap volume", "Volumen de nalgada");
            A("t.slapVolume", null, "Volumen del sonido de la nalgada.");
            A("f.slapParticles", "Slap particles", "Partículas de nalgada");
            A("t.slapParticles", null, "Un destello corto y líneas de impacto en el glúteo en cada nalgada. Requiere Impacto (golpes). Dos sistemas de partículas por glúteo, solo al subir el avatar.");
            A("f.slapBounce", "Slap bounce", "Rebote de golpe");
            A("t.slapBounce", null, "Rebote después de un golpe. Glúteos: se aplastan, rebotan y tiemblan cerca de un segundo, desvaneciéndose, además de la física. Pecho: se mece arriba y abajo, se aplasta y rebota durante cerca de un segundo, desvaneciéndose. 0 = apagado. Requiere Impacto (golpes). Va en el animator: no usa bits sincronizados.");
            A("e.SlapSound.Off","Off (no sound)", "Apagado (sin sonido)");
            A("e.SlapSound.Slap1", "Slap 1", "Nalgada 1");
            A("e.SlapSound.Slap2", "Slap 2", "Nalgada 2");
            A("e.SlapSound.Slap3", "Slap 3 (long)", "Nalgada 3 (larga)");
            A("e.SlapSound.Slap4", "Slap 4", "Nalgada 4");
            A("e.SlapSound.Slap5", "Slap 5", "Nalgada 5");
            A("e.SlapSound.Custom", "Custom clip", "Clip personalizado");
            A("ui.gluteNaturalDefault","Glute Natural (default)", "Glute Natural (por defecto)");
            A("ui.introGlutes", "Softform adds nothing to your scene. When you build or upload, it adds the glute physics, the touch and slap effects (with sound and particles), the volume effect and the menu to a copy of the avatar (through NDMF); the avatar in your scene is not modified.",
                "Softform no agrega nada a tu escena. Al compilar o subir, agrega la física de los glúteos, los efectos de touch y nalgada (con sonido y partículas), el efecto de volumen y el menú a una copia del avatar (con NDMF); el avatar de tu escena no se modifica.");
            A("f.radius", "Radius", "Radio");
            A("t.radius", null, "Radio del PhysBone en metros, medido en el mundo sin importar la escala del rig: define el área de agarre de cada hueso y qué tanto toca los colliders. Se usa en modo Manual. Con «Limitar radio al lado vecino» nunca pasa de 0.45 × la distancia entre los dos lados.");

            // inspector tabs and groups (Breast and Glutes)
            A("tab.setup", "Setup", "Configuración");
            A("tab.physics", "Physics", "Física");
            A("tab.effects", "Interaction", "Interacción");
            A("tab.info", "Info", "Info");
            A("ui.advanced", "Advanced: {0}", "Avanzado: {0}");
            A("g.bones", "Bones and mesh", "Huesos y malla");
            A("g.setupMore", "Build options", "Opciones de build");
            A("g.shape", "Size and fit", "Tamaño y ajuste");
            A("g.sizeManual", "Manual size source", "Fuente de tamaño manual");
            A("g.preset", "Preset and sides", "Preset y lados");
            A("g.presetValues", "Fine-tune", "Ajuste fino");
            A("g.intensity", "Physics strength by situation", "Fuerza de la física por situación");
            A("g.hands", "Hand and custom colliders", "Colliders de manos y propios");
            A("g.floor", "Floor", "Piso");
            A("g.collidersGlutes", "Thighs and floor", "Muslos y piso");
            A("g.slap", "Slap", "Slap (golpe)");
            A("g.grab", "Grab", "Agarre");
            A("g.contacts", "Contact volumes (touch and slap)", "Volúmenes de contacto (touch y slap)");
            A("g.gravity", "Gravity and posture", "Gravedad y postura");
            A("g.gravityMore", "Gravity details", "Detalles de gravedad");
            A("g.touch", "Touch", "Toque");
            A("g.touchMore", "Touch extras", "Extras de toque");
            A("g.colliders", "Colliders", "Colliders");
            A("g.collidersMore", "Thigh details", "Detalles de los muslos");
            A("g.customColliders", "Custom colliders", "Colliders propios");
            A("g.volume", "Volume (squash and spread)", "Volumen (aplastar y abrir)");
            A("g.volumeMore", "Volume details and blendshapes", "Detalles del volumen y blendshapes");

            // glutes: colliders and volume
            A("f.thighColliders", "Thigh colliders", "Colliders de muslo");
            A("t.thighColliders", null, "Una cápsula en cada muslo: al subir la pierna para sentarte empuja a los glúteos hacia afuera y atrás, sin animación ni bits. Se activa solo desde aquí, no desde el menú radial. Con el modo de collider AutoDetect (experimental) su radio se mide del muslo en la malla del cuerpo y los campos de radio se ignoran.");
            A("f.leftThigh", "Left thigh bone", "Hueso de muslo izquierdo");
            A("f.rightThigh", "Right thigh bone", "Hueso de muslo derecho");
            A("t.leftThigh", null, "Opcional. Vacío = el hueso del muslo izquierdo del humanoide del avatar.");
            A("t.rightThigh", null, "Opcional. Vacío = el hueso del muslo derecho del humanoide del avatar.");
            A("f.thighRadius", "Thigh collider radius", "Radio del collider de muslo");
            A("t.thighRadius", null, "Radio de la cápsula del muslo en metros. Debe quedar apenas tangente al glúteo en reposo: si lo traslapa, empuja la pose de reposo.");
            A("f.thighLength", "Thigh collider length", "Largo del collider de muslo");
            A("t.thighLength", null, "Largo de la cápsula del muslo como múltiplo de la distancia cadera-rodilla, escalado desde su centro. 1 = todo el muslo.");
            A("f.thighRadiusRight", "Right thigh radius", "Radio del muslo derecho");
            A("t.thighRadiusRight", null, "Radio de la cápsula del muslo derecho en metros. Solo se usa con Espejo de colisión desactivado.");
            A("f.thighOffsetRight", "Right thigh offset", "Offset del muslo derecho");
            A("t.thighOffsetRight", null, "Offset de la cápsula del muslo derecho, en los mismos ejes que el izquierdo (X hacia afuera). Solo se usa con Espejo de colisión desactivado.");
            A("f.thighLengthRight", "Right thigh length", "Largo del muslo derecho");
            A("t.thighLengthRight", null, "Multiplicador del largo de la cápsula del muslo derecho. Solo se usa con Espejo de colisión desactivado.");
            A("f.thighKeepSize", "Respect my size", "Respetar mi tamaño");
            A("t.thighKeepSize", null, "Desactivado (por defecto): la cápsula se achica sola hasta no tocar el glúteo en reposo, porque un collider que lo traslapa lo mantiene desplazado. Activado: se construye exactamente con el tamaño de arriba, aunque lo traslape (aparece un aviso).");
            A("f.thighOffset", "Thigh collider offset", "Offset del collider de muslo");
            A("t.thighOffset", null, "Desplazamiento en metros respecto al hueso del muslo, en ejes del avatar: X hacia afuera (se espeja en el lado derecho), Y arriba, Z adelante. Usa el gizmo de la escena para ajustarlo.");
            A("f.floorPlane", "Floor plane", "Plano de piso");
            A("t.floorPlane", null, "Un collider plano a la altura del piso del avatar: si te sientas o te recuestas en el piso, o en una cama cuya superficie esté en el origen del avatar, la zona se aplasta contra él. No sirve en sillas ni con una estación que incline todo el avatar. Se activa solo desde aquí, no desde el menú radial.");
            A("f.floorOffset", "Floor height", "Altura del piso");
            A("t.floorOffset", null, "Altura del plano sobre el origen del avatar, en metros. Súbela para igualar la altura de una cama u otra superficie donde te recuestes.");
            A("f.volumeSquash", "Squash", "Aplastar");
            A("t.volumeSquash", null, "Cuánto se aplastan los glúteos cuando se desplazan (un golpe, un aterrizaje, sentarte). Más fuerte el movimiento, más aplastamiento; se desvanece con el rebote. 0 = sin efecto de volumen.");
            A("f.volumeSpread", "Spread", "Abrir hacia los lados");
            A("t.volumeSpread", null, "Cuánto se abren hacia afuera los glúteos cuando se desplazan. 0 = sin apertura.");
            A("f.squashShape", "Drive Glute_Squash (optional)", "Manejar Glute_Squash (opcional)");
            A("t.squashShape", null, "Opcional: los huesos ya hacen el efecto. Actívalo solo si la malla objetivo tiene el blendshape Glute_Squash.");
            A("f.spreadShape", "Drive Glute_Spread (optional)", "Manejar Glute_Spread (opcional)");
            A("t.spreadShape", null, "Opcional: los huesos ya hacen el efecto. Actívalo solo si la malla objetivo tiene el blendshape Glute_Spread.");
            A("f.volumeAttackSeconds", "Squash attack (s)", "Ataque del aplastamiento (s)");
            A("t.volumeAttackSeconds", null, "Segundos que tarda el volumen en subir cuando el glúteo se desplaza. Más bajo = reacciona más rápido.");
            A("f.volumeReleaseSeconds", "Squash release (s)", "Liberación del aplastamiento (s)");
            A("t.volumeReleaseSeconds", null, "Segundos que tarda el volumen en volver a reposo. Más alto = se recupera más despacio.");

            // ---- enum values
            A("e.GravityMode.Off", "Off", "Apagado");
            A("e.GravityMode.Plumb", "Plumb (full)", "Plumb (completo)");
            A("e.GravityMode.UprightOnly", "Upright only (Quest)", "Solo Upright (Quest)");
            A("e.GravityMode.Angle", "Angle (PhysBone, no contacts)", "Angle (PhysBone, sin contactos)");
            A("e.ColliderMode.Manual", "Manual", "Manual");
            A("e.ColliderMode.AutoDetect", "AutoDetect (experimental)", "AutoDetect (experimental)");
            A("e.TouchMode.Off", "Off (not built)", "Apagado (no se construye)");
            A("e.TouchMode.Menu", "In the menu", "En el menú");
            A("e.TouchMode.Always", "Always on", "Siempre activo");

            // ---- field labels
            A("f.leftBase", "Left base bone", "Hueso base izquierdo");
            A("f.rightBase", "Right base bone", "Hueso base derecho");
            A("f.leftEnd", "Left chain end", "Final de cadena izquierda");
            A("f.rightEnd", "Right chain end", "Final de cadena derecha");
            A("f.targetMesh", "Target mesh (body)", "Malla objetivo (cuerpo)");
            A("f.menuName", "Menu name", "Nombre del menú");
            A("f.writeDefaults", "Write Defaults", "Write Defaults");
            A("f.mirrorLR", "Mirror L/R", "Espejo I/D");
            A("f.preset", "Preset values", "Valores del preset");
            A("f.presetRight", "Right side values", "Valores del lado derecho");
            A("f.asymmetry", "Left/right variation (%)", "Variación izquierda/derecha (%)");
            A("f.handColliders", "Hand colliders", "Colliders de las manos");
            A("f.customColliders", "Custom colliders", "Colliders propios");
            A("f.gravityMode", "Gravity mode", "Modo de gravedad");
            A("f.stretchAmount", "Stretch amount", "Cantidad de estiramiento");
            A("f.squashAmount", "Squash amount", "Cantidad de aplastamiento");
            A("f.spreadAmount", "Spread amount", "Cantidad de desplazamiento");
            A("f.sideReceivers", "Side receivers", "Receptores laterales");
            A("f.contactScale", "Contact size", "Tamaño de contactos");
            A("f.driveStretchShape", "Drive Grav_Stretch (optional)", "Manejar Grav_Stretch (opcional)");
            A("f.driveSquashShape", "Drive Grav_Squash (optional)", "Manejar Grav_Squash (opcional)");
            A("f.driveSpreadShape", "Drive Grav_Spread (optional)", "Manejar Grav_Spread (opcional)");
            A("f.sizeAffectsGravity", "Size affects gravity", "El tamaño afecta la gravedad");
            A("f.gravityAtSmallest", "Gravity at smallest", "Gravedad en el tamaño mínimo");
            A("f.gravityAtLargest", "Gravity at largest", "Gravedad en el tamaño máximo");
            A("f.splayAngle", "Splay angle", "Ángulo de splay");
            A("f.splayOffset", "Splay offset", "Desplazamiento del splay");
            A("f.splayAttackSeconds", "Splay time (s)", "Tiempo del splay (s)");
            A("f.postureSmoothSeconds", "Posture smoothing (s)", "Suavizado de postura (s)");
            A("f.touchOthers", "Touch Others", "Touch de otros");
            A("f.touchSelf", "Touch Self", "Touch propio");
            A("f.touchAmount", "Touch strength", "Intensidad de touch");
            A("f.touchTop", "Touch from above", "Touch desde arriba");
            A("f.touchImpact", "Slap (fast hits)", "Slap (golpes rápidos)");
            A("f.impactMinVelocity", "Slap min speed (m/s)", "Velocidad mínima del slap (m/s)");
            A("f.touchMutual", "Mutual squash", "Aplastamiento mutuo");
            A("f.allowOthersGrab", "Allow Others Grab", "Permitir que otros agarren");
            A("f.breastColliders", "Breast colliders", "Colliders de pecho");
            A("f.gluteColliders", "Glute colliders", "Colliders de glúteo");
            A("t.gluteColliders", null, "Colisión entre glúteos (apagado por defecto): un collider cápsula por glúteo, y el PhysBone de cada lado choca con el del otro, así que se empujan al tocarse. Apagado = no se construyen colliders de glúteo; la forma de abajo igual fija el receptor de toque. Necesita ambos lados. La forma sale de los ajustes de Forma del collider (manual por defecto, AutoDetect es experimental).");
            A("f.colliderMode", "Collider mode", "Modo de collider");
            A("f.manualRadius", "Manual radius", "Radio manual");
            A("f.manualStretch", "Manual stretch", "Estiramiento manual");
            A("f.colliderOffset", "Collider offset", "Offset del collider");
            A("f.colliderSizeScale", "Collider size scale", "Escala del collider");
            A("f.limitRadiusToNeighbour", "Limit radius to neighbour", "Limitar radio al lado vecino");
            A("f.sizeBlendshapes", "Size blendshapes", "Blendshapes de tamaño");
            A("f.followBlendshapes", "Follow avatar size", "Seguir el tamaño del avatar");
            A("f.manualSizeSource", "Manual size source", "Fuente de tamaño manual");
            A("f.sizeParameter", "Size parameter", "Parámetro de tamaño");
            A("f.sizeMin", "Size min (value)", "Tamaño mínimo (valor)");
            A("f.sizeDefault", "Size neutral (value)", "Tamaño neutral (valor)");
            A("f.sizeMax", "Size max (value)", "Tamaño máximo (valor)");
            A("f.seatedIntensity", "Seated intensity", "Intensidad sentado");
            A("f.afkIntensity", "AFK intensity", "Intensidad AFK");
            A("f.idleIntensity", "Idle intensity", "Intensidad en reposo");
            A("f.speedFullAt", "Full speed (m/s)", "Velocidad completa (m/s)");
            A("f.braParameter", "Bra parameter", "Parámetro de bra");
            A("f.braIntensity", "Bra intensity", "Intensidad con bra");
            // fields of one preset
            A("f.name", "Name", "Nombre");
            A("f.notes", "Description", "Descripción");
            A("f.integrationType", "Integration type", "Tipo de integración");
            A("f.pull", "Pull", "Pull (retorno)");
            A("f.spring", "Spring", "Spring (rebote)");
            A("f.momentum", "Momentum", "Momentum (rebote)");
            A("f.stiffness", "Stiffness", "Stiffness (rigidez)");
            A("f.gravity", "Gravity", "Gravedad");
            A("f.gravityFalloff", "Gravity falloff", "Caída de la gravedad");
            A("f.immobile", "Immobile", "Immobile (inmovilidad)");
            A("f.maxPitch", "Max pitch", "Pitch máximo");
            A("f.maxYaw", "Max yaw", "Yaw máximo");
            A("f.maxStretch", "Max stretch", "Estiramiento máximo");
            A("f.maxSquish", "Max squish", "Aplastamiento máximo");
            A("f.stretchMotion", "Stretch motion", "Estiramiento por movimiento");
            A("f.splayFactor", "Splay factor", "Factor de splay");

            // ---- field tooltips (English comes from the [Tooltip] attribute unless given here)
            A("t.leftBase", "The bone where the left side starts (the breast or the glute). \"Suggest bones\" finds it by name.", "El hueso donde empieza el lado izquierdo (el pecho o el glúteo). «Sugerir huesos» lo busca por nombre.");
            A("t.rightBase", "The bone where the right side starts (the breast or the glute). \"Suggest bones\" finds it by name.", "El hueso donde empieza el lado derecho (el pecho o el glúteo). «Sugerir huesos» lo busca por nombre.");
            A("t.leftEnd", null, "Opcional. Vacío = sigue al primer hijo, hasta 3 huesos.");
            A("t.rightEnd", null, "Opcional. Vacío = sigue al primer hijo, hasta 3 huesos.");
            A("t.targetMesh", "The body's SkinnedMeshRenderer. Used to measure the colliders and to read the size blendshapes.", "El SkinnedMeshRenderer del cuerpo. Se usa para medir los colliders y leer los blendshapes de tamaño.");
            A("t.menuName", "Name of the submenu in the radial menu.", "Nombre del submenú en el menú radial.");
            A("t.writeDefaults", null, "Write Defaults del estado FX generado. Activado (por defecto) es lo común; desactívalo si el resto de tus capas FX usa Write Defaults desactivado. Se ve igual en ambos casos.");
            A("t.mirrorLR", null, "Activado: el lado derecho usa los valores del preset izquierdo (con la asimetría). Desactivado: preset por lado. La colisión tiene su propio Espejo de colisión.");
            A("t.preset", null, "Valores de PhysBone que se construyen en el avatar. Elige un preset en la biblioteca de arriba o edítalos a mano. Solo se construye este preset (sin cambio por radial), lo que mantiene bajo el conteo de PhysBones.");
            A("t.presetRight", null, "Solo se usa con Espejo I/D desactivado.");
            A("t.asymmetry", null, "Con Espejo I/D activado, el Pull, el Momentum y el Spring del lado derecho varían más o menos este porcentaje (4 % = cambios de 3-5 %), para que los lados no se muevan perfectamente espejados. Igual en cada build y en cada cliente. 0 = lados idénticos.");
            A("t.handColliders", null, "PhysBoneColliders de tus manos y dedos que empujan los pechos o los glúteos. Vacío = se detectan solos bajo los huesos de las manos (rigs humanoides).");
            A("t.customColliders", null, "PhysBoneColliders extra que se agregan a todos los PhysBones que construye Softform (además de tus manos, el piso y el otro lado). Los espacios vacíos y los colliders fuera del avatar se ignoran.");
            A("t.gravityMode", null, "Angle (predeterminado): la postura con dos PhysBones plumb y sus parámetros de ángulo, sin contactos. Plumb: sensor PhysBone + contactos de postura (5 contactos con los laterales). UprightOnly: parámetro Upright integrado, solo intensidad (apto para Quest). Apagado: sin gravedad.");
            A("t.stretchAmount", null, "Cuánto se estiran los pechos al inclinarse hacia adelante, al acostarse boca abajo y boca arriba.");
            A("t.squashAmount", null, "Intensidad de aplastamiento del modo UprightOnly (Quest). En modo Plumb, acostarse boca arriba estira en lugar de aplastar.");
            A("t.spreadAmount", null, "Cuánto se juntan los pechos al acostarse boca arriba o abajo, y cuánto se desplazan de lado al acostarse de costado.");
            A("t.sideReceivers", null, "Crea receptores Side_L / Side_R (desplazamiento lateral al acostarse de costado).");
            A("t.contactScale", null, "Tamaño de los receptores de touch (y de los sensores de postura en los pechos), como múltiplo del tamaño de la zona. Súbelo si los contactos se ven muy chicos.");
            A("t.driveStretchShape", null, "Opcional: los huesos ya hacen la deformación. Actívalo solo si la malla objetivo tiene los blendshapes Grav_Stretch / Grav_Squash / Grav_Spread y quieres que también se manejen.");
            A("t.driveSquashShape", null, "Opcional: maneja el blendshape Grav_Squash de la malla objetivo, además de los huesos.");
            A("t.driveSpreadShape", null, "Opcional: maneja el blendshape Grav_Spread de la malla objetivo, además de los huesos.");
            A("t.sizeAffectsGravity", null, "Hace que los efectos de gravedad (estirar, aplastar, juntar, splay) dependan del tamaño del pecho, siguiendo el parámetro de tamaño del avatar. Necesita una curva de tamaño detectada (ver Vista previa); si no, no hace nada.");
            A("t.gravityAtSmallest", null, "Fuerza de la gravedad en el tamaño más chico, como múltiplo de las cantidades de arriba (1 = sin cambio).");
            A("t.gravityAtLargest", null, "Fuerza de la gravedad en el tamaño más grande, como múltiplo de las cantidades de arriba (1 = sin cambio). Arriba de 1 sube las cantidades; los blendshapes no pasan de peso 100.");
            A("t.splayAngle", null, "Grados que cada pecho cae hacia su lado al acostarse. Mantenlo bajo (o en 0, que desactiva el splay) si quieres que los pechos se queden juntos.");
            A("t.splayOffset", null, "Desplazamiento hacia la axila, 0..1 (escalado por la altura del avatar).");
            A("t.splayAttackSeconds", null, "Segundos que tarda el splay en asentarse (ataque lento: se ve como una caída por peso).");
            A("t.postureSmoothSeconds", null, "Segundos para suavizar los contactos de postura (estirar / aplastar).");
            A("t.touchOthers", null, "Las manos de otros jugadores aplastan el pecho o el glúteo. Apagado = no se construye. En el menú = toggle en el radial (1 bit sincronizado). Siempre activo = siempre encendido, sin entrada en el radial. La física de tus propias manos y el estirar/aplastar al agarrar no dependen de esto.");
            A("t.touchSelf", null, "Tus propias manos también aplastan el pecho o el glúteo (el empujón de PhysBone de tus manos es aparte y siempre está activo). Apagado = no se construye. En el menú = toggle en el radial (1 bit sincronizado). Siempre activo = siempre encendido, sin entrada en el radial.");
            A("t.touchAmount", null, "Fuerza del aplastamiento por touch y del estirar / aplastar al agarrar.");
            A("t.touchTop", null, "Receptor extra sobre cada pecho: las manos que tocan por arriba lo aplastan verticalmente. Cuesta 2 contactos.");
            A("t.touchImpact", null, "Receptor extra en cada pecho o glúteo que reacciona a golpes rápidos (una nalgada): un aplastamiento corto adicional y un empujón que activa la física (rebote). Cuesta 2 contactos.");
            A("t.impactMinVelocity", null, "Velocidad mínima de una mano al entrar al pecho o glúteo para que cuente como impacto.");
            A("t.touchMutual", null, "Aplastamiento mutuo: los pechos de dos avatares con Softform se presionan entre sí (un abrazo). Agrega un sender en el pecho (tag BP_Mutual) y un receptor extra por pecho: 3 contactos. Necesita Touch de otros.");
            A("t.allowOthersGrab", null, "Agrega un toggle (Allow Grab) que permite que otros agarren los pechos o los glúteos. Necesita un segundo set de PhysBones (duplica PhysBones, transforms y chequeos de colisión) y un bit sincronizado más.");
            A("t.breastColliders", null, "Colisión entre pechos (apagado por defecto): un collider cápsula por pecho, y el PhysBone de cada lado choca con el del otro, así que se empujan al tocarse. Apagado = no se construyen colliders de pecho; los tamaños de abajo igual fijan el receptor de touch y el radio del PhysBone. Necesita ambos lados.");
            A("t.colliderMode", null, "Manual: tú pones radio, alto y offset (confiable, por defecto). AutoDetect (experimental): mide la forma desde la malla del cuerpo; puede fallar en algunas mallas, y el offset y el tamaño de abajo se aplican encima.");
            A("t.manualRadius", null, "Modo manual: radio del collider en metros (en glúteos empieza en 9 cm). Crece todo el collider (el largo sigue al radio), como una esfera.");
            A("t.manualStretch", null, "Modo manual: cuánto más larga que una esfera es la cápsula a lo largo de la cadena de huesos, como múltiplo de su diámetro. 0 = esfera.");
            A("t.colliderOffset", null, "Desde el hueso base, en metros, relativo al avatar: X hacia afuera (espejado en el derecho), Y arriba, Z adelante. Mueve juntos el collider y el receptor de touch (y el radio del PhysBone en los pechos). La vista previa lo muestra en vivo.");
            A("t.colliderSizeScale", null, "Agranda o achica a la vez todo el collider y el receptor de touch (y el radio del PhysBone en los pechos; radio y largo juntos), encima del tamaño manual o del ajuste automático.");
            A("t.limitRadiusToNeighbour", null, "Activado: el receptor de touch y el radio del PhysBone nunca llegan al otro lado (el radio se limita a 0.45 × la distancia entre los centros), así agarrar un lado no mueve el otro. El collider en sí nunca se limita. Desactívalo solo si los quieres tan grandes como los pones.");
            A("t.sizeBlendshapes", null, "Blendshapes de la malla objetivo que cambian el tamaño del pecho o del glúteo (por ejemplo Breast +, Glute +). Los colliders y los contactos se miden con ellos aplicados. Usa «Sugerir» para llenar la lista.");
            A("t.followBlendshapes", null, "Activado: sigue el control de tamaño propio del avatar (un blend tree sobre un parámetro que maneja los blendshapes de tamaño) para que los colliders crezcan y se encojan con el cuerpo. Desactivado: mide una vez con los pesos actuales de la malla. Los toggles de VRCFury no se leen.");
            A("t.manualSizeSource", null, "Usa el parámetro y los pesos de abajo en lugar de detectar la curva de tamaño del avatar. Para avatares cuyo tamaño lo manejan toggles de VRCFury u otra cosa que no es un solo blend tree 1D. El avatar igual debe manejar el parámetro en runtime.");
            A("t.sizeParameter", null, "Fuente manual: el parámetro del animator que cambia el tamaño del pecho o del glúteo (por ejemplo BoobaSize).");
            A("t.sizeMin", null, "Fuente manual: el valor más bajo del parámetro.");
            A("t.sizeDefault", null, "Fuente manual: el valor neutral, con el que carga el avatar.");
            A("t.sizeMax", null, "Fuente manual: el valor más alto del parámetro.");
            A("t.seatedIntensity", null, "Qué tanto siguen los pechos la física, de 0 (pose de reposo) a 1 (completo, por defecto). Si aplican varios gana el primero en este orden: AFK, sentado, bra, velocidad. Todo en 1 y sin parámetro de bra = apagado (no se construye nada, 0 bits sincronizados, 0 PhysBones). El touch, la gravedad y el agarre no se escalan.");
            A("t.afkIntensity", null, "Intensidad mientras el avatar está AFK.");
            A("t.idleIntensity", null, "Intensidad al estar quieto. Sube a 1 cuando la velocidad llega a «Velocidad completa» (correr); 1 = sin efecto de velocidad.");
            A("t.speedFullAt", null, "Velocidad en m/s (el parámetro integrado VelocityMagnitude) a la que la intensidad llega a 1.");
            A("t.braParameter", null, "Opcional: nombre de un parámetro existente del avatar que está encendido mientras se usa bra (por ejemplo un toggle de ropa). Vacío = apagado. Sin bits sincronizados extra.");
            A("t.braIntensity", null, "Intensidad mientras el parámetro de bra está encendido.");
            // tooltips of the preset values
            A("t.integrationType", "Native VRC PhysBone integration. Simplified: more stable, a bit slower and less reactive, easier to configure (Pull and Spring). Advanced: less stable but more reactive, with more options (Pull, Momentum and Stiffness). Each mode keeps its own values, so switching does not lose them. Advanced is the default.", "Integración nativa del PhysBone de VRChat. Simplified: más estable, algo más lenta y menos reactiva, más fácil de configurar (Pull y Spring). Advanced: menos estable pero más reactiva y con más opciones (Pull, Momentum y Stiffness). Cada modo conserva sus propios valores, así que al cambiar no se pierden. Advanced es el predeterminado.");
            A("t.spring", "Simplified integration only. How much the bones wobble on the way back to rest (Spring in the VRC PhysBone). Kept apart from Momentum: the two are not the same value.", "Solo integración Simplified. Cuánto oscilan los huesos al regresar al reposo (Spring del PhysBone de VRC). Va aparte de Momentum: no son el mismo valor.");
            A("t.pull", "Force that returns the bones to their rest position: higher = returns and oscillates faster.", "Fuerza que regresa los huesos a su posición de reposo: más alto = regresa y oscila más rápido.");
            A("t.momentum", "Advanced integration only. How much the bones wobble on the way back to rest. Above about 0.5 it wobbles like a spring.", "Solo integración Advanced. Cuánto oscilan los huesos al regresar al reposo. Arriba de ~0.5 rebotan como resorte.");
            A("t.stiffness", "Advanced integration only. How much the bones try to stay where they are.", "Solo integración Advanced. Cuánto tratan los huesos de mantenerse donde están.");
            A("t.gravity", "How much gravity pulls the bones down.", "Cuánto jala la gravedad los huesos hacia abajo.");
            A("t.gravityFalloff", "1 = gravity does not move the rest pose, it only acts once the bones are displaced.", "1 = la gravedad no mueve la pose de reposo, solo actúa cuando los huesos se desplazan.");
            A("t.immobile", "Reduces the movement that comes from the body: higher = less twitchy and heavier.", "Reduce el movimiento que viene del cuerpo: más alto = menos nervioso y más pesado.");
            A("t.maxPitch", "Vertical range in degrees.", "Rango vertical en grados.");
            A("t.maxYaw", "Sideways range in degrees.", "Rango horizontal en grados.");
            A("t.maxStretch", "Extra length the bone can stretch, as a fraction of its length (0 = none, 0.1 = 10 % longer).", "Cuánto se puede alargar el hueso, como fracción de su largo (0 = nada, 0.1 = 10 % más largo).");
            A("t.maxSquish", "How much the bone can squash (fraction of its length).", "Cuánto se puede aplastar el hueso (fracción de su largo).");
            A("t.stretchMotion", "How much motion stretches and squashes the bones.", "Cuánto estira y aplasta el movimiento a los huesos.");
            A("t.splayFactor", null, "Escala el ángulo y el desplazamiento del splay de este preset (firme < 1, suave > 1).");
            return d;
        }
    }
}
