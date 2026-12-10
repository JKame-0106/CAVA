using System;
using System.Collections.Generic;
using System.Text;
using CavaDiorama.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Herramienta de Set-Dressing Ambiental (Terror / Escena de Crimen) para la Cava de Vinos.
/// Crea prefabs limpios de sangre y telarañas a partir de los modelos del usuario y decora DIORAMS.unity
/// bajo un único objeto raíz limpio 'Decoracion_Terror_Props', respetando el Transform actual de Diorama_Cava
/// y protegiendo al 100% todos los muros, suelos, techos, luces, arcos, entorno exterior y props existentes.
/// </summary>
public static class CavaTerrorSetDressingTool
{
    public const string DecorRootName = "Decoracion_Terror_Props";
    private const string DioramaRootName = "Diorama_Cava";

    // Assets fuente del usuario
    private const string BarrilPrefabPath = "Assets/_ProyectoCava/Prefabs/PF_barril.prefab";
    private const string CajaRealPrefabPath = "Assets/_ProyectoCava/Prefabs/PF_CajaVino_EscalaReal.prefab";
    private const string BotellaPrefabPath = "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_BotellaVino.prefab";
    private const string EstanteDG2Path = "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_DG2_MisBotellas.prefab";
    private const string EstanteHRZPath = "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_HRZ_Apilado_MisBotellas.prefab";
    private const string EstanteVRTPath = "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_VRT_MisBotellas.prefab";
    private const string SangreFbxPath = "Assets/_ProyectoCava/Modelos/blood-spattered/source/sangre.fbx";
    private const string SangreTexPath = "Assets/_ProyectoCava/Modelos/blood-spattered/textures/sangreColor1.jpeg";
    private const string CobwebFbxPath = "Assets/_ProyectoCava/Modelos/webs/source/Cobweb.fbx";
    private const string CobwebTexFolder = "Assets/_ProyectoCava/Modelos/webs/textures";

    // Salida de materiales y prefabs nuevos de terror
    private const string TerrorMatsFolder = "Assets/_ProyectoCava/Materiales/Terror";
    private const string TerrorPrefabsFolder = "Assets/_ProyectoCava/Prefabs/Terror";

    [MenuItem("Tools/Cava de Vinos/Aplicar Set-Dressing Terror (Escena de Crimen)", false, 26)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyTerrorSetDressingOnDiorams()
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
            Debug.LogError("[CavaTerror] Excepción fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = FindRootByName(scene, DioramaRootName);
        if (dioramaGo == null)
        {
            Debug.LogError("[CavaTerror] No se encontró 'Diorama_Cava' en la escena activa.");
            return false;
        }

        Transform diorama = dioramaGo.transform;
        EnsureFolder(TerrorMatsFolder);
        EnsureFolder(TerrorPrefabsFolder);

        // 1. Preparar materiales y prefabs limpios de Sangre, Telarañas y Placeholder blanco
        Material matSangre = CreateOrLoadBloodMaterial();
        Material matWhitePlaceholder = CreateOrLoadWhitePlaceholderMaterial();
        GameObject pfSangreCharco = BuildNormalizedBloodPrefab(matSangre);
        var cobwebPrefabs = BuildCobwebPrefabs();

        GameObject pfBarril = AssetDatabase.LoadAssetAtPath<GameObject>(BarrilPrefabPath);
        GameObject pfCaja = AssetDatabase.LoadAssetAtPath<GameObject>(CajaRealPrefabPath);
        GameObject pfBotella = AssetDatabase.LoadAssetAtPath<GameObject>(BotellaPrefabPath);
        GameObject pfEstanteDG2 = AssetDatabase.LoadAssetAtPath<GameObject>(EstanteDG2Path);
        GameObject pfEstanteHRZ = AssetDatabase.LoadAssetAtPath<GameObject>(EstanteHRZPath);
        GameObject pfEstanteVRT = AssetDatabase.LoadAssetAtPath<GameObject>(EstanteVRTPath);

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Set-Dressing Terror Cava de Vinos");

        // Reemplazar únicamente el contenedor limpio Decoracion_Terror_Props si ya existía (NUNCA toca nada más!)
        GameObject existingDecor = FindRootByName(scene, DecorRootName);
        if (existingDecor != null)
            Undo.DestroyObjectImmediate(existingDecor);

        GameObject decorRoot = new GameObject(DecorRootName);
        Undo.RegisterCreatedObjectUndo(decorRoot, "Crear " + DecorRootName);
        decorRoot.transform.position = Vector3.zero;
        decorRoot.transform.rotation = Quaternion.identity;
        decorRoot.transform.localScale = Vector3.one;

        Transform grpVineras = CreateChild(decorRoot.transform, "01_Vineras_Pasillo");
        Transform grpBarrilesCajas = CreateChild(decorRoot.transform, "02_Barriles_y_Cajas");
        Transform grpPlaceholders = CreateChild(decorRoot.transform, "03_Placeholders_Cajas_Blancas");
        Transform grpSangre = CreateChild(decorRoot.transform, "04_Sangre_Escena_Crimen");
        Transform grpTelaranas = CreateChild(decorRoot.transform, "05_Telaranas");

        // 2. Colocar vineras dentro de los 3 arcos murales libres del Pasillo de Vinos (PF_Arco (3), (4), (5) en Muro_Pasillo_E X_local=17.17)
        int vinerasCount = PopulatePasilloWallArches(grpVineras, diorama, pfEstanteDG2, pfEstanteHRZ, pfEstanteVRT, pfCaja);

        // 3. Colocar clusters orgánicos de barriles, cajas de vino y botellas caídas (respetando zona central del cadáver y props existentes)
        int barrelsCratesCount = PopulateBarrelsAndCrates(grpBarrilesCajas, diorama, pfBarril, pfCaja, pfBotella);

        // 4. Colocar cubos blancos simples como placeholders para las cajas faltantes del compañero
        int placeholdersCount = PopulateWhiteCratePlaceholders(grpPlaceholders, diorama, matWhitePlaceholder);

        // 5. Colocar rastro de sangre coherente (escalera + muro + camino + gran charco central reservado para el cadáver)
        int bloodCount = PopulateMurderBloodStorytelling(grpSangre, diorama, pfSangreCharco);

        // 6. Colocar telarañas en barandales/balaustres de escalera, esquinas superiores, arcos, vineras y barriles
        int webCount = PopulateCobwebs(grpTelaranas, diorama, cobwebPrefabs);

        // 7. Validar paso libre en los 5 arcos interiores y zona central despejada para el cadáver
        Physics.SyncTransforms();
        bool validationOk = ValidateHorrorPass(diorama, grpBarrilesCajas, grpPlaceholders, out string valMsg);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        var sb = new StringBuilder();
        sb.AppendLine("=== SET-DRESSING DE TERROR COMPLETADO (Decoracion_Terror_Props) ===");
        sb.AppendLine($"• 01_Vineras_Pasillo (en 3 arcos murales del Pasillo de Vinos): {vinerasCount} estantes/cajas");
        sb.AppendLine($"• 02_Barriles_y_Cajas (almacenamiento orgánico + botellas caídas): {barrelsCratesCount} props");
        sb.AppendLine($"• 03_Placeholders_Cajas_Blancas (cajas faltantes): {placeholdersCount} cubos blancos");
        sb.AppendLine($"• 04_Sangre_Escena_Crimen (escalera, muro, rastro + Marcador_Charco_Sangre_Cadaver): {bloodCount} manchas");
        sb.AppendLine($"• 05_Telaranas (barandales/balaustres, esquinas, arcos, vineras y barriles): {webCount} telarañas");
        sb.AppendLine($"• Validación de pasos libres y zona central reservada del cadáver: {valMsg}");

        if (validationOk) Debug.Log(sb.ToString());
        else Debug.LogError(sb.ToString());

        if (interactive)
            EditorUtility.DisplayDialog("Cava de Vinos — Set-Dressing de Terror", sb.ToString(), "Aceptar");

        return validationOk;
    }

    // =========================================================================
    // A. CREACIÓN DE MATERIALES Y PREFABS REUTILIZABLES (SANGRE, TELARAÑAS, WHITE)
    // =========================================================================
    private static Material CreateOrLoadBloodMaterial()
    {
        string path = $"{TerrorMatsFolder}/M_Sangre_Crimen.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader std = Shader.Find("Standard");
            mat = new Material(std != null ? std : Shader.Find("Diffuse"));
            AssetDatabase.CreateAsset(mat, path);
        }

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(SangreTexPath);
        if (mat.HasProperty("_MainTex") && tex != null) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.42f, 0.03f, 0.03f, 1f)); // rojo sangre oscuro coagulado
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.05f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.80f); // aspecto húmedo bajo faroles
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material CreateOrLoadWhitePlaceholderMaterial()
    {
        string path = $"{TerrorMatsFolder}/M_Placeholder_Caja_Blanca.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            Shader std = Shader.Find("Standard");
            mat = new Material(std != null ? std : Shader.Find("Diffuse"));
            AssetDatabase.CreateAsset(mat, path);
        }
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.95f, 0.95f, 0.95f, 1f));
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.15f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>
    /// Normaliza sangre.fbx (originalmente ~13.5 x 1.09 x 16.1 m) a un prefab limpio de 1.0 x 0.015 x 1.0 m
    /// centrado en (0,0,0), con material húmedo oscuro y sin proyectar sombras artificiales.
    /// </summary>
    private static GameObject BuildNormalizedBloodPrefab(Material matSangre)
    {
        string outPath = $"{TerrorPrefabsFolder}/PF_Sangre_Charco.prefab";
        GameObject src = AssetDatabase.LoadAssetAtPath<GameObject>(SangreFbxPath);
        if (src == null) return null;

        GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(src);
        MeshFilter srcMf = temp.GetComponentInChildren<MeshFilter>(true);
        MeshRenderer srcMr = temp.GetComponentInChildren<MeshRenderer>(true);
        Bounds rawB = srcMr.bounds;

        GameObject root = new GameObject("PF_Sangre_Charco");
        GameObject child = new GameObject("Malla_Sangre");
        child.transform.SetParent(root.transform, false);

        MeshFilter mf = child.AddComponent<MeshFilter>();
        mf.sharedMesh = srcMf.sharedMesh;
        MeshRenderer mr = child.AddComponent<MeshRenderer>();
        mr.sharedMaterial = matSangre;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = true;

        float sx = 1.0f / Mathf.Max(0.01f, rawB.size.x);
        float sy = 0.014f / Mathf.Max(0.01f, rawB.size.y);
        float sz = 1.0f / Mathf.Max(0.01f, rawB.size.z);
        child.transform.localScale = new Vector3(sx, sy, sz);

        Bounds scaledB = mr.bounds;
        child.transform.localPosition = new Vector3(-scaledB.center.x, -scaledB.min.y, -scaledB.center.z);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        UnityEngine.Object.DestroyImmediate(temp);
        return saved;
    }

    private struct CobwebPrefabSet
    {
        public GameObject CornerCurved;  // Web1 (esquina / arco curvo)
        public GameObject HangingArc;    // Web2 (colgante en arco / viga)
        public GameObject DrapedSurface; // Web3 (drapeada sobre barriles / estantes)
        public GameObject FlatBaluster;  // Web4 (plana para barandales / barrotes)
        public GameObject SlantedCorner; // Web6 (esquina inclinada)
    }

    private static CobwebPrefabSet BuildCobwebPrefabs()
    {
        var set = new CobwebPrefabSet();
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(CobwebFbxPath);
        if (fbx == null) return set;

        Material matWeb1 = CreateOrLoadCobwebMaterial("M_Telarana_01", "Cobweb4.png");
        Material matWeb2 = CreateOrLoadCobwebMaterial("M_Telarana_02", "Cobweb5.png");
        Material matWeb3 = CreateOrLoadCobwebMaterial("M_Telarana_03", "WebbedSurface.png");
        Material matWeb4 = CreateOrLoadCobwebMaterial("M_Telarana_04", "Cobweb6.png");
        Material matWeb6 = CreateOrLoadCobwebMaterial("M_Telarana_05", "Cobweb7.png");

        GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        temp.transform.position = Vector3.zero;
        temp.transform.rotation = Quaternion.identity;
        temp.transform.localScale = Vector3.one;

        set.CornerCurved  = ExtractCobwebSubmeshPrefab(temp, "Web1", "PF_Telarana_Esquina",  matWeb1);
        set.HangingArc    = ExtractCobwebSubmeshPrefab(temp, "Web2", "PF_Telarana_Colgante", matWeb2);
        set.DrapedSurface = ExtractCobwebSubmeshPrefab(temp, "Web3", "PF_Telarana_Drapeada", matWeb3);
        set.FlatBaluster  = ExtractCobwebSubmeshPrefab(temp, "Web4", "PF_Telarana_Barandal", matWeb4);
        set.SlantedCorner = ExtractCobwebSubmeshPrefab(temp, "Web6", "PF_Telarana_Rincon",   matWeb6);

        UnityEngine.Object.DestroyImmediate(temp);
        return set;
    }

    private static GameObject ExtractCobwebSubmeshPrefab(GameObject fbxInst, string childName, string prefabName, Material mat)
    {
        Transform srcTr = fbxInst.transform.Find(childName);
        if (srcTr == null) return null;

        MeshFilter srcMf = srcTr.GetComponent<MeshFilter>();
        MeshRenderer srcMr = srcTr.GetComponent<MeshRenderer>();
        if (srcMf == null || srcMf.sharedMesh == null) return null;

        GameObject root = new GameObject(prefabName);
        GameObject meshGo = new GameObject("Malla_" + childName);
        meshGo.transform.SetParent(root.transform, false);
        meshGo.transform.position = srcTr.position;
        meshGo.transform.rotation = srcTr.rotation;
        meshGo.transform.localScale = srcTr.lossyScale;

        MeshFilter mf = meshGo.AddComponent<MeshFilter>();
        mf.sharedMesh = srcMf.sharedMesh;
        MeshRenderer mr = meshGo.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // Centrar pivote en el centro geométrico y normalizar ancho X/Z a ~1.0 m (original mide 2.0 m)
        Bounds b = mr.bounds;
        meshGo.transform.position -= b.center;
        float normScale = 1.0f / Mathf.Max(0.01f, Mathf.Max(b.size.x, b.size.z));
        meshGo.transform.localScale *= normScale;
        meshGo.transform.localPosition *= normScale;

        string outPath = $"{TerrorPrefabsFolder}/{prefabName}.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    private static Material CreateOrLoadCobwebMaterial(string matName, string pngName)
    {
        string texPath = $"{CobwebTexFolder}/{pngName}";
        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        bool hasAlpha = true;

        if (tex != null)
        {
            TextureImporter ti = AssetImporter.GetAtPath(texPath) as TextureImporter;
            if (ti != null)
            {
                hasAlpha = ti.DoesSourceTextureHaveAlpha();
                if (hasAlpha && !ti.alphaIsTransparency)
                {
                    ti.alphaIsTransparency = true;
                    ti.SaveAndReimport();
                    tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                }
            }
        }

        string matPath = $"{TerrorMatsFolder}/{matName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        Shader shader = hasAlpha
            ? Shader.Find("Particles/Standard Unlit")
            : Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null) shader = Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        else
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_MainTex") && tex != null) mat.SetTexture("_MainTex", tex);

        if (hasAlpha)
        {
            // Transparente limpio (Fade) + doble cara (Cull Off) para que se vea desde ambos lados del barandal/arco
            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Cull Off (Two-Sided!)
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;
            Color webCol = new Color(0.84f, 0.84f, 0.80f, 0.62f);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", webCol);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", webCol);
        }
        else
        {
            // Aditivo si la textura es blanco sobre negro
            Color webCol = new Color(0.65f, 0.65f, 0.62f, 0.55f);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", webCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", webCol);
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    // =========================================================================
    // 1. VINERAS EN LOS 3 ARCOS MURALES LIBRES DEL PASILLO DE VINOS
    // =========================================================================
    private static int PopulatePasilloWallArches(
        Transform parent,
        Transform diorama,
        GameObject pfDG2,
        GameObject pfHRZ,
        GameObject pfVRT,
        GameObject pfCaja)
    {
        int count = 0;
        // Los 3 arcos murales del muro este del Pasillo (PF_Arco (3), (4), (5)) están en X_local ≈ 17.17, Z_local = 5.36, 7.91, 10.45
        // Cada arco tiene hueco interior de ~2.0 m de ancho en Z; los estantes miden 0.53 m de ancho en Z y 0.37 m de fondo en X!
        // Ponemos los estantes contra la cara interior de Muro_Pasillo_E (X_local = 17.325 -> centro estante en X_local = 17.10, mirando hacia -X local = yaw 180°)
        float[] archZs = { 5.36f, 7.91f, 10.45f };
        float shelfX = 17.08f;

        for (int a = 0; a < archZs.Length; a++)
        {
            float cz = archZs[a];
            float[] zSlots = { cz - 0.56f, cz, cz + 0.56f };

            // Base de cajas de vino debajo de cada arco (en el suelo Y=0)
            if (pfCaja != null)
            {
                PlacePrefabLocal(pfCaja, $"Caja_BajoArco_Pasillo_{a + 1}_A", parent, diorama, new Vector3(17.05f, 0.0f, cz - 0.45f), 90f, Vector3.one, snapBottom: true);
                PlacePrefabLocal(pfCaja, $"Caja_BajoArco_Pasillo_{a + 1}_B", parent, diorama, new Vector3(17.05f, 0.0f, cz + 0.45f), 90f, Vector3.one, snapBottom: true);
                count += 2;
            }

            // 3 niveles de estantes con botellas (Y_local = 0.55, 1.05, 1.55 m) encajados dentro del arco
            float[] levelsY = { 0.55f, 1.05f, 1.55f };
            for (int lv = 0; lv < levelsY.Length; lv++)
            {
                GameObject chosen = (lv == 0) ? pfHRZ : (lv == 1 ? pfDG2 : pfVRT);
                if (chosen == null) continue;

                for (int s = 0; s < zSlots.Length; s++)
                {
                    // Dejar un hueco ocasional para que se vea orgánico/saqueado
                    if (a == 1 && lv == 2 && s == 1) continue;

                    PlacePrefabLocal(
                        chosen,
                        $"Vinera_Pasillo_A{a + 1}_N{lv + 1}_{s + 1}",
                        parent,
                        diorama,
                        new Vector3(shelfX, levelsY[lv], zSlots[s]),
                        localYawDeg: 180f, // botellas mirando hacia el pasillo (-X local)
                        localScale: Vector3.one,
                        snapBottom: true);
                    count++;
                }
            }
        }

        return count;
    }

    // =========================================================================
    // 2. CLUSTERS ORGÁNICOS DE BARRILES, CAJAS DE VINO Y BOTELLAS CAÍDAS
    // =========================================================================
    private static int PopulateBarrelsAndCrates(
        Transform parent,
        Transform diorama,
        GameObject pfBarril,
        GameObject pfCaja,
        GameObject pfBotella)
    {
        int count = 0;

        // A. Barriles (PF_barril nativo viene acostado en Z; rotX=-90° lo pone parado vertical!)
        if (pfBarril != null)
        {
            var barrelSpecs = new (string name, Vector3 localPos, Vector3 localEuler)[]
            {
                // Junto a la base de la escalera (esquina noreste del Salón X=10.8..11.4, Z=6.8..7.5 — igual que la referencia!)
                ("Barril_BaseEscalera_01", new Vector3(11.15f, 0.0f, 7.35f), new Vector3(-90f,  15f, 0f)),
                ("Barril_BaseEscalera_02", new Vector3(10.35f, 0.0f, 7.40f), new Vector3(-90f, -25f, 0f)),
                ("Barril_BaseEscalera_Volcado", new Vector3(10.85f, 0.0f, 6.45f), new Vector3(0f, 38f, 0f)), // barril tumbado junto al rastro!

                // Alcoba / costado oeste de la escalera en el Salón Norte (X=1.2..3.6, Z=7.2)
                ("Barril_SalonNorte_01",   new Vector3(1.65f, 0.0f, 7.30f),  new Vector3(-90f,  10f, 0f)),
                ("Barril_SalonNorte_02",   new Vector3(2.45f, 0.0f, 7.35f),  new Vector3(-90f, -40f, 0f)),
                ("Barril_SalonNorte_03",   new Vector3(3.25f, 0.0f, 7.30f),  new Vector3(-90f,  55f, 0f)),
                ("Barril_SalonNorte_Acost",new Vector3(2.05f, 0.95f, 7.32f), new Vector3(  0f,  90f, 0f)), // barril apilado encima

                // Fondo norte del Pasillo de Vinos (X=12.8..15.6, Z=12.1)
                ("Barril_PasilloNorte_01", new Vector3(12.85f, 0.0f, 12.20f), new Vector3(-90f,  20f, 0f)),
                ("Barril_PasilloNorte_02", new Vector3(13.65f, 0.0f, 12.25f), new Vector3(-90f, -15f, 0f)),
                ("Barril_PasilloNorte_03", new Vector3(14.45f, 0.0f, 12.18f), new Vector3(-90f,  75f, 0f)),
                ("Barril_PasilloNorte_04", new Vector3(13.25f, 0.95f, 12.22f),new Vector3(  0f,  90f, 0f)),

                // Anexo ampliado (esquina noroeste X=-0.9..-0.2, Z=-1.0..-2.5)
                ("Barril_Anexo_01",        new Vector3(-0.85f, 0.0f, -0.85f), new Vector3(-90f,  30f, 0f)),
                ("Barril_Anexo_02",        new Vector3(-0.85f, 0.0f, -1.68f), new Vector3(-90f, -10f, 0f)),
                ("Barril_Anexo_03",        new Vector3( 4.25f, 0.0f, -4.30f), new Vector3(-90f,  45f, 0f)),
                ("Barril_Anexo_04",        new Vector3( 3.45f, 0.0f, -4.35f), new Vector3(-90f, -60f, 0f)),

                // Oficina ampliada (esquina suroeste X=12.7..13.5, Z=-1.9)
                ("Barril_Oficina_01",      new Vector3(12.80f, 0.0f, -1.90f), new Vector3(-90f,  25f, 0f)),
                ("Barril_Oficina_02",      new Vector3(13.60f, 0.0f, -1.95f), new Vector3(-90f, -35f, 0f)),

                // Sala de Cata ampliada (esquina sureste X=10.2, Z=-5.3 — lejos de los barriles del usuario en Z=-3.5)
                ("Barril_SalaCata_01",     new Vector3(10.25f, 0.0f, -5.30f), new Vector3(-90f,  15f, 0f)),
                ("Barril_SalaCata_02",     new Vector3( 9.45f, 0.0f, -5.35f), new Vector3(-90f, -50f, 0f))
            };

            foreach (var b in barrelSpecs)
            {
                PlacePrefabLocalEuler(pfBarril, b.name, parent, diorama, b.localPos, b.localEuler, Vector3.one, snapBottomToY: true);
                count++;
            }
        }

        // B. Cajas de vino reales (PF_CajaVino_EscalaReal) agrupadas en esquinas/depósitos
        if (pfCaja != null)
        {
            var crateSpecs = new (string name, Vector3 localPos, float yaw)[]
            {
                ("CajaVino_SalonNorte_01",   new Vector3(4.25f, 0.0f, 7.35f),   8f),
                ("CajaVino_SalonNorte_02",   new Vector3(4.28f, 0.34f, 7.34f), -12f), // apilada encima
                ("CajaVino_Anexo_01",        new Vector3(4.20f, 0.0f, -3.40f), 85f),
                ("CajaVino_Anexo_02",        new Vector3(4.22f, 0.34f, -3.38f), 96f),
                ("CajaVino_PasilloNorte_01", new Vector3(15.40f, 0.0f, 12.25f), -6f),
                ("CajaVino_PasilloNorte_02", new Vector3(15.42f, 0.34f, 12.24f), 11f),
                ("CajaVino_Oficina_01",      new Vector3(14.50f, 0.0f, -1.95f), 5f),
                ("CajaVino_SalaCata_01",     new Vector3(10.25f, 0.0f, -4.40f), 88f)
            };

            foreach (var c in crateSpecs)
            {
                PlacePrefabLocal(pfCaja, c.name, parent, diorama, c.localPos, c.yaw, Vector3.one, snapBottom: true);
                count++;
            }
        }

        // C. Botellas sueltas caídas en el suelo (detalle narrativo de forcejeo junto a la escalera y escena central)
        if (pfBotella != null)
        {
            var bottleSpecs = new (string name, Vector3 localPos, Vector3 localEuler)[]
            {
                ("Botella_Caida_Escalera_01", new Vector3(9.65f, 0.0f, 7.45f), new Vector3(90f,  35f, 0f)),
                ("Botella_Caida_Escalera_02", new Vector3(8.15f, 0.0f, 6.85f), new Vector3(90f, 125f, 0f)),
                ("Botella_Caida_Crimen_01",   new Vector3(8.95f, 0.0f, 4.10f), new Vector3(90f, -48f, 0f))
            };

            foreach (var bt in bottleSpecs)
            {
                PlacePrefabLocalEuler(pfBotella, bt.name, parent, diorama, bt.localPos, bt.localEuler, Vector3.one, snapBottomToY: true);
                count++;
            }
        }

        return count;
    }

    // =========================================================================
    // 3. PLACEHOLDERS BLANCOS PARA CAJAS FALTANTES DEL COMPAÑERO
    // =========================================================================
    private static int PopulateWhiteCratePlaceholders(Transform parent, Transform diorama, Material whiteMat)
    {
        // Cubos blancos simples (~0.56 x 0.44 x 0.44 m) en los huecos de depósito pendientes, nunca tapando pasillos ni el centro
        var spots = new (Vector3 localBasePos, Vector3 size, float yaw)[]
        {
            // Anexo ampliado (esquina sur-oeste)
            (new Vector3(-0.75f, 0.00f, -4.25f), new Vector3(0.58f, 0.46f, 0.46f),  6f),
            (new Vector3(-0.10f, 0.00f, -4.28f), new Vector3(0.56f, 0.44f, 0.46f), -4f),
            (new Vector3(-0.72f, 0.46f, -4.24f), new Vector3(0.52f, 0.42f, 0.42f), 14f), // apilada
            (new Vector3( 0.65f, 0.00f, -4.30f), new Vector3(0.58f, 0.46f, 0.46f),  3f),

            // Sala de Cata ampliada (esquina sur-oeste, lejos de barriles del usuario)
            (new Vector3( 7.05f, 0.00f, -5.30f), new Vector3(0.58f, 0.46f, 0.46f), -8f),
            (new Vector3( 7.72f, 0.00f, -5.32f), new Vector3(0.56f, 0.44f, 0.46f),  5f),
            (new Vector3( 7.08f, 0.46f, -5.29f), new Vector3(0.50f, 0.40f, 0.40f), 12f),

            // Oficina ampliada (esquina sur-este)
            (new Vector3(18.25f, 0.00f, -1.95f), new Vector3(0.58f, 0.46f, 0.46f), -5f),
            (new Vector3(18.25f, 0.00f, -1.32f), new Vector3(0.56f, 0.44f, 0.46f),  9f),

            // Pasillo de Vinos (fondo norte-oeste libre junto a Muro_Pasillo_O)
            (new Vector3(12.70f, 0.00f, 10.75f), new Vector3(0.54f, 0.44f, 0.46f),  4f),
            (new Vector3(12.72f, 0.00f, 11.38f), new Vector3(0.54f, 0.44f, 0.46f), -7f),

            // Salón Principal (junto al muro norte-centro, sin bloquear la escalera)
            (new Vector3( 4.95f, 0.00f,  7.38f), new Vector3(0.56f, 0.44f, 0.46f),  6f)
        };

        for (int i = 0; i < spots.Length; i++)
        {
            var sp = spots[i];
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = $"Placeholder_Caja_Faltante_{i + 1:00}";
            cube.transform.SetParent(parent, false);
            cube.transform.position = diorama.TransformPoint(sp.localBasePos + new Vector3(0f, sp.size.y * 0.5f, 0f));
            cube.transform.rotation = diorama.rotation * Quaternion.Euler(0f, sp.yaw, 0f);
            cube.transform.localScale = sp.size;

            MeshRenderer mr = cube.GetComponent<MeshRenderer>();
            if (mr != null && whiteMat != null)
                mr.sharedMaterial = whiteMat;
        }

        return spots.Length;
    }

    // =========================================================================
    // 4. RASTRO DE SANGRE COHERENTE + MARCADOR CENTRAL RESERVADO PARA EL CADÁVER
    // =========================================================================
    private static int PopulateMurderBloodStorytelling(Transform parent, Transform diorama, GameObject pfSangre)
    {
        if (pfSangre == null) return 0;
        int count = 0;

        // A. Rastro descendiendo por los escalones de la escalera (Escalera X=7.8..9.8, Z=8.0..11.6, 12 peldaños rise=0.20, tread=0.30)
        //    Escalon_k (1..12): Z_center = 8.0 + (k - 0.5)*0.30, topY = k * 0.20
        var stairDrops = new (string name, int stepNum, float offsetX, float scaleXZ, float yaw)[]
        {
            ("Sangre_Escalon_10", 10,  0.30f, 0.28f,  25f),
            ("Sangre_Escalon_08",  8,  0.15f, 0.34f, 110f),
            ("Sangre_Escalon_06",  6,  0.22f, 0.42f, -40f),
            ("Sangre_Escalon_04",  4, -0.08f, 0.36f,  75f),
            ("Sangre_Escalon_02",  2,  0.10f, 0.44f, 165f),
            ("Sangre_Escalon_01",  1, -0.15f, 0.48f, -15f)
        };

        foreach (var sd in stairDrops)
        {
            float zStep = 8.0f + (sd.stepNum - 0.5f) * 0.30f;
            float yStep = sd.stepNum * 0.20f + 0.008f; // +8 mm sobre la huella -> 0 Z-fighting!
            PlaceBloodLocal(pfSangre, sd.name, parent, diorama,
                new Vector3(8.80f + sd.offsetX, yStep, zStep),
                new Vector3(0f, sd.yaw, 0f),
                new Vector3(sd.scaleXZ, 1.0f, Mathf.Min(0.28f, sd.scaleXZ * 0.72f))); // cabe exacto dentro de la huella de 0.30 m
            count++;
        }

        // B. 2 salpicaduras/arrastres verticales en el muro lateral derecho de la escalera (Escalera_E cara interior X_local = 10.325)
        PlaceBloodLocal(pfSangre, "Sangre_Muro_Escalera_01", parent, diorama,
            new Vector3(10.305f, 2.15f, 10.55f),
            new Vector3(0f, 0f, 90f),
            new Vector3(0.55f, 1.0f, 0.70f));
        PlaceBloodLocal(pfSangre, "Sangre_Muro_Escalera_02", parent, diorama,
            new Vector3(10.305f, 1.25f, 9.20f),
            new Vector3(0f, 0f, 90f),
            new Vector3(0.45f, 1.0f, 0.62f));
        count += 2;

        // C. Sendero de sangre desde la base de la escalera hasta la zona media del Salón Principal
        var trailSpots = new (string name, Vector3 localPos, Vector3 scale, float yaw)[]
        {
            ("Sangre_Rastro_01_BaseEscalera", new Vector3(8.75f, 0.008f, 7.45f), new Vector3(0.75f, 1.0f, 0.62f),  35f),
            ("Sangre_Rastro_02_Arrastre",     new Vector3(8.35f, 0.008f, 6.25f), new Vector3(0.58f, 1.0f, 0.85f),  18f),
            ("Sangre_Rastro_03_Arrastre",     new Vector3(7.90f, 0.008f, 5.10f), new Vector3(0.65f, 1.0f, 0.90f), -22f),
            ("Sangre_Rastro_04_Gotas",        new Vector3(7.55f, 0.008f, 4.35f), new Vector3(0.48f, 1.0f, 0.52f),  65f),
            // Indicio secundario hacia la Oficina (conecta con CrimeClue_Office)
            ("Sangre_Pista_Oficina",          new Vector3(11.45f, 0.008f, 1.65f), new Vector3(0.55f, 1.0f, 0.45f), 105f)
        };

        foreach (var ts in trailSpots)
        {
            PlaceBloodLocal(pfSangre, ts.name, parent, diorama, ts.localPos, new Vector3(0f, ts.yaw, 0f), ts.scale);
            count++;
        }

        // D. GRAN CHARCO CENTRAL RESERVADO PARA EL CADÁVER (zona media despejada del Salón Principal, sobre VictimPlaceholder)
        //    No se colocan barriles ni cajas aquí: solo este gran charco como marcador claro de dónde irá el cuerpo.
        PlaceBloodLocal(
            pfSangre,
            "Marcador_Charco_Sangre_Cadaver",
            parent,
            diorama,
            new Vector3(7.35f, 0.010f, 3.45f),
            new Vector3(0f, 22f, 0f),
            new Vector3(2.25f, 1.2f, 1.85f));
        count++;

        return count;
    }

    private static void PlaceBloodLocal(
        GameObject pfSangre,
        string name,
        Transform parent,
        Transform diorama,
        Vector3 localPos,
        Vector3 localEuler,
        Vector3 scale)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pfSangre, parent);
        inst.name = name;
        inst.transform.position = diorama.TransformPoint(localPos);
        inst.transform.rotation = diorama.rotation * Quaternion.Euler(localEuler);
        inst.transform.localScale = scale;
    }

    // =========================================================================
    // 5. TELARAÑAS (BARANDALES DE ESCALERA, ESQUINAS, ARCOS, VINERAS Y BARRILES)
    // =========================================================================
    private static int PopulateCobwebs(Transform parent, Transform diorama, CobwebPrefabSet webs)
    {
        if (webs.CornerCurved == null && webs.FlatBaluster == null) return 0;
        int count = 0;

        // A. Barandales y espacios entre los barrotes/balaustres de la escalera + bajo Arco_Almacen_BajoDescanso
        //    - Baranda horizontal del descanso: Z_local = 11.66, X = 5.68..7.72, Y = 2.40..3.40
        //    - Baranda inclinada lateral: X_local = 7.72, Z = 8.0..11.6, Y = 0.0..2.4 (+ altura baranda 0.5 m)
        var stairWebs = new (GameObject pf, string name, Vector3 localPos, Vector3 localEuler, Vector3 scale)[]
        {
            // Entre los barrotes horizontales del descanso superior (plano vertical en Z=11.66 -> rotX=90°)
            (webs.FlatBaluster, "Telarana_Barandal_Descanso_01", new Vector3(6.15f, 2.95f, 11.66f), new Vector3(90f,   0f, 0f), new Vector3(0.65f, 0.65f, 0.65f)),
            (webs.FlatBaluster, "Telarana_Barandal_Descanso_02", new Vector3(7.15f, 2.85f, 11.66f), new Vector3(90f, 180f, 0f), new Vector3(0.70f, 0.65f, 0.65f)),
            // Entre los postes de la baranda inclinada de la escalera (plano vertical en X=7.72 -> rotZ=90°)
            (webs.FlatBaluster, "Telarana_Barandal_Escalera_01", new Vector3(7.72f, 2.25f, 10.75f), new Vector3(0f, 0f, 90f), new Vector3(0.75f, 0.75f, 0.85f)),
            (webs.FlatBaluster, "Telarana_Barandal_Escalera_02", new Vector3(7.72f, 1.35f,  9.45f), new Vector3(0f, 0f, 90f), new Vector3(0.70f, 0.70f, 0.85f)),
            (webs.FlatBaluster, "Telarana_Barandal_Escalera_03", new Vector3(7.72f, 0.62f,  8.45f), new Vector3(0f, 0f, 90f), new Vector3(0.55f, 0.55f, 0.65f)),
            // Colgando bajo el arco del almacén bajo el descanso (como en la imagen de referencia!)
            (webs.HangingArc,   "Telarana_Arco_BajoDescanso_01", new Vector3(6.25f, 1.72f, 11.42f), new Vector3(90f,  15f, 0f), new Vector3(0.85f, 0.85f, 0.85f)),
            (webs.CornerCurved, "Telarana_Arco_BajoDescanso_02", new Vector3(7.15f, 1.65f, 11.45f), new Vector3(85f, -20f, 0f), new Vector3(0.75f, 0.75f, 0.75f))
        };

        foreach (var w in stairWebs)
        {
            if (PlaceWebLocal(w.pf, w.name, parent, diorama, w.localPos, w.localEuler, w.scale)) count++;
        }

        // B. Esquinas superiores muro-techo y vigas del techo (Y_local ≈ 4.7..5.3 m)
        var ceilingCornerWebs = new (GameObject pf, string name, Vector3 localPos, Vector3 localEuler, Vector3 scale)[]
        {
            (webs.CornerCurved,  "Telarana_Esquina_Salon_NO",    new Vector3( 0.70f, 4.95f,  7.30f), new Vector3( 25f,  45f, 0f), new Vector3(1.35f, 1.35f, 1.35f)),
            (webs.CornerCurved,  "Telarana_Esquina_Salon_SO",    new Vector3( 0.70f, 4.95f,  0.70f), new Vector3( 25f, 135f, 0f), new Vector3(1.25f, 1.25f, 1.25f)),
            (webs.HangingArc,    "Telarana_Viga_Salon_01",       new Vector3( 4.60f, 5.05f,  3.20f), new Vector3( 80f,   0f, 0f), new Vector3(1.40f, 1.20f, 1.20f)),
            (webs.HangingArc,    "Telarana_Viga_Salon_02",       new Vector3( 8.80f, 5.05f,  5.00f), new Vector3( 80f, 180f, 0f), new Vector3(1.30f, 1.15f, 1.15f)),
            (webs.CornerCurved,  "Telarana_Esquina_Escalera_NO", new Vector3( 6.15f, 4.95f, 12.95f), new Vector3( 20f,  45f, 0f), new Vector3(1.25f, 1.25f, 1.25f)),
            (webs.CornerCurved,  "Telarana_Esquina_Pasillo_NE",  new Vector3(16.75f, 4.90f, 12.30f), new Vector3( 25f, -45f, 0f), new Vector3(1.35f, 1.35f, 1.35f)),
            (webs.HangingArc,    "Telarana_ArcoFajon_Pasillo",   new Vector3(14.70f, 4.95f,  7.00f), new Vector3( 85f,   0f, 0f), new Vector3(1.45f, 1.20f, 1.20f)),
            (webs.CornerCurved,  "Telarana_Esquina_Oficina_SE",  new Vector3(18.25f, 4.95f, -1.85f), new Vector3( 25f, -135f,0f), new Vector3(1.30f, 1.30f, 1.30f)),
            (webs.CornerCurved,  "Telarana_Esquina_Cata_SO",     new Vector3( 7.05f, 4.95f, -5.35f), new Vector3( 25f, 135f, 0f), new Vector3(1.25f, 1.25f, 1.25f)),
            (webs.CornerCurved,  "Telarana_Esquina_Anexo_SO",    new Vector3(-0.85f, 4.95f, -4.35f), new Vector3( 25f, 135f, 0f), new Vector3(1.30f, 1.30f, 1.30f))
        };

        foreach (var w in ceilingCornerWebs)
        {
            if (PlaceWebLocal(w.pf, w.name, parent, diorama, w.localPos, w.localEuler, w.scale)) count++;
        }

        // C. Dentro/debajo de los arcos de piedra y sobre vineras/barriles
        var archAndPropWebs = new (GameObject pf, string name, Vector3 localPos, Vector3 localEuler, Vector3 scale)[]
        {
            // Arcos interiores de paso (parte superior interna del arco, dejando libre paso abajo!)
            (webs.SlantedCorner, "Telarana_Arco_Anexo",         new Vector3( 1.95f, 2.55f,  0.00f), new Vector3( 90f,   0f, 0f), new Vector3(0.75f, 0.75f, 0.75f)),
            (webs.SlantedCorner, "Telarana_Arco_Cata",          new Vector3( 9.55f, 2.55f,  0.00f), new Vector3( 90f, 180f, 0f), new Vector3(0.75f, 0.75f, 0.75f)),
            (webs.SlantedCorner, "Telarana_Arco_Oficina",       new Vector3(12.00f, 2.40f,  1.05f), new Vector3( 90f,  90f, 0f), new Vector3(0.70f, 0.70f, 0.70f)),
            (webs.SlantedCorner, "Telarana_Arco_Pasillo",       new Vector3(12.00f, 2.60f,  7.00f), new Vector3( 90f,  90f, 0f), new Vector3(0.85f, 0.85f, 0.85f)),
            (webs.SlantedCorner, "Telarana_Arco_OficPasillo",   new Vector3(13.30f, 2.25f,  3.00f), new Vector3( 90f,   0f, 0f), new Vector3(0.65f, 0.65f, 0.65f)),

            // Sobre vineras del Salón Oeste (respetando los estantes del usuario!) y Pasillo Este
            (webs.DrapedSurface, "Telarana_Vinera_SalonOeste_01", new Vector3( 0.55f, 2.25f,  1.50f), new Vector3( 15f,  90f, 0f), new Vector3(1.10f, 0.90f, 0.90f)),
            (webs.DrapedSurface, "Telarana_Vinera_SalonOeste_02", new Vector3( 0.55f, 2.25f,  6.55f), new Vector3( 15f,  90f, 0f), new Vector3(1.05f, 0.90f, 0.90f)),
            (webs.DrapedSurface, "Telarana_Vinera_Pasillo_01",    new Vector3(16.95f, 2.05f,  5.36f), new Vector3( 15f, -90f, 0f), new Vector3(1.15f, 0.90f, 0.90f)),
            (webs.DrapedSurface, "Telarana_Vinera_Pasillo_02",    new Vector3(16.95f, 2.05f, 10.45f), new Vector3( 15f, -90f, 0f), new Vector3(1.10f, 0.90f, 0.90f)),

            // Sobre clusters de barriles (Salón Norte, Pasillo Norte, Sala de Cata, Anexo)
            (webs.DrapedSurface, "Telarana_Barriles_SalonNorte",  new Vector3( 2.25f, 1.50f,  7.25f), new Vector3( 12f,   0f, 0f), new Vector3(1.30f, 1.00f, 1.10f)),
            (webs.DrapedSurface, "Telarana_Barriles_PasilloNorte",new Vector3(13.50f, 1.48f, 12.15f), new Vector3( 12f,   0f, 0f), new Vector3(1.30f, 1.00f, 1.10f)),
            (webs.DrapedSurface, "Telarana_Barriles_SalaCata",    new Vector3( 9.05f, 1.05f, -3.15f), new Vector3( 10f,  25f, 0f), new Vector3(1.20f, 0.95f, 1.10f)),
            (webs.DrapedSurface, "Telarana_Barriles_Anexo",       new Vector3(-0.75f, 1.02f, -1.25f), new Vector3( 10f,  90f, 0f), new Vector3(1.15f, 0.95f, 1.05f))
        };

        foreach (var w in archAndPropWebs)
        {
            if (PlaceWebLocal(w.pf, w.name, parent, diorama, w.localPos, w.localEuler, w.scale)) count++;
        }

        return count;
    }

    private static bool PlaceWebLocal(
        GameObject webPrefab,
        string name,
        Transform parent,
        Transform diorama,
        Vector3 localPos,
        Vector3 localEuler,
        Vector3 scale)
    {
        if (webPrefab == null) return false;
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(webPrefab, parent);
        inst.name = name;
        inst.transform.position = diorama.TransformPoint(localPos);
        inst.transform.rotation = diorama.rotation * Quaternion.Euler(localEuler);
        inst.transform.localScale = scale;
        return true;
    }

    // =========================================================================
    // VALIDACIÓN DE PASOS LIBRES Y ZONA CENTRAL DEL CADÁVER DESPEJADA
    // =========================================================================
    private static bool ValidateHorrorPass(Transform diorama, Transform grpBarrilesCajas, Transform grpPlaceholders, out string msg)
    {
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        int mask = ignoreLayer >= 0 ? ~(1 << ignoreLayer) : ~0;

        // 1. Verificar que los 5 arcos interiores siguen 100% libres para el Player (height=1.72, radius=0.32)
        var archCenters = new (string id, Vector3 localFoot)[]
        {
            ("Acceso_anexo",           new Vector3( 2.50f, 0.05f, 0.00f)),
            ("Acceso_cata",            new Vector3( 9.00f, 0.05f, 0.00f)),
            ("Acceso_oficina",         new Vector3(12.00f, 0.05f, 1.50f)),
            ("Acceso_pasillo",         new Vector3(12.00f, 0.05f, 6.25f)),
            ("Acceso_oficina_pasillo", new Vector3(13.75f, 0.05f, 3.00f))
        };

        var issues = new List<string>();
        foreach (var a in archCenters)
        {
            Vector3 p0 = diorama.TransformPoint(a.localFoot + Vector3.up * 0.34f);
            Vector3 p1 = diorama.TransformPoint(a.localFoot + Vector3.up * 1.38f);
            Collider[] hits = Physics.OverlapCapsule(p0, p1, 0.32f, mask, QueryTriggerInteraction.Ignore);
            foreach (Collider h in hits)
            {
                if (h == null || h.name.StartsWith("Suelo_", StringComparison.Ordinal)) continue;
                issues.Add($"Arco {a.id} obstruido por '{h.name}'");
            }
        }

        // 2. Verificar que la zona central reservada para el cadáver (local (7.35, 0, 3.45), radio 1.5 m) no tenga barriles ni cajas encima
        Vector3 corpseWorld = diorama.TransformPoint(new Vector3(7.35f, 0.5f, 3.45f));
        Transform[] checkGroups = { grpBarrilesCajas, grpPlaceholders };
        foreach (Transform grp in checkGroups)
        {
            for (int i = 0; i < grp.childCount; i++)
            {
                Transform child = grp.GetChild(i);
                if (child.name.StartsWith("Botella_Caida_", StringComparison.Ordinal)) continue;
                Vector3 diff = child.position - corpseWorld;
                diff.y = 0f;
                if (diff.magnitude < 1.50f)
                    issues.Add($"Prop '{child.name}' demasiado cerca del espacio reservado del cadáver ({diff.magnitude:F2} m)");
            }
        }

        if (issues.Count == 0)
        {
            msg = "APROBADA (5/5 arcos libres, zona central del cadáver 100% despejada)";
            return true;
        }
        msg = "OBSERVACIONES: " + string.Join(" | ", issues);
        return false;
    }

    // =========================================================================
    // UTILIDADES DE COLOCACIÓN EN ESPACIO LOCAL CON APOYO EXACTO EN SUPERFICIE
    // =========================================================================
    private static GameObject PlacePrefabLocal(
        GameObject prefab,
        string name,
        Transform parent,
        Transform diorama,
        Vector3 localAnchor,
        float localYawDeg,
        Vector3 localScale,
        bool snapBottom)
    {
        return PlacePrefabLocalEuler(prefab, name, parent, diorama, localAnchor, new Vector3(0f, localYawDeg, 0f), localScale, snapBottom);
    }

    private static GameObject PlacePrefabLocalEuler(
        GameObject prefab,
        string name,
        Transform parent,
        Transform diorama,
        Vector3 localAnchor,
        Vector3 localEuler,
        Vector3 localScale,
        bool snapBottomToY)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        if (inst == null) return null;

        inst.name = name;
        inst.transform.position = diorama.TransformPoint(localAnchor);
        inst.transform.rotation = diorama.rotation * Quaternion.Euler(localEuler);
        inst.transform.localScale = localScale;

        if (snapBottomToY)
        {
            Bounds wb = ComputeWorldBounds(inst);
            if (wb.size.sqrMagnitude > 1e-6f)
            {
                float targetWorldY = diorama.TransformPoint(localAnchor).y;
                float deltaY = targetWorldY - wb.min.y;
                inst.transform.position += new Vector3(0f, deltaY, 0f);
            }
        }

        return inst;
    }

    private static Bounds ComputeWorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++)
            if (rs[i] != null) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static Transform CreateChild(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == name) return go;
        return null;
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
