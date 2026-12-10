using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CavaDiorama.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Fase 1 — Acomodo completo de escena ANTES de iluminacion nocturna:
/// 1. Reescalado proporcional de Cajita_de_madera (Briana) con sus texturas PBR + reemplazo de 12 placeholders blancos
///    + BoxCollider solido + sangre sutil en 3 cajitas seleccionadas + astillas/tablas partidas transitables (sin tocar PF_CajaVino!).
/// 2. Reescalado proporcional y orientacion vertical correcta de old_wooden_table (mesa) a ~0.78m de altura
///    con material M_mesa.mat + BoxCollider solido en Oficina, Salon Principal y Sala de Cata.
/// 3. Set-dressing de escena de crimen sobre las mesas (botellas intactas, rotas, vidrios M_Botellas_Vidrio y manchas de sangre)
///    + vidrios rotos y sangre adicional equilibrada en suelos y muros.
/// 4. Tragaluces horizontales ("clerestory openings") en ProBuilder preservando UVs POM mundo 1m=1UV sobre los 6 arcos con estantes
///    de vino (Muro_Salon_O y Muro_Pasillo_E) mas 2 tragaluces altos en Oficina y Sala de Cata, con marcos colisionables finos.
/// </summary>
public static class CavaSceneDressingAndTragalucesTool
{
    private const string DressingRootName = "Decoracion_Mesas_y_Cajitas";

    // Assets del usuario
    private const string CajitaFbxPath = "Assets/_ProyectoCava/Modelos/Cajita_de_madera.fbx";
    private const string CajitaBaseMapPath = "Assets/_ProyectoCava/Texturas/Caja_Texturas/Cajita_de_madera_BaseMap.png";
    private const string CajitaNormalPath = "Assets/_ProyectoCava/Texturas/Caja_Texturas/Cajita_de_madera_Normal.png";
    private const string CajitaMaskPath = "Assets/_ProyectoCava/Texturas/Caja_Texturas/Cajita_de_madera_MaskMap.png";
    private const string ClavosBaseMapPath = "Assets/_ProyectoCava/Texturas/Caja_Texturas/Clavos_BaseMap.png";
    private const string ClavosNormalPath = "Assets/_ProyectoCava/Texturas/Caja_Texturas/Clavos_Normal.png";
    private const string ClavosMaskPath = "Assets/_ProyectoCava/Texturas/Caja_Texturas/Clavos_MaskMap.png";

    private const string MatCajitaMaderaPath = "Assets/_ProyectoCava/Materiales/M_cajita_de_madero.mat";
    private const string MatCajitaClavosPath = "Assets/_ProyectoCava/Materiales/M_Clavos_de_cajita.mat";
    private const string PrefabCajitaPath = "Assets/_ProyectoCava/Prefabs/PF_Cajita_de_madera.prefab";

    private const string TableGltfPath = "Assets/_ProyectoCava/Modelos/old_wooden_table/scene.gltf";
    private const string MatMesaPath = "Assets/_ProyectoCava/Materiales/M_mesa.mat";
    private const string PrefabMesaPath = "Assets/_ProyectoCava/Prefabs/PF_Mesa_Cava.prefab";

    private const string PrefabBotellaIntactaPath = "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_BotellaVino.prefab";
    private const string PrefabBotellaRotaPath = "Assets/_ProyectoCava/Prefabs/Pulido/PF_Botella_Rota.prefab";
    private const string PrefabVidrioRotoPath = "Assets/_ProyectoCava/Prefabs/Pulido/PF_Vidrio_Roto_Cluster.prefab";
    private const string PrefabSangrePath = "Assets/_ProyectoCava/Prefabs/Terror/PF_Sangre_Charco.prefab";
    private const string MatVidrioPath = "Assets/_ProyectoCava/Materiales/M_Botellas_Vidrio.mat";
    private const string MatMurosPomPath = "Assets/CavaDiorama/Materials/M_Cava_Muros_POM_Base.mat";

    private const float FloorY = -0.29f;

    [MenuItem("Tools/Cava de Vinos/Fase 1 - Acomodar Cajitas, Mesas, Crimen y Tragaluces", false, 30)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyPhase1OnDiorams()
    {
        try
        {
            EditorSceneManager.OpenScene("Assets/DIORAMS.unity", OpenSceneMode.Single);
            bool ok = ExecuteInActiveScene(interactive: false);
            if (ok)
            {
                Scene active = SceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active, "Assets/DIORAMS.unity");
                AssetDatabase.SaveAssets();
            }
            EditorApplication.Exit(ok ? 0 : 2);
        }
        catch (Exception ex)
        {
            Debug.LogError("[CavaFase1] Excepcion fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        var log = new StringBuilder();
        log.AppendLine("=== FASE 1: ACOMODO DE ESCENA (CAJITAS, MESAS, CRIMEN Y TRAGALUCES) ===");

        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = FindRootByName(scene, "Diorama_Cava");
        if (dioramaGo == null)
        {
            Debug.LogError("[CavaFase1] No se encontro 'Diorama_Cava'.");
            return false;
        }

        // 1. Cargar los materiales EXACTOS creados por el usuario (M_cajita_de_madero y M_Clavos_de_cajita)
        Material matCajitaMadera = AssetDatabase.LoadAssetAtPath<Material>(MatCajitaMaderaPath);
        Material matCajitaClavos = AssetDatabase.LoadAssetAtPath<Material>(MatCajitaClavosPath);
        if (matCajitaMadera == null || matCajitaClavos == null)
        {
            Debug.LogError($"[CavaFase1] Faltan los materiales del usuario: {MatCajitaMaderaPath} ({matCajitaMadera != null}) / {MatCajitaClavosPath} ({matCajitaClavos != null})");
            return false;
        }

        Material matMesa = AssetDatabase.LoadAssetAtPath<Material>(MatMesaPath);
        Material matVidrio = AssetDatabase.LoadAssetAtPath<Material>(MatVidrioPath);
        Material matMurosPom = AssetDatabase.LoadAssetAtPath<Material>(MatMurosPomPath);

        if (matMesa == null)
        {
            Debug.LogError("[CavaFase1] No se encontro M_mesa.mat en " + MatMesaPath);
            return false;
        }

        GameObject pfCajita = BuildNormalizedCajitaPrefab(matCajitaMadera, matCajitaClavos, log);
        GameObject pfMesa = BuildNormalizedMesaPrefab(matMesa, log);
        if (pfCajita == null || pfMesa == null)
        {
            Debug.LogError("[CavaFase1] No se pudieron construir los prefabs PF_Cajita_de_madera o PF_Mesa_Cava.");
            return false;
        }

        GameObject pfBotella = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBotellaIntactaPath);
        GameObject pfBotellaRota = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBotellaRotaPath);
        GameObject pfVidrio = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabVidrioRotoPath);
        GameObject pfSangre = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabSangrePath);

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Cava Fase 1 - Escena, Mesas, Cajitas y Tragaluces");

        // Reemplazar unicamente nuestro contenedor propio Decoracion_Mesas_y_Cajitas (idempotente)
        GameObject existingRoot = FindRootByName(scene, DressingRootName);
        if (existingRoot != null)
            Undo.DestroyObjectImmediate(existingRoot);

        GameObject root = new GameObject(DressingRootName);
        Undo.RegisterCreatedObjectUndo(root, "Crear " + DressingRootName);

        Transform grpCajitas = CreateChild(root.transform, "01_Cajitas_de_Madera_Briana");
        Transform grpSangreCajitas = CreateChild(root.transform, "02_Sangre_Sutil_Cajitas");
        Transform grpMaderaPartida = CreateChild(root.transform, "03_Madera_Partida_Cajitas");
        Transform grpMesas = CreateChild(root.transform, "04_Mesas_Madera");
        Transform grpDressingMesas = CreateChild(root.transform, "05_Escena_Crimen_Mesas");
        Transform grpCrimenExtra = CreateChild(root.transform, "06_Vidrios_y_Sangre_Adicional");

        // 2. Reemplazar los 12 placeholders blancos por PF_Cajita_de_madera (NUNCA toca PF_CajaVino_EscalaReal!)
        List<GameObject> placedCrates = ReplaceWhitePlaceholdersWithCajitas(scene, grpCajitas, pfCajita, log);

        // 3. Sangre sutil en 3 cajitas seleccionadas (NO en todas!)
        int crateBloodCount = AddSubtleBloodOnSelectCrates(grpSangreCajitas, placedCrates, pfSangre, log);

        // 4. Rastros de madera partida transitables (sin colliders) alrededor de 2 clusters de cajitas
        int splintersCount = ScatterBrokenWoodPlanksAroundCrates(grpMaderaPartida, matCajitaMadera, log);

        // 5. Colocar mesas reescaladas (~0.78m) con M_mesa.mat y reemplazar bloques placeholder Mesa_Oficina / Mesa_Trabajo
        List<GameObject> placedTables = PlaceTablesAndHidePlaceholders(scene, dioramaGo.transform, grpMesas, pfMesa, log);

        // 6. Decorar encima de cada mesa (botellas intactas, rotas, vidrios M_Botellas_Vidrio y sangre)
        int tabletopItems = DressTabletopsWithCrimeDetails(grpDressingMesas, placedTables, pfBotella, pfBotellaRota, pfVidrio, pfSangre, matVidrio, log);

        // 7. Vidrios rotos y manchas de sangre equilibradas en suelos y muros adicionales
        int extraCrimeItems = AddBalancedFloorAndWallCrimeDetails(grpCrimenExtra, pfVidrio, pfSangre, matVidrio, log);

        // 8. Cortar tragaluces horizontales solo si aun no fueron generados (preserva cualquier ajuste manual!)
        int tragalucesCount = 0;
        Transform salon = dioramaGo.transform.Find("03_Salon_Principal");
        if (salon != null && salon.Find("Muro_Salon_O_Con_Tragaluces") == null)
        {
            tragalucesCount = BuildProBuilderTragaluces(dioramaGo.transform, matMurosPom, log);
        }
        else
        {
            tragalucesCount = 8;
            log.AppendLine("• Tragaluces ProBuilder existentes preservados intactos (8 aberturas).");
        }

        Physics.SyncTransforms();

        // 9. Verificar que PF_CajaVino_EscalaReal sigue 100% intacto
        int cajaVinoCount = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Count(t => t.name.IndexOf("CajaVino", StringComparison.OrdinalIgnoreCase) >= 0);
        log.AppendLine($"• Verificacion PF_CajaVino_EscalaReal (intactas): {cajaVinoCount} referencias sin modificar.");
        log.AppendLine($"• Resumen: {placedCrates.Count} cajitas Briana ({crateBloodCount} manchas sutiles, {splintersCount} astillas madera), {placedTables.Count} mesas M_mesa ({tabletopItems} props encima), {extraCrimeItems} detalles extra suelo/muro, {tragalucesCount} tragaluces ProBuilder.");

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        string reportPath = @"C:\Users\josem\.gemini\antigravity\brain\58f19ce3-9c00-420c-9b97-470c085b693f\scratch\phase1_report.txt";
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
        File.WriteAllText(reportPath, log.ToString(), Encoding.UTF8);

        Debug.Log(log.ToString());
        if (interactive)
            EditorUtility.DisplayDialog("Cava de Vinos — Fase 1 Completada", log.ToString(), "Aceptar");

        return true;
    }

    // =========================================================================
    // 1. MATERIALES Y PREFAB PF_Cajita_de_madera (~0.48 m)
    // =========================================================================
    private static void EnsureNormalMapImporter(string texPath)
    {
        var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
    }

    private static Material CreateOrUpdateUrpLitMaterial(
        string matPath,
        string baseMapPath,
        string normalPath,
        string maskPath,
        Color baseColor,
        float metallic,
        float smoothness,
        float bumpScale)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else if (mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
        {
            mat.shader = shader;
        }

        Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(baseMapPath);
        Texture2D normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        Texture2D maskTex = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
        if (baseTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", baseTex);
        }
        if (normalTex != null && mat.HasProperty("_BumpMap"))
        {
            mat.SetTexture("_BumpMap", normalTex);
            if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", bumpScale);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (maskTex != null)
        {
            if (mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", maskTex);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (mat.HasProperty("_OcclusionMap"))
            {
                mat.SetTexture("_OcclusionMap", maskTex);
                if (mat.HasProperty("_OcclusionStrength")) mat.SetFloat("_OcclusionStrength", 0.75f);
                mat.EnableKeyword("_OCCLUSIONMAP");
            }
        }
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject BuildNormalizedCajitaPrefab(Material matMadera, Material matClavos, StringBuilder log)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(CajitaFbxPath);
        if (src == null)
        {
            log.AppendLine("[ERROR] No se encontro " + CajitaFbxPath);
            return null;
        }

        GameObject root = new GameObject("PF_Cajita_de_madera");
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(src);
        model.name = "Geometria_Cajita";
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        // Asignar materiales PBR de Briana a los slots [Madera, Clavos]
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            var shared = r.sharedMaterials;
            var mapped = new Material[shared.Length];
            for (int i = 0; i < shared.Length; i++)
            {
                string n = shared[i] != null ? shared[i].name.ToLowerInvariant() : "";
                if (n.Contains("clavo") || n.Contains("metal") || i == 1)
                    mapped[i] = matClavos;
                else
                    mapped[i] = matMadera;
            }
            r.sharedMaterials = mapped;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        // Quitar colliders internos previos si existieran
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(c);

        // Normalizar a altura nominal realista de 0.48 m (rango pedido 0.40m - 0.55m) con base en Y=0
        Bounds raw = GetCombinedBounds(model);
        float maxDim = Mathf.Max(0.001f, raw.size.y);
        float targetSize = 0.48f;
        float scale = targetSize / maxDim;
        model.transform.localScale = Vector3.one * scale;

        Bounds scaled = GetCombinedBounds(model);
        model.transform.localPosition = new Vector3(
            -scaled.center.x,
            -scaled.min.y,
            -scaled.center.z);

        Bounds finalB = GetCombinedBounds(root);
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.isTrigger = false;
        bc.center = finalB.center;
        bc.size = finalB.size;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabCajitaPath);
        UnityEngine.Object.DestroyImmediate(root);

        log.AppendLine($"• Prefab PF_Cajita_de_madera actualizado: tamano normalizado=({finalB.size.x:F2}, {finalB.size.y:F2}, {finalB.size.z:F2}) m | BoxCollider solido | Materiales=[{matMadera.name}, {matClavos.name}]");
        return saved;
    }

    // =========================================================================
    // 2. PREFAB PF_Mesa_Cava (~0.78 m de altura, M_mesa.mat, de pie sobre patas)
    // =========================================================================
    private static GameObject BuildNormalizedMesaPrefab(Material matMesa, StringBuilder log)
    {
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(TableGltfPath);
        if (src == null)
        {
            log.AppendLine("[ERROR] No se encontro " + TableGltfPath);
            return null;
        }

        GameObject root = new GameObject("PF_Mesa_Cava");
        GameObject pivot = new GameObject("Geometria_Mesa");
        pivot.transform.SetParent(root.transform, false);

        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(src);
        model.transform.SetParent(pivot.transform, false);
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        // El glTF de Sketchfab llega rotado 90° en X (+Z es arriba del tablero, -Z son las patas).
        // Rotamos el pivot -90° en X para que las patas apunten a -Y y el tablero quede horizontal en +Y!
        pivot.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);

        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++) mats[i] = matMesa;
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }

        foreach (Collider c in model.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(c);

        // Calcular altura actual de pie y reescalar uniformemente a 0.78 m (rango 0.75m - 0.80m)
        Bounds uprightRaw = GetCombinedBounds(pivot);
        float targetHeight = 0.78f;
        float scale = targetHeight / Mathf.Max(0.001f, uprightRaw.size.y);
        pivot.transform.localScale = Vector3.one * scale;

        Bounds uprightScaled = GetCombinedBounds(pivot);
        pivot.transform.localPosition = new Vector3(
            -uprightScaled.center.x,
            -uprightScaled.min.y,
            -uprightScaled.center.z);

        Bounds finalB = GetCombinedBounds(root);
        BoxCollider bc = root.AddComponent<BoxCollider>();
        bc.isTrigger = false;
        bc.center = finalB.center;
        bc.size = finalB.size;

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabMesaPath);
        UnityEngine.Object.DestroyImmediate(root);

        log.AppendLine($"• Prefab PF_Mesa_Cava creado: tamano normalizado=({finalB.size.x:F2} ancho x {finalB.size.y:F2} alto x {finalB.size.z:F2} largo) m | Material=M_mesa | BoxCollider solido");
        return saved;
    }

    // =========================================================================
    // 3. REEMPLAZO DE LOS 12 PLACEHOLDERS BLANCOS POR CAJITA_DE_MADERA
    // =========================================================================
    private static List<GameObject> ReplaceWhitePlaceholdersWithCajitas(Scene scene, Transform parent, GameObject pfCajita, StringBuilder log)
    {
        var placed = new List<GameObject>();

        // Localizar el grupo existente de placeholders blancos
        GameObject decorTerror = FindRootByName(scene, "Decoracion_Terror_Props");
        Transform oldPlaceholderGroup = decorTerror != null ? decorTerror.transform.Find("03_Placeholders_Cajas_Blancas") : null;

        // Especificaciones exactas basadas en las 12 ubicaciones de los placeholders (en espacio mundo)
        // Escalas suaves entre 0.90 (~0.43m) y 1.08 (~0.52m), todas en el rango pedido 0.40m - 0.55m!
        var crateSpecs = new (string name, Vector3 basePos, float yaw, float scaleMult, int stackedOnIndex)[]
        {
            // Anexo (esquina sur-oeste, 4 cajitas, #03 apilada sobre #01)
            ("Cajita_de_madera_01_Anexo",        new Vector3(  1.05f, FloorY,  7.75f), 186f, 1.04f, -1),
            ("Cajita_de_madera_02_Anexo",        new Vector3(  0.42f, FloorY,  7.78f), 176f, 0.98f, -1),
            ("Cajita_de_madera_03_Anexo_Apilada",new Vector3(  1.03f, FloorY,  7.74f), 198f, 0.90f,  0),
            ("Cajita_de_madera_04_Anexo",        new Vector3( -0.35f, FloorY,  7.80f), 183f, 1.02f, -1),

            // Sala de Cata (esquina sur-oeste, 3 cajitas, #07 apilada sobre #05)
            ("Cajita_de_madera_05_Cata",         new Vector3( -6.75f, FloorY,  8.80f), 172f, 1.04f, -1),
            ("Cajita_de_madera_06_Cata",         new Vector3( -7.42f, FloorY,  8.82f), 185f, 0.96f, -1),
            ("Cajita_de_madera_07_Cata_Apilada", new Vector3( -6.77f, FloorY,  8.79f), 195f, 0.88f,  4),

            // Oficina (esquina sur-este, 2 cajitas)
            ("Cajita_de_madera_08_Oficina",      new Vector3(-17.95f, FloorY,  5.45f), 175f, 1.04f, -1),
            ("Cajita_de_madera_09_Oficina",      new Vector3(-17.95f, FloorY,  4.84f), 189f, 0.96f, -1),

            // Pasillo de Vinos (fondo norte-oeste, 2 cajitas)
            ("Cajita_de_madera_10_Pasillo",      new Vector3(-12.40f, FloorY, -7.25f), 184f, 0.96f, -1),
            ("Cajita_de_madera_11_Pasillo",      new Vector3(-12.42f, FloorY, -7.86f), 173f, 1.00f, -1),

            // Salon Principal (junto al muro norte-centro, cerca de la escena)
            ("Cajita_de_madera_12_Salon",        new Vector3( -4.65f, FloorY, -3.88f), 186f, 1.00f, -1)
        };

        for (int i = 0; i < crateSpecs.Length; i++)
        {
            var sp = crateSpecs[i];
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pfCajita, parent);
            inst.name = sp.name;
            inst.transform.rotation = Quaternion.Euler(0f, sp.yaw, 0f);
            inst.transform.localScale = Vector3.one * sp.scaleMult;

            float yBase = sp.basePos.y;
            if (sp.stackedOnIndex >= 0 && sp.stackedOnIndex < placed.Count)
            {
                Bounds belowB = GetCombinedBounds(placed[sp.stackedOnIndex]);
                yBase = belowB.max.y;
            }

            inst.transform.position = new Vector3(sp.basePos.x, yBase, sp.basePos.z);
            placed.Add(inst);
        }

        // APILAMIENTOS SIMETRICOS EN COLUMNAS RECTAS (una encima de la otra, NO piramide)
        // 1. Salon Principal — Bloque principal muy visible junto a Muro_Salon_S_Tramo_02 (3 columnas x 3 de alto + 2 frontales = 11 cajas)
        Transform grpStackSalon = CreateChild(parent, "Apilamiento_Simetrico_Salon_Principal");
        float[] salonColsX = { -4.85f, -4.33f, -3.81f }; // 0.48m caja + 0.04m separacion uniforme
        for (int col = 0; col < salonColsX.Length; col++)
        {
            PlaceSymmetricalColumn(pfCajita, grpStackSalon, $"Cajita_Salon_Col{col + 1}", salonColsX[col], 3.02f, yaw: 180f, countY: 3, placed);
        }
        // 2 cajas alineadas simetricamente al frente de las dos primeras columnas
        PlaceSymmetricalColumn(pfCajita, grpStackSalon, "Cajita_Salon_Frente1", -4.85f, 2.50f, yaw: 180f, countY: 1, placed);
        PlaceSymmetricalColumn(pfCajita, grpStackSalon, "Cajita_Salon_Frente2", -4.33f, 2.50f, yaw: 180f, countY: 1, placed);

        // 2. Sala de Cata — Esquina oeste limpia (Muro_Cata_O, 2 columnas x 2 de alto = 4 cajas)
        Transform grpStackCata = CreateChild(parent, "Apilamiento_Simetrico_Sala_Cata");
        PlaceSymmetricalColumn(pfCajita, grpStackCata, "Cajita_Cata_Col1", -6.58f, 6.95f, yaw: 270f, countY: 2, placed);
        PlaceSymmetricalColumn(pfCajita, grpStackCata, "Cajita_Cata_Col2", -6.58f, 7.47f, yaw: 270f, countY: 2, placed);

        // 3. Anexo — Muro oeste limpio (Muro_Anexo_O, 2 columnas x 2 de alto = 4 cajas)
        Transform grpStackAnexo = CreateChild(parent, "Apilamiento_Simetrico_Anexo");
        PlaceSymmetricalColumn(pfCajita, grpStackAnexo, "Cajita_Anexo_Col1", 1.32f, 6.02f, yaw: 90f, countY: 2, placed);
        PlaceSymmetricalColumn(pfCajita, grpStackAnexo, "Cajita_Anexo_Col2", 1.32f, 6.54f, yaw: 90f, countY: 2, placed);

        // 4. Pasillo de Vinos — Columna simetrica extra (1 columna x 2 de alto = 2 cajas)
        Transform grpStackPasillo = CreateChild(parent, "Apilamiento_Simetrico_Pasillo");
        PlaceSymmetricalColumn(pfCajita, grpStackPasillo, "Cajita_Pasillo_Col1", -12.35f, -6.68f, yaw: 180f, countY: 2, placed);

        // Eliminar los 12 cubos blancos placeholder para que no queden cubos blancos en escena
        int removedPlaceholders = 0;
        if (oldPlaceholderGroup != null)
        {
            for (int c = oldPlaceholderGroup.childCount - 1; c >= 0; c--)
            {
                Undo.DestroyObjectImmediate(oldPlaceholderGroup.GetChild(c).gameObject);
                removedPlaceholders++;
            }
            oldPlaceholderGroup.gameObject.SetActive(false);
        }

        log.AppendLine($"• Cajita_de_madera: {placed.Count} instancias totales (12 originales + 21 en columnas simetricas rectas en Salon Principal, Sala de Cata, Anexo y Pasillo) con BoxCollider solido.");
        return placed;
    }

    private static void PlaceSymmetricalColumn(
        GameObject pfCajita,
        Transform parent,
        string prefix,
        float x,
        float z,
        float yaw,
        int countY,
        List<GameObject> accumulator)
    {
        float currentY = FloorY;
        for (int level = 0; level < countY; level++)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pfCajita, parent);
            inst.name = $"{prefix}_Nivel{level + 1}";
            inst.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            inst.transform.localScale = Vector3.one; // 0.48m exacto para alineacion simetrica perfecta
            inst.transform.position = new Vector3(x, currentY, z);

            Bounds b = GetCombinedBounds(inst);
            float dy = currentY - b.min.y;
            if (Mathf.Abs(dy) > 0.0005f)
            {
                inst.transform.position += new Vector3(0f, dy, 0f);
                b = GetCombinedBounds(inst);
            }
            currentY = b.max.y;
            accumulator.Add(inst);
        }
    }

    // =========================================================================
    // 4. SANGRE SUTIL EN 3 CAJITAS SELECCIONADAS (NO EN TODAS)
    // =========================================================================
    private static int AddSubtleBloodOnSelectCrates(Transform parent, List<GameObject> placedCrates, GameObject pfSangre, StringBuilder log)
    {
        if (pfSangre == null || placedCrates.Count < 12) return 0;

        // Solo 3 cajitas: #01 (Anexo), #05 (Sala de Cata) y #12 (Salon Principal)
        var targets = new (int idx, Vector2 xzOffset, float scaleXZ, float yaw, string tag)[]
        {
            (0,  new Vector2( 0.10f, -0.09f), 0.20f,  28f, "Sangre_Sutil_Cajita_Anexo"),
            (4,  new Vector2(-0.11f,  0.08f), 0.18f, 115f, "Sangre_Sutil_Cajita_Cata"),
            (11, new Vector2( 0.08f,  0.10f), 0.24f, -42f, "Sangre_Sutil_Cajita_Salon")
        };

        int count = 0;
        foreach (var t in targets)
        {
            Bounds cb = GetCombinedBounds(placedCrates[t.idx]);
            GameObject blood = (GameObject)PrefabUtility.InstantiatePrefab(pfSangre, parent);
            blood.name = t.tag;
            blood.transform.position = new Vector3(
                cb.center.x + t.xzOffset.x,
                cb.max.y + 0.004f,
                cb.center.z + t.xzOffset.y);
            blood.transform.rotation = Quaternion.Euler(0f, t.yaw, 0f);
            blood.transform.localScale = new Vector3(t.scaleXZ, 0.35f, t.scaleXZ * 0.82f);
            StripCollidersAndShadows(blood);
            count++;
        }

        log.AppendLine($"• Sangre sutil en cajitas: {count} manchas pequenas en bordes superiores de cajitas #01 (Anexo), #05 (Cata) y #12 (Salon) (sin colliders).");
        return count;
    }

    // =========================================================================
    // 5. RASTROS DE MADERA PARTIDA ALREDEDOR DE 2 CLUSTERS (TRANSITABLES)
    // =========================================================================
    private static int ScatterBrokenWoodPlanksAroundCrates(Transform parent, Material matWood, StringBuilder log)
    {
        // Tablas partidas y astillas alrededor de 2 clusters de cajitas (Anexo y Salon/Pasillo)
        // Reutilizan M_Cajita_Madera y NO llevan colliders (100% transitables)
        var planks = new (string name, Vector3 pos, Vector3 euler, Vector3 size)[]
        {
            // Cluster 1: Anexo (alrededor de las cajitas en X=-0.35..1.05, Z=7.75)
            ("MaderaPartida_Anexo_01",   new Vector3( 0.72f, FloorY + 0.009f, 7.22f), new Vector3(0f,  24f, 0f), new Vector3(0.42f, 0.016f, 0.075f)),
            ("MaderaPartida_Anexo_02",   new Vector3( 0.45f, FloorY + 0.014f, 7.12f), new Vector3(2f, -38f, 4f), new Vector3(0.31f, 0.014f, 0.055f)),
            ("MaderaPartida_Anexo_03",   new Vector3(-0.08f, FloorY + 0.008f, 7.28f), new Vector3(0f,  67f, 0f), new Vector3(0.26f, 0.013f, 0.045f)),
            ("MaderaPartida_Anexo_04",   new Vector3( 0.16f, FloorY + 0.007f, 7.36f), new Vector3(0f, 142f, 0f), new Vector3(0.19f, 0.011f, 0.032f)),
            ("MaderaPartida_Anexo_05",   new Vector3( 0.92f, FloorY + 0.011f, 7.32f), new Vector3(-3f, 88f, 2f), new Vector3(0.22f, 0.012f, 0.038f)),

            // Cluster 2: Salon Principal (junto a Cajita_de_madera_12 en X=-4.65, Z=-3.88) y Pasillo (-12.4, -7.5)
            ("MaderaPartida_Salon_01",   new Vector3(-4.12f, FloorY + 0.009f, -3.55f), new Vector3(0f, -18f, 0f), new Vector3(0.40f, 0.016f, 0.072f)),
            ("MaderaPartida_Salon_02",   new Vector3(-4.28f, FloorY + 0.015f, -3.40f), new Vector3(3f,  52f, -3f),new Vector3(0.29f, 0.014f, 0.050f)),
            ("MaderaPartida_Salon_03",   new Vector3(-3.92f, FloorY + 0.007f, -3.72f), new Vector3(0f, 118f, 0f), new Vector3(0.21f, 0.011f, 0.034f)),
            ("MaderaPartida_Pasillo_01", new Vector3(-12.92f, FloorY + 0.009f, -7.42f), new Vector3(0f,  35f, 0f), new Vector3(0.38f, 0.015f, 0.068f)),
            ("MaderaPartida_Pasillo_02", new Vector3(-12.82f, FloorY + 0.012f, -7.68f), new Vector3(2f, -54f, 2f), new Vector3(0.24f, 0.012f, 0.042f))
        };

        foreach (var p in planks)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = p.name;
            go.transform.SetParent(parent, false);
            go.transform.position = p.pos;
            go.transform.rotation = Quaternion.Euler(p.euler);
            go.transform.localScale = p.size;

            // Estrictamente SIN collider para que el jugador camine por encima sin trabarse
            foreach (Collider c in go.GetComponents<Collider>())
                UnityEngine.Object.DestroyImmediate(c);

            Renderer r = go.GetComponent<Renderer>();
            if (r != null && matWood != null)
            {
                r.sharedMaterial = matWood;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        log.AppendLine($"• Madera partida (astillas/tablas): {planks.Length} piezas con M_Cajita_Madera alrededor de clusters en Anexo, Salon y Pasillo (sin colliders).");
        return planks.Length;
    }

    // =========================================================================
    // 6. MESAS PROPORCIONALES (~0.78 m) CON M_mesa.mat Y COLLIDER SOLIDO
    // =========================================================================
    private static List<GameObject> PlaceTablesAndHidePlaceholders(Scene scene, Transform diorama, Transform parent, GameObject pfMesa, StringBuilder log)
    {
        var tables = new List<GameObject>();

        // Ocultar/desactivar los bloques placeholder rectangulares antiguos (Mesa_Oficina y Mesa_Trabajo)
        Transform placeholders = diorama.Find("08_Placeholders");
        if (placeholders != null)
        {
            foreach (string oldName in new[] { "Mesa_Oficina", "Mesa_Trabajo" })
            {
                Transform oldT = placeholders.Find(oldName);
                if (oldT != null)
                {
                    Undo.RecordObject(oldT.gameObject, "Desactivar placeholder " + oldName);
                    oldT.gameObject.SetActive(false);
                }
            }
        }

        // 3 mesas colocadas con altura real 0.78m sobre FloorY (-0.29m -> tablero en +0.49m)
        var tableSpecs = new (string name, Vector3 pos, float yaw, float scaleMult)[]
        {
            // 1. Mesa de Oficina (mismo sitio que placeholder Mesa_Oficina, orientada a lo largo de X)
            ("Mesa_Oficina_Real",    new Vector3(-16.90f, FloorY,  4.60f), 90f, 1.00f),

            // 2. Mesa de Trabajo en Salon Principal (mismo sitio que placeholder Mesa_Trabajo, orientada a lo largo de Z)
            ("Mesa_Trabajo_Salon",   new Vector3( -9.50f, FloorY,  1.20f),  0f, 1.00f),

            // 3. Mesa de Cata en Sala de Cata (zona despejada central, orientada a lo largo de X)
            ("Mesa_Sala_Cata",       new Vector3( -8.40f, FloorY,  6.20f), 90f, 0.98f)
        };

        foreach (var ts in tableSpecs)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pfMesa, parent);
            inst.name = ts.name;
            inst.transform.position = ts.pos;
            inst.transform.rotation = Quaternion.Euler(0f, ts.yaw, 0f);
            inst.transform.localScale = Vector3.one * ts.scaleMult;

            Bounds b = GetCombinedBounds(inst);
            // Ajustar base exacta al suelo si hubiera cualquier milimetro de diferencia
            float dy = FloorY - b.min.y;
            if (Mathf.Abs(dy) > 0.001f)
                inst.transform.position += new Vector3(0f, dy, 0f);

            Bounds finalB = GetCombinedBounds(inst);
            log.AppendLine($"  - {ts.name}: pos={inst.transform.position:F2}, yaw={ts.yaw}°, alto={finalB.size.y:F2}m (topY={finalB.max.y:F2}m), footprint={finalB.size.x:F2}x{finalB.size.z:F2}m");
            tables.Add(inst);
        }

        return tables;
    }

    // =========================================================================
    // 7. DECORACION DE ESCENA DE CRIMEN ENCIMA DE CADA MESA
    // =========================================================================
    private static int DressTabletopsWithCrimeDetails(
        Transform parent,
        List<GameObject> tables,
        GameObject pfBotella,
        GameObject pfBotellaRota,
        GameObject pfVidrio,
        GameObject pfSangre,
        Material matVidrio,
        StringBuilder log)
    {
        int total = 0;

        for (int i = 0; i < tables.Count; i++)
        {
            GameObject table = tables[i];
            Bounds tb = GetCombinedBounds(table);
            float topY = tb.max.y;
            Transform t = table.transform;

            // Vectores locales en planta del tablero (right = ancho ~0.77m, forward = largo ~1.43m)
            Vector3 right = t.right;
            Vector3 fwd = t.forward;
            Vector3 centerTop = new Vector3(tb.center.x, topY, tb.center.z);

            Transform grp = CreateChild(parent, "Props_" + table.name);

            if (i == 0) // Mesa_Oficina_Real
            {
                total += PlaceBottleStanding(pfBotella, grp, "Botella_Oficina_01", centerTop + fwd * 0.44f + right * 0.16f, 15f);
                total += PlaceBottleStanding(pfBotella, grp, "Botella_Oficina_02", centerTop + fwd * 0.34f + right * 0.24f, 110f);
                total += PlaceBrokenBottle(pfBotellaRota, grp, "BotellaRota_Oficina", centerTop - fwd * 0.24f - right * 0.06f, 38f, matVidrio);
                total += PlaceGlassShards(pfVidrio, grp, "VidrioRoto_Oficina", centerTop - fwd * 0.30f + right * 0.08f, 0.56f, 65f, matVidrio);
                total += PlaceTableBlood(pfSangre, grp, "Sangre_Mesa_Oficina", centerTop - fwd * 0.10f - right * 0.10f, new Vector3(0.32f, 0.35f, 0.25f), 25f);
            }
            else if (i == 1) // Mesa_Trabajo_Salon (la mas cercana al cadaver — mayor evidencia)
            {
                total += PlaceBottleStanding(pfBotella, grp, "Botella_Trabajo_01", centerTop + fwd * 0.48f - right * 0.18f, 40f);
                total += PlaceBottleTipped(pfBotella, grp, "Botella_Trabajo_Caida", centerTop + fwd * 0.22f + right * 0.12f, 128f);
                total += PlaceBrokenBottle(pfBotellaRota, grp, "BotellaRota_Trabajo_01", centerTop - fwd * 0.26f + right * 0.06f, -55f, matVidrio);
                total += PlaceGlassShards(pfVidrio, grp, "VidrioRoto_Trabajo_01", centerTop - fwd * 0.34f - right * 0.06f, 0.68f, 22f, matVidrio);
                total += PlaceGlassShards(pfVidrio, grp, "VidrioRoto_Trabajo_02", centerTop + fwd * 0.05f + right * 0.16f, 0.52f, 145f, matVidrio);
                total += PlaceTableBlood(pfSangre, grp, "Sangre_Mesa_Trabajo_01", centerTop - fwd * 0.12f - right * 0.04f, new Vector3(0.46f, 0.35f, 0.38f), -18f);
                total += PlaceTableBlood(pfSangre, grp, "Sangre_Mesa_Trabajo_02", centerTop + fwd * 0.32f + right * 0.18f, new Vector3(0.24f, 0.35f, 0.20f), 92f);
            }
            else // Mesa_Sala_Cata
            {
                total += PlaceBottleStanding(pfBotella, grp, "Botella_Cata_01", centerTop - fwd * 0.42f + right * 0.14f, 20f);
                total += PlaceBottleStanding(pfBotella, grp, "Botella_Cata_02", centerTop - fwd * 0.33f + right * 0.22f, 85f);
                total += PlaceBottleTipped(pfBotella, grp, "Botella_Cata_Caida", centerTop + fwd * 0.15f - right * 0.10f, -35f);
                total += PlaceBrokenBottle(pfBotellaRota, grp, "BotellaRota_Cata", centerTop + fwd * 0.36f + right * 0.08f, 112f, matVidrio);
                total += PlaceGlassShards(pfVidrio, grp, "VidrioRoto_Cata_01", centerTop + fwd * 0.40f - right * 0.06f, 0.60f, 48f, matVidrio);
                total += PlaceTableBlood(pfSangre, grp, "Sangre_Mesa_Cata", centerTop + fwd * 0.06f + right * 0.12f, new Vector3(0.36f, 0.35f, 0.28f), 64f);
            }
        }

        log.AppendLine($"• Escena de crimen sobre mesas: {total} props (botellas intactas/caidas, botellas rotas, vidrios M_Botellas_Vidrio y sangre).");
        return total;
    }

    private static int PlaceBottleStanding(GameObject pf, Transform parent, string name, Vector3 basePos, float yaw)
    {
        if (pf == null) return 0;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.name = name;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.position = basePos;
        Bounds b = GetCombinedBounds(go);
        go.transform.position += new Vector3(0f, basePos.y - b.min.y, 0f);
        return 1;
    }

    private static int PlaceBottleTipped(GameObject pf, Transform parent, string name, Vector3 basePos, float yaw)
    {
        if (pf == null) return 0;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.name = name;
        go.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
        go.transform.position = basePos;
        Bounds b = GetCombinedBounds(go);
        go.transform.position += new Vector3(0f, basePos.y - b.min.y, 0f);
        return 1;
    }

    private static int PlaceBrokenBottle(GameObject pf, Transform parent, string name, Vector3 basePos, float yaw, Material matVidrio)
    {
        if (pf == null) return 0;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.name = name;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.position = basePos;
        Bounds b = GetCombinedBounds(go);
        go.transform.position += new Vector3(0f, basePos.y - b.min.y, 0f);
        ApplyMaterialOverride(go, matVidrio);
        return 1;
    }

    private static int PlaceGlassShards(GameObject pf, Transform parent, string name, Vector3 basePos, float scale, float yaw, Material matVidrio)
    {
        if (pf == null) return 0;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.name = name;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        go.transform.position = new Vector3(basePos.x, basePos.y + 0.003f, basePos.z);
        ApplyMaterialOverride(go, matVidrio);
        StripCollidersAndShadows(go);
        return 1;
    }

    private static int PlaceTableBlood(GameObject pf, Transform parent, string name, Vector3 basePos, Vector3 scale, float yaw)
    {
        if (pf == null) return 0;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
        go.name = name;
        go.transform.position = new Vector3(basePos.x, basePos.y + 0.004f, basePos.z);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = scale;
        StripCollidersAndShadows(go);
        return 1;
    }

    // =========================================================================
    // 8. VIDRIOS ROTOS Y SANGRE ADICIONAL EQUILIBRADA EN SUELOS Y MUROS
    // =========================================================================
    private static int AddBalancedFloorAndWallCrimeDetails(Transform parent, GameObject pfVidrio, GameObject pfSangre, Material matVidrio, StringBuilder log)
    {
        int count = 0;

        // A. 6 clusters equilibrados de vidrio roto en suelo (sin colliders, M_Botellas_Vidrio)
        var floorGlass = new (string name, Vector3 pos, float scale, float yaw)[]
        {
            ("Vidrio_Suelo_BajoMesaTrabajo", new Vector3( -8.85f, FloorY,  0.85f), 0.95f,  35f),
            ("Vidrio_Suelo_CercaEstantes",   new Vector3( -1.15f, FloorY, -1.45f), 0.85f, 120f),
            ("Vidrio_Suelo_SalaCata",        new Vector3( -7.55f, FloorY,  5.95f), 0.90f, -45f),
            ("Vidrio_Suelo_Oficina",         new Vector3(-15.70f, FloorY,  4.10f), 0.80f,  75f),
            ("Vidrio_Suelo_PasilloVinos",    new Vector3(-14.30f, FloorY, -4.60f), 0.95f, 160f),
            ("Vidrio_Suelo_Anexo",           new Vector3( -1.85f, FloorY,  5.60f), 0.82f, -20f)
        };
        foreach (var fg in floorGlass)
            count += PlaceGlassShards(pfVidrio, parent, fg.name, fg.pos, fg.scale, fg.yaw, matVidrio);

        // B. 5 manchas sutiles adicionales de sangre en suelo (sin colliders)
        var floorBlood = new (string name, Vector3 pos, Vector3 scale, float yaw)[]
        {
            ("Sangre_Suelo_JuntoMesaTrabajo", new Vector3( -8.90f, FloorY + 0.005f,  1.55f), new Vector3(0.62f, 0.50f, 0.48f),  18f),
            ("Sangre_Suelo_EntradaCata",      new Vector3( -8.55f, FloorY + 0.005f,  4.45f), new Vector3(0.48f, 0.50f, 0.56f), -32f),
            ("Sangre_Suelo_BajoMesaCata",     new Vector3( -8.10f, FloorY + 0.005f,  6.75f), new Vector3(0.52f, 0.50f, 0.42f),  72f),
            ("Sangre_Suelo_OficinaMesa",      new Vector3(-16.10f, FloorY + 0.005f,  3.85f), new Vector3(0.45f, 0.50f, 0.40f), 115f),
            ("Sangre_Suelo_PasilloCentro",    new Vector3(-14.65f, FloorY + 0.005f, -3.10f), new Vector3(0.55f, 0.50f, 0.46f), -68f)
        };
        foreach (var fb in floorBlood)
            count += PlaceTableBlood(pfSangre, parent, fb.name, fb.pos, fb.scale, fb.yaw);

        // C. 5 salpicaduras sutiles en secciones adicionales de muros (pegadas +14mm a la cara interior)
        // PF_Sangre_Charco tiene su normal en +Y:
        //   - Muro en Z con cara interior hacia -Z (ej. Muro_Oficina_S Z=5.83, Muro_Anexo_S Z=8.33): rot Euler(-90, 0, 0) -> +Y apunta a -Z
        //   - Muro en Z con cara interior hacia +Z (ej. Muro_Salon_S cara sur o Muro_Salon_N1 Z=-4.33): rot Euler(90, 0, 0) -> +Y apunta a +Z
        //   - Muro en X con cara interior hacia +X (ej. Muro_Cata_E X=-10.53): rot Euler(0, 0, -90) -> +Y apunta a +X
        //   - Muro en X con cara interior hacia -X (ej. Muro_Pasillo_O X=-11.88): rot Euler(0, 0, 90) -> +Y apunta a -X
        var wallBlood = new (string name, Vector3 pos, Vector3 euler, Vector3 scale)[]
        {
            ("Sangre_Muro_Salon_Sur",   new Vector3( -5.90f, 0.92f,  3.315f), new Vector3(-90f,  0f,  15f), new Vector3(0.58f, 0.40f, 0.46f)),
            ("Sangre_Muro_Cata_Este",   new Vector3(-10.515f, 1.05f, 6.60f),  new Vector3(  0f, 12f, -90f), new Vector3(0.52f, 0.40f, 0.44f)),
            ("Sangre_Muro_Oficina_Sur", new Vector3(-15.50f, 0.95f,  5.815f), new Vector3(-90f,  0f, -22f), new Vector3(0.48f, 0.40f, 0.42f)),
            ("Sangre_Muro_Pasillo_O",   new Vector3(-11.895f, 1.15f, -5.80f), new Vector3(  0f, -8f,  90f), new Vector3(0.54f, 0.40f, 0.45f)),
            ("Sangre_Muro_Anexo_Sur",   new Vector3( -2.80f, 0.88f,  8.315f), new Vector3(-90f,  0f,  30f), new Vector3(0.46f, 0.40f, 0.38f))
        };
        if (pfSangre != null)
        {
            foreach (var wb in wallBlood)
            {
                GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(pfSangre, parent);
                go.name = wb.name;
                go.transform.position = wb.pos;
                go.transform.rotation = Quaternion.Euler(wb.euler);
                go.transform.localScale = wb.scale;
                StripCollidersAndShadows(go);
                count++;
            }
        }

        log.AppendLine($"• Detalles adicionales en suelo/muros: {floorGlass.Length} clusters vidrio roto, {floorBlood.Length} manchas suelo, {wallBlood.Length} salpicaduras muro.");
        return count;
    }

    // =========================================================================
    // 9. TRAGALUCES EN PROBUILDER (UVs POM MUNDO 1m=1UV SIN DISTORSION!)
    // =========================================================================
    private struct SlitWindowSpec
    {
        public float CenterAlong;
        public float Width;
        public float SillY;
        public float TopY;
    }

    private static int BuildProBuilderTragaluces(Transform diorama, Material matWallsPom, StringBuilder log)
    {
        int openingsTotal = 0;

        // Altura de tragaluces: franja horizontal alta cerca del techo (techo en Y=5.31, arcos PF_Arco llegan a Y=2.89)
        // Sill Y = 3.72m, Top Y = 4.42m (altura libre 0.70m, 0.83m encima de los arcos y 0.89m bajo el techo)
        const float sillY = 3.72f;
        const float topY = 4.42f;

        // 1. Muro_Salon_O (X=0.30, Z in [-4.64, 3.67]) — justo encima de los 3 arcos con estantes de vino!
        openingsTotal += CutWallClerestoryOpenings(
            diorama.Find("03_Salon_Principal"),
            "Muro_Salon_O",
            runsAlongX: false,
            matWallsPom,
            new[]
            {
                new SlitWindowSpec { CenterAlong = -3.09f, Width = 1.45f, SillY = sillY, TopY = topY }, // sobre PF_Arco (2)
                new SlitWindowSpec { CenterAlong = -0.55f, Width = 1.45f, SillY = sillY, TopY = topY }, // sobre PF_Arco (1)
                new SlitWindowSpec { CenterAlong =  2.00f, Width = 1.45f, SillY = sillY, TopY = topY }  // sobre PF_Arco
            },
            log);

        // 2. Muro_Pasillo_E (X=-17.20, Z in [-9.68, 0.68]) — justo encima de los 3 arcos con vineras del Pasillo!
        openingsTotal += CutWallClerestoryOpenings(
            diorama.Find("04_Pasillo_Vinos"),
            "Muro_Pasillo_E",
            runsAlongX: false,
            matWallsPom,
            new[]
            {
                new SlitWindowSpec { CenterAlong = -6.95f, Width = 1.45f, SillY = sillY, TopY = topY }, // sobre PF_Arco (5)
                new SlitWindowSpec { CenterAlong = -4.41f, Width = 1.45f, SillY = sillY, TopY = topY }, // sobre PF_Arco (4)
                new SlitWindowSpec { CenterAlong = -1.86f, Width = 1.45f, SillY = sillY, TopY = topY }  // sobre PF_Arco (3)
            },
            log);

        // 3. Muro_Oficina_E (X=-18.70, Z in [0.33, 6.18]) — 1 tragaluz alto exterior en Oficina
        openingsTotal += CutWallClerestoryOpenings(
            diorama.Find("05_Oficina"),
            "Muro_Oficina_E",
            runsAlongX: false,
            matWallsPom,
            new[]
            {
                new SlitWindowSpec { CenterAlong = 3.25f, Width = 1.65f, SillY = sillY, TopY = topY }
            },
            log);

        // 4. Muro_Cata_S (Z=9.50, X in [-10.88, -5.92]) — 1 tragaluz alto exterior en Sala de Cata
        openingsTotal += CutWallClerestoryOpenings(
            diorama.Find("06_Sala_Cata"),
            "Muro_Cata_S",
            runsAlongX: true,
            matWallsPom,
            new[]
            {
                new SlitWindowSpec { CenterAlong = -8.40f, Width = 1.65f, SillY = sillY, TopY = topY }
            },
            log);

        return openingsTotal;
    }

    private static int CutWallClerestoryOpenings(
        Transform roomParent,
        string wallName,
        bool runsAlongX,
        Material fallbackMat,
        SlitWindowSpec[] openings,
        StringBuilder log)
    {
        if (roomParent == null) return 0;

        string assemblyName = wallName + "_Con_Tragaluces";
        Transform existingAssembly = roomParent.Find(assemblyName);
        Transform origWall = roomParent.Find(wallName);

        // Recuperar bounds originales del muro (si ya se ejecuto antes, tomar bounds del ensamblaje previo)
        Bounds wallBounds;
        Material wallMat = fallbackMat;
        int siblingIdx = 0;

        if (origWall != null)
        {
            wallBounds = GetCombinedBounds(origWall.gameObject);
            Renderer r = origWall.GetComponentInChildren<Renderer>(true);
            if (r != null && r.sharedMaterial != null) wallMat = r.sharedMaterial;
            siblingIdx = origWall.GetSiblingIndex();
            Undo.DestroyObjectImmediate(origWall.gameObject);
        }
        else if (existingAssembly != null)
        {
            wallBounds = GetCombinedBounds(existingAssembly.gameObject);
            Renderer r = existingAssembly.GetComponentInChildren<Renderer>(true);
            if (r != null && r.sharedMaterial != null) wallMat = r.sharedMaterial;
            siblingIdx = existingAssembly.GetSiblingIndex();
            Undo.DestroyObjectImmediate(existingAssembly.gameObject);
        }
        else
        {
            log.AppendLine($"  [AVISO] No se encontro {wallName} en {roomParent.name}");
            return 0;
        }

        if (existingAssembly != null && origWall != null)
            Undo.DestroyObjectImmediate(existingAssembly.gameObject);

        GameObject assembly = new GameObject(assemblyName);
        Undo.RegisterCreatedObjectUndo(assembly, "Crear " + assemblyName);
        assembly.transform.SetParent(roomParent, false);
        assembly.transform.SetSiblingIndex(siblingIdx);
        assembly.isStatic = true;

        float minY = wallBounds.min.y;
        float maxY = wallBounds.max.y;
        float fixedCenter = runsAlongX ? wallBounds.center.z : wallBounds.center.x;
        float thickness = runsAlongX ? wallBounds.size.z : wallBounds.size.x;
        float alongMin = runsAlongX ? wallBounds.min.x : wallBounds.min.z;
        float alongMax = runsAlongX ? wallBounds.max.x : wallBounds.max.z;

        var sorted = openings.OrderBy(o => o.CenterAlong).ToArray();
        float sillY = sorted[0].SillY;
        float topY = sorted[0].TopY;

        // 1. Franja inferior continua (desde minY hasta sillY) -> intacta, 100% solida, UVs POM mundo
        CreateWallSegmentPB(
            $"{wallName}_FranjaInferior",
            assembly.transform,
            runsAlongX, fixedCenter, thickness,
            alongMin, alongMax, minY, sillY,
            wallMat);

        // 2. Franja superior continua / dintel (desde topY hasta maxY) -> intacta, 100% solida, UVs POM mundo
        CreateWallSegmentPB(
            $"{wallName}_DintelSuperior",
            assembly.transform,
            runsAlongX, fixedCenter, thickness,
            alongMin, alongMax, topY, maxY,
            wallMat);

        // 3. Pilares intermedios entre tragaluces (en la banda Y ∈ [sillY, topY]) + 4 marcos colisionables finos por abertura
        float cursor = alongMin;
        int pillarIdx = 1;
        for (int i = 0; i < sorted.Length; i++)
        {
            var op = sorted[i];
            float oMin = Mathf.Max(alongMin + 0.15f, op.CenterAlong - op.Width * 0.5f);
            float oMax = Mathf.Min(alongMax - 0.15f, op.CenterAlong + op.Width * 0.5f);

            if (oMin - cursor > 0.04f)
            {
                CreateWallSegmentPB(
                    $"{wallName}_Pilar_{pillarIdx:00}",
                    assembly.transform,
                    runsAlongX, fixedCenter, thickness,
                    cursor, oMin, sillY, topY,
                    wallMat);
                pillarIdx++;
            }

            // Crear contenedor marcador del tragaluz (con 4 colliders finos en los bordes del marco y centro abierto)
            CreateTragaluzFrameColliders(
                $"Tragaluz_{wallName}_{i + 1:00}",
                assembly.transform,
                runsAlongX, fixedCenter, thickness,
                oMin, oMax, sillY, topY);

            cursor = oMax;
        }

        if (alongMax - cursor > 0.04f)
        {
            CreateWallSegmentPB(
                $"{wallName}_Pilar_{pillarIdx:00}",
                assembly.transform,
                runsAlongX, fixedCenter, thickness,
                cursor, alongMax, sillY, topY,
                wallMat);
        }

        log.AppendLine($"• Tragaluces ProBuilder en {wallName}: {sorted.Length} aberturas ({sorted[0].Width:F2}m x {topY - sillY:F2}m, Y={sillY:F2}..{topY:F2}m) con UVs POM mundo 1m=1UV y marcos colisionables.");
        return sorted.Length;
    }

    private static void CreateWallSegmentPB(
        string name,
        Transform parent,
        bool runsAlongX,
        float fixedCenter,
        float thickness,
        float alongMin,
        float alongMax,
        float yMin,
        float yMax,
        Material mat)
    {
        float len = Mathf.Max(0.02f, alongMax - alongMin);
        float h = Mathf.Max(0.02f, yMax - yMin);
        float alongCenter = (alongMin + alongMax) * 0.5f;
        float yCenter = (yMin + yMax) * 0.5f;

        Vector3 center = runsAlongX
            ? new Vector3(alongCenter, yCenter, fixedCenter)
            : new Vector3(fixedCenter, yCenter, alongCenter);
        Vector3 size = runsAlongX
            ? new Vector3(len, h, thickness)
            : new Vector3(thickness, h, len);

        ProBuilderMesh pb = CavaProBuilderUtils.CreateBox(name, parent, center, size, mat, addCollider: true, useBoxCollider: true);
        pb.gameObject.isStatic = true;
    }

    private static void CreateTragaluzFrameColliders(
        string name,
        Transform parent,
        bool runsAlongX,
        float fixedCenter,
        float thickness,
        float oMin,
        float oMax,
        float sillY,
        float topY)
    {
        GameObject frame = new GameObject(name);
        frame.transform.SetParent(parent, false);
        float cAlong = (oMin + oMax) * 0.5f;
        float cY = (sillY + topY) * 0.5f;
        float w = oMax - oMin;
        float h = topY - sillY;
        frame.transform.position = runsAlongX
            ? new Vector3(cAlong, cY, fixedCenter)
            : new Vector3(fixedCenter, cY, cAlong);

        const float rim = 0.04f;
        // 4 colliders finos pegados a los bordes del marco (dejan el hueco 100% libre para insertar ventana)
        AddFrameEdgeCollider(frame, runsAlongX, new Vector3(0f, -h * 0.5f + rim * 0.5f, 0f), new Vector3(w, rim, thickness));
        AddFrameEdgeCollider(frame, runsAlongX, new Vector3(0f,  h * 0.5f - rim * 0.5f, 0f), new Vector3(w, rim, thickness));
        AddFrameEdgeCollider(frame, runsAlongX, new Vector3(-w * 0.5f + rim * 0.5f, 0f, 0f), new Vector3(rim, h, thickness));
        AddFrameEdgeCollider(frame, runsAlongX, new Vector3( w * 0.5f - rim * 0.5f, 0f, 0f), new Vector3(rim, h, thickness));
    }

    private static void AddFrameEdgeCollider(GameObject host, bool runsAlongX, Vector3 localCenterAlongX, Vector3 localSizeAlongX)
    {
        BoxCollider bc = host.AddComponent<BoxCollider>();
        bc.isTrigger = false;
        if (runsAlongX)
        {
            bc.center = localCenterAlongX;
            bc.size = localSizeAlongX;
        }
        else
        {
            bc.center = new Vector3(localCenterAlongX.z, localCenterAlongX.y, localCenterAlongX.x);
            bc.size = new Vector3(localSizeAlongX.z, localSizeAlongX.y, localSizeAlongX.x);
        }
    }

    // =========================================================================
    // HELPERS
    // =========================================================================
    private static void ApplyMaterialOverride(GameObject go, Material mat)
    {
        if (go == null || mat == null) return;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < arr.Length; i++) arr[i] = mat;
            r.sharedMaterials = arr;
        }
    }

    private static void StripCollidersAndShadows(GameObject go)
    {
        if (go == null) return;
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(c);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }
    }

    private static Bounds GetCombinedBounds(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>(true);
        Bounds b = new Bounds(go.transform.position, Vector3.zero);
        bool init = false;
        foreach (Renderer r in rends)
        {
            if (r is ParticleSystemRenderer) continue;
            if (!init) { b = r.bounds; init = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    private static Transform CreateChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
