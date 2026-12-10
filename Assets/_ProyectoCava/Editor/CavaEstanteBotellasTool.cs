using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Extrae la botella del usuario desde PF_CajaVino.prefab (con su material M_Botellas_Vidrio),
/// genera PF_BotellaVino a escala real (~29.4 cm), reescala PF_CajaVino a tamaño real (~51x34x33 cm),
/// limpia las botellas originales de bottles.fbx dejando solo las bases de estante con sus texturas de madera,
/// y construye los prefabs combinados con las botellas del usuario en las mismas posiciones y ángulos exactos.
/// </summary>
public static class CavaEstanteBotellasTool
{
    public const string BottlesFbxPath = "Assets/_ProyectoCava/Modelos/bottles.fbx";
    public const string CajaVinoPrefabPath = "Assets/_ProyectoCava/Prefabs/PF_CajaVino.prefab";
    public const string ShelfTexturesFolder = "Assets/_ProyectoCava/Modelos/bottles-and-shelves/textures";
    public const string MaterialsOutFolder = "Assets/_ProyectoCava/Materiales/Estantes_Botellas";
    public const string PrefabsOutFolder = "Assets/_ProyectoCava/Prefabs/Estantes_Botellas";

    public const string BotellaPrefabPath = PrefabsOutFolder + "/PF_BotellaVino.prefab";
    public const string CajaRealPrefabPath = "Assets/_ProyectoCava/Prefabs/PF_CajaVino_EscalaReal.prefab";

    [MenuItem("Tools/Cava de Vinos/Generar Prefabs Estantes + Mis Botellas", false, 40)]
    public static void BuildAllMenu()
    {
        BuildAllPrefabs(interactive: true);
    }

    public static void BatchBuildMergedShelfPrefabs()
    {
        try
        {
            bool ok = BuildAllPrefabs(interactive: false);
            EditorApplication.Exit(ok ? 0 : 2);
        }
        catch (Exception ex)
        {
            Debug.LogError("[CavaBotellas] Excepción fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool BuildAllPrefabs(bool interactive)
    {
        EnsureFolder(MaterialsOutFolder);
        EnsureFolder(PrefabsOutFolder);

        GameObject bottlesFbx = AssetDatabase.LoadAssetAtPath<GameObject>(BottlesFbxPath);
        GameObject cajaPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(CajaVinoPrefabPath);
        if (bottlesFbx == null || cajaPrefab == null)
        {
            Debug.LogError($"[CavaBotellas] Faltan assets fuente: bottles={bottlesFbx != null}, caja={cajaPrefab != null}");
            return false;
        }

        // 1. Crear materiales de madera reales para los estantes usando las texturas de bottles-and-shelves/textures
        Material matDg1 = CreateShelfWoodMaterial("M_Estante_DG1", "vdcjfiw_4K_Albedo.jpeg", "sub_dg1_normal.png");
        Material matDg2 = CreateShelfWoodMaterial("M_Estante_DG2", "vdcjfiw_4K_Albedo.jpeg", "sub_dg2_normal.png");
        Material matHrz = CreateShelfWoodMaterial("M_Estante_HRZ", "vdcjfiw_4K_Albedo.jpeg", "sub_hrz_normal.png");
        Material matVrt = CreateShelfWoodMaterial("M_Estante_VRT", "vdcjfiw_4K_Albedo.jpeg", "sub_vrt_normal.png");

        // 2. Extraer PF_BotellaVino.prefab (botella del usuario a escala real: ~0.072m x 0.294m x 0.072m, pivote en centro geométrico)
        GameObject botellaPrefab = BuildSingleBottlePrefab(cajaPrefab, out Vector3 bottleRealSize);
        if (botellaPrefab == null)
        {
            Debug.LogError("[CavaBotellas] No se pudo crear PF_BotellaVino.prefab.");
            return false;
        }

        // 3. Crear PF_CajaVino_EscalaReal.prefab (~0.51m x 0.34m x 0.33m, pivote en base centrada, con BoxCollider)
        Vector3 cajaRealSize = BuildScaledWineCratePrefab(cajaPrefab);

        // 4. Construir los estantes: SOLO BASE y COMBINADOS con las botellas del usuario en las mismas posiciones y ángulos
        var sb = new StringBuilder();
        sb.AppendLine("=== PREFABS GENERADOS (ESTANTES + BOTELLAS DEL USUARIO) ===");
        sb.AppendLine($"• PF_BotellaVino: {BotellaPrefabPath} | tamaño real = {bottleRealSize:F3} m");
        sb.AppendLine($"• PF_CajaVino_EscalaReal: {CajaRealPrefabPath} | tamaño real = {cajaRealSize:F3} m (original medía 6.00 x 4.02 x 3.84 m)");

        var shelfConfigs = new (string srcGroup, string shelfMeshName, string baseOutName, string mergedOutName, Material woodMat)[]
        {
            ("wf_bottles_shelf_dg2",   "wf_shelf_dg_2", "PF_Estante_Base_DG2",  "PF_Estante_DG2_MisBotellas",          matDg2),
            ("wf_bottles_shelf_dg1",   "wf_shelf_dg_1", "PF_Estante_Base_DG1",  "PF_Estante_DG1_MisBotellas",          matDg1),
            ("wf_bottles_shelf_hrz1",  "wf_shelf_hr",   "PF_Estante_Base_HRZ",  "PF_Estante_HRZ_Apilado_MisBotellas",  matHrz),
            ("wf_bottles_shelf_hrz2",  "wf_shelf_hr",   null,                   "PF_Estante_HRZ_Simple_MisBotellas",   matHrz),
            ("wf_bottles_shelf_vrt_2", "wf_shelf_vr_1", "PF_Estante_Base_VRT",  "PF_Estante_VRT_MisBotellas",          matVrt)
        };

        int createdCount = 2; // botella + caja
        foreach (var cfg in shelfConfigs)
        {
            BuildShelfPair(bottlesFbx, botellaPrefab, cfg.srcGroup, cfg.shelfMeshName, cfg.baseOutName, cfg.mergedOutName, cfg.woodMat, sb, ref createdCount);
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string summary = sb.ToString();
        Debug.Log(summary);

        if (interactive)
        {
            EditorUtility.DisplayDialog("Cava de Vinos — Estantes y Botellas", summary, "Aceptar");
        }

        return createdCount >= 6;
    }

    /// <summary>
    /// Extrae Botella_01_low de PF_CajaVino con su material M_Botellas_Vidrio,
    /// la centra exactamente en el origen (0,0,0) y la escala a altura real de botella de vino (0.294 m).
    /// </summary>
    private static GameObject BuildSingleBottlePrefab(GameObject cajaPrefab, out Vector3 finalSize)
    {
        finalSize = Vector3.zero;
        GameObject tempCaja = (GameObject)PrefabUtility.InstantiatePrefab(cajaPrefab);
        tempCaja.transform.position = Vector3.zero;
        tempCaja.transform.rotation = Quaternion.identity;
        tempCaja.transform.localScale = Vector3.one;

        Transform bottleSrc = tempCaja.transform.Find("Botella_01_low");
        if (bottleSrc == null)
        {
            foreach (Transform t in tempCaja.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.ToLowerInvariant().Contains("botella"))
                {
                    bottleSrc = t;
                    break;
                }
            }
        }

        if (bottleSrc == null)
        {
            UnityEngine.Object.DestroyImmediate(tempCaja);
            return null;
        }

        MeshFilter srcMf = bottleSrc.GetComponent<MeshFilter>();
        MeshRenderer srcMr = bottleSrc.GetComponent<MeshRenderer>();
        Bounds rawBounds = srcMr.bounds; // (~1.002 x 3.697 x 1.002 m)

        // Escalar para que mida exactamente 0.294 m de alto y ~0.072 m de diámetro (encaja perfecto en las ranuras de 0.081 m de los estantes!)
        float scaleY = 0.294f / Mathf.Max(0.001f, rawBounds.size.y);
        float scaleXZ = 0.072f / Mathf.Max(0.001f, Mathf.Max(rawBounds.size.x, rawBounds.size.z));

        GameObject root = new GameObject("PF_BotellaVino");
        GameObject meshChild = new GameObject("Malla_Botella");
        meshChild.transform.SetParent(root.transform, false);

        MeshFilter mf = meshChild.AddComponent<MeshFilter>();
        mf.sharedMesh = srcMf.sharedMesh;
        MeshRenderer mr = meshChild.AddComponent<MeshRenderer>();
        mr.sharedMaterials = srcMr.sharedMaterials;

        // Centrar exactamente el pivote del prefab en el centro geométrico de la botella
        meshChild.transform.localScale = new Vector3(scaleXZ, scaleY, scaleXZ);
        Bounds scaledBounds = mr.bounds;
        meshChild.transform.localPosition = -scaledBounds.center;

        // Verificar tamaño final
        finalSize = mr.bounds.size;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, BotellaPrefabPath);

        UnityEngine.Object.DestroyImmediate(root);
        UnityEngine.Object.DestroyImmediate(tempCaja);
        return saved;
    }

    /// <summary>
    /// Crea PF_CajaVino_EscalaReal.prefab reduciendo la caja gigante de 6.0 m a un tamaño real de ~0.51 m de ancho,
    /// con pivote apoyado en la base centrada (0, 0, 0) y BoxCollider ajustado.
    /// </summary>
    private static Vector3 BuildScaledWineCratePrefab(GameObject cajaPrefab)
    {
        GameObject root = new GameObject("PF_CajaVino_EscalaReal");
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(cajaPrefab, root.transform);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        Bounds rawBounds = ComputeBounds(inst); // ~6.00 x 4.02 x 3.84 m
        float targetWidth = 0.50f; // 50 cm ancho real para una caja de 8 botellas
        float factor = targetWidth / Mathf.Max(0.001f, rawBounds.size.x);
        inst.transform.localScale = Vector3.one * factor;

        Bounds scaledBounds = ComputeBounds(inst);
        // Apoyar base centrada exactamente en (0, 0, 0)
        Vector3 baseCenter = new Vector3(scaledBounds.center.x, scaledBounds.min.y, scaledBounds.center.z);
        inst.transform.localPosition = -baseCenter;

        Bounds finalBounds = ComputeBounds(root);
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.center = finalBounds.center;
        bc.size = finalBounds.size;

        PrefabUtility.SaveAsPrefabAsset(root, CajaRealPrefabPath);
        Vector3 sizeOut = finalBounds.size;
        UnityEngine.Object.DestroyImmediate(root);
        return sizeOut;
    }

    /// <summary>
    /// Extrae un módulo de estante de bottles.fbx:
    /// 1) Guarda la versión SOLO BASE (sin botellas) con material de madera real y BoxCollider.
    /// 2) Guarda la versión COMBINADA reemplazando cada botella original por una instancia de PF_BotellaVino
    ///    exactamente en el mismo centro y ángulo 3D.
    /// </summary>
    private static void BuildShelfPair(
        GameObject bottlesFbx,
        GameObject botellaPrefab,
        string srcGroupName,
        string shelfMeshNodeName,
        string basePrefabName,
        string mergedPrefabName,
        Material shelfWoodMat,
        StringBuilder sb,
        ref int createdCount)
    {
        GameObject tempFbx = (GameObject)PrefabUtility.InstantiatePrefab(bottlesFbx);
        tempFbx.transform.position = Vector3.zero;
        tempFbx.transform.rotation = Quaternion.identity;
        tempFbx.transform.localScale = Vector3.one;

        Transform groupTr = tempFbx.transform.Find(srcGroupName);
        if (groupTr == null)
        {
            Debug.LogWarning($"[CavaBotellas] No se encontró el grupo '{srcGroupName}' en bottles.fbx.");
            UnityEngine.Object.DestroyImmediate(tempFbx);
            return;
        }

        // Localizar la malla de la base del estante y las botellas originales (sus centros y ejes base->cuello)
        Transform shelfMeshTr = null;
        var bottleSlots = new List<(Vector3 worldCenter, Vector3 worldAxisUp)>();

        for (int i = 0; i < groupTr.childCount; i++)
        {
            Transform child = groupTr.GetChild(i);
            if (child.name == shelfMeshNodeName || child.name.Contains("shelf"))
            {
                shelfMeshTr = child;
                continue;
            }

            // Cada hijo wf_bottle_* contiene wf_bottle### (el vidrio exterior) y wf_wine_* (el líquido)
            MeshRenderer bottleGlassMr = null;
            foreach (MeshRenderer mr in child.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.gameObject.name.ToLowerInvariant();
                if (n.StartsWith("wf_bottle"))
                {
                    bottleGlassMr = mr;
                    break;
                }
            }

            if (bottleGlassMr != null)
            {
                // En bottles.fbx (3ds Max Z-up), el eje forward (+Z local) de wf_bottle### apunta exactamente de la base al cuello!
                Vector3 axisUp = bottleGlassMr.transform.forward.normalized;
                bottleSlots.Add((bottleGlassMr.bounds.center, axisUp));
            }
        }

        if (shelfMeshTr == null)
        {
            Debug.LogWarning($"[CavaBotellas] No se encontró la base del estante en '{srcGroupName}'.");
            UnityEngine.Object.DestroyImmediate(tempFbx);
            return;
        }

        MeshFilter srcShelfMf = shelfMeshTr.GetComponent<MeshFilter>();
        MeshRenderer srcShelfMr = shelfMeshTr.GetComponent<MeshRenderer>();
        Bounds shelfWorldBounds = srcShelfMr.bounds;
        // Pivote de referencia: centro horizontal y parte inferior de la base del estante
        Vector3 anchorWorld = new Vector3(shelfWorldBounds.center.x, shelfWorldBounds.min.y, shelfWorldBounds.center.z);

        // --- A. Crear prefab SOLO BASE (si aplica) ---
        if (!string.IsNullOrEmpty(basePrefabName))
        {
            GameObject baseRoot = new GameObject(basePrefabName);
            GameObject shelfPart = CreateShelfBaseChild(baseRoot.transform, shelfMeshTr, srcShelfMf, shelfWoodMat, anchorWorld);
            Bounds bBounds = ComputeBounds(baseRoot);
            BoxCollider bc = baseRoot.AddComponent<BoxCollider>();
            bc.center = bBounds.center;
            bc.size = bBounds.size;

            string basePath = $"{PrefabsOutFolder}/{basePrefabName}.prefab";
            PrefabUtility.SaveAsPrefabAsset(baseRoot, basePath);
            sb.AppendLine($"• {basePrefabName} (solo base): {basePath} | tamaño = {bBounds.size:F3} m");
            createdCount++;
            UnityEngine.Object.DestroyImmediate(baseRoot);
        }

        // --- B. Crear prefab COMBINADO (base limpia + instancias de PF_BotellaVino en cada posición/ángulo original) ---
        GameObject mergedRoot = new GameObject(mergedPrefabName);
        CreateShelfBaseChild(mergedRoot.transform, shelfMeshTr, srcShelfMf, shelfWoodMat, anchorWorld);

        GameObject bottlesContainer = new GameObject("Mis_Botellas");
        bottlesContainer.transform.SetParent(mergedRoot.transform, false);

        for (int i = 0; i < bottleSlots.Count; i++)
        {
            var slot = bottleSlots[i];
            GameObject bInst = (GameObject)PrefabUtility.InstantiatePrefab(botellaPrefab, bottlesContainer.transform);
            bInst.name = $"Botella_{i + 1:00}";
            bInst.transform.localPosition = slot.worldCenter - anchorWorld;
            bInst.transform.localRotation = Quaternion.FromToRotation(Vector3.up, slot.worldAxisUp);
            bInst.transform.localScale = Vector3.one;
        }

        Bounds mBounds = ComputeBounds(mergedRoot);
        BoxCollider mbc = mergedRoot.AddComponent<BoxCollider>();
        mbc.center = mBounds.center;
        mbc.size = mBounds.size;

        string mergedPath = $"{PrefabsOutFolder}/{mergedPrefabName}.prefab";
        PrefabUtility.SaveAsPrefabAsset(mergedRoot, mergedPath);
        sb.AppendLine($"• {mergedPrefabName} (base + {bottleSlots.Count} botellas tuyas): {mergedPath} | tamaño = {mBounds.size:F3} m");
        createdCount++;

        UnityEngine.Object.DestroyImmediate(mergedRoot);
        UnityEngine.Object.DestroyImmediate(tempFbx);
    }

    private static GameObject CreateShelfBaseChild(Transform parent, Transform srcShelfTr, MeshFilter srcShelfMf, Material woodMat, Vector3 anchorWorld)
    {
        GameObject part = new GameObject("Base_Estante");
        part.transform.SetParent(parent, false);
        part.transform.position = srcShelfTr.position - anchorWorld;
        part.transform.rotation = srcShelfTr.rotation;
        part.transform.localScale = srcShelfTr.lossyScale;

        MeshFilter mf = part.AddComponent<MeshFilter>();
        mf.sharedMesh = srcShelfMf.sharedMesh;
        MeshRenderer mr = part.AddComponent<MeshRenderer>();
        mr.sharedMaterial = woodMat;
        return part;
    }

    private static Material CreateShelfWoodMaterial(string matName, string albedoFile, string normalFile)
    {
        string matPath = $"{MaterialsOutFolder}/{matName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            Shader std = Shader.Find("Standard");
            mat = new Material(std != null ? std : Shader.Find("Diffuse"));
            AssetDatabase.CreateAsset(mat, matPath);
        }

        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ShelfTexturesFolder}/{albedoFile}");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ShelfTexturesFolder}/{normalFile}");

        // Asegurar que la textura de normal esté importada como NormalMap
        if (normal != null)
        {
            string nPath = AssetDatabase.GetAssetPath(normal);
            TextureImporter ti = AssetImporter.GetAtPath(nPath) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap)
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
                normal = AssetDatabase.LoadAssetAtPath<Texture2D>(nPath);
            }
        }

        if (mat.HasProperty("_MainTex") && albedo != null) mat.SetTexture("_MainTex", albedo);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_BumpMap") && normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.0f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.25f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Bounds ComputeBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static void EnsureFolder(string path)
    {
        string[] parts = path.Split('/');
        string cur = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = cur + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(cur, parts[i]);
            cur = next;
        }
    }
}
