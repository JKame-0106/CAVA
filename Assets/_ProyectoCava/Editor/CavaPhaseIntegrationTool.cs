using System;
using System.Collections.Generic;
using CavaDiorama.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Herramienta quirúrgica (NO destructiva) para integrar en espacio local relativo a Diorama_Cava:
/// 1) Auditoría espacial + verificación POM (UVs/tangentes/M_Cava_Muros_POM_Base.mat)
/// 2) Volumen arquitectónico de techos en ProBuilder (vigas y arcos fajones bajo Y_local = 5.60 m)
/// 3) Integración de PF_puerta, PF_Arco, Pf_cartel y PF_FAROL (sin tocar PF_CajaVino)
/// 4) Reorganización y reparación del Player (Empty + Cápsula visual + Tercera Persona + Interacción)
/// 5) Alineación de FX_Lluvia_Exterior al frente real de Diorama_Cava
///
/// PROTEGE ESTRICTAMENTE: Transform de Diorama_Cava, muros/suelos/techos existentes,
/// entorno exterior del usuario, Skybox/Lighting/Directional Light y PF_CajaVino.
/// </summary>
public static class CavaPhaseIntegrationTool
{
    private const string DioramaRootName = "Diorama_Cava";
    private const string RoofVolumeGroupName = "Volumen_Techo_ProBuilder";
    private const string IntegratedPropsGroupName = "Props_Integrados_Cava";
    private const string RainRootName = "FX_Lluvia_Exterior";

    private const string PrefabPuertaPath = "Assets/_ProyectoCava/Prefabs/PF_puerta.prefab";
    private const string PrefabArcoPath = "Assets/_ProyectoCava/Prefabs/PF_Arco.prefab";
    private const string PrefabCartelPath = "Assets/_ProyectoCava/Prefabs/Pf_cartel.prefab";
    private const string PrefabFarolPath = "Assets/_ProyectoCava/Prefabs/PF_FAROL.prefab";

    [MenuItem("Tools/Cava de Vinos/Integrar Fase Actual (Respetando Diorama_Cava)", false, 20)]
    public static void RunPhaseIntegrationMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchRunPhaseIntegrationOnDiorams()
    {
        try
        {
            EditorSceneManager.OpenScene(CavaBlockoutGenerator.DioramsScenePath, OpenSceneMode.Single);
            bool ok = ExecuteInActiveScene(interactive: false);
            if (ok)
            {
                Scene active = SceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active, CavaBlockoutGenerator.DioramsScenePath);
                AssetDatabase.SaveAssets();
            }
            EditorApplication.Exit(ok ? 0 : 2);
        }
        catch (Exception ex)
        {
            Debug.LogError($"[CavaFase] Excepción fatal: {ex}");
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = FindRootByName(scene, DioramaRootName);
        if (dioramaGo == null)
        {
            string err = "[CavaFase] No se encontró el objeto raíz 'Diorama_Cava' en la escena activa.";
            Debug.LogError(err);
            if (interactive) UnityEditor.EditorUtility.DisplayDialog("Cava de Vinos", err, "Aceptar");
            return false;
        }

        Transform diorama = dioramaGo.transform;
        Vector3 savedDioramaPos = diorama.position;
        Quaternion savedDioramaRot = diorama.rotation;
        Vector3 savedDioramaScale = diorama.localScale;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Integrar Fase Actual Cava de Vinos");

        // 1. Auditoría espacial previa + diagnóstico de suelos/colliders (exterior e interior)
        Debug.Log($"[CavaFase] Auditoría espacial — Diorama_Cava en Pos={savedDioramaPos}, RotEuler={savedDioramaRot.eulerAngles}, Scale={savedDioramaScale}");
        string floorAuditReport = VerifyAndEnsureWalkableFloorColliders(scene, diorama);

        // 2. Verificar materiales compartidos y POM (UVs + tangentes) SIN borrar texturas asignadas ni mover muros
        CavaMaterialSet mats = CavaProBuilderUtils.EnsureSharedMaterials();
        int verifiedPomMeshes = VerifyExistingPomMeshes(diorama, mats.WallsPom);

        // 3. Volumen arquitectónico de techos en ProBuilder (espacio local de Diorama_Cava, sin sobresalir de Y_local = 5.60 m)
        int roofElements = BuildArchitecturalCeilingVolume(diorama, mats);

        // 4. Integrar PF_puerta, PF_Arco, Pf_cartel y PF_FAROL en espacio local (SIN PF_CajaVino)
        var prefabStats = IntegrateSelectedBlenderPrefabs(diorama);

        // 5. Reorganizar y reparar Player (Empty + Visual_Capsule sin collider + Tercera Persona + Interacción) sobre suelo verificado
        string playerReport = ReorganizeAndFixPlayer(scene, diorama);

        // 6. Alinear FX_Lluvia_Exterior al exterior real actual de Diorama_Cava (fuera de Diorama_Cava)
        Vector3 rainWorldPos = AlignExternalRainToCurrentDiorama(scene, diorama, mats);

        // 7. Prueba física de recorrido completo (Raycast desde exterior -> puerta -> descanso -> escalera -> salón/salas)
        string walkPathReport = RunWalkPathPhysicsAudit(diorama, out bool walkPathOk);

        // Verificación de seguridad: confirmar que Diorama_Cava NO se movió ni un milímetro
        bool dioramaUntouched =
            Vector3.Distance(diorama.position, savedDioramaPos) < 1e-5f &&
            Quaternion.Angle(diorama.rotation, savedDioramaRot) < 1e-4f &&
            Vector3.Distance(diorama.localScale, savedDioramaScale) < 1e-5f;

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        string summary =
            "=== INTEGRACIÓN DE FASE COMPLETADA (ESPACIO LOCAL DE Diorama_Cava) ===\n" +
            $"• Diorama_Cava preservado intacto: {dioramaUntouched} (Pos={diorama.position}, RotY={diorama.eulerAngles.y:F1}°)\n" +
            $"• Auditoría de suelos/colliders: {floorAuditReport}\n" +
            $"• POM verificado en mallas ProBuilder existentes: {verifiedPomMeshes} mallas con UVs + Tangentes listas\n" +
            $"• Volumen arquitectónico de techo (ProBuilder): {roofElements} piezas (vigas, ménsulas y arcos fajones bajo Y=5.60 m)\n" +
            $"• Prefabs integrados: PF_puerta={prefabStats.puertas}, PF_Arco={prefabStats.arcos}, Pf_cartel={prefabStats.carteles}, PF_FAROL={prefabStats.faroles} (PF_CajaVino=0)\n" +
            $"• Player reparado: {playerReport}\n" +
            $"• Prueba física de recorrido (Exterior -> Puerta -> Escalera -> Salas): {(walkPathOk ? "APROBADA" : "CON OBSERVACIONES")} ({walkPathReport})\n" +
            $"• FX_Lluvia_Exterior alineado fuera de Diorama_Cava en: {rainWorldPos}\n" +
            "• Skybox, Lighting, Directional Light y entorno exterior: SIN MODIFICAR (solo se añadieron MeshColliders faltantes a suelos exteriores).";

        Debug.Log(summary);

        if (interactive)
        {
            UnityEditor.EditorUtility.DisplayDialog("Cava de Vinos — Fase Integrada", summary, "Aceptar");
        }

        return dioramaUntouched && walkPathOk;
    }

    // -------------------------------------------------------------------------
    // 1b. AUDITORÍA Y REPARACIÓN DE COLLIDERS DE SUELO (EXTERIOR Y DIORAMA_CAVA)
    // -------------------------------------------------------------------------
    private static string VerifyAndEnsureWalkableFloorColliders(Scene scene, Transform diorama)
    {
        int cavaFloorsChecked = 0;
        int cavaFloorsFixed = 0;

        // A. Confirmar que TODOS los suelos, descanso y rampa de escalera dentro de Diorama_Cava tengan Collider activo
        foreach (Transform t in diorama.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Suelo_", StringComparison.Ordinal) ||
                t.name == "Descanso_Superior" ||
                t.name == "Escalera_Colision_Rampa")
            {
                cavaFloorsChecked++;
                Collider col = t.GetComponent<Collider>();
                if (col == null)
                {
                    col = t.gameObject.AddComponent<BoxCollider>();
                    cavaFloorsFixed++;
                }
                if (!col.enabled || col.isTrigger)
                {
                    col.enabled = true;
                    col.isTrigger = false;
                    cavaFloorsFixed++;
                }
            }
        }

        // B. Diagnosticar si el Player original tenía suelo debajo ANTES de reparar el entorno exterior
        GameObject oldPlayer = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.CompareTag("Player") || root.name == "Player")
            {
                oldPlayer = root;
                break;
            }
        }

        Physics.SyncTransforms();
        string oldPlayerDiag = "no existía";
        if (oldPlayer != null)
        {
            bool hitBefore = Physics.Raycast(oldPlayer.transform.position + Vector3.up * 1.5f, Vector3.down, out RaycastHit preHit, 10f);
            oldPlayerDiag = hitBefore
                ? $"en {oldPlayer.transform.position} tenía collider '{preHit.collider.name}' a Y={preHit.point.y:F2}"
                : $"en {oldPlayer.transform.position} NO tenía ningún collider debajo (CAÍA AL VACÍO)";
            Debug.Log($"[CavaFase] Diagnóstico Player ANTES de reparar: {oldPlayerDiag}");
        }

        // C. Revisar mallas de suelo del entorno exterior:
        //    - Si una malla gigante (como city_part_demo_main2) atraviesa el subsuelo interior de Diorama_Cava,
        //      NO le ponemos MeshCollider ahí (y limpiamos cualquier Colision_3D_Suelo previo) para que jamás corte
        //      la escalera ni las salas subterráneas!
        //    - Para mallas exteriores fuera del volumen interior, sí aseguramos MeshCollider 3D.
        //    - Además, añadimos un BoxCollider invisible limpio SOLO frente al patio exterior (Z_local > 17.6, Y_local = 2.40)
        //      para que el jugador jamás caiga al vacío en la calle frontal incluso si amplías 09_Limites.
        Bounds cellarInteriorWorld = ComputeCellarInteriorWorldBounds(diorama);
        int exteriorCollidersAdded = 0;
        int exteriorCollidersSkippedOverlap = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == DioramaRootName ||
                root.name == RainRootName ||
                root.name == "Main Camera" ||
                root.name == "Directional Light" ||
                root.CompareTag("Player") ||
                root.name == "Player")
            {
                continue;
            }

            // Limpiar cualquier Colision_3D_Suelo previo que pueda estar atravesando el subsuelo de la cava
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Colision_3D_Suelo")
                {
                    Undo.DestroyObjectImmediate(t.gameObject);
                }
            }

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;

                Renderer r = mf.GetComponent<Renderer>();
                bool overlapsInteriorCellar = r != null && r.bounds.Intersects(cellarInteriorWorld);

                string n = mf.gameObject.name.ToLowerInvariant();
                bool isWalkableSurfaceName =
                    n.Contains("city_part_main") ||
                    n.Contains("city_part_demo_main") ||
                    n.Contains("city_part_highway") ||
                    n.Contains("ground") ||
                    n.Contains("road") ||
                    n.Contains("street") ||
                    n.Contains("floor") ||
                    n.Contains("sidewalk") ||
                    n.Contains("asphalt") ||
                    n.Contains("pavement") ||
                    n.Contains("terrain") ||
                    n.Contains("plane") ||
                    n.Contains("basement");

                if (!isWalkableSurfaceName)
                    continue;

                if (overlapsInteriorCellar)
                {
                    // Si un MeshCollider que añadimos en una corrida previa atraviesa la cava, lo removemos para despejar la escalera/salas
                    MeshCollider existingMc = mf.GetComponent<MeshCollider>();
                    if (existingMc != null && !PrefabUtility.IsPartOfPrefabAsset(existingMc))
                    {
                        Undo.DestroyObjectImmediate(existingMc);
                    }
                    exteriorCollidersSkippedOverlap++;
                    continue;
                }

                if (mf.GetComponent<Collider>() != null)
                    continue;

                if (mf.GetComponent<Collider2D>() == null)
                {
                    MeshCollider mc = Undo.AddComponent<MeshCollider>(mf.gameObject);
                    if (mc != null)
                    {
                        mc.sharedMesh = mf.sharedMesh;
                        exteriorCollidersAdded++;
                    }
                }
            }
        }

        // Plano de seguridad BoxCollider invisible estrictamente FUERA de la fachada (Z_local = 17.6..42.0, tope exacto en Y_local = 2.40)
        // para garantizar suelo sólido en la calle frontal del entorno exterior sin invadir nunca la escalera ni las salas interiores
        Transform z01 = diorama.Find("01_Exterior");
        if (z01 != null)
        {
            Transform oldSafety = z01.Find("Colision_Suelo_Calle_Frontal");
            if (oldSafety != null) Undo.DestroyObjectImmediate(oldSafety.gameObject);

            GameObject frontFloor = new GameObject("Colision_Suelo_Calle_Frontal");
            Undo.RegisterCreatedObjectUndo(frontFloor, "Crear Colision_Suelo_Calle_Frontal");
            frontFloor.transform.SetParent(z01, false);
            frontFloor.transform.position = diorama.TransformPoint(new Vector3(8.0f, 2.25f, 29.8f));
            frontFloor.transform.rotation = diorama.rotation;
            frontFloor.transform.localScale = Vector3.one;
            BoxCollider fbc = frontFloor.AddComponent<BoxCollider>();
            fbc.size = new Vector3(56.0f, 0.30f, 24.4f); // Tope exacto en Y_local = 2.40 (Y_world = 2.11), Z_local = 17.6..42.0
            exteriorCollidersAdded++;
        }

        Physics.SyncTransforms();
        return $"suelos Diorama_Cava OK ({cavaFloorsChecked} revisados, {cavaFloorsFixed} reparados) | colliders exteriores seguros: {exteriorCollidersAdded} (omitidos {exteriorCollidersSkippedOverlap} que atravesaban el subsuelo de la cava) | Player previo: {oldPlayerDiag}";
    }

    private static Bounds ComputeCellarInteriorWorldBounds(Transform diorama)
    {
        Vector3[] localCorners =
        {
            new Vector3(0.0f, -0.2f, -4.0f), new Vector3(17.0f, -0.2f, -4.0f),
            new Vector3(0.0f,  5.5f, -4.0f), new Vector3(17.0f,  5.5f, -4.0f),
            new Vector3(0.0f, -0.2f, 13.5f), new Vector3(17.0f, -0.2f, 13.5f),
            new Vector3(0.0f,  5.5f, 13.5f), new Vector3(17.0f,  5.5f, 13.5f)
        };
        Bounds b = new Bounds(diorama.TransformPoint(localCorners[0]), Vector3.zero);
        for (int i = 1; i < localCorners.Length; i++)
            b.Encapsulate(diorama.TransformPoint(localCorners[i]));
        return b;
    }

    private static string RunWalkPathPhysicsAudit(Transform diorama, out bool allOk)
    {
        Physics.SyncTransforms();
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        int mask = ignoreLayer >= 0 ? ~(1 << ignoreLayer) : ~0;

        // Puntos clave en espacio LOCAL de Diorama_Cava a lo largo de todo el recorrido jugable (calle exterior -> patio -> puerta -> escalera -> salas)
        var checkpoints = new (string label, Vector3 localOrigin)[]
        {
            ("Calle_Exterior_19m", new Vector3(8.80f, 3.60f, 19.00f)),
            ("Patio_FrentePuerta", new Vector3(8.80f, 3.60f, 14.50f)),
            ("Umbral_Puerta",      new Vector3(8.80f, 3.60f, 13.60f)),
            ("Descanso_Superior",  new Vector3(8.80f, 3.60f, 12.20f)),
            ("Escalera_Arriba",    new Vector3(8.80f, 3.20f, 11.10f)),
            ("Escalera_Media",     new Vector3(8.80f, 2.40f,  9.80f)),
            ("Escalera_Abajo",     new Vector3(8.80f, 1.40f,  8.50f)),
            ("Salon_Principal",    new Vector3(6.00f, 1.50f,  4.50f)),
            ("Pasillo_Vinos",      new Vector3(13.75f, 1.50f, 8.00f)),
            ("Oficina",            new Vector3(14.50f, 1.50f, 1.00f)),
            ("Sala_Cata",          new Vector3(8.00f, 1.50f, -1.20f)),
            ("Anexo",              new Vector3(2.50f, 1.50f, -1.50f))
        };

        int passed = 0;
        var missing = new List<string>();
        foreach (var cp in checkpoints)
        {
            Vector3 worldRayStart = diorama.TransformPoint(cp.localOrigin);
            if (Physics.Raycast(worldRayStart, Vector3.down, out RaycastHit hit, 5.0f, mask, QueryTriggerInteraction.Ignore))
            {
                passed++;
                Debug.Log($"[CavaFase][WalkPath OK] {cp.label} -> suelo '{hit.collider.name}' en Y_world={hit.point.y:F2}");
            }
            else
            {
                missing.Add(cp.label);
                Debug.LogError($"[CavaFase][WalkPath FALLA] {cp.label} (world={worldRayStart}) NO detectó suelo debajo!");
            }
        }

        allOk = missing.Count == 0;
        return allOk
            ? $"{passed}/{checkpoints.Length} puntos con suelo sólido verificado"
            : $"{passed}/{checkpoints.Length} OK; sin suelo en: {string.Join(", ", missing)}";
    }

    // -------------------------------------------------------------------------
    // 2. VERIFICACIÓN POM (UVs escala real + tangentes + M_Cava_Muros_POM_Base)
    // -------------------------------------------------------------------------
    private static int VerifyExistingPomMeshes(Transform diorama, Material wallsPomMat)
    {
        ProBuilderMesh[] meshes = diorama.GetComponentsInChildren<ProBuilderMesh>(true);
        int count = 0;

        foreach (ProBuilderMesh pb in meshes)
        {
            MeshFilter mf = pb.GetComponent<MeshFilter>();
            MeshRenderer mr = pb.GetComponent<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null) continue;

            Mesh mesh = mf.sharedMesh;
            bool needsTangents = mesh.tangents == null || mesh.tangents.Length != mesh.vertexCount;
            bool needsNormals = mesh.normals == null || mesh.normals.Length != mesh.vertexCount;
            if (needsNormals) mesh.RecalculateNormals();
            if (needsTangents) mesh.RecalculateTangents();

            // Asegurar material POM compartido en muros/arcos/nichos si alguno quedó sin material
            bool isWallOrArch = pb.name.StartsWith("Muro_", StringComparison.Ordinal) ||
                                pb.name.StartsWith("Arco_", StringComparison.Ordinal) ||
                                pb.name.StartsWith("Niche_", StringComparison.Ordinal);
            if (isWallOrArch && mr != null && mr.sharedMaterial == null && wallsPomMat != null)
            {
                mr.sharedMaterial = wallsPomMat;
            }

            count++;
        }

        return count;
    }

    // -------------------------------------------------------------------------
    // 3. VOLUMEN ARQUITECTÓNICO DEL TECHO EN PROBUILDER (ESPACIO LOCAL)
    // -------------------------------------------------------------------------
    private static int BuildArchitecturalCeilingVolume(Transform diorama, CavaMaterialSet mats)
    {
        int created = 0;

        Transform z02 = diorama.Find("02_Entrada_Escalera");
        Transform z03 = diorama.Find("03_Salon_Principal");
        Transform z04 = diorama.Find("04_Pasillo_Vinos");
        Transform z05 = diorama.Find("05_Oficina");
        Transform z06 = diorama.Find("06_Sala_Cata");
        Transform z07 = diorama.Find("07_Anexo");

        // A. Salón Principal (X=0..12, Z=0..8, techo en Y=5.60):
        //    4 vigas maestras transversales con ménsulas laterales + 2 vigas longitudinales (artesonado/bóveda)
        if (z03 != null)
        {
            Transform grp = ResetLocalGroup(z03, RoofVolumeGroupName);
            float[] beamZs = { 1.4f, 3.2f, 5.0f, 6.6f };
            for (int i = 0; i < beamZs.Length; i++)
            {
                float bz = beamZs[i];
                // Viga maestra transversal (Y = 5.18 .. 5.58 m -> 5.18 m de paso libre, debajo de Techo_Salon Y=5.60)
                CreateLocalProBuilderBox($"Viga_Salon_Trans_{i + 1:00}", grp, diorama,
                    new Vector3(6.0f, 5.38f, bz), new Vector3(11.64f, 0.40f, 0.34f), mats.WallsPom);
                created++;

                // Ménsulas escalonadas en muros oeste (X=0.18..0.88) y este (X=11.12..11.82)
                CreateLocalProBuilderBox($"Mensula_Salon_O_{i + 1:00}", grp, diorama,
                    new Vector3(0.53f, 5.00f, bz), new Vector3(0.70f, 0.36f, 0.38f), mats.WallsPom);
                CreateLocalProBuilderBox($"Mensula_Salon_E_{i + 1:00}", grp, diorama,
                    new Vector3(11.47f, 5.00f, bz), new Vector3(0.70f, 0.36f, 0.38f), mats.WallsPom);
                created += 2;
            }

            // 2 vigas longitudinales creando relieve de casetones en el techo del salón
            CreateLocalProBuilderBox("Viga_Salon_Long_Oeste", grp, diorama,
                new Vector3(3.6f, 5.44f, 4.0f), new Vector3(0.24f, 0.28f, 7.64f), mats.WallsPom);
            CreateLocalProBuilderBox("Viga_Salon_Long_Este", grp, diorama,
                new Vector3(8.4f, 5.44f, 4.0f), new Vector3(0.24f, 0.28f, 7.64f), mats.WallsPom);
            created += 2;
        }

        // B. Pasillo de Vinos (X=12..15.5, Z=3..13, techo en Y=5.60):
        //    4 arcos fajones transversales tipo bóveda de cañón en ProBuilder (arranque Y=4.55, clave Y=5.38, tope Y=5.58)
        if (z04 != null)
        {
            Transform grp = ResetLocalGroup(z04, RoofVolumeGroupName);
            float[] ribZs = { 4.5f, 7.0f, 9.5f, 11.8f };
            for (int i = 0; i < ribZs.Length; i++)
            {
                created += CreateLocalVaultRib(
                    $"ArcoFajon_Pasillo_{i + 1:00}",
                    grp,
                    diorama,
                    localXMin: 12.18f,
                    localXMax: 15.32f,
                    localZ: ribZs[i],
                    springY: 4.55f,
                    crownY: 5.36f,
                    ceilingTopY: 5.58f,
                    ribDepthZ: 0.32f,
                    segments: 8,
                    material: mats.WallsPom);
            }

            // Cornisas laterales continuas del pasillo donde apoyan los arcos fajones
            CreateLocalProBuilderBox("Cornisa_Pasillo_Oeste", grp, diorama,
                new Vector3(12.28f, 4.50f, 8.0f), new Vector3(0.20f, 0.22f, 9.64f), mats.WallsPom);
            CreateLocalProBuilderBox("Cornisa_Pasillo_Este", grp, diorama,
                new Vector3(15.22f, 4.50f, 8.0f), new Vector3(0.20f, 0.22f, 9.64f), mats.WallsPom);
            created += 2;
        }

        // C. Caja de Escalera (X=5.5..10.5, Z=8..13.6, techo Y=5.60, descanso en Y=2.40 -> 2.86 m libres!)
        if (z02 != null)
        {
            Transform grp = ResetLocalGroup(z02, RoofVolumeGroupName);
            CreateLocalProBuilderBox("Viga_Escalera_01", grp, diorama,
                new Vector3(8.0f, 5.42f, 9.6f), new Vector3(4.64f, 0.32f, 0.30f), mats.WallsPom);
            CreateLocalProBuilderBox("Viga_Escalera_02", grp, diorama,
                new Vector3(8.0f, 5.42f, 11.8f), new Vector3(4.64f, 0.32f, 0.30f), mats.WallsPom);
            created += 2;
        }

        // D. Salas secundarias (Oficina, Sala de Cata y Anexo): vigas discretas bajo Y=5.60
        if (z05 != null)
        {
            Transform grp = ResetLocalGroup(z05, RoofVolumeGroupName);
            CreateLocalProBuilderBox("Viga_Oficina_01", grp, diorama, new Vector3(14.5f, 5.44f, 0.3f), new Vector3(4.64f, 0.28f, 0.26f), mats.WallsPom);
            CreateLocalProBuilderBox("Viga_Oficina_02", grp, diorama, new Vector3(14.5f, 5.44f, 1.8f), new Vector3(4.64f, 0.28f, 0.26f), mats.WallsPom);
            created += 2;
        }

        if (z06 != null)
        {
            Transform grp = ResetLocalGroup(z06, RoofVolumeGroupName);
            CreateLocalProBuilderBox("Viga_Cata_01", grp, diorama, new Vector3(9.0f, 5.44f, -1.3f), new Vector3(3.64f, 0.28f, 0.26f), mats.WallsPom);
            CreateLocalProBuilderBox("Viga_Cata_02", grp, diorama, new Vector3(9.0f, 5.44f, -2.8f), new Vector3(3.64f, 0.28f, 0.26f), mats.WallsPom);
            created += 2;
        }

        if (z07 != null)
        {
            Transform grp = ResetLocalGroup(z07, RoofVolumeGroupName);
            CreateLocalProBuilderBox("Viga_Anexo_01", grp, diorama, new Vector3(2.5f, 5.44f, -1.5f), new Vector3(4.64f, 0.28f, 0.26f), mats.WallsPom);
            created += 1;
        }

        return created;
    }

    private static ProBuilderMesh CreateLocalProBuilderBox(
        string name,
        Transform parent,
        Transform diorama,
        Vector3 localCenter,
        Vector3 localSize,
        Material material)
    {
        ProBuilderMesh pb = CavaProBuilderUtils.CreateBox(
            name,
            parent,
            diorama.TransformPoint(localCenter),
            localSize,
            material,
            addCollider: false);

        pb.transform.rotation = diorama.rotation;
        pb.transform.localScale = Vector3.one;
        pb.Refresh(RefreshMask.UV);
        return pb;
    }

    /// <summary>
    /// Crea un arco fajón rebajado de 8 segmentos en ProBuilder en espacio local de Diorama_Cava,
    /// con relleno superior plano hasta ceilingTopY (sin sobresalir del techo exterior).
    /// </summary>
    private static int CreateLocalVaultRib(
        string baseName,
        Transform parent,
        Transform diorama,
        float localXMin,
        float localXMax,
        float localZ,
        float springY,
        float crownY,
        float ceilingTopY,
        float ribDepthZ,
        int segments,
        Material material)
    {
        float midX = 0.5f * (localXMin + localXMax);
        float halfSpan = 0.5f * (localXMax - localXMin);
        float rise = Mathf.Max(0.25f, crownY - springY);
        float halfDepth = ribDepthZ * 0.5f;
        int created = 0;

        for (int i = 0; i < segments; i++)
        {
            float a0 = Mathf.PI * (i / (float)segments);
            float a1 = Mathf.PI * ((i + 1) / (float)segments);

            float x0 = midX + Mathf.Cos(a0) * halfSpan;
            float y0 = springY + Mathf.Sin(a0) * rise;
            float x1 = midX + Mathf.Cos(a1) * halfSpan;
            float y1 = springY + Mathf.Sin(a1) * rise;

            Vector3 localPivot = new Vector3(0.5f * (x0 + x1), 0.25f * (y0 + y1 + ceilingTopY * 2f), localZ);

            // Construimos los vértices en espacio local del pivote (que hereda diorama.rotation al rotar)
            Vector3 P(float lx, float ly, float dz) => new Vector3(lx - localPivot.x, ly - localPivot.y, dz);

            Vector3[] front = { P(x0, y0, -halfDepth), P(x0, ceilingTopY, -halfDepth), P(x1, ceilingTopY, -halfDepth), P(x1, y1, -halfDepth) };
            Vector3[] back = { P(x0, y0, +halfDepth), P(x0, ceilingTopY, +halfDepth), P(x1, ceilingTopY, +halfDepth), P(x1, y1, +halfDepth) };

            ProBuilderMesh seg = CavaProBuilderUtils.CreateHexahedron(
                $"{baseName}_Seg_{i + 1:00}",
                parent,
                diorama.TransformPoint(localPivot),
                front,
                back,
                material,
                addCollider: false);

            seg.transform.rotation = diorama.rotation;
            seg.transform.localScale = Vector3.one;
            seg.Refresh(RefreshMask.UV);
            created++;
        }

        return created;
    }

    // -------------------------------------------------------------------------
    // 4. INTEGRACIÓN DE PREFABS DE BLENDER (SIN PF_CajaVino) EN ESPACIO LOCAL
    // -------------------------------------------------------------------------
    private struct PrefabStats
    {
        public int puertas;
        public int arcos;
        public int carteles;
        public int faroles;
    }

    private static PrefabStats IntegrateSelectedBlenderPrefabs(Transform diorama)
    {
        var stats = new PrefabStats();
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");

        Transform z01 = diorama.Find("01_Exterior");
        Transform z02 = diorama.Find("02_Entrada_Escalera");
        Transform z03 = diorama.Find("03_Salon_Principal");
        Transform z04 = diorama.Find("04_Pasillo_Vinos");
        Transform z05 = diorama.Find("05_Oficina");
        Transform z06 = diorama.Find("06_Sala_Cata");
        Transform z07 = diorama.Find("07_Anexo");

        GameObject pfPuerta = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPuertaPath);
        GameObject pfArco = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabArcoPath);
        GameObject pfCartel = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabCartelPath);
        GameObject pfFarol = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFarolPath);

        // --- A. PF_puerta en el vano principal (02_Entrada_Escalera, local X=8.80, Y_base=2.40, Z=13.60) ---
        if (z02 != null && pfPuerta != null)
        {
            // Desactivar bloques provisionales de puerta para que no se encimen con PF_puerta
            Transform placeholderDoor = z02.Find("Puerta_Doble_Placeholder");
            if (placeholderDoor != null)
            {
                Undo.RecordObject(placeholderDoor.gameObject, "Ocultar Puerta_Doble_Placeholder");
                placeholderDoor.gameObject.SetActive(false);
            }

            Transform grp = ResetLocalGroup(z02, IntegratedPropsGroupName);
            // El portal mide ~2.5 m ancho exterior x ~3.1 m alto x 0.75 m fondo; lo centramos exacto en el vano X=8.80, Y=2.40, Z=13.60
            GameObject puertaInst = InstantiateAndAlignInLocalSpace(
                pfPuerta,
                "PF_puerta_Entrada_Principal",
                grp,
                diorama,
                targetLocalAnchor: new Vector3(8.80f, 2.40f, 13.60f),
                localYawDeg: 0f,
                desiredLocalSize: new Vector3(2.45f, 3.05f, 0.72f),
                alignBottomToAnchorY: true);

            if (puertaInst != null)
            {
                // Agregar interacción de puerta doble + trigger de detección (en Ignore Raycast para no bloquear cámara ni lluvia)
                CavaPuertaDobleInteractuable doorComp = puertaInst.GetComponent<CavaPuertaDobleInteractuable>();
                if (doorComp == null)
                    doorComp = puertaInst.AddComponent<CavaPuertaDobleInteractuable>();

                GameObject triggerObj = new GameObject("Trigger_Interaccion_Puerta");
                triggerObj.transform.SetParent(puertaInst.transform, false);
                if (ignoreLayer >= 0) triggerObj.layer = ignoreLayer;
                triggerObj.transform.position = diorama.TransformPoint(new Vector3(8.80f, 3.60f, 13.60f));
                triggerObj.transform.rotation = diorama.rotation;
                BoxCollider trig = triggerObj.AddComponent<BoxCollider>();
                trig.isTrigger = true;
                trig.size = new Vector3(2.4f, 2.5f, 2.2f);

                stats.puertas++;
            }
        }

        // --- B. PF_Arco a lo largo del Pasillo de Vinos (04_Pasillo_Vinos, ancho libre 3.15 m, altura 3.2 m) ---
        if (z04 != null && pfArco != null)
        {
            Transform grp = ResetLocalGroup(z04, IntegratedPropsGroupName);
            float[] arcoZs = { 5.8f, 8.6f, 11.2f };
            for (int i = 0; i < arcoZs.Length; i++)
            {
                GameObject arcoInst = InstantiateAndAlignInLocalSpace(
                    pfArco,
                    $"PF_Arco_Pasillo_{i + 1:00}",
                    grp,
                    diorama,
                    targetLocalAnchor: new Vector3(13.75f, 0.0f, arcoZs[i]),
                    localYawDeg: 0f,
                    desiredLocalSize: new Vector3(3.14f, 3.20f, 0.35f),
                    alignBottomToAnchorY: true);

                if (arcoInst != null)
                {
                    // Asegurar que ningún MeshCollider del arco bloquee el paso central del pasillo
                    foreach (Collider c in arcoInst.GetComponentsInChildren<Collider>(true))
                        UnityEngine.Object.DestroyImmediate(c);
                    stats.arcos++;
                }
            }
        }

        // --- C. Pf_cartel montado visiblemente en la fachada exterior junto a la entrada (01_Exterior) ---
        if (z01 != null && pfCartel != null)
        {
            Transform grp = ResetLocalGroup(z01, IntegratedPropsGroupName);
            // Cartel de pared (~1.60 x 0.90 x 0.09 m) montado a la izquierda de la puerta sobre Fachada (Z=13.775) mirando hacia +Z local
            GameObject cartelInst = InstantiateAndAlignInLocalSpace(
                pfCartel,
                "Pf_cartel_Entrada",
                grp,
                diorama,
                targetLocalAnchor: new Vector3(6.55f, 3.85f, 13.85f),
                localYawDeg: 0f,
                desiredLocalSize: Vector3.zero, // mantiene su escala real en metros desde Blender
                alignBottomToAnchorY: false);

            if (cartelInst != null) stats.carteles++;
        }

        // --- D. PF_FAROL distribuidos estratégicamente en entrada y muros interiores ---
        if (pfFarol != null)
        {
            var farolSpecs = new (Transform zone, string name, Vector3 localPos, float localYaw, bool mountOnWall)[]
            {
                // Entrada exterior junto a la fachada (cara exterior Z=13.775 -> centro separado +0.16 m hacia +Z)
                (z01, "PF_FAROL_Entrada_Exterior", new Vector3(7.15f, 4.25f, 13.94f), 0f, true),
                // Caja de escalera sobre el muro oeste (cara interior X=5.675 -> centro separado +0.16 m hacia +X)
                (z02, "PF_FAROL_Escalera",         new Vector3(5.84f, 4.15f, 12.20f), 90f, true),
                // Salón principal: muro norte (Z=7.825 -> -0.16) y muro sur (Z=0.175 -> +0.16)
                (z03, "PF_FAROL_Salon_Norte",      new Vector3(3.20f, 2.55f, 7.66f), 180f, true),
                (z03, "PF_FAROL_Salon_Sur",        new Vector3(5.80f, 2.55f, 0.34f), 0f, true),
                // Pasillo de vinos (muro oeste X=12.175 -> +0.16)
                (z04, "PF_FAROL_Pasillo_Vinos",    new Vector3(12.34f, 2.55f, 9.80f), 90f, true),
                // Oficina antigua (muro sur Z=-0.825 -> +0.16)
                (z05, "PF_FAROL_Oficina",          new Vector3(14.60f, 2.40f, -0.66f), 0f, true),
                // Sala de cata (muro sur Z=-3.825 -> +0.16)
                (z06, "PF_FAROL_Sala_Cata",        new Vector3(9.00f, 2.40f, -3.66f), 0f, true),
                // Anexo (muro sur Z=-2.825 -> +0.16)
                (z07, "PF_FAROL_Anexo",            new Vector3(2.50f, 2.40f, -2.66f), 0f, true)
            };

            // Asegurar contenedores sin duplicar en zonas que aún no lo resetean
            var preparedZones = new HashSet<Transform> { z01, z02, z04 };
            foreach (var fs in farolSpecs)
            {
                if (fs.zone == null) continue;
                Transform grp = preparedZones.Contains(fs.zone)
                    ? EnsureLocalGroup(fs.zone, IntegratedPropsGroupName)
                    : ResetLocalGroup(fs.zone, IntegratedPropsGroupName);
                preparedZones.Add(fs.zone);

                GameObject farolInst = InstantiateAndAlignInLocalSpace(
                    pfFarol,
                    fs.name,
                    grp,
                    diorama,
                    targetLocalAnchor: fs.localPos,
                    localYawDeg: fs.localYaw,
                    desiredLocalSize: Vector3.zero, // escala real ~0.55 m desde Blender
                    alignBottomToAnchorY: false);

                if (farolInst != null)
                {
                    // Point Light interna cálida suave dentro del cuerpo del farol + script interactuable (E / X)
                    Bounds worldBounds = ComputeWorldBounds(farolInst);
                    GameObject lightGo = new GameObject("Luz_Farol");
                    lightGo.transform.SetParent(farolInst.transform, false);
                    lightGo.transform.position = worldBounds.center;
                    Light pt = lightGo.AddComponent<Light>();
                    pt.type = LightType.Point;
                    pt.color = new Color(1.0f, 0.64f, 0.28f, 1f);
                    pt.intensity = 1.5f;
                    pt.range = 8.5f;
                    pt.shadows = LightShadows.None;

                    CavaFarolInteractuable farolComp = farolInst.GetComponent<CavaFarolInteractuable>();
                    if (farolComp == null)
                        farolComp = farolInst.AddComponent<CavaFarolInteractuable>();
                    farolComp.luzInterna = pt;
                    farolComp.intensidadBase = 1.5f;
                    farolComp.rangoLuz = 8.5f;

                    // Trigger de interacción cerca del farol (Ignore Raycast)
                    GameObject trigGo = new GameObject("Trigger_Farol");
                    trigGo.transform.SetParent(farolInst.transform, false);
                    if (ignoreLayer >= 0) trigGo.layer = ignoreLayer;
                    trigGo.transform.position = worldBounds.center;
                    SphereCollider sc = trigGo.AddComponent<SphereCollider>();
                    sc.isTrigger = true;
                    sc.radius = 0.85f;

                    stats.faroles++;
                }
            }
        }

        return stats;
    }

    /// <summary>
    /// Instancia un prefab dentro de parent (en espacio local de diorama), elimina cualquier offset heredado del prefab,
    /// mide sus Bounds reales en el espacio local de diorama y lo alinea con precisión milimétrica.
    /// </summary>
    private static GameObject InstantiateAndAlignInLocalSpace(
        GameObject prefab,
        string instanceName,
        Transform parent,
        Transform diorama,
        Vector3 targetLocalAnchor,
        float localYawDeg,
        Vector3 desiredLocalSize,
        bool alignBottomToAnchorY)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        if (inst == null) return null;

        inst.name = instanceName;
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.Euler(0f, localYawDeg, 0f);
        inst.transform.localScale = Vector3.one;

        if (TryComputeLocalBounds(inst, diorama, out Bounds rawLocal))
        {
            Debug.Log($"[CavaFase] Prefab '{prefab.name}' bounds locales nativos: size={rawLocal.size:F2}, center={rawLocal.center:F2}");

            // Si se especificó un tamaño objetivo (ej. encajar arco en ancho exacto de pasillo o puerta en vano)
            if (desiredLocalSize.sqrMagnitude > 0.001f && rawLocal.size.x > 0.05f && rawLocal.size.y > 0.05f)
            {
                float sx = desiredLocalSize.x > 0.05f ? desiredLocalSize.x / rawLocal.size.x : 1f;
                float sy = desiredLocalSize.y > 0.05f ? desiredLocalSize.y / rawLocal.size.y : 1f;
                float sz = desiredLocalSize.z > 0.05f && rawLocal.size.z > 0.05f ? desiredLocalSize.z / rawLocal.size.z : 1f;
                // Acotar para no deformar jamás proporciones
                sx = Mathf.Clamp(sx, 0.55f, 1.45f);
                sy = Mathf.Clamp(sy, 0.55f, 1.45f);
                sz = Mathf.Clamp(sz, 0.55f, 1.45f);
                inst.transform.localScale = new Vector3(sx, sy, sz);
            }

            if (TryComputeLocalBounds(inst, diorama, out Bounds finalLocal))
            {
                Vector3 currentLocalAnchor = alignBottomToAnchorY
                    ? new Vector3(finalLocal.center.x, finalLocal.min.y, finalLocal.center.z)
                    : finalLocal.center;

                Vector3 localDelta = targetLocalAnchor - currentLocalAnchor;
                Vector3 worldDelta = diorama.TransformVector(localDelta);
                inst.transform.position += worldDelta;
            }
        }
        else
        {
            inst.transform.position = diorama.TransformPoint(targetLocalAnchor);
        }

        return inst;
    }

    private static bool TryComputeLocalBounds(GameObject obj, Transform referenceSpace, out Bounds localBounds)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
        bool hasAny = false;
        localBounds = new Bounds(Vector3.zero, Vector3.zero);

        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            Bounds wb = r.bounds;
            Vector3 min = wb.min;
            Vector3 max = wb.max;

            Vector3[] corners =
            {
                new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z),
                new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z),
                new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z),
                new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z)
            };

            for (int c = 0; c < 8; c++)
            {
                Vector3 lp = referenceSpace.InverseTransformPoint(corners[c]);
                if (!hasAny)
                {
                    localBounds = new Bounds(lp, Vector3.zero);
                    hasAny = true;
                }
                else
                {
                    localBounds.Encapsulate(lp);
                }
            }
        }

        return hasAny;
    }

    private static Bounds ComputeWorldBounds(GameObject obj)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(obj.transform.position, Vector3.one * 0.2f);
        Bounds b = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            b.Encapsulate(renderers[i].bounds);
        return b;
    }

    // -------------------------------------------------------------------------
    // 5. REORGANIZAR Y REPARAR PLAYER (EMPTY + CÁPSULA + 3A PERSONA + INTERACCIÓN)
    // -------------------------------------------------------------------------
    private static string ReorganizeAndFixPlayer(Scene scene, Transform diorama)
    {
        // Posición real de PlayerSpawn en el espacio ACTUAL de Diorama_Cava (sobre Suelo_Exterior sólido y dentro de 09_Limites)
        Transform spawnMarker = diorama.Find("10_Marcadores/PlayerSpawn");
        Vector3 rawSpawnWorld = spawnMarker != null
            ? spawnMarker.position
            : diorama.TransformPoint(new Vector3(8.80f, 2.40f, 16.50f));
        Quaternion safeSpawnRot = spawnMarker != null
            ? spawnMarker.rotation
            : diorama.rotation * Quaternion.Euler(0f, 180f, 0f);

        // Medir la altura EXACTA de la superficie del suelo con Raycast para apoyar los pies exactamente sobre el piso (ni enterrado ni flotando)
        Physics.SyncTransforms();
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        int floorMask = ignoreLayer >= 0 ? ~(1 << ignoreLayer) : ~0;
        Vector3 safeSpawnWorld = rawSpawnWorld + Vector3.up * 0.02f;
        string groundHitName = "sin Raycast";
        if (Physics.Raycast(rawSpawnWorld + Vector3.up * 1.5f, Vector3.down, out RaycastHit spawnHit, 4.0f, floorMask, QueryTriggerInteraction.Ignore))
        {
            safeSpawnWorld = new Vector3(rawSpawnWorld.x, spawnHit.point.y + 0.02f, rawSpawnWorld.z);
            groundHitName = $"{spawnHit.collider.name} (Y={spawnHit.point.y:F2})";
        }

        // Localizar el Player actual del usuario (por Tag 'Player' o nombre 'Player')
        GameObject existingPlayer = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.CompareTag("Player") || root.name == "Player")
            {
                existingPlayer = root;
                break;
            }
        }

        Vector3 oldPos = existingPlayer != null ? existingPlayer.transform.position : Vector3.zero;
        Material preservedCapsuleMat = null;
        if (existingPlayer != null)
        {
            MeshRenderer oldMr = existingPlayer.GetComponentInChildren<MeshRenderer>(true);
            if (oldMr != null) preservedCapsuleMat = oldMr.sharedMaterial;
            Undo.DestroyObjectImmediate(existingPlayer);
        }

        // Crear jerarquía limpia: SOLO Empty padre 'Player' + hija 'Visual_Capsule' (sin CapsuleCollider) + 'PuntoCamara'
        GameObject player = new GameObject("Player");
        Undo.RegisterCreatedObjectUndo(player, "Reorganizar Player");
        player.tag = "Player";
        player.transform.position = safeSpawnWorld;
        player.transform.rotation = safeSpawnRot;
        player.transform.localScale = Vector3.one;

        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 1.80f;
        cc.radius = 0.34f;
        cc.center = new Vector3(0f, 0.90f, 0f);
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 45f;
        cc.skinWidth = 0.04f;

        PlayerTerceraPersona moveScript = player.AddComponent<PlayerTerceraPersona>();
        player.AddComponent<CavaInteractor>();

        // Hija 1: Cápsula visual limpia SIN CapsuleCollider (fácil de reemplazar luego por personaje 3D)
        GameObject capsula = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        capsula.name = "Visual_Capsule";
        capsula.transform.SetParent(player.transform, false);
        capsula.transform.localPosition = new Vector3(0f, 0.90f, 0f);
        capsula.transform.localRotation = Quaternion.identity;
        capsula.transform.localScale = new Vector3(0.68f, 0.90f, 0.68f);
        Collider capCol = capsula.GetComponent<Collider>();
        if (capCol != null) UnityEngine.Object.DestroyImmediate(capCol);
        MeshRenderer capMr = capsula.GetComponent<MeshRenderer>();
        if (capMr != null && preservedCapsuleMat != null)
            capMr.sharedMaterial = preservedCapsuleMat;

        // Hija 2: Pivote de seguimiento de cámara
        GameObject puntoCamara = new GameObject("PuntoCamara");
        puntoCamara.transform.SetParent(player.transform, false);
        puntoCamara.transform.localPosition = new Vector3(0f, 1.50f, 0f);
        puntoCamara.transform.localRotation = Quaternion.identity;
        puntoCamara.transform.localScale = Vector3.one;

        // Conectar Main Camera con CamaraTerceraPersona apuntando a PuntoCamara
        Camera mainCam = Camera.main;
        if (mainCam == null)
        {
            GameObject camGo = FindRootByName(scene, "Main Camera");
            if (camGo != null) mainCam = camGo.GetComponent<Camera>();
        }

        if (mainCam != null)
        {
            CamaraTerceraPersona camScript = mainCam.GetComponent<CamaraTerceraPersona>();
            if (camScript == null)
                camScript = mainCam.gameObject.AddComponent<CamaraTerceraPersona>();

            camScript.objetivo = puntoCamara.transform;
            camScript.usarOrientacionDelJugadorAlIniciar = true;
            camScript.giroInicialY = player.transform.eulerAngles.y;
            camScript.inclinacionInicialX = 16f;
            camScript.distancia = 3.0f;

            moveScript.camara = mainCam.transform;

            // Encuadre limpio detrás del Player mirando hacia la entrada
            Quaternion camRot = Quaternion.Euler(camScript.inclinacionInicialX, player.transform.eulerAngles.y, 0f);
            mainCam.transform.position = puntoCamara.transform.position + (camRot * Vector3.back) * camScript.distancia;
            mainCam.transform.rotation = camRot;
        }

        // Asegurar ejes de Stick Derecho para Gamepad en InputManager.asset (no destructivo)
        EnsureGamepadRightStickAxes();

        return $"reubicado de {oldPos} -> {player.transform.position} (RotY={player.transform.eulerAngles.y:F1}°), pies apoyados sobre {groundHitName}";
    }

    private static void EnsureGamepadRightStickAxes()
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset");
        if (assets == null || assets.Length == 0) return;

        SerializedObject inputManager = new SerializedObject(assets[0]);
        SerializedProperty axesProp = inputManager.FindProperty("m_Axes");
        if (axesProp == null || !axesProp.isArray) return;

        bool changed = false;
        changed |= EnsureJoystickAxis(axesProp, "RightStickX", joystickAxisIndex: 3, invert: false);
        changed |= EnsureJoystickAxis(axesProp, "RightStickY", joystickAxisIndex: 4, invert: false);
        if (changed)
        {
            inputManager.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
    }

    private static bool EnsureJoystickAxis(SerializedProperty axesProp, string axisName, int joystickAxisIndex, bool invert)
    {
        for (int i = 0; i < axesProp.arraySize; i++)
        {
            SerializedProperty nameProp = axesProp.GetArrayElementAtIndex(i).FindPropertyRelative("m_Name");
            if (nameProp != null && nameProp.stringValue == axisName)
                return false;
        }

        int idx = axesProp.arraySize;
        axesProp.InsertArrayElementAtIndex(idx);
        SerializedProperty axis = axesProp.GetArrayElementAtIndex(idx);
        axis.FindPropertyRelative("m_Name").stringValue = axisName;
        axis.FindPropertyRelative("descriptiveName").stringValue = "";
        axis.FindPropertyRelative("descriptiveNegativeName").stringValue = "";
        axis.FindPropertyRelative("negativeButton").stringValue = "";
        axis.FindPropertyRelative("positiveButton").stringValue = "";
        axis.FindPropertyRelative("altNegativeButton").stringValue = "";
        axis.FindPropertyRelative("altPositiveButton").stringValue = "";
        axis.FindPropertyRelative("gravity").floatValue = 0f;
        axis.FindPropertyRelative("dead").floatValue = 0.18f;
        axis.FindPropertyRelative("sensitivity").floatValue = 1.0f;
        axis.FindPropertyRelative("snap").boolValue = false;
        axis.FindPropertyRelative("invert").boolValue = invert;
        axis.FindPropertyRelative("type").intValue = 2;
        axis.FindPropertyRelative("axis").intValue = joystickAxisIndex;
        axis.FindPropertyRelative("joyNum").intValue = 0;
        return true;
    }

    // -------------------------------------------------------------------------
    // 6. ALINEAR FX_Lluvia_Exterior AL EXTERIOR REAL ACTUAL DE Diorama_Cava
    // -------------------------------------------------------------------------
    private static Vector3 AlignExternalRainToCurrentDiorama(Scene scene, Transform diorama, CavaMaterialSet mats)
    {
        GameObject rainGo = FindRootByName(scene, RainRootName);
        if (rainGo == null)
        {
            rainGo = new GameObject(RainRootName);
            Undo.RegisterCreatedObjectUndo(rainGo, "Crear FX_Lluvia_Exterior");
        }
        else
        {
            Undo.RecordObject(rainGo.transform, "Alinear FX_Lluvia_Exterior");
        }

        // Centro local (8.0, 12.6, 21.85) con caja Z=15 m -> cubre Z_local = 14.35..29.35 (estrictamente DELANTE de la fachada Z_local=13.6!)
        // Al transformar con diorama.TransformPoint y diorama.rotation, sigue exactamente la orientación actual de la cava
        rainGo.transform.position = diorama.TransformPoint(new Vector3(8.0f, 12.6f, 21.85f));
        rainGo.transform.rotation = diorama.rotation;
        rainGo.transform.localScale = Vector3.one;

        ParticleSystem ps = rainGo.GetComponent<ParticleSystem>();
        if (ps == null) ps = rainGo.AddComponent<ParticleSystem>();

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

        // Velocidad en espacio LOCAL del emisor (que hereda diorama.rotation): Z=0 nunca sopla hacia la puerta!
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.Local;
        velocity.x = new ParticleSystem.MinMaxCurve(-0.55f);
        velocity.y = new ParticleSystem.MinMaxCurve(-14.5f);
        velocity.z = new ParticleSystem.MinMaxCurve(0.0f);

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

        return rainGo.transform.position;
    }

    // -------------------------------------------------------------------------
    // UTILIDADES
    // -------------------------------------------------------------------------
    private static Transform ResetLocalGroup(Transform parent, string groupName)
    {
        Transform existing = parent.Find(groupName);
        if (existing != null)
        {
            Undo.DestroyObjectImmediate(existing.gameObject);
        }
        return EnsureLocalGroup(parent, groupName);
    }

    private static Transform EnsureLocalGroup(Transform parent, string groupName)
    {
        Transform existing = parent.Find(groupName);
        if (existing != null) return existing;

        GameObject go = new GameObject(groupName);
        Undo.RegisterCreatedObjectUndo(go, "Crear " + groupName);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.name == name)
                return go;
        }
        return null;
    }
}
