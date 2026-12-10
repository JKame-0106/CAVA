using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CavaDiorama.Editor
{
    public static class CavaBlockoutGenerator
    {
        public const string RootName = "Diorama_Cava";
        public const string RainRootName = "FX_Lluvia_Exterior";
        public const string DioramsScenePath = "Assets/DIORAMS.unity";
        public const string NewBlockoutScenePath = "Assets/CavaDiorama/Scenes/Cava_Blockout.unity";
        public const float UniformWallTopY = 5.6f;

        // Menu principal: genera en la escena DIORAMS.unity (solicitada por el usuario) preservando todo lo externo a Diorama_Cava
        [MenuItem("Tools/Cava de Vinos/Generar blockout", false, 10)]
        public static void GenerateInDioramsMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string targetScene = ResolveDioramsOrNewScene(preferDiorams: true);
            GenerateInScene(targetScene, interactive: true);
        }

        // Menu secundario: genera en una escena nueva aislada Assets/CavaDiorama/Scenes/Cava_Blockout.unity
        [MenuItem("Tools/Cava de Vinos/Generar blockout (Escena nueva aislada)", false, 11)]
        public static void GenerateInNewSceneMenu()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            string targetScene = ResolveDioramsOrNewScene(preferDiorams: false);
            GenerateInScene(targetScene, interactive: true);
        }

        private static string ResolveDioramsOrNewScene(bool preferDiorams)
        {
            if (preferDiorams && AssetDatabase.LoadAssetAtPath<SceneAsset>(DioramsScenePath) != null)
                return DioramsScenePath;

            CavaProBuilderUtils.EnsureFolder("Assets/CavaDiorama/Scenes");
            return NewBlockoutScenePath;
        }

        public static GameObject GenerateInScene(string scenePath, bool interactive)
        {
            Scene scene;
            bool sceneExists = System.IO.File.Exists(scenePath);
            if (sceneExists)
            {
                scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            }
            else
            {
                CavaProBuilderUtils.EnsureFolder("Assets/CavaDiorama/Scenes");
                scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            }

            GameObject root = BuildBlockoutInActiveScene(out string sourceInfo);

            // Validate before saving
            CavaValidationReport report = CavaBlockoutValidator.ValidateActiveScene(logToConsole: true);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene, scenePath);
            AssetDatabase.SaveAssets();

            string summary =
                $"[Cava de Vinos] Blockout ProBuilder generado en '{scenePath}'.\n" +
                $"Fuente: {sourceInfo}\n" +
                $"Pipeline detectado: {CavaProBuilderUtils.DetectRenderPipelineName()}\n" +
                $"ProBuilderMeshes: {report.ProBuilderMeshCount} | Validación: {(report.Passed ? "APROBADA" : "CON OBSERVACIONES")} " +
                $"(Errores: {report.Errors.Count}, Advertencias: {report.Warnings.Count}) | Guardada: {saved}";

            Debug.Log(summary);

            if (interactive)
            {
                Selection.activeGameObject = root;
                if (SceneView.lastActiveSceneView != null)
                    SceneView.lastActiveSceneView.FrameSelected();

                EditorUtility.DisplayDialog(
                    "Cava de Vinos — Blockout ProBuilder",
                    summary + "\n\nRevisa la Consola para ver el informe detallado de validación.",
                    "Aceptar");
            }

            return root;
        }

        public static GameObject BuildBlockoutInActiveScene(out string sourceInfo)
        {
            CavaGeometrySpec spec = CavaGeometryLoader.LoadCanonicalSpec(out sourceInfo);
            CavaMaterialSet mats = CavaProBuilderUtils.EnsureSharedMaterials();

            Undo.IncrementCurrentGroup();
            int undoGroup = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("Generar Blockout Cava de Vinos");

            // Safe regeneration: destroy ONLY existing Diorama_Cava root(s), preserving everything else in the scene!
            Scene activeScene = SceneManager.GetActiveScene();
            foreach (GameObject existing in activeScene.GetRootGameObjects())
            {
                if (existing.name == RootName)
                {
                    Undo.DestroyObjectImmediate(existing);
                }
            }

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Crear Diorama_Cava");

            // Exact approved 10-zone hierarchy
            var z01 = CreateZone(root.transform, "01_Exterior");
            var z02 = CreateZone(root.transform, "02_Entrada_Escalera");
            var z03 = CreateZone(root.transform, "03_Salon_Principal");
            var z04 = CreateZone(root.transform, "04_Pasillo_Vinos");
            var z05 = CreateZone(root.transform, "05_Oficina");
            var z06 = CreateZone(root.transform, "06_Sala_Cata");
            var z07 = CreateZone(root.transform, "07_Anexo");
            var z08 = CreateZone(root.transform, "08_Placeholders");
            var z09 = CreateZone(root.transform, "09_Limites");
            var z10 = CreateZone(root.transform, "10_Marcadores");

            var zoneByRoomId = new Dictionary<string, Transform>
            {
                { "exterior", z01 },
                { "escalera", z02 },
                { "salon", z03 },
                { "pasillo", z04 },
                { "oficina", z05 },
                { "cata", z06 },
                { "vestibulo", z07 }
            };

            // 1. FLOORS & ROOFS (all real ProBuilderMesh; interior rooms get solid roofs at Y=5.6..5.9 to block rain & night sky)
            foreach (RoomSpec room in spec.rooms)
            {
                Transform parentZone = zoneByRoomId.ContainsKey(room.id) ? zoneByRoomId[room.id] : z03;
                float w = room.x_max - room.x_min;
                float d = room.z_max - room.z_min;
                float h = room.floor_thickness;
                Vector3 center = new Vector3(
                    0.5f * (room.x_min + room.x_max),
                    room.floor_y - 0.5f * h,
                    0.5f * (room.z_min + room.z_max));

                CavaProBuilderUtils.CreateBox(
                    $"Suelo_{Sanitize(room.id)}",
                    parentZone,
                    center,
                    new Vector3(w, h, d),
                    mats.Floors,
                    addCollider: true,
                    useBoxCollider: true);

                // Techo sólido de ProBuilder para cada sala interior (deja 01_Exterior completamente abierto al cielo)
                if (!room.id.Equals("exterior", StringComparison.OrdinalIgnoreCase))
                {
                    const float roofThick = 0.30f;
                    const float wallOverlap = 0.36f; // cubre completamente el grosor (0.35m) de los muros perimetrales
                    Vector3 roofCenter = new Vector3(
                        0.5f * (room.x_min + room.x_max),
                        UniformWallTopY + roofThick * 0.5f,
                        0.5f * (room.z_min + room.z_max));

                    CavaProBuilderUtils.CreateBox(
                        $"Techo_{Sanitize(room.id)}",
                        parentZone,
                        roofCenter,
                        new Vector3(w + wallOverlap, roofThick, d + wallOverlap),
                        mats.WallsPom,
                        addCollider: true,
                        useBoxCollider: true);
                }
            }

            // Solid masonry plinth beneath elevated exterior patio (Y = -0.30..2.10) so the diorama base looks solid externally
            CavaProBuilderUtils.CreateBox(
                "Base_Exterior_Elevado",
                z01,
                new Vector3(8.0f, 0.9f, 15.6f),
                new Vector3(5.0f, 2.4f, 4.0f),
                mats.WallsPom,
                addCollider: true,
                useBoxCollider: true);

            // 2. WALLS & ARCHED OPENINGS (uniform top_y = 5.6 m across ALL walls; strictly split around EVERY opening!)
            foreach (WallSpec wall in spec.walls)
            {
                wall.top_y = UniformWallTopY;
                Transform parentZone = ResolveWallZone(wall.id, z02, z03, z04, z05, z06, z07);
                BuildWallWithOpenings(wall, parentZone, mats.WallsPom);
            }

            // Solid retaining wall beneath Fachada (Z=13.6, X=5.5..10.5, Y=0..2.4) closing the storage alcove under landing
            CavaProBuilderUtils.CreateBox(
                "Muro_Fachada_BajoDescanso",
                z02,
                new Vector3(8.0f, 1.2f, 13.6f),
                new Vector3(5.35f, 2.4f, 0.35f),
                mats.WallsPom,
                addCollider: true,
                useBoxCollider: true);

            // 3. DECORATIVE INNER NICHES (continuous exterior wall; pilasters & arch trim strictly on INNER side!)
            foreach (DecorativeArchSpec niche in spec.decorative_arches)
            {
                BuildDecorativeNiche(niche, spec.walls, z03, z04, mats.WallsPom);
            }

            // 4. STAIRCASE, LANDING, RAILING, DECORATIVE LOWER STORAGE ARCH & PLACEHOLDER DOUBLE DOOR
            BuildStaircaseZone(spec.stairs, z02, mats);

            // 5. PROVISIONAL PLACEHOLDER PROPS (08_Placeholders — all real ProBuilderMesh!)
            foreach (PropSpec prop in spec.props)
            {
                Vector3 c = new Vector3(prop.center[0], prop.center[1], prop.center[2]);
                Vector3 s = new Vector3(prop.size[0], prop.size[1], prop.size[2]);

                if (!string.IsNullOrEmpty(prop.shape) && prop.shape.Equals("cylinder", StringComparison.OrdinalIgnoreCase))
                {
                    float r = 0.5f * Mathf.Max(s.x, s.z);
                    CavaProBuilderUtils.CreateCylinder(
                        prop.id,
                        z08,
                        c,
                        r,
                        s.y,
                        16,
                        mats.Props,
                        addCollider: true);
                }
                else
                {
                    CavaProBuilderUtils.CreateBox(
                        prop.id,
                        z08,
                        c,
                        s,
                        mats.Props,
                        addCollider: true,
                        useBoxCollider: true);
                }
            }

            // 6. INVISIBLE EXTERIOR BOUNDARIES (09_Limites — BoxCollider only, no renderer, height >= 4.0m above Y=2.4)
            // Ubicados en capa Ignore Raycast para contener al jugador sin interferir con la cámara 3a persona ni la lluvia.
            int ignoreRaycastLayer = LayerMask.NameToLayer("Ignore Raycast");
            foreach (BoundarySpec b in spec.invisible_boundaries)
            {
                bool runsX = b.axis.Equals("X", StringComparison.OrdinalIgnoreCase);
                float len = Mathf.Abs(b.end - b.start) + 0.60f; // traslape generoso en esquinas sin rendijas
                float mid = 0.5f * (b.start + b.end);
                float boundaryH = 4.2f; // >= 3.0 m sobre el patio exterior Y=2.4
                float boundaryY = 2.4f + boundaryH * 0.5f;

                // Ajuste sutil hacia el borde interior del patio para mantener recorrido corto y controlado frente a la puerta
                float fixedAdjusted = b.@fixed;
                if (b.id == "Limite_O") fixedAdjusted = 5.55f;
                else if (b.id == "Limite_E") fixedAdjusted = 10.45f;
                else if (b.id == "Limite_N") fixedAdjusted = 17.50f;

                GameObject lim = new GameObject(b.id);
                lim.transform.SetParent(z09, false);
                if (ignoreRaycastLayer >= 0) lim.layer = ignoreRaycastLayer;
                lim.transform.position = runsX
                    ? new Vector3(mid, boundaryY, fixedAdjusted)
                    : new Vector3(fixedAdjusted, boundaryY, mid);
                lim.transform.rotation = Quaternion.identity;
                lim.transform.localScale = Vector3.one;

                BoxCollider bc = lim.AddComponent<BoxCollider>();
                bc.size = runsX ? new Vector3(len, boundaryH, 0.35f) : new Vector3(0.35f, boundaryH, len);
            }

            // 7. MARKERS & FUTURE ART CONTAINERS (10_Marcadores)
            foreach (MarkerSpec m in spec.markers)
            {
                GameObject marker = new GameObject(m.id);
                marker.transform.SetParent(z10, false);
                marker.transform.position = new Vector3(m.position[0], m.position[1], m.position[2]);
                marker.transform.rotation = ResolveFacingRotation(m.facing);
                marker.transform.localScale = Vector3.one;
            }

            // Named empty containers for future art/FX/lighting/audio pass
            string[] futureContainers =
            {
                "Contenedor_Decals_Sangre_Sutil",
                "Contenedor_Telaranas",
                "Contenedor_Barriles",
                "Contenedor_Botellas_Vino",
                "Contenedor_Mobiliario",
                "Contenedor_Iluminacion_Audio"
            };
            foreach (string cname in futureContainers)
            {
                CreateZone(z10, cname);
            }

            // 8. Limpiar restos temporales del Player/cámara, restaurar iluminación neutra y mantener FX_Lluvia_Exterior fuera de Diorama_Cava
            CleanupTemporaryPlayerAndInputAxes(activeScene);
            RestoreNeutralWorkingLighting(activeScene);
            EnsureExternalRainSystem(activeScene, mats);

            Undo.CollapseUndoOperations(undoGroup);
            return root;
        }

        private static void CleanupTemporaryPlayerAndInputAxes(Scene activeScene)
        {
            foreach (GameObject go in activeScene.GetRootGameObjects())
            {
                // Quitar cápsula temporal Player_Cava creada en la fase anterior
                if (go.name == "Player_Cava")
                {
                    Undo.DestroyObjectImmediate(go);
                    continue;
                }

                // Quitar prefabs sueltos de Versatile Studio Assets fuera de Entorno_Exterior (preserva futuros prefabs del usuario dentro de Entorno_Exterior)
                if (go.name != "Entorno_Exterior")
                {
                    string rootPrefabPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(go);
                    if (!string.IsNullOrEmpty(rootPrefabPath) && rootPrefabPath.Contains("Versatile Studio Assets"))
                    {
                        Undo.DestroyObjectImmediate(go);
                        continue;
                    }
                }

                // Quitar scripts faltantes (ej. CavaThirdPersonCamera eliminado) en Main Camera y restaurar vista limpia
                int removed = GameObjectUtility.RemoveMonoBehavioursWithMissingScript(go);
                if (go.name == "Main Camera")
                {
                    Camera cam = go.GetComponent<Camera>();
                    if (cam != null)
                    {
                        cam.clearFlags = CameraClearFlags.Skybox;
                        cam.backgroundColor = new Color(0.19215687f, 0.3019608f, 0.4745098f, 0f);
                    }
                    if (removed > 0)
                    {
                        go.transform.position = new Vector3(8.8f, 6.2f, 21.5f);
                        go.transform.LookAt(new Vector3(8.8f, 3.0f, 13.6f));
                    }
                }
            }

            // Limpiar ejes temporales Cava_RightStickX / Cava_RightStickY de InputManager.asset si existen
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset");
            if (assets != null && assets.Length > 0)
            {
                SerializedObject inputManager = new SerializedObject(assets[0]);
                SerializedProperty axesProp = inputManager.FindProperty("m_Axes");
                if (axesProp != null && axesProp.isArray)
                {
                    bool changed = false;
                    for (int i = axesProp.arraySize - 1; i >= 0; i--)
                    {
                        SerializedProperty elem = axesProp.GetArrayElementAtIndex(i);
                        SerializedProperty nameProp = elem.FindPropertyRelative("m_Name");
                        if (nameProp != null && (nameProp.stringValue == "Cava_RightStickX" || nameProp.stringValue == "Cava_RightStickY"))
                        {
                            axesProp.DeleteArrayElementAtIndex(i);
                            changed = true;
                        }
                    }
                    if (changed)
                    {
                        inputManager.ApplyModifiedProperties();
                        AssetDatabase.SaveAssets();
                    }
                }
            }
        }

        private static void RestoreNeutralWorkingLighting(Scene activeScene)
        {
            Material defaultSky = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
            RenderSettings.skybox = defaultSky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 1.0f;
            RenderSettings.fog = false;

            foreach (GameObject go in activeScene.GetRootGameObjects())
            {
                Light[] lights = go.GetComponentsInChildren<Light>(true);
                for (int i = 0; i < lights.Length; i++)
                {
                    if (lights[i].type == LightType.Directional)
                    {
                        lights[i].transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                        lights[i].color = new Color(1.0f, 0.95686275f, 0.8392157f, 1f);
                        lights[i].intensity = 1.0f;
                        lights[i].shadows = LightShadows.Soft;
                        lights[i].shadowStrength = 1.0f;
                        RenderSettings.sun = lights[i];
                        break;
                    }
                }
            }
        }

        private static void EnsureExternalRainSystem(Scene activeScene, CavaMaterialSet mats)
        {
            // Mantener FX_Lluvia_Exterior como objeto limpio en la raíz FUERA de Diorama_Cava
            foreach (GameObject go in activeScene.GetRootGameObjects())
            {
                if (go.name == RainRootName)
                {
                    return; // Preservar si el usuario ya lo ajustó manualmente
                }
            }

            GameObject rainGo = new GameObject(RainRootName);
            Undo.RegisterCreatedObjectUndo(rainGo, "Crear FX_Lluvia_Exterior");
            // Emisor estrictamente al frente exterior (Z = 14.35..29.35, delante de la fachada Z = 13.6)
            rainGo.transform.position = new Vector3(8.0f, 12.6f, 21.85f);
            rainGo.transform.rotation = Quaternion.identity;
            rainGo.transform.localScale = Vector3.one;

            ParticleSystem ps = rainGo.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 4.0f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.85f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.0f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.055f);
            main.startColor = new Color(0.75f, 0.85f, 0.96f, 0.34f);
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 3600;
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 1100f;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(30.0f, 0.3f, 15.0f);

            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.55f);
            velocity.y = new ParticleSystem.MinMaxCurve(-14.5f);
            velocity.z = new ParticleSystem.MinMaxCurve(0.0f);

            // Colisión 3D contra techos, muros y suelo exterior; excluye Ignore Raycast (09_Limites)
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.quality = ParticleSystemCollisionQuality.High;
            collision.dampen = 1.0f;
            collision.bounce = 0.0f;
            collision.lifetimeLoss = 1.0f;
            collision.radiusScale = 0.25f;
            int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
            collision.collidesWith = ignoreLayer >= 0 ? ~(1 << ignoreLayer) : ~0;

            ParticleSystemRenderer renderer = rainGo.GetComponent<ParticleSystemRenderer>();
            if (renderer != null)
            {
                renderer.renderMode = ParticleSystemRenderMode.Stretch;
                renderer.velocityScale = 0.042f;
                renderer.lengthScale = 1.6f;
                renderer.cameraVelocityScale = 0f;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                if (mats.RainParticle != null)
                    renderer.sharedMaterial = mats.RainParticle;
            }
        }

        private static void BuildWallWithOpenings(WallSpec wall, Transform parent, Material wallMat)
        {
            bool runsX = wall.axis.Equals("X", StringComparison.OrdinalIgnoreCase);
            float halfT = wall.thickness * 0.5f;
            float wallH = wall.top_y - wall.base_y;
            float wallMidY = wall.base_y + wallH * 0.5f;

            // Extend outer wall extremities cleanly by halfThickness to stitch corners without notches
            float wStart = wall.start - halfT;
            float wEnd = wall.end + halfT;

            if (wall.openings == null || wall.openings.Length == 0)
            {
                float len = wEnd - wStart;
                float mid = 0.5f * (wStart + wEnd);
                Vector3 center = runsX ? new Vector3(mid, wallMidY, wall.@fixed) : new Vector3(wall.@fixed, wallMidY, mid);
                Vector3 size = runsX ? new Vector3(len, wallH, wall.thickness) : new Vector3(wall.thickness, wallH, len);

                CavaProBuilderUtils.CreateBox(
                    $"Muro_{wall.id}",
                    parent,
                    center,
                    size,
                    wallMat,
                    addCollider: true,
                    useBoxCollider: true);
                return;
            }

            // Sort openings along wall axis and split wall cleanly around every opening
            var openings = wall.openings.OrderBy(o => o.start).ToList();
            float cursor = wStart;
            int segIndex = 1;

            foreach (OpeningSpec op in openings)
            {
                // Solid wall segment BEFORE opening
                if (op.start > cursor + 0.02f)
                {
                    float segLen = op.start - cursor;
                    float segMid = 0.5f * (cursor + op.start);
                    Vector3 c = runsX ? new Vector3(segMid, wallMidY, wall.@fixed) : new Vector3(wall.@fixed, wallMidY, segMid);
                    Vector3 s = runsX ? new Vector3(segLen, wallH, wall.thickness) : new Vector3(wall.thickness, wallH, segLen);

                    CavaProBuilderUtils.CreateBox(
                        $"Muro_{wall.id}_Tramo_{segIndex++:00}",
                        parent,
                        c,
                        s,
                        wallMat,
                        addCollider: true,
                        useBoxCollider: true);
                }

                // Sill below opening if opening.base_y > wall.base_y
                if (op.base_y > wall.base_y + 0.02f)
                {
                    float sillH = op.base_y - wall.base_y;
                    float opW = op.end - op.start;
                    float opMid = 0.5f * (op.start + op.end);
                    Vector3 c = runsX
                        ? new Vector3(opMid, wall.base_y + sillH * 0.5f, wall.@fixed)
                        : new Vector3(wall.@fixed, wall.base_y + sillH * 0.5f, opMid);
                    Vector3 s = runsX ? new Vector3(opW, sillH, wall.thickness) : new Vector3(wall.thickness, sillH, opW);

                    CavaProBuilderUtils.CreateBox(
                        $"Muro_{wall.id}_Antepecho_{op.id}",
                        parent,
                        c,
                        s,
                        wallMat,
                        addCollider: true,
                        useBoxCollider: true);
                }

                // Arch (12 ProBuilder wedge segments + spandrel fill up to wall.top_y + jamb pilasters)
                if (!string.IsNullOrEmpty(op.kind) && op.kind.Equals("arch", StringComparison.OrdinalIgnoreCase))
                {
                    CavaProBuilderUtils.CreateSemicircularArchAssembly(
                        $"Arco_{op.id}",
                        parent,
                        runsX,
                        wall.@fixed,
                        op.start,
                        op.end,
                        op.base_y,
                        op.clear_height,
                        wall.top_y,
                        wall.thickness,
                        wallMat,
                        archSegments: 12,
                        includeSpandrelFill: true,
                        includeJambPilasters: true,
                        addColliders: true);
                }
                else
                {
                    // Rectangular header above rectangular opening
                    float headerBase = op.base_y + op.clear_height;
                    if (wall.top_y > headerBase + 0.02f)
                    {
                        float hH = wall.top_y - headerBase;
                        float opW = op.end - op.start;
                        float opMid = 0.5f * (op.start + op.end);
                        Vector3 c = runsX
                            ? new Vector3(opMid, headerBase + hH * 0.5f, wall.@fixed)
                            : new Vector3(wall.@fixed, headerBase + hH * 0.5f, opMid);
                        Vector3 s = runsX ? new Vector3(opW, hH, wall.thickness) : new Vector3(wall.thickness, hH, opW);
                        CavaProBuilderUtils.CreateBox($"Dintel_{op.id}", parent, c, s, wallMat, addCollider: true, useBoxCollider: true);
                    }
                }

                cursor = op.end;
            }

            // Solid wall segment AFTER last opening
            if (wEnd > cursor + 0.02f)
            {
                float segLen = wEnd - cursor;
                float segMid = 0.5f * (cursor + wEnd);
                Vector3 c = runsX ? new Vector3(segMid, wallMidY, wall.@fixed) : new Vector3(wall.@fixed, wallMidY, segMid);
                Vector3 s = runsX ? new Vector3(segLen, wallH, wall.thickness) : new Vector3(wall.thickness, wallH, segLen);

                CavaProBuilderUtils.CreateBox(
                    $"Muro_{wall.id}_Tramo_{segIndex:00}",
                    parent,
                    c,
                    s,
                    wallMat,
                    addCollider: true,
                    useBoxCollider: true);
            }
        }

        private static void BuildDecorativeNiche(DecorativeArchSpec niche, WallSpec[] walls, Transform zSalon, Transform zPasillo, Material wallMat)
        {
            WallSpec hostWall = walls.FirstOrDefault(w => w.id == niche.wall);
            if (hostWall == null) return;

            bool isSalonWest = niche.wall == "Salon_O";
            Transform parent = isSalonWest ? zSalon : zPasillo;

            // Keep exterior wall continuous; place decorative arch trim + pilasters strictly on INNER side!
            // Salon_O is at X=0 -> inner side is +X (+0.175 to +0.525)
            // Pasillo_E is at X=15.5 -> inner side is -X (15.325 down to 14.975)
            float innerDir = isSalonWest ? 1f : -1f;
            float innerCenterX = hostWall.@fixed + innerDir * (hostWall.thickness * 0.5f + niche.depth * 0.5f);

            float openStart = niche.center_z - niche.clear_width * 0.5f;
            float openEnd = niche.center_z + niche.clear_width * 0.5f;

            CavaProBuilderUtils.CreateSemicircularArchAssembly(
                niche.id,
                parent,
                runsAlongX: false,
                fixedCoord: innerCenterX,
                openStart: openStart,
                openEnd: openEnd,
                baseY: 0f,
                clearHeight: niche.clear_height,
                wallTopY: hostWall.top_y,
                wallThickness: niche.depth,
                material: wallMat,
                archSegments: 10,
                includeSpandrelFill: false,
                includeJambPilasters: true,
                addColliders: false); // purely decorative trim on inner wall face
        }

        private static void BuildStaircaseZone(StairsSpec stairs, Transform z02, CavaMaterialSet mats)
        {
            // 1. Upper Landing (top exact at Y=2.4, meets exterior patio at Z=13.6 without gap!)
            var lnd = stairs.landing;
            float lndW = lnd.x_max - lnd.x_min;
            float lndD = lnd.z_max - lnd.z_min;
            CavaProBuilderUtils.CreateBox(
                "Descanso_Superior",
                z02,
                new Vector3(0.5f * (lnd.x_min + lnd.x_max), lnd.top_y - 0.5f * lnd.thickness, 0.5f * (lnd.z_min + lnd.z_max)),
                new Vector3(lndW, lnd.thickness, lndD),
                mats.Floors,
                addCollider: true,
                useBoxCollider: true);

            // 2. 12 Solid ProBuilder Stone Steps (ascending +Z from Z=8.0 to 11.6, descending -Z, rise 0.20, tread 0.30)
            Transform stepsGroup = CreateZone(z02, stairs.id);
            float stairW = stairs.x_max - stairs.x_min;
            float stairMidX = 0.5f * (stairs.x_min + stairs.x_max);

            for (int i = 0; i < stairs.steps; i++)
            {
                // Step 0 at Z=[8.0, 8.3], top Y=0.20; Step 11 at Z=[11.3, 11.6], top Y=2.40 (meets landing at Z=11.6!)
                float z0 = stairs.z_min + i * stairs.tread;
                float z1 = z0 + stairs.tread;
                float topY = stairs.lower_y + (i + 1) * stairs.rise;
                float stepH = topY - stairs.lower_y;

                // Visual solid ProBuilder step down to floor Y=0; step colliders disabled in favor of smooth ramp collider!
                CavaProBuilderUtils.CreateBox(
                    $"Escalon_{i + 1:00}",
                    stepsGroup,
                    new Vector3(stairMidX, stairs.lower_y + stepH * 0.5f, 0.5f * (z0 + z1)),
                    new Vector3(stairW, stepH, stairs.tread),
                    mats.Floors,
                    addCollider: false);
            }

            // Separate smooth invisible ramp collider (no contradictory overlapping step colliders!)
            BuildSmoothStairRampCollider(stairs, stepsGroup);

            // 3. Modular ProBuilder Railing (height 1.0m, on exposed landing edge X=5.5..7.8 + left stair side X=7.72)
            BuildModularRailing(stairs, z02, mats.Props);

            // 4. Decorative Lower Storage Arch beneath the upper landing (Z=11.6, center X=6.65, width 1.5, height 1.95)
            var sa = stairs.storage_arch;
            Transform storageGroup = CreateZone(z02, "Almacen_Bajo_Descanso");
            float underLandingTop = lnd.top_y - lnd.thickness; // Y = 2.15
            float archOpenStart = sa.center_x - sa.clear_width * 0.5f; // 5.90
            float archOpenEnd = sa.center_x + sa.clear_width * 0.5f;   // 7.40

            // Left & right low masonry cheeks flanking the decorative storage arch (X=5.5..5.90 and X=7.40..7.80)
            CavaProBuilderUtils.CreateBox(
                "Muro_BajoDescanso_Izq",
                storageGroup,
                new Vector3(0.5f * (5.675f + archOpenStart), underLandingTop * 0.5f, sa.z),
                new Vector3(Mathf.Max(0.15f, archOpenStart - 5.675f), underLandingTop, sa.depth),
                mats.WallsPom,
                addCollider: true,
                useBoxCollider: true);

            CavaProBuilderUtils.CreateBox(
                "Muro_BajoDescanso_Der",
                storageGroup,
                new Vector3(0.5f * (archOpenEnd + 7.80f), underLandingTop * 0.5f, sa.z),
                new Vector3(Mathf.Max(0.15f, 7.80f - archOpenEnd), underLandingTop, sa.depth),
                mats.WallsPom,
                addCollider: true,
                useBoxCollider: true);

            CavaProBuilderUtils.CreateSemicircularArchAssembly(
                "Arco_Almacen_BajoDescanso",
                storageGroup,
                runsAlongX: true,
                fixedCoord: sa.z,
                openStart: archOpenStart,
                openEnd: archOpenEnd,
                baseY: 0f,
                clearHeight: sa.clear_height,
                wallTopY: underLandingTop,
                wallThickness: sa.depth,
                material: mats.WallsPom,
                archSegments: 10,
                includeSpandrelFill: true,
                includeJambPilasters: false,
                addColliders: true);

            // 5. Two simple independent placeholder door leaves at Z=13.6, X=7.8..9.8, base Y=2.4 with exact HINGE pivots!
            Transform doorGroup = CreateZone(z02, "Puerta_Doble_Placeholder");
            float doorBaseY = 2.4f;
            float doorH = 2.72f;
            float doorHalfT = 0.045f;
            float zDoor = 13.6f;

            // Left leaf: pivot at exact left hinge (X=7.8, Y=2.4, Z=13.6)
            CavaProBuilderUtils.CreateBoxWithCustomPivot(
                "Puerta_Placeholder_Izquierda",
                doorGroup,
                new Vector3(7.80f, doorBaseY, zDoor),
                new Vector3(7.81f, doorBaseY + 0.01f, zDoor - doorHalfT),
                new Vector3(8.79f, doorBaseY + doorH, zDoor + doorHalfT),
                mats.Props,
                addCollider: false); // keep passage traversable during blockout test (collider can be toggled on door script)

            // Right leaf: pivot at exact right hinge (X=9.8, Y=2.4, Z=13.6)
            CavaProBuilderUtils.CreateBoxWithCustomPivot(
                "Puerta_Placeholder_Derecha",
                doorGroup,
                new Vector3(9.80f, doorBaseY, zDoor),
                new Vector3(8.81f, doorBaseY + 0.01f, zDoor - doorHalfT),
                new Vector3(9.79f, doorBaseY + doorH, zDoor + doorHalfT),
                mats.Props,
                addCollider: false);
        }

        private static void BuildSmoothStairRampCollider(StairsSpec stairs, Transform parent)
        {
            float run = stairs.z_max - stairs.z_min;   // 3.6 m
            float rise = stairs.upper_y - stairs.lower_y; // 2.4 m
            float slopeLen = Mathf.Sqrt(run * run + rise * rise);
            float slopeAngleDeg = Mathf.Atan2(rise, run) * Mathf.Rad2Deg; // ~33.69 deg
            float width = stairs.x_max - stairs.x_min; // 2.0 m
            float thickness = 0.20f;

            GameObject ramp = new GameObject("Escalera_Colision_Rampa");
            ramp.transform.SetParent(parent, false);

            // Top surface of ramp box passes cleanly through (midX, 0.0, 8.0) and (midX, 2.4, 11.6)
            Vector3 midSurface = new Vector3(
                0.5f * (stairs.x_min + stairs.x_max),
                0.5f * (stairs.lower_y + stairs.upper_y),
                0.5f * (stairs.z_min + stairs.z_max));

            Quaternion rot = Quaternion.Euler(-slopeAngleDeg, 0f, 0f);
            Vector3 normalDown = rot * Vector3.down;
            ramp.transform.position = midSurface + normalDown * (thickness * 0.5f);
            ramp.transform.rotation = rot;
            ramp.transform.localScale = Vector3.one;

            BoxCollider bc = ramp.AddComponent<BoxCollider>();
            bc.size = new Vector3(width, thickness, slopeLen + 0.15f);
        }

        private static void BuildModularRailing(StairsSpec stairs, Transform z02, Material railMat)
        {
            Transform railGroup = CreateZone(z02, "Baranda_Escalera");
            float h = stairs.rail.height; // 1.0 m
            float yLnd = stairs.landing.top_y; // 2.4 m
            float zEdge = stairs.landing.z_min + 0.06f; // Z=11.66 (sits cleanly on landing edge)

            // A. Horizontal landing railing along exposed edge X = 5.68 .. 7.72 (zero overlap with stair X = 7.8..9.8!)
            float xStart = 5.68f;
            float xEnd = 7.72f;
            float len = xEnd - xStart;

            // Top handrail & bottom rail
            CavaProBuilderUtils.CreateBox("Baranda_Descanso_Pasamanos", railGroup, new Vector3(0.5f * (xStart + xEnd), yLnd + h - 0.04f, zEdge), new Vector3(len + 0.08f, 0.08f, 0.09f), railMat, addCollider: false);
            CavaProBuilderUtils.CreateBox("Baranda_Descanso_Zocalo", railGroup, new Vector3(0.5f * (xStart + xEnd), yLnd + 0.10f, zEdge), new Vector3(len, 0.06f, 0.06f), railMat, addCollider: false);

            // End posts + balusters
            int balusterCount = 7;
            for (int i = 0; i <= balusterCount; i++)
            {
                float bx = Mathf.Lerp(xStart, xEnd, i / (float)balusterCount);
                bool isPost = (i == 0 || i == balusterCount);
                float pw = isPost ? 0.10f : 0.045f;
                CavaProBuilderUtils.CreateBox(
                    isPost ? $"Baranda_Poste_Descanso_{i}" : $"Baranda_Balustre_Descanso_{i}",
                    railGroup,
                    new Vector3(bx, yLnd + h * 0.5f, zEdge),
                    new Vector3(pw, h, pw),
                    railMat,
                    addCollider: false);
            }

            // Invisible safety collider along exposed landing railing (prevents falling off landing, leaves stair opening X=7.8..9.8 completely clear!)
            GameObject safetyCol = new GameObject("Colision_Seguridad_Descanso");
            safetyCol.transform.SetParent(railGroup, false);
            safetyCol.transform.position = new Vector3(0.5f * (xStart + xEnd), yLnd + 0.75f, zEdge);
            BoxCollider sbc = safetyCol.AddComponent<BoxCollider>();
            sbc.size = new Vector3(len, 1.5f, 0.14f);

            // B. Sloped stair railing along left edge X = 7.72 (strictly outside stair walking width X=7.8..9.8!)
            float rx = 7.72f;
            float run = stairs.z_max - stairs.z_min;
            float rise = stairs.upper_y - stairs.lower_y;
            float slopeLen = Mathf.Sqrt(run * run + rise * rise);
            float slopeAngle = Mathf.Atan2(rise, run) * Mathf.Rad2Deg;

            // Sloped handrail
            Vector3 railMid = new Vector3(rx, 0.5f * (stairs.lower_y + stairs.upper_y) + h - 0.04f, 0.5f * (stairs.z_min + stairs.z_max));
            ProBuilderMesh slopedRail = CavaProBuilderUtils.CreateBox("Baranda_Escalera_Pasamanos", railGroup, railMid, new Vector3(0.09f, 0.08f, slopeLen + 0.08f), railMat, addCollider: false);
            slopedRail.transform.rotation = Quaternion.Euler(-slopeAngle, 0f, 0f);
            slopedRail.Refresh(RefreshMask.UV);

            // Stair posts along X = 7.72
            for (int i = 0; i <= 4; i++)
            {
                float t = i / 4f;
                float pz = Mathf.Lerp(stairs.z_min + 0.06f, stairs.z_max - 0.06f, t);
                float py = Mathf.Lerp(stairs.lower_y, stairs.upper_y, t);
                bool isPost = (i == 0 || i == 4);
                float pw = isPost ? 0.10f : 0.05f;
                CavaProBuilderUtils.CreateBox(
                    $"Baranda_Poste_Escalera_{i}",
                    railGroup,
                    new Vector3(rx, py + h * 0.5f, pz),
                    new Vector3(pw, h, pw),
                    railMat,
                    addCollider: false);
            }

            // Sloped invisible safety collider on left stair side (at X=7.72, clear of walking path X=7.8..9.8)
            GameObject stairSafety = new GameObject("Colision_Seguridad_Escalera_Izq");
            stairSafety.transform.SetParent(railGroup, false);
            stairSafety.transform.position = new Vector3(rx, 0.5f * (stairs.lower_y + stairs.upper_y) + 0.70f, 0.5f * (stairs.z_min + stairs.z_max));
            stairSafety.transform.rotation = Quaternion.Euler(-slopeAngle, 0f, 0f);
            BoxCollider ssbc = stairSafety.AddComponent<BoxCollider>();
            ssbc.size = new Vector3(0.12f, 1.4f, slopeLen);
        }

        private static Transform ResolveWallZone(string wallId, Transform z02, Transform z03, Transform z04, Transform z05, Transform z06, Transform z07)
        {
            if (wallId.StartsWith("Escalera", StringComparison.OrdinalIgnoreCase) || wallId.StartsWith("Fachada", StringComparison.OrdinalIgnoreCase))
                return z02;
            if (wallId.StartsWith("Pasillo", StringComparison.OrdinalIgnoreCase))
                return z04;
            if (wallId.StartsWith("Oficina", StringComparison.OrdinalIgnoreCase))
                return z05;
            if (wallId.StartsWith("Cata", StringComparison.OrdinalIgnoreCase))
                return z06;
            if (wallId.StartsWith("Anexo", StringComparison.OrdinalIgnoreCase))
                return z07;
            return z03;
        }

        private static Quaternion ResolveFacingRotation(string facing)
        {
            if (string.IsNullOrEmpty(facing)) return Quaternion.identity;
            switch (facing.Trim().ToUpperInvariant())
            {
                case "-Z": return Quaternion.Euler(0f, 180f, 0f);
                case "+Z": return Quaternion.identity;
                case "+X": return Quaternion.Euler(0f, 90f, 0f);
                case "-X": return Quaternion.Euler(0f, -90f, 0f);
                default: return Quaternion.identity;
            }
        }

        private static Transform CreateZone(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            return go.transform;
        }

        private static string Sanitize(string raw)
        {
            return string.IsNullOrEmpty(raw) ? "Objeto" : char.ToUpperInvariant(raw[0]) + raw.Substring(1);
        }
    }
}
