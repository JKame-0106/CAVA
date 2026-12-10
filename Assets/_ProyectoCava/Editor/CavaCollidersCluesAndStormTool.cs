using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CavaDiorama.Editor;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Herramienta integral de Colisiones Reales, Reescalado de Sillas, Pistas de Investigación (Agacharse + Subtítulos UI)
/// y Relámpago Visual Exterior (sin audio) para DIORAMS.unity.
/// </summary>
public static class CavaCollidersCluesAndStormTool
{
    private const string BarrilPrefabPath = "Assets/_ProyectoCava/Prefabs/PF_barril.prefab";
    private const string BarrilRotoPrefabPath = "Assets/_ProyectoCava/Prefabs/Pulido/PF_Barril_Roto_Base.prefab";
    private const string BotellaPrefabPath = "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_BotellaVino.prefab";
    private const string ArcoPrefabPath = "Assets/_ProyectoCava/Prefabs/PF_Arco.prefab";
    private const string CajaRealPrefabPath = "Assets/_ProyectoCava/Prefabs/PF_CajaVino_EscalaReal.prefab";
    private const string ControllerPath = "Assets/_ProyectoCava/animaciones/AC_Player_Cava.controller";
    private const string AnimFolder = "Assets/_ProyectoCava/animaciones";

    private static readonly string[] EstantePrefabPaths =
    {
        "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_DG2_MisBotellas.prefab",
        "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_HRZ_Apilado_MisBotellas.prefab",
        "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_HRZ_Simple_MisBotellas.prefab",
        "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_VRT_MisBotellas.prefab"
    };

    [MenuItem("Tools/Cava de Vinos/Aplicar Colisiones, Sillas, Pistas y Relámpago", false, 29)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyAllOnDiorams()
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
            Debug.LogError("[CavaColisiones] Excepción fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        var log = new StringBuilder();
        log.AppendLine("=== COLISIONES REALES, SILLAS, INVESTIGACIÓN Y RELÁMPAGO ===");

        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = FindRootByName(scene, "Diorama_Cava");
        if (dioramaGo == null)
        {
            Debug.LogError("[CavaColisiones] No se encontró 'Diorama_Cava'.");
            return false;
        }
        Transform diorama = dioramaGo.transform;

        // 1. COLISIONES SÓLIDAS EN PREFABS (Barriles, Barriles Rotos, Botellas, Estantes, Cajas, Arcos 3-partes)
        ConfigureBarrelPrefabCollider(BarrilPrefabPath, log);
        ConfigureBrokenBarrelPrefabCollider(BarrilRotoPrefabPath, log);
        ConfigureBottlePrefabCollider(BotellaPrefabPath, log);
        ConfigureWineRackPrefabsColliders(log);
        VerifyCratePrefabCollider(CajaRealPrefabPath, log);
        ConfigureArchwayCompoundCollider(ArcoPrefabPath, log);
        VerifyBloodAndCobwebsHaveNoColliders(log);

        // 2. COLISIÓN SÓLIDA EN EL CADÁVER ('scene')
        GameObject corpseGo = FindCorpseInScene(scene);
        ConfigureCorpseSolidCollider(corpseGo, log);

        // 3. REESCALAR PROPORCIONALMENTE TODAS LAS SILLAS/BANCAS EXTERIORES + COLISIÓN + SITANCHOR + TRIGGER SEPARADO DE FAROLAS
        int benchesUpdated = RescaleAndConfigureAllExteriorBenches(scene, log);
        int overlapFixed = EnsureZeroLanternChairTriggerOverlap(scene, log);
        log.AppendLine($"• Sillas/bancas reescaladas y configuradas: {benchesUpdated} | Solapamientos farola-silla resueltos: {overlapFixed}");

        // 4. CONECTAR ANIMACIÓN DE INSPECCIÓN (Standing To Crouched -> Kneeling Inspecting -> Crouched To Standing) EN ANIMATOR
        bool animOk = AddInspectStatesToAnimatorController(log);

        // 5. CREAR PANEL UI DE SUBTÍTULOS DEL DETECTIVE Y LOS 2 TRIGGERS DE PISTAS (CADÁVER + MURO CON SANGRE)
        CreateOrUpdateSubtitleCanvas(scene);
        int cluesCreated = CreateDetectiveClueTriggers(scene, corpseGo, log);
        log.AppendLine($"• UI de Subtítulos (Canvas_Subtitulos_Detective) y {cluesCreated} pistas interactuables creadas.");

        // 6. CREAR RELÁMPAGO VISUAL EXTERIOR (ExteriorLightningFlash.cs, SIN SONIDO)
        CreateOrUpdateExteriorLightning(scene, diorama, log);

        // 7. VALIDACIÓN TÉCNICA FINAL
        Physics.SyncTransforms();
        bool valid = ValidateAll(scene, animOk, out string valMsg);
        log.AppendLine($"• Validación técnica: {valMsg}");

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        if (valid) Debug.Log(log.ToString());
        else Debug.LogWarning(log.ToString());

        if (interactive)
            UnityEditor.EditorUtility.DisplayDialog("Cava de Vinos — Colisiones e Investigación", log.ToString(), "Aceptar");

        return valid;
    }

    // =========================================================================
    // 1. COLISIONES SÓLIDAS AJUSTADAS A PROPS Y ARCOS
    // =========================================================================
    private static void ConfigureBarrelPrefabCollider(string prefabPath, StringBuilder log)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            foreach (Collider old in root.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(old);

            if (!TryGetLocalBounds(root, out Bounds lb)) return;

            CapsuleCollider cap = root.AddComponent<CapsuleCollider>();
            cap.isTrigger = false;
            cap.center = lb.center;

            // Detectar eje longitudinal del cilindro del barril (PF_barril nativo suele tener altura en Z o Y)
            if (lb.size.z >= lb.size.x && lb.size.z >= lb.size.y)
            {
                cap.direction = 2; // Z
                cap.height = lb.size.z;
                cap.radius = Mathf.Max(lb.size.x, lb.size.y) * 0.48f;
            }
            else if (lb.size.y >= lb.size.x)
            {
                cap.direction = 1; // Y
                cap.height = lb.size.y;
                cap.radius = Mathf.Max(lb.size.x, lb.size.z) * 0.48f;
            }
            else
            {
                cap.direction = 0; // X
                cap.height = lb.size.x;
                cap.radius = Mathf.Max(lb.size.y, lb.size.z) * 0.48f;
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            log.AppendLine($"• PF_barril: CapsuleCollider sólido (dir={cap.direction}, r={cap.radius:F2}m, h={cap.height:F2}m)");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void ConfigureBrokenBarrelPrefabCollider(string prefabPath, StringBuilder log)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return;
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            foreach (Collider old in root.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(old);

            if (!TryGetLocalBounds(root, out Bounds lb)) return;

            BoxCollider box = root.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.center = lb.center;
            box.size = new Vector3(lb.size.x * 0.90f, lb.size.y * 0.92f, lb.size.z * 0.90f);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            log.AppendLine($"• PF_Barril_Roto_Base: BoxCollider sólido ({box.size.x:F2}x{box.size.y:F2}x{box.size.z:F2}m)");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void ConfigureBottlePrefabCollider(string prefabPath, StringBuilder log)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            foreach (Collider old in root.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(old);

            if (!TryGetLocalBounds(root, out Bounds lb)) return;

            CapsuleCollider cap = root.AddComponent<CapsuleCollider>();
            cap.isTrigger = false;
            cap.center = lb.center;
            cap.direction = 1; // Y vertical
            cap.height = Mathf.Clamp(lb.size.y, 0.22f, 0.36f);
            cap.radius = Mathf.Clamp(Mathf.Max(lb.size.x, lb.size.z) * 0.48f, 0.032f, 0.055f);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            log.AppendLine($"• PF_BotellaVino: CapsuleCollider sólido (r={cap.radius:F3}m, h={cap.height:F2}m)");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void ConfigureWineRackPrefabsColliders(StringBuilder log)
    {
        foreach (string path in EstantePrefabPaths)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            try
            {
                if (!TryGetLocalBounds(root, out Bounds lb)) continue;

                BoxCollider box = root.GetComponent<BoxCollider>();
                if (box == null) box = root.AddComponent<BoxCollider>();
                box.isTrigger = false;
                box.center = lb.center;
                box.size = lb.size;

                PrefabUtility.SaveAsPrefabAsset(root, path);
                log.AppendLine($"• {System.IO.Path.GetFileNameWithoutExtension(path)}: BoxCollider sólido ({lb.size.x:F2}x{lb.size.y:F2}x{lb.size.z:F2}m)");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }

    private static void VerifyCratePrefabCollider(string prefabPath, StringBuilder log)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null) return;
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            if (!TryGetLocalBounds(root, out Bounds lb)) return;
            BoxCollider box = root.GetComponent<BoxCollider>();
            if (box == null) box = root.AddComponent<BoxCollider>();
            box.isTrigger = false;
            box.center = lb.center;
            box.size = lb.size;
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            log.AppendLine($"• PF_CajaVino_EscalaReal: BoxCollider sólido verificado ({lb.size.x:F2}x{lb.size.y:F2}x{lb.size.z:F2}m)");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>
    /// Crea un collider compuesto de 3 BoxColliders en PF_Arco.prefab (Pilar Izquierdo, Pilar Derecho, Dintel Superior)
    /// analizando directamente los vértices de la malla para que los pilares de piedra bloqueen al jugador
    /// mientras el vano central queda 100% libre y transitable.
    /// </summary>
    private static void ConfigureArchwayCompoundCollider(string prefabPath, StringBuilder log)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            // Limpiar colliders antiguos
            foreach (Collider old in root.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(old);

            string[] oldChildCols = { "Col_Pilar_Izquierdo", "Col_Pilar_Derecho", "Col_Dintel_Superior" };
            foreach (string cn in oldChildCols)
            {
                Transform existing = root.transform.Find(cn);
                if (existing != null) UnityEngine.Object.DestroyImmediate(existing.gameObject);
            }

            if (!TryGetLocalBounds(root, out Bounds lb)) return;

            // Determinar qué eje horizontal (X o Z) es el ancho del vano vs el espesor del muro
            bool spanAlongX = lb.size.x >= lb.size.z;
            float spanMin = spanAlongX ? lb.min.x : lb.min.z;
            float spanMax = spanAlongX ? lb.max.x : lb.max.z;
            float spanTotal = spanMax - spanMin;
            float spanMid = (spanMin + spanMax) * 0.5f;

            float depthCenter = spanAlongX ? lb.center.z : lb.center.x;
            float depthSize = spanAlongX ? lb.size.z : lb.size.x;

            // Analizar los vértices reales de la malla en espacio local del prefab para medir los pilares exactos y el dintel
            float leftPillarInner = spanMin + spanTotal * 0.14f;
            float rightPillarInner = spanMax - spanTotal * 0.14f;
            float archClearTopY = lb.min.y + lb.size.y * 0.80f;

            float maxLeftFound = spanMin;
            float minRightFound = spanMax;
            float minCenterTopY = lb.max.y;

            MeshFilter[] mfs = root.GetComponentsInChildren<MeshFilter>(true);
            foreach (MeshFilter mf in mfs)
            {
                if (mf.sharedMesh == null) continue;
                Vector3[] verts = mf.sharedMesh.vertices;
                Transform t = mf.transform;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 p = root.transform.InverseTransformPoint(t.TransformPoint(verts[i]));
                    float s = spanAlongX ? p.x : p.z;
                    float relY = (p.y - lb.min.y) / Mathf.Max(0.001f, lb.size.y);

                    // En la zona baja de piernas (10%..55% de altura), los vértices pertenecen a los pilares izquierdo y derecho
                    if (relY >= 0.10f && relY <= 0.55f)
                    {
                        if (s < spanMid && s > maxLeftFound) maxLeftFound = s;
                        if (s > spanMid && s < minRightFound) minRightFound = s;
                    }

                    // En el centro del vano (dentro del 25% central del ancho), el vértice más bajo en la mitad superior es la clave del arco
                    if (Mathf.Abs(s - spanMid) < spanTotal * 0.12f && relY > 0.55f)
                    {
                        if (p.y < minCenterTopY) minCenterTopY = p.y;
                    }
                }
            }

            // Aplicar las medidas reales si produjeron un hueco central sano (> 55% del ancho)
            if (minRightFound - maxLeftFound > spanTotal * 0.55f)
            {
                leftPillarInner = maxLeftFound;
                rightPillarInner = minRightFound;
            }
            if (minCenterTopY > lb.min.y + lb.size.y * 0.65f && minCenterTopY < lb.max.y - 0.05f)
            {
                archClearTopY = minCenterTopY;
            }

            float leftWidth = Mathf.Max(0.06f, leftPillarInner - spanMin);
            float rightWidth = Mathf.Max(0.06f, spanMax - rightPillarInner);
            float lintelHeight = Mathf.Max(0.08f, lb.max.y - archClearTopY);

            // 1. Pilar Izquierdo
            CreateArchBoxChild(root.transform, "Col_Pilar_Izquierdo", spanAlongX,
                spanCenter: spanMin + leftWidth * 0.5f,
                spanWidth: leftWidth,
                depthCenter: depthCenter,
                depthSize: depthSize,
                yCenter: lb.center.y,
                yHeight: lb.size.y);

            // 2. Pilar Derecho
            CreateArchBoxChild(root.transform, "Col_Pilar_Derecho", spanAlongX,
                spanCenter: spanMax - rightWidth * 0.5f,
                spanWidth: rightWidth,
                depthCenter: depthCenter,
                depthSize: depthSize,
                yCenter: lb.center.y,
                yHeight: lb.size.y);

            // 3. Dintel / Curva Superior
            CreateArchBoxChild(root.transform, "Col_Dintel_Superior", spanAlongX,
                spanCenter: spanMid,
                spanWidth: spanTotal,
                depthCenter: depthCenter,
                depthSize: depthSize,
                yCenter: archClearTopY + lintelHeight * 0.5f,
                yHeight: lintelHeight);

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            log.AppendLine($"• PF_Arco: Collider compuesto de 3 BoxColliders (eje={(spanAlongX ? "X" : "Z")}, pilarIzq={leftWidth:F2}m, vanoLibre={(rightPillarInner - leftPillarInner):F2}m, pilarDer={rightWidth:F2}m, alturaLibre={(archClearTopY - lb.min.y):F2}m)");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void CreateArchBoxChild(
        Transform parent,
        string name,
        bool spanAlongX,
        float spanCenter,
        float spanWidth,
        float depthCenter,
        float depthSize,
        float yCenter,
        float yHeight)
    {
        GameObject child = new GameObject(name);
        child.transform.SetParent(parent, false);
        child.transform.localPosition = Vector3.zero;
        child.transform.localRotation = Quaternion.identity;
        child.transform.localScale = Vector3.one;

        BoxCollider box = child.AddComponent<BoxCollider>();
        box.isTrigger = false;
        if (spanAlongX)
        {
            box.center = new Vector3(spanCenter, yCenter, depthCenter);
            box.size = new Vector3(spanWidth, yHeight, depthSize);
        }
        else
        {
            box.center = new Vector3(depthCenter, yCenter, spanCenter);
            box.size = new Vector3(depthSize, yHeight, spanWidth);
        }
    }

    private static void VerifyBloodAndCobwebsHaveNoColliders(StringBuilder log)
    {
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_ProyectoCava/Prefabs/Terror" });
        int cleaned = 0;
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            GameObject root = PrefabUtility.LoadPrefabContents(p);
            try
            {
                Collider[] cols = root.GetComponentsInChildren<Collider>(true);
                if (cols.Length > 0)
                {
                    foreach (Collider c in cols) UnityEngine.Object.DestroyImmediate(c);
                    PrefabUtility.SaveAsPrefabAsset(root, p);
                    cleaned += cols.Length;
                }
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
        log.AppendLine($"• Sangre y telarañas verificadas SIN colliders (eliminados={cleaned}).");
    }

    private static GameObject FindCorpseInScene(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == "scene") return root;
        }
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Transform found = FindDeepChild(root.transform, "scene");
            if (found != null) return found.gameObject;
        }
        return null;
    }

    private static void ConfigureCorpseSolidCollider(GameObject corpseGo, StringBuilder log)
    {
        if (corpseGo == null)
        {
            log.AppendLine("• ADVERTENCIA: No se encontró el modelo del cadáver ('scene') en la escena.");
            return;
        }

        Transform oldCol = corpseGo.transform.Find("Colision_Cadaver");
        if (oldCol != null) UnityEngine.Object.DestroyImmediate(oldCol.gameObject);

        Renderer[] rends = corpseGo.GetComponentsInChildren<Renderer>(false);
        if (rends.Length == 0) return;

        Bounds wb = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) wb.Encapsulate(rends[i].bounds);

        GameObject colGo = new GameObject("Colision_Cadaver");
        colGo.transform.SetParent(corpseGo.transform, true);
        colGo.transform.position = wb.center;
        colGo.transform.rotation = Quaternion.identity;

        // Mantener escala mundial exacta 1,1,1 compensando la escala padre del cadáver
        Vector3 ps = corpseGo.transform.lossyScale;
        colGo.transform.localScale = new Vector3(
            1f / Mathf.Max(0.001f, Mathf.Abs(ps.x)),
            1f / Mathf.Max(0.001f, Mathf.Abs(ps.y)),
            1f / Mathf.Max(0.001f, Mathf.Abs(ps.z)));

        BoxCollider box = colGo.AddComponent<BoxCollider>();
        box.isTrigger = false;
        box.center = Vector3.zero;
        box.size = new Vector3(
            Mathf.Max(0.25f, wb.size.x * 0.92f),
            Mathf.Max(0.25f, wb.size.y * 0.95f),
            Mathf.Max(0.25f, wb.size.z * 0.92f));

        log.AppendLine($"• Cadáver ('{corpseGo.name}'): BoxCollider sólido ajustado ({box.size.x:F2}x{box.size.y:F2}x{box.size.z:F2}m en {wb.center})");
    }

    // =========================================================================
    // 2. REESCALADO PROPORCIONAL DE TODAS LAS SILLAS/BANCAS EXTERIORES + COLISIÓN + TRIGGER
    // =========================================================================
    private static int RescaleAndConfigureAllExteriorBenches(Scene scene, StringBuilder log)
    {
        GameObject exterrior = FindRootByName(scene, "exterrior");
        if (exterrior == null) return 0;

        string[] allBenchNames = { "bench", "bench (1)", "bench (2)", "bench (3)" };
        int count = 0;

        // Altura realista de banca/silla con respaldo para un jugador de ~1.72m:
        // Total respaldo = 0.86m -> asiento real ≈ 0.46-0.48m!
        const float targetBenchTotalHeight = 0.86f;

        foreach (string bName in allBenchNames)
        {
            Transform chairTr = FindDeepChild(exterrior.transform, bName);
            if (chairTr == null) continue;

            // Quitar nodos previos de interacción/colisión antes de medir la malla real
            Transform oldNode = chairTr.Find("Interaccion_Silla");
            if (oldNode != null) UnityEngine.Object.DestroyImmediate(oldNode.gameObject);
            Transform oldSolid = chairTr.Find("Colision_Silla_Solida");
            if (oldSolid != null) UnityEngine.Object.DestroyImmediate(oldSolid.gameObject);

            Renderer[] rends = chairTr.GetComponentsInChildren<Renderer>(false);
            if (rends.Length == 0) continue;

            Bounds origB = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) origB.Encapsulate(rends[i].bounds);

            float origBottomY = origB.min.y;
            float origHeight = origB.size.y;

            // Reescalar proporcionalmente si está sobredimensionada o subdimensionada frente a 0.86m
            if (origHeight > 0.05f && Mathf.Abs(origHeight - targetBenchTotalHeight) > 0.03f)
            {
                float ratio = Mathf.Clamp(targetBenchTotalHeight / origHeight, 0.40f, 1.35f);
                chairTr.localScale *= ratio;
            }

            // Re-medir bounds ya reescalados y apoyar exactamente sobre el mismo suelo (origBottomY)
            Bounds newB = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) newB.Encapsulate(rends[i].bounds);

            float deltaY = origBottomY - newB.min.y;
            chairTr.position += new Vector3(0f, deltaY, 0f);

            // Re-medir bounds finales en el suelo
            newB = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) newB.Encapsulate(rends[i].bounds);

            // Orientación horizontal limpia hacia el frente de la banca
            Vector3 flatForward = chairTr.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            Quaternion flatRot = Quaternion.LookRotation(flatForward.normalized, Vector3.up);

            // 1) Collider sólido ajustado exactamente al tamaño reescalado de la silla/banca
            foreach (Collider existingCol in chairTr.GetComponentsInChildren<Collider>(true))
                UnityEngine.Object.DestroyImmediate(existingCol);

            GameObject solidGo = new GameObject("Colision_Silla_Solida");
            solidGo.transform.SetParent(chairTr, false);
            solidGo.transform.position = newB.center;
            solidGo.transform.rotation = flatRot;
            SetWorldUnitScale(solidGo.transform);

            Vector3 localBenchSize = AbsVec(solidGo.transform.InverseTransformVector(newB.size));
            BoxCollider solidBox = solidGo.AddComponent<BoxCollider>();
            solidBox.isTrigger = false;
            solidBox.center = Vector3.zero;
            solidBox.size = localBenchSize;

            // 2) Nodo de interacción compacto (SitAnchor + StandAnchor + Trigger ajustado)
            GameObject node = new GameObject("Interaccion_Silla");
            node.transform.SetParent(chairTr, false);
            node.transform.position = new Vector3(newB.center.x, newB.min.y, newB.center.z);
            node.transform.rotation = flatRot;
            SetWorldUnitScale(node.transform);

            BoxCollider trig = node.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            // Compacto alrededor de la silla (altura máxima ~1.05m para quedar muy por debajo de farolas)
            Vector3 trigSize = new Vector3(
                Mathf.Clamp(localBenchSize.x + 0.22f, 0.70f, 1.80f),
                Mathf.Clamp(localBenchSize.y + 0.18f, 0.85f, 1.05f),
                Mathf.Clamp(localBenchSize.z + 0.36f, 0.75f, 1.45f));
            trig.size = trigSize;
            trig.center = new Vector3(0f, trigSize.y * 0.5f, 0.10f);

            // SitAnchor ajustado exactamente al asiento humano reescalado
            GameObject sitAnchor = new GameObject("SitAnchor");
            sitAnchor.transform.SetParent(node.transform, false);
            sitAnchor.transform.localPosition = new Vector3(0f, 0f, localBenchSize.z * 0.34f);
            sitAnchor.transform.localRotation = Quaternion.identity;

            // StandAnchor frente a la banca (despejado de la colisión sólida)
            GameObject standAnchor = new GameObject("StandAnchor");
            standAnchor.transform.SetParent(node.transform, false);
            standAnchor.transform.localPosition = new Vector3(0f, 0f, localBenchSize.z * 0.5f + 0.52f);
            standAnchor.transform.localRotation = Quaternion.identity;

            CavaSillaInteractuable silla = node.AddComponent<CavaSillaInteractuable>();
            silla.sitAnchor = sitAnchor.transform;
            silla.standAnchor = standAnchor.transform;

            log.AppendLine($"  [Silla Reescalada] '{bName}': h {origHeight:F2}m -> {newB.size.y:F2}m (asiento ~{newB.size.y * 0.54f:F2}m) | Solido={localBenchSize} | Trigger={trigSize}");
            count++;
        }

        return count;
    }

    /// <summary>
    /// Verifica todas las parejas entre Trigger_Farol y Interaccion_Silla (y otros triggers) para garantizar
    /// cero solapamiento entre farolas y sillas.
    /// </summary>
    private static int EnsureZeroLanternChairTriggerOverlap(Scene scene, StringBuilder log)
    {
        var lanternTriggers = new List<SphereCollider>();
        var chairTriggers = new List<BoxCollider>();

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (CavaFarolInteractuable f in root.GetComponentsInChildren<CavaFarolInteractuable>(true))
            {
                Transform t = FindDeepChild(f.transform, "Trigger_Farol");
                if (t != null)
                {
                    SphereCollider sc = t.GetComponent<SphereCollider>();
                    if (sc != null) lanternTriggers.Add(sc);
                }
            }
            foreach (CavaSillaInteractuable s in root.GetComponentsInChildren<CavaSillaInteractuable>(true))
            {
                BoxCollider bc = s.GetComponent<BoxCollider>();
                if (bc != null) chairTriggers.Add(bc);
            }
        }

        Physics.SyncTransforms();
        int fixedCount = 0;

        foreach (SphereCollider lantern in lanternTriggers)
        {
            foreach (BoxCollider chair in chairTriggers)
            {
                Bounds lb = lantern.bounds;
                Bounds cb = chair.bounds;

                // Revisar intersección o cercanía menor a 0.15 m
                Bounds expandedCb = cb;
                expandedCb.Expand(0.30f);

                if (lb.Intersects(expandedCb))
                {
                    Vector3 closestOnChair = chair.ClosestPoint(lantern.bounds.center);
                    float dist = Vector3.Distance(lantern.bounds.center, closestOnChair);
                    float maxWorldRadius = Mathf.Max(0.28f, dist - 0.18f);
                    float scaleFactor = Mathf.Max(0.001f, Mathf.Max(lantern.transform.lossyScale.x, Mathf.Max(lantern.transform.lossyScale.y, lantern.transform.lossyScale.z)));
                    float newLocalRadius = Mathf.Min(lantern.radius, maxWorldRadius / scaleFactor);

                    lantern.radius = Mathf.Max(0.26f, newLocalRadius);
                    fixedCount++;
                    log.AppendLine($"  [Separación Trigger] Ajustado '{lantern.transform.parent?.name}/Trigger_Farol' a radio={lantern.radius:F2}m para separar de '{chair.transform.parent?.name}' (dist={dist:F2}m)");
                }
            }
        }

        return fixedCount;
    }

    // =========================================================================
    // 3. ANIMATOR CONTROLLER: AÑADIR INSPECTTRIGGER (CROUCH -> INSPECT -> STAND)
    // =========================================================================
    private static bool AddInspectStatesToAnimatorController(StringBuilder log)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            log.AppendLine("• ERROR: No se encontró AC_Player_Cava.controller.");
            return false;
        }

        AnimationClip clipCrouchDown = LoadMainClip($"{AnimFolder}/Standing To Crouched.fbx");
        AnimationClip clipInspect = LoadMainClip($"{AnimFolder}/Kneeling Inspecting.fbx");
        AnimationClip clipStandUp = LoadMainClip($"{AnimFolder}/Crouched To Standing.fbx");

        if (clipCrouchDown == null || clipInspect == null || clipStandUp == null)
        {
            log.AppendLine("• ADVERTENCIA: Faltan uno o más clips de agacharse/inspeccionar.");
            return false;
        }

        // Agregar parámetros si no existen
        if (!controller.parameters.Any(p => p.name == "InspectTrigger"))
            controller.AddParameter("InspectTrigger", AnimatorControllerParameterType.Trigger);
        if (!controller.parameters.Any(p => p.name == "IsInspecting"))
            controller.AddParameter("IsInspecting", AnimatorControllerParameterType.Bool);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;

        // Eliminar estados previos de inspección si re-ejecutamos para mantener el grafo limpio
        string[] inspectStateNames = { "InspectCrouchDown", "InspectKneeling", "InspectStandUp" };
        foreach (string sName in inspectStateNames)
        {
            var existing = sm.states.FirstOrDefault(s => s.state.name == sName);
            if (existing.state != null) sm.RemoveState(existing.state);
        }

        AnimatorState stIdle = sm.states.FirstOrDefault(s => s.state.name == "Idle").state;
        AnimatorState stLoco = sm.states.FirstOrDefault(s => s.state.name == "Locomotion").state;
        if (stIdle == null) return false;

        AnimatorState stDown = sm.AddState("InspectCrouchDown", new Vector3(310, 260, 0));
        stDown.motion = clipCrouchDown;
        stDown.writeDefaultValues = true;

        AnimatorState stKneel = sm.AddState("InspectKneeling", new Vector3(560, 260, 0));
        stKneel.motion = clipInspect;
        stKneel.writeDefaultValues = true;

        AnimatorState stUp = sm.AddState("InspectStandUp", new Vector3(310, 360, 0));
        stUp.motion = clipStandUp;
        stUp.writeDefaultValues = true;

        // Transiciones limpias sin Jump/Fall
        var tIdleToInspect = stIdle.AddTransition(stDown);
        tIdleToInspect.hasExitTime = false;
        tIdleToInspect.hasFixedDuration = true;
        tIdleToInspect.duration = 0.18f;
        tIdleToInspect.AddCondition(AnimatorConditionMode.If, 0f, "InspectTrigger");

        if (stLoco != null)
        {
            var tLocoToInspect = stLoco.AddTransition(stDown);
            tLocoToInspect.hasExitTime = false;
            tLocoToInspect.hasFixedDuration = true;
            tLocoToInspect.duration = 0.18f;
            tLocoToInspect.AddCondition(AnimatorConditionMode.If, 0f, "InspectTrigger");
        }

        var tDownToKneel = stDown.AddTransition(stKneel);
        tDownToKneel.hasExitTime = true;
        tDownToKneel.exitTime = 0.85f;
        tDownToKneel.hasFixedDuration = true;
        tDownToKneel.duration = 0.20f;
        tDownToKneel.AddCondition(AnimatorConditionMode.If, 0f, "IsInspecting");

        var tDownCancel = stDown.AddTransition(stUp);
        tDownCancel.hasExitTime = false;
        tDownCancel.hasFixedDuration = true;
        tDownCancel.duration = 0.18f;
        tDownCancel.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsInspecting");

        var tKneelToUp = stKneel.AddTransition(stUp);
        tKneelToUp.hasExitTime = false;
        tKneelToUp.hasFixedDuration = true;
        tKneelToUp.duration = 0.22f;
        tKneelToUp.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsInspecting");

        var tUpToIdle = stUp.AddTransition(stIdle);
        tUpToIdle.hasExitTime = true;
        tUpToIdle.exitTime = 0.88f;
        tUpToIdle.hasFixedDuration = true;
        tUpToIdle.duration = 0.24f;

        UnityEditor.EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        log.AppendLine("• Animator actualizado: InspectTrigger -> InspectCrouchDown (Standing To Crouched) -> InspectKneeling (Kneeling Inspecting) -> InspectStandUp (Crouched To Standing) -> Idle.");
        return true;
    }

    // =========================================================================
    // 4. UI DE SUBTÍTULOS Y 2 TRIGGERS DE PISTAS DE INVESTIGACIÓN
    // =========================================================================
    private static void CreateOrUpdateSubtitleCanvas(Scene scene)
    {
        GameObject old = FindRootByName(scene, "Canvas_Subtitulos_Detective");
        if (old != null) UnityEngine.Object.DestroyImmediate(old);

        GameObject canvasGo = new GameObject("Canvas_Subtitulos_Detective");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();

        // Contenedor inferior elegante (encima del prompt [E / X] para cero solapamiento)
        GameObject panelGo = new GameObject("Panel_Subtitulo");
        panelGo.transform.SetParent(canvasGo.transform, false);
        RectTransform panelRt = panelGo.AddComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0f);
        panelRt.anchorMax = new Vector2(0.5f, 0f);
        panelRt.pivot = new Vector2(0.5f, 0f);
        panelRt.anchoredPosition = new Vector2(0f, 130f);
        panelRt.sizeDelta = new Vector2(1060f, 88f);

        Image bg = panelGo.AddComponent<Image>();
        bg.color = new Color(0.04f, 0.04f, 0.06f, 0.84f);
        bg.raycastTarget = false;

        CanvasGroup cg = panelGo.AddComponent<CanvasGroup>();
        cg.alpha = 0f;
        cg.interactable = false;
        cg.blocksRaycasts = false;

        GameObject textGo = new GameObject("Texto_Subtitulo");
        textGo.transform.SetParent(panelGo.transform, false);
        RectTransform textRt = textGo.AddComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = new Vector2(28f, 10f);
        textRt.offsetMax = new Vector2(-28f, -10f);

        Text txt = textGo.AddComponent<Text>();
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = 27;
        txt.fontStyle = FontStyle.Italic;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = new Color(0.96f, 0.93f, 0.86f, 1f);
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Truncate;
        txt.raycastTarget = false;
        txt.text = "";

        Shadow shadow = textGo.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);

        CavaSubtitulosUI ui = canvasGo.AddComponent<CavaSubtitulosUI>();
        ui.canvasGroup = cg;
        ui.textoSubtitulo = txt;
    }

    private static int CreateDetectiveClueTriggers(Scene scene, GameObject corpseGo, StringBuilder log)
    {
        GameObject interRoot = FindRootByName(scene, "Interacciones_Cava");
        if (interRoot == null) interRoot = new GameObject("Interacciones_Cava");

        Transform oldClues = interRoot.transform.Find("02_Pistas_Investigacion");
        if (oldClues != null) UnityEngine.Object.DestroyImmediate(oldClues.gameObject);

        Transform grpClues = new GameObject("02_Pistas_Investigacion").transform;
        grpClues.SetParent(interRoot.transform, false);

        int count = 0;

        // Pista 1: Cadáver / Víctima ('scene')
        Vector3 corpseCenter = new Vector3(-6.74f, 0.35f, -0.04f);
        Vector3 corpseTrigSize = new Vector3(1.85f, 1.35f, 1.85f);
        if (corpseGo != null)
        {
            Renderer[] rends = corpseGo.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                corpseCenter = new Vector3(b.center.x, b.min.y + 0.65f, b.center.z);
                corpseTrigSize = new Vector3(
                    Mathf.Clamp(b.size.x + 0.65f, 1.40f, 2.30f),
                    1.35f,
                    Mathf.Clamp(b.size.z + 0.65f, 1.40f, 2.30f));
            }
        }

        GameObject clueCorpse = new GameObject("Pista_Cadaver_Victima");
        clueCorpse.transform.SetParent(grpClues, false);
        clueCorpse.transform.position = corpseCenter;
        BoxCollider colCorpse = clueCorpse.AddComponent<BoxCollider>();
        colCorpse.isTrigger = true;
        colCorpse.size = corpseTrigSize;

        CavaPistaInteractuable pistaCorpse = clueCorpse.AddComponent<CavaPistaInteractuable>();
        pistaCorpse.textoPrompt = "Inspeccionar cadáver";
        pistaCorpse.duracionInspeccion = 3.2f;
        pistaCorpse.duracionSubtitulo = 5.4f;
        pistaCorpse.seleccionAleatoria = false;
        pistaCorpse.mensajesInvestigacion = new[]
        {
            "Fue asesinado por 35 puñaladas. ¿Quién lo habrá hecho?"
        };
        log.AppendLine($"  [Pista 1] Pista_Cadaver_Victima en {corpseCenter} (Trigger={corpseTrigSize})");
        count++;

        // Pista 2: Muro manchado de sangre (Sangre_Rastro_03_Arrastre (1) en el Salón Principal)
        GameObject wallBlood = FindAnyByName(scene, "Sangre_Rastro_03_Arrastre (1)");
        Vector3 wallBloodPos = wallBlood != null
            ? new Vector3(wallBlood.transform.position.x, -0.29f + 0.90f, wallBlood.transform.position.z - 0.25f)
            : new Vector3(-6.10f, 0.61f, 3.05f);

        GameObject clueWall = new GameObject("Pista_Muro_Sangre");
        clueWall.transform.SetParent(grpClues, false);
        clueWall.transform.position = wallBloodPos;
        BoxCollider colWall = clueWall.AddComponent<BoxCollider>();
        colWall.isTrigger = true;
        colWall.size = new Vector3(1.25f, 1.80f, 0.75f);

        CavaPistaInteractuable pistaWall = clueWall.AddComponent<CavaPistaInteractuable>();
        pistaWall.textoPrompt = "Inspeccionar rastros de sangre";
        pistaWall.duracionInspeccion = 3.0f;
        pistaWall.duracionSubtitulo = 5.2f;
        pistaWall.seleccionAleatoria = true;
        pistaWall.mensajesInvestigacion = new[]
        {
            "Rastros de sangre... ¿Cuánto habrá perdido de sangre la víctima?",
            "¿Por qué será que la asesinaron?"
        };
        log.AppendLine($"  [Pista 2] Pista_Muro_Sangre en {wallBloodPos} (Trigger={colWall.size})");
        count++;

        return count;
    }

    // =========================================================================
    // 5. RELÁMPAGO VISUAL EXTERIOR (SIN AUDIO, RESTRINGIDO AL PATIO EXTERIOR)
    // =========================================================================
    private static void CreateOrUpdateExteriorLightning(Scene scene, Transform diorama, StringBuilder log)
    {
        GameObject old = FindRootByName(scene, "FX_Relampago_Exterior");
        if (old != null) UnityEngine.Object.DestroyImmediate(old);

        GameObject root = new GameObject("FX_Relampago_Exterior");
        // Posicionar sobre el patio lluvioso exterior (01_Exterior: X_local=5.5..10.5, Z_local=13.6..17.6, Y=2.40)
        root.transform.position = diorama.TransformPoint(new Vector3(8.0f, 8.8f, 16.4f));
        root.transform.LookAt(diorama.TransformPoint(new Vector3(8.0f, 2.4f, 15.2f)));

        // Luz principal tipo Spot enfocada solo al patio y fachada exterior -> NO ilumina el interior profundo
        Light spot = root.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.spotAngle = 118f;
        spot.innerSpotAngle = 62f;
        spot.range = 19.5f;
        spot.color = new Color(0.78f, 0.88f, 1.00f, 1f);
        spot.intensity = 0f;
        spot.shadows = LightShadows.Soft;
        spot.enabled = false;

        // Luz de relleno exterior corta para destacar la lluvia sobre la entrada (Z_local=16.2, alcance 11m)
        GameObject fillGo = new GameObject("Luz_Relleno_Relampago_Exterior");
        fillGo.transform.SetParent(root.transform, false);
        fillGo.transform.position = diorama.TransformPoint(new Vector3(8.0f, 5.8f, 16.2f));
        Light fill = fillGo.AddComponent<Light>();
        fill.type = LightType.Point;
        fill.range = 11.0f;
        fill.color = new Color(0.78f, 0.88f, 1.00f, 1f);
        fill.intensity = 0f;
        fill.shadows = LightShadows.None;
        fill.enabled = false;

        ExteriorLightningFlash fx = root.AddComponent<ExteriorLightningFlash>();
        fx.luzPrincipal = spot;
        fx.luzRellenoExterior = fill;
        fx.intervaloMinSegundos = 26f;
        fx.intervaloMaxSegundos = 34f;
        fx.intensidadPicoPrincipal = 190f;
        fx.intensidadPicoRelleno = 28f;

        log.AppendLine($"• FX_Relampago_Exterior creado en {root.transform.position} (Spot range=19.5m + Fill range=11m, pulso doble 26-34s, SIN audio, confinado al exterior).");
    }

    // =========================================================================
    // 6. VALIDACIÓN TÉCNICA INTEGRAL
    // =========================================================================
    private static bool ValidateAll(Scene scene, bool animOk, out string report)
    {
        var issues = new List<string>();
        if (!animOk) issues.Add("Animator InspectTrigger no configurado");

        // Verificar que todos los triggers de farolas estén separados de todos los triggers de sillas
        var lanternTriggers = new List<SphereCollider>();
        var chairTriggers = new List<BoxCollider>();
        int archClearPass = 0;

        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (CavaFarolInteractuable f in root.GetComponentsInChildren<CavaFarolInteractuable>(true))
            {
                Transform t = FindDeepChild(f.transform, "Trigger_Farol");
                if (t != null && t.TryGetComponent(out SphereCollider sc)) lanternTriggers.Add(sc);
            }
            foreach (CavaSillaInteractuable s in root.GetComponentsInChildren<CavaSillaInteractuable>(true))
            {
                if (s.TryGetComponent(out BoxCollider bc)) chairTriggers.Add(bc);
            }
            // Verificar que los 5 arcos de paso interior tengan su centro libre de colisiones
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("PF_Arco_Acceso_", StringComparison.OrdinalIgnoreCase))
                {
                    Vector3 centerCheck = t.position + Vector3.up * 0.95f;
                    Collider[] hits = Physics.OverlapCapsule(centerCheck - Vector3.up * 0.55f, centerCheck + Vector3.up * 0.55f, 0.28f, ~0, QueryTriggerInteraction.Ignore);
                    bool blockedByOwnArch = hits.Any(h => h.transform.IsChildOf(t));
                    if (blockedByOwnArch)
                        issues.Add($"Arco de paso bloqueado por su propio collider: {t.name}");
                    else
                        archClearPass++;
                }
            }
        }

        int overlappingPairs = 0;
        foreach (var l in lanternTriggers)
            foreach (var c in chairTriggers)
                if (l.bounds.Intersects(c.bounds)) overlappingPairs++;

        if (overlappingPairs > 0)
            issues.Add($"Persisten {overlappingPairs} solapamientos entre Trigger_Farol y sillas");

        if (FindRootByName(scene, "Canvas_Subtitulos_Detective") == null)
            issues.Add("Falta Canvas_Subtitulos_Detective");
        if (FindRootByName(scene, "FX_Relampago_Exterior") == null)
            issues.Add("Falta FX_Relampago_Exterior");

        if (issues.Count == 0)
        {
            report = $"OK (0 solapamientos farola-silla entre {lanternTriggers.Count} farolas y {chairTriggers.Count} sillas, {archClearPass}/5 arcos interiores con paso 100% libre, Animator InspectTrigger + UI Subtítulos + Relámpago exterior verificados).";
            return true;
        }

        report = "ADVERTENCIAS: " + string.Join(" | ", issues);
        return false;
    }

    // =========================================================================
    // UTILIDADES
    // =========================================================================
    private static bool TryGetLocalBounds(GameObject root, out Bounds localBounds)
    {
        localBounds = default;
        Renderer[] rends = root.GetComponentsInChildren<Renderer>(false);
        if (rends.Length == 0) return false;

        bool initialized = false;
        foreach (Renderer r in rends)
        {
            Bounds wb = r.bounds;
            Vector3 min = wb.min;
            Vector3 max = wb.max;
            for (int x = 0; x <= 1; x++)
            for (int y = 0; y <= 1; y++)
            for (int z = 0; z <= 1; z++)
            {
                Vector3 corner = new Vector3(x == 0 ? min.x : max.x, y == 0 ? min.y : max.y, z == 0 ? min.z : max.z);
                Vector3 lp = root.transform.InverseTransformPoint(corner);
                if (!initialized) { localBounds = new Bounds(lp, Vector3.zero); initialized = true; }
                else localBounds.Encapsulate(lp);
            }
        }
        return initialized;
    }

    private static void SetWorldUnitScale(Transform tr)
    {
        if (tr.parent == null) { tr.localScale = Vector3.one; return; }
        Vector3 ps = tr.parent.lossyScale;
        tr.localScale = new Vector3(
            1f / Mathf.Max(0.0001f, Mathf.Abs(ps.x)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(ps.y)),
            1f / Mathf.Max(0.0001f, Mathf.Abs(ps.z)));
    }

    private static Vector3 AbsVec(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private static AnimationClip LoadMainClip(string fbxPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }

    private static GameObject FindAnyByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name) return root;
            Transform f = FindDeepChild(root.transform, name);
            if (f != null) return f.gameObject;
        }
        return null;
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform c = parent.GetChild(i);
            if (c.name == targetName) return c;
            Transform found = FindDeepChild(c, targetName);
            if (found != null) return found;
        }
        return null;
    }
}
