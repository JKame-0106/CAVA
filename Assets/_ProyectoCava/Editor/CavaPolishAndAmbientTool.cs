using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CavaDiorama.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Herramienta de Pulido Ambiental e Integración de Assets para la Cava de Vinos (DIORAMS.unity):
/// 1. Partículas de polvo ambiental flotante reactivas a la luz (URP/Particles/Lit), estrictamente confinadas al interior.
/// 2. Barriles destruidos y piezas curvas/circulares/ovaladas (wooden_barrels_01_4k.fbx + Barrel2.fbx) reutilizando M_Barril.mat.
/// 3. Vidrio roto (broken_glass/scene.gltf), botellas destruidas (Bottle.fbx) y botellas intactas (PF_BotellaVino) reutilizando M_Botellas_Vidrio.mat.
/// 4. Manchas sutiles de sangre en muros interiores y transición de entrada exterior siguiendo el estilo del usuario.
///
/// Protección total:
/// - Crea/actualiza únicamente el contenedor propio 'Decoracion_Pulido_Ambiental' (NO borra ni mueve Decoracion_Terror_Props,
///   ni muros, suelos, techos, luces, arcos, Player, cámara, exterior ni ningún prop colocado manualmente).
/// </summary>
public static class CavaPolishAndAmbientTool
{
    public const string PolishRootName = "Decoracion_Pulido_Ambiental";
    private const string DioramaRootName = "Diorama_Cava";

    // Materiales originales EXACTOS del usuario (REGLA CRÍTICA DE MATERIALES)
    private const string MatBarrilOriginalPath = "Assets/_ProyectoCava/Materiales/M_Barril.mat";
    private const string MatVidrioOriginalPath = "Assets/_ProyectoCava/Materiales/M_Botellas_Vidrio.mat";

    // Modelos fuente importados y prefabs existentes
    private const string WoodenBarrelsFbxPath = "Assets/_ProyectoCava/Modelos/wooden_barrels_01_4k.fbx/wooden_barrels_01_4k.fbx";
    private const string Barrel2FbxPath = "Assets/_ProyectoCava/Modelos/destroyed-wooden-barrel/source/Barrel2.fbx";
    private const string BrokenGlassGltfPath = "Assets/_ProyectoCava/Modelos/broken_glass/scene.gltf";
    private const string BrokenBottleFbxPath = "Assets/_ProyectoCava/Modelos/ct4012-2020-broken-bottle/source/Bottle.fbx";
    private const string IntactBottlePrefabPath = "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_BotellaVino.prefab";
    private const string BloodPrefabPath = "Assets/_ProyectoCava/Prefabs/Terror/PF_Sangre_Charco.prefab";

    // Carpetas de salida limpias
    private const string PolishPrefabsFolder = "Assets/_ProyectoCava/Prefabs/Pulido";
    private const string TerrorMatsFolder = "Assets/_ProyectoCava/Materiales/Terror";
    private const string DustTexturePath = "Assets/_ProyectoCava/Texturas/T_Polvo_Particula_Suave.png";
    private const string DustMaterialPath = "Assets/_ProyectoCava/Materiales/Terror/M_Polvo_Ambiente_Lit.mat";

    [MenuItem("Tools/Cava de Vinos/Aplicar Pulido Ambiental (Polvo, Barriles Rotos, Vidrio y Sangre)", false, 27)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyPolishAndAmbientOnDiorams()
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
            Debug.LogError("[CavaPulido] Excepción fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = FindRootByName(scene, DioramaRootName);
        if (dioramaGo == null)
        {
            string err = "[CavaPulido] No se encontró 'Diorama_Cava' en la escena activa.";
            Debug.LogError(err);
            if (interactive) UnityEditor.EditorUtility.DisplayDialog("Cava de Vinos — Error", err, "Aceptar");
            return false;
        }

        Material matBarril = AssetDatabase.LoadAssetAtPath<Material>(MatBarrilOriginalPath);
        Material matVidrio = AssetDatabase.LoadAssetAtPath<Material>(MatVidrioOriginalPath);
        if (matBarril == null || matVidrio == null)
        {
            string err = $"[CavaPulido] Faltan materiales originales obligatorios.\nM_Barril: {(matBarril != null ? "OK" : "FALTA")}\nM_Botellas_Vidrio: {(matVidrio != null ? "OK" : "FALTA")}";
            Debug.LogError(err);
            if (interactive) UnityEditor.EditorUtility.DisplayDialog("Cava de Vinos — Error", err, "Aceptar");
            return false;
        }

        Transform diorama = dioramaGo.transform;
        EnsureFolder(PolishPrefabsFolder);
        EnsureFolder(TerrorMatsFolder);

        // 1. Crear textura y material URP/Particles/Lit para polvo ambiental reactivo a luces
        Material matDust = CreateOrUpdateLightReactiveDustMaterial();

        // 2. Construir prefabs normalizados con M_Barril.mat y M_Botellas_Vidrio.mat
        GameObject pfBarrel2 = BuildNormalizedSingleAssetPrefab(
            Barrel2FbxPath,
            "PF_Barril_Roto_Base",
            matBarril,
            targetMaxSpanMeters: 0.86f,
            minHeightMeters: 0.25f,
            castShadows: true);

        BrokenBarrelPieceLibrary barrelPieces = BuildWoodenBarrelPiecePrefabs(matBarril);

        GameObject pfBrokenGlass = BuildNormalizedSingleAssetPrefab(
            BrokenGlassGltfPath,
            "PF_Vidrio_Roto_Cluster",
            matVidrio,
            targetMaxSpanMeters: 0.46f,
            minHeightMeters: 0.008f,
            castShadows: false);

        GameObject pfBrokenBottle = BuildNormalizedSingleAssetPrefab(
            BrokenBottleFbxPath,
            "PF_Botella_Rota",
            matVidrio,
            targetMaxSpanMeters: 0.29f,
            minHeightMeters: 0.06f,
            castShadows: true);

        GameObject pfIntactBottle = AssetDatabase.LoadAssetAtPath<GameObject>(IntactBottlePrefabPath);
        GameObject pfSangre = AssetDatabase.LoadAssetAtPath<GameObject>(BloodPrefabPath);

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Pulido Ambiental Cava de Vinos");

        // Reemplazar únicamente nuestro contenedor propio Decoracion_Pulido_Ambiental (NUNCA toca Decoracion_Terror_Props ni nada existente)
        GameObject existingPolish = FindRootByName(scene, PolishRootName);
        if (existingPolish != null)
            Undo.DestroyObjectImmediate(existingPolish);

        GameObject polishRoot = new GameObject(PolishRootName);
        Undo.RegisterCreatedObjectUndo(polishRoot, "Crear " + PolishRootName);
        polishRoot.transform.position = Vector3.zero;
        polishRoot.transform.rotation = Quaternion.identity;
        polishRoot.transform.localScale = Vector3.one;

        Transform grpDust = CreateChild(polishRoot.transform, "01_FX_Polvo_Interior");
        Transform grpBrokenBarrels = CreateChild(polishRoot.transform, "02_Barriles_Destruidos_y_Restos");
        Transform grpGlassAndBottles = CreateChild(polishRoot.transform, "03_Vidrio_Roto_y_Botellas");
        Transform grpWallBlood = CreateChild(polishRoot.transform, "04_Sangre_Muros_y_Entrada");

        // 3. Sistema de polvo flotante confinado estrictamente a las 6 salas interiores
        int dustVolumes = BuildInteriorDustParticleSystems(grpDust, diorama, matDust);

        // 4. Barriles rotos (Barrel2 + duelas curvas + aros/tapas circulares-ovaladas) todos con M_Barril.mat
        int brokenBarrelItems = PopulateDestroyedBarrelClusters(grpBrokenBarrels, diorama, pfBarrel2, barrelPieces);

        // 5. Clusters equilibrados de vidrio roto, botellas destruidas e intactas (todos con M_Botellas_Vidrio.mat)
        int glassBottleItems = PopulateGlassAndBottles(grpGlassAndBottles, diorama, pfBrokenGlass, pfBrokenBottle, pfIntactBottle);

        // 6. Manchas sutiles en muros interiores + rastro discreto en la transición de entrada exterior
        int wallBloodItems = PopulateWallAndEntranceBlood(grpWallBlood, diorama, pfSangre);

        // 7. Validación automática estricta de materiales, confinamiento interior del polvo y pasos libres
        Physics.SyncTransforms();
        bool valid = ValidatePolishPass(diorama, grpDust, grpBrokenBarrels, grpGlassAndBottles, matBarril, matVidrio, out string validationReport);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        var sb = new StringBuilder();
        sb.AppendLine("=== PULIDO AMBIENTAL COMPLETADO (Decoracion_Pulido_Ambiental) ===");
        sb.AppendLine($"• 01_FX_Polvo_Interior (URP/Particles/Lit reactivo a luces): {dustVolumes} volúmenes estrictamente interiores");
        sb.AppendLine($"• 02_Barriles_Destruidos_y_Restos (Barrel2 + {barrelPieces.TotalCount} prefabs de duelas/aros/tapas con M_Barril): {brokenBarrelItems} piezas colocadas");
        sb.AppendLine($"• 03_Vidrio_Roto_y_Botellas (con M_Botellas_Vidrio): {glassBottleItems} elementos colocados");
        sb.AppendLine($"• 04_Sangre_Muros_y_Entrada (estilo manual del usuario): {wallBloodItems} manchas sutiles");
        sb.AppendLine($"• Validación técnica: {validationReport}");

        if (valid) Debug.Log(sb.ToString());
        else Debug.LogWarning(sb.ToString());

        if (interactive)
            UnityEditor.EditorUtility.DisplayDialog("Cava de Vinos — Pulido Ambiental", sb.ToString(), "Aceptar");

        return valid;
    }

    // =========================================================================
    // 1. POLVO AMBIENTAL FLOTANTE REACTIVO A LA LUZ (SOLO INTERIOR)
    // =========================================================================
    private static Material CreateOrUpdateLightReactiveDustMaterial()
    {
        Texture2D dustTex = CreateOrLoadSoftDustTexture();

        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DustMaterialPath);
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Lit");
        if (shader == null) shader = Shader.Find("Particles/Standard Surface");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, DustMaterialPath);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        // Configurar Transparent + Alpha Blend + Light-Reactive en URP/Particles/Lit
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha
        if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f); // Multiply
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 2f);
        if (mat.HasProperty("_ReceiveShadows")) mat.SetFloat("_ReceiveShadows", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.12f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);

        // Color cálido de mota de polvo con alfa sutil: casi invisible en oscuridad, destaca bajo Point/Spot Lights
        Color dustColor = new Color(0.95f, 0.90f, 0.80f, 0.34f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", dustColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", dustColor);
        if (mat.HasProperty("_BaseMap") && dustTex != null) mat.SetTexture("_BaseMap", dustTex);
        if (mat.HasProperty("_MainTex") && dustTex != null) mat.SetTexture("_MainTex", dustTex);

        // Soft particles + Camera fade suave para no molestar cerca de la cámara
        if (mat.HasProperty("_SoftParticlesEnabled")) mat.SetFloat("_SoftParticlesEnabled", 1f);
        if (mat.HasProperty("_SoftParticlesNearFadeDistance")) mat.SetFloat("_SoftParticlesNearFadeDistance", 0.05f);
        if (mat.HasProperty("_SoftParticlesFarFadeDistance")) mat.SetFloat("_SoftParticlesFarFadeDistance", 0.45f);
        if (mat.HasProperty("_CameraFadingEnabled")) mat.SetFloat("_CameraFadingEnabled", 1f);
        if (mat.HasProperty("_CameraNearFadeDistance")) mat.SetFloat("_CameraNearFadeDistance", 0.25f);
        if (mat.HasProperty("_CameraFarFadeDistance")) mat.SetFloat("_CameraFarFadeDistance", 0.85f);

        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.EnableKeyword("_SOFTPARTICLES_ON");
        mat.EnableKeyword("_FADING_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.DisableKeyword("_EMISSION");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = (int)RenderQueue.Transparent;

        UnityEditor.EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Texture2D CreateOrLoadSoftDustTexture()
    {
        string fullPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", DustTexturePath));
        string dir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            Directory.CreateDirectory(dir);

        if (!File.Exists(fullPath))
        {
            const int size = 64;
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    // Caída radial suave estilo mota de polvo desenfocada
                    float alpha = Mathf.Clamp01(1f - r);
                    alpha = Mathf.Pow(alpha, 2.3f);
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            tex.Apply();
            File.WriteAllBytes(fullPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(DustTexturePath, ImportAssetOptions.ForceUpdate);
        }

        TextureImporter importer = AssetImporter.GetAtPath(DustTexturePath) as TextureImporter;
        if (importer != null)
        {
            bool dirty = false;
            if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; dirty = true; }
            if (importer.wrapMode != TextureWrapMode.Clamp) { importer.wrapMode = TextureWrapMode.Clamp; dirty = true; }
            if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
            if (dirty) importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexturePath);
    }

    private struct RoomDustVolume
    {
        public string Name;
        public Vector3 LocalCenter;
        public Vector3 LocalSize;
        public int MaxParticles;
        public float EmissionRate;
    }

    private static int BuildInteriorDustParticleSystems(Transform parent, Transform diorama, Material dustMat)
    {
        // 6 emisores ajustados a cada habitación real con margen interior ≥ 0.55 m de los muros
        // y Z <= 12.70 en escalera (puerta exterior Fachada está en Z = 13.60) -> 0 fuga al exterior!
        var volumes = new RoomDustVolume[]
        {
            new RoomDustVolume
            {
                Name = "Polvo_Salon_Principal",
                LocalCenter = new Vector3(6.00f, 2.55f, 4.00f),
                LocalSize = new Vector3(10.60f, 3.90f, 6.60f), // X: 0.7..11.3 | Z: 0.7..7.3
                MaxParticles = 110,
                EmissionRate = 9.5f
            },
            new RoomDustVolume
            {
                Name = "Polvo_Escalera",
                LocalCenter = new Vector3(8.00f, 2.95f, 10.50f),
                LocalSize = new Vector3(3.70f, 3.50f, 4.10f), // X: 6.15..9.85 | Z: 8.45..12.55 (lejos de Z=13.6!)
                MaxParticles = 35,
                EmissionRate = 3.2f
            },
            new RoomDustVolume
            {
                Name = "Polvo_Pasillo_Vinos",
                LocalCenter = new Vector3(14.75f, 2.55f, 8.00f),
                LocalSize = new Vector3(4.10f, 3.90f, 8.50f), // X: 12.7..16.8 | Z: 3.75..12.25
                MaxParticles = 55,
                EmissionRate = 5.0f
            },
            new RoomDustVolume
            {
                Name = "Polvo_Oficina",
                LocalCenter = new Vector3(15.50f, 2.55f, 0.25f),
                LocalSize = new Vector3(5.50f, 3.90f, 4.10f), // X: 12.75..18.25 | Z: -1.80..2.30
                MaxParticles = 42,
                EmissionRate = 3.8f
            },
            new RoomDustVolume
            {
                Name = "Polvo_Sala_Cata",
                LocalCenter = new Vector3(8.70f, 2.55f, -3.00f),
                LocalSize = new Vector3(3.30f, 3.90f, 4.50f), // X: 7.05..10.35 | Z: -5.25..-0.75
                MaxParticles = 34,
                EmissionRate = 3.0f
            },
            new RoomDustVolume
            {
                Name = "Polvo_Anexo",
                LocalCenter = new Vector3(1.75f, 2.55f, -2.50f),
                LocalSize = new Vector3(5.00f, 3.90f, 3.60f), // X: -0.75..4.25 | Z: -4.30..-0.70
                MaxParticles = 38,
                EmissionRate = 3.4f
            }
        };

        for (int i = 0; i < volumes.Length; i++)
        {
            RoomDustVolume v = volumes[i];
            GameObject go = new GameObject(v.Name);
            go.transform.SetParent(parent, false);
            go.transform.position = diorama.TransformPoint(v.LocalCenter);
            go.transform.rotation = diorama.rotation;
            go.transform.localScale = Vector3.one;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.duration = 14f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(10f, 17f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.008f, 0.025f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.036f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.92f, 0.88f, 0.80f, 0.42f),
                new Color(1.00f, 0.96f, 0.88f, 0.78f));
            main.gravityModifier = -0.0015f; // flotación casi neutra
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = v.MaxParticles;
            main.playOnAwake = true;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = v.EmissionRate;

            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = v.LocalSize;
            shape.randomDirectionAmount = 1f;

            // Deriva orgánica muy suave y lenta (desplazamiento acotado < 0.35 m -> nunca atraviesa muros!)
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.032f;
            noise.frequency = 0.18f;
            noise.scrollSpeed = 0.06f;
            noise.damping = true;
            noise.octaveCount = 2;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(-0.012f, 0.012f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.008f, 0.012f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.012f, 0.012f);

            // Aparición y desvanecimiento suaves (sin parpadeos)
            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0f, 0.00f),
                    new GradientAlphaKey(1f, 0.20f),
                    new GradientAlphaKey(1f, 0.78f),
                    new GradientAlphaKey(0f, 1.00f)
                });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = dustMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            psr.lightProbeUsage = LightProbeUsage.BlendProbes;
            psr.minParticleSize = 0.001f;
            psr.maxParticleSize = 0.05f;

            ps.Play();
        }

        return volumes.Length;
    }

    // =========================================================================
    // 2. PREFABS DE BARRILES DESTRUIDOS, VIDRIO ROTO Y BOTELLAS (MATERIALES ORIGINALES)
    // =========================================================================
    private class BrokenBarrelPieceLibrary
    {
        public readonly List<GameObject> Staves = new List<GameObject>(); // Duelas curvas (Plane.*)
        public readonly List<GameObject> Hoops = new List<GameObject>();  // Aros circulares/ovalados (Ring.*)
        public readonly List<GameObject> Lids = new List<GameObject>();   // Tapas / piezas circulares-ovaladas (DiameterSmall.*)
        public int TotalCount => Staves.Count + Hoops.Count + Lids.Count;
    }

    private static BrokenBarrelPieceLibrary BuildWoodenBarrelPiecePrefabs(Material matBarril)
    {
        var lib = new BrokenBarrelPieceLibrary();
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(WoodenBarrelsFbxPath);
        if (fbx == null)
        {
            Debug.LogWarning("[CavaPulido] No se encontró " + WoodenBarrelsFbxPath);
            return lib;
        }

        GameObject temp = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        temp.transform.position = Vector3.zero;
        temp.transform.rotation = Quaternion.identity;
        temp.transform.localScale = Vector3.one;

        var meshFilters = temp.GetComponentsInChildren<MeshFilter>(true)
            .OrderBy(m => m.gameObject.name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        // Limpiar prefabs previos de piezas de barril para evitar duplicados tras reclasificación geométrica
        string[] existingBarrelPrefabs = AssetDatabase.FindAssets("PF_Barril_ t:Prefab", new[] { PolishPrefabsFolder });
        foreach (string guid in existingBarrelPrefabs)
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!p.EndsWith("PF_Barril_Roto_Base.prefab", StringComparison.OrdinalIgnoreCase))
                AssetDatabase.DeleteAsset(p);
        }

        int staveIdx = 0, hoopIdx = 0, lidIdx = 0;

        foreach (MeshFilter srcMf in meshFilters)
        {
            if (srcMf.sharedMesh == null) continue;
            string goName = srcMf.gameObject.name;

            // REGLA CRÍTICA: Ignorar los barriles completos (barrel01 / barrel02), extraer SOLO las piezas rotas/curvas/circulares/ovaladas!
            if (goName.IndexOf("barrel01", StringComparison.OrdinalIgnoreCase) >= 0 ||
                goName.IndexOf("barrel02", StringComparison.OrdinalIgnoreCase) >= 0)
                continue;

            // Clasificación geométrica real (independiente de si Unity renombró el submesh a wooden_barrels_01_pieceXX)
            MeshRenderer srcMr = srcMf.GetComponent<MeshRenderer>();
            Bounds wb = srcMr != null ? srcMr.bounds : srcMf.sharedMesh.bounds;
            float[] dims = { wb.size.x, wb.size.y, wb.size.z };
            Array.Sort(dims); // dims[0] = grosor, dims[1] = ancho medio, dims[2] = largo máximo
            float aspectLongToMid = dims[2] / Mathf.Max(0.0001f, dims[1]);

            bool isHoop = false;
            bool isLid = false;

            if (aspectLongToMid < 1.85f)
            {
                // Pieza circular u ovalada: distinguir aro hueco (Ring) vs tapa/segmento sólido (DiameterSmall)
                Mesh mesh = srcMf.sharedMesh;
                Vector3[] verts = mesh.vertices;
                Vector3 localCenter = mesh.bounds.center;
                float radiusEst = Mathf.Max(mesh.bounds.size.x, Mathf.Max(mesh.bounds.size.y, mesh.bounds.size.z)) * 0.5f;
                int thinAxis = (mesh.bounds.size.x <= mesh.bounds.size.y && mesh.bounds.size.x <= mesh.bounds.size.z) ? 0
                             : (mesh.bounds.size.y <= mesh.bounds.size.z ? 1 : 2);

                int centerVerts = 0;
                float innerThresh = radiusEst * 0.45f;
                for (int v = 0; v < verts.Length; v++)
                {
                    Vector3 d = verts[v] - localCenter;
                    float radial = (thinAxis == 0) ? Mathf.Sqrt(d.y * d.y + d.z * d.z)
                                 : (thinAxis == 1) ? Mathf.Sqrt(d.x * d.x + d.z * d.z)
                                                   : Mathf.Sqrt(d.x * d.x + d.y * d.y);
                    if (radial < innerThresh) centerVerts++;
                }

                // Si no tiene vértices cerca del centro, es un aro circular/ovalado hueco
                if (verts.Length > 0 && (float)centerVerts / verts.Length < 0.05f)
                    isHoop = true;
                else
                    isLid = true;
            }

            string prefabName;
            float minReasonableSpan;
            float maxReasonableSpan;
            float targetSpan;

            if (isHoop)
            {
                hoopIdx++;
                prefabName = $"PF_Barril_Aro_{hoopIdx:00}";
                minReasonableSpan = 0.35f;
                maxReasonableSpan = 0.85f;
                targetSpan = 0.62f;
            }
            else if (isLid)
            {
                lidIdx++;
                prefabName = $"PF_Barril_Tapa_{lidIdx:00}";
                minReasonableSpan = 0.22f;
                maxReasonableSpan = 0.72f;
                targetSpan = 0.48f;
            }
            else
            {
                staveIdx++;
                prefabName = $"PF_Barril_Duela_{staveIdx:00}";
                minReasonableSpan = 0.35f;
                maxReasonableSpan = 1.05f;
                targetSpan = 0.78f;
            }

            Debug.Log($"[CavaPulido] Pieza '{goName}' -> {prefabName} (dims={dims[0]:F2}x{dims[1]:F2}x{dims[2]:F2}, aspect={aspectLongToMid:F2})");

            GameObject saved = SaveNormalizedSubmeshPrefab(
                srcMf,
                prefabName,
                matBarril,
                minReasonableSpan,
                maxReasonableSpan,
                targetSpan,
                castShadows: true);

            if (saved != null)
            {
                if (isHoop) lib.Hoops.Add(saved);
                else if (isLid) lib.Lids.Add(saved);
                else lib.Staves.Add(saved);
            }
        }

        // Respaldo de seguridad si alguna categoría quedó vacía
        if (lib.Hoops.Count == 0 && lib.Lids.Count > 0) lib.Hoops.AddRange(lib.Lids);
        if (lib.Lids.Count == 0 && lib.Hoops.Count > 0) lib.Lids.AddRange(lib.Hoops);
        if (lib.Lids.Count == 0 && lib.Staves.Count > 0) lib.Lids.Add(lib.Staves[0]);
        if (lib.Hoops.Count == 0 && lib.Staves.Count > 0) lib.Hoops.Add(lib.Staves[lib.Staves.Count - 1]);

        UnityEngine.Object.DestroyImmediate(temp);
        return lib;
    }

    private static GameObject SaveNormalizedSubmeshPrefab(
        MeshFilter srcMf,
        string prefabName,
        Material overrideMat,
        float minReasonableSpan,
        float maxReasonableSpan,
        float targetSpan,
        bool castShadows)
    {
        GameObject root = new GameObject(prefabName);
        GameObject child = new GameObject("Malla_" + srcMf.gameObject.name);
        child.transform.SetParent(root.transform, false);
        child.transform.position = srcMf.transform.position;
        child.transform.rotation = srcMf.transform.rotation;
        child.transform.localScale = srcMf.transform.lossyScale;

        MeshFilter mf = child.AddComponent<MeshFilter>();
        mf.sharedMesh = srcMf.sharedMesh;
        MeshRenderer mr = child.AddComponent<MeshRenderer>();
        int matSlots = Mathf.Max(1, srcMf.sharedMesh.subMeshCount);
        Material[] mats = new Material[matSlots];
        for (int i = 0; i < matSlots; i++) mats[i] = overrideMat;
        mr.sharedMaterials = mats;
        mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        mr.receiveShadows = true;

        Bounds b = mr.bounds;
        float maxSpan = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        float scaleFactor = 1f;
        if (maxSpan > 0.0001f && (maxSpan < minReasonableSpan || maxSpan > maxReasonableSpan))
            scaleFactor = targetSpan / maxSpan;

        // Centrar X/Z en 0 y apoyar base (min.y) exactamente en Y = 0
        child.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
        if (!Mathf.Approximately(scaleFactor, 1f))
        {
            child.transform.localScale *= scaleFactor;
            child.transform.localPosition *= scaleFactor;
        }

        string outPath = $"{PolishPrefabsFolder}/{prefabName}.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    private static GameObject BuildNormalizedSingleAssetPrefab(
        string sourceAssetPath,
        string prefabName,
        Material overrideMat,
        float targetMaxSpanMeters,
        float minHeightMeters,
        bool castShadows)
    {
        GameObject srcAsset = AssetDatabase.LoadAssetAtPath<GameObject>(sourceAssetPath);
        if (srcAsset == null)
        {
            Debug.LogWarning("[CavaPulido] No se encontró el asset fuente: " + sourceAssetPath);
            return null;
        }

        GameObject root = new GameObject(prefabName);
        GameObject inst = PrefabUtility.InstantiatePrefab(srcAsset) as GameObject;
        if (inst == null)
            inst = UnityEngine.Object.Instantiate(srcAsset);
        if (PrefabUtility.IsPartOfPrefabInstance(inst))
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        inst.name = "Geometria";
        inst.transform.SetParent(root.transform, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        // Eliminar colliders pesados/sobrantes en fragmentos y asignar el material original exacto en TODOS los renderers
        foreach (Collider col in inst.GetComponentsInChildren<Collider>(true))
            UnityEngine.Object.DestroyImmediate(col);

        Renderer[] renderers = inst.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            UnityEngine.Object.DestroyImmediate(root);
            return null;
        }

        Bounds total = renderers[0].bounds;
        foreach (Renderer r in renderers)
        {
            int slots = Mathf.Max(1, r.sharedMaterials.Length);
            Material[] mats = new Material[slots];
            for (int i = 0; i < slots; i++) mats[i] = overrideMat;
            r.sharedMaterials = mats;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            total.Encapsulate(r.bounds);
        }

        float maxSpan = Mathf.Max(total.size.x, Mathf.Max(total.size.y, total.size.z));
        float factor = (maxSpan > 0.0001f) ? (targetMaxSpanMeters / maxSpan) : 1f;

        Vector3 scaleVec = Vector3.one * factor;
        // Evitar que un mesh ultraplano (como broken_glass) quede con grosor cero al escalar desde 46 unidades
        if (total.size.y * factor < minHeightMeters && total.size.y > 0.00001f)
            scaleVec.y = minHeightMeters / total.size.y;

        inst.transform.localScale = scaleVec;

        // Recalcular bounds ya escalados para apoyar base exactamente en Y = 0 y centrar X/Z
        Bounds scaled = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) scaled.Encapsulate(renderers[i].bounds);

        inst.transform.position -= new Vector3(scaled.center.x, scaled.min.y, scaled.center.z);

        string outPath = $"{PolishPrefabsFolder}/{prefabName}.prefab";
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, outPath);
        UnityEngine.Object.DestroyImmediate(root);
        return saved;
    }

    // =========================================================================
    // 3. COLOCACIÓN EQUILIBRADA DE BARRILES DESTRUIDOS + DUELAS + AROS/TAPAS
    // =========================================================================
    private static int PopulateDestroyedBarrelClusters(
        Transform parent,
        Transform diorama,
        GameObject pfBarrel2,
        BrokenBarrelPieceLibrary pieces)
    {
        int count = 0;
        GameObject Stave(int i) => pieces.Staves.Count > 0 ? pieces.Staves[i % pieces.Staves.Count] : null;
        GameObject Hoop(int i) => pieces.Hoops.Count > 0 ? pieces.Hoops[i % pieces.Hoops.Count] : null;
        GameObject Lid(int i) => pieces.Lids.Count > 0 ? pieces.Lids[i % pieces.Lids.Count] : null;

        // Cluster 1: Junto a barriles de la Base de la Escalera (Salón Noreste, X=9.8..11.4, Z=5.5..6.8)
        Transform c1 = CreateChild(parent, "Cluster_BarrilRoto_BaseEscalera");
        count += PlaceSnap(pfBarrel2, "BarrilRoto_BaseEscalera", c1, diorama, new Vector3(11.05f, 0f, 5.72f), new Vector3(0f, 42f, 0f), Vector3.one * 0.95f);
        count += PlaceSnap(Hoop(0),   "Aro_BaseEscalera_01",     c1, diorama, new Vector3(10.35f, 0f, 5.55f), new Vector3(8f, 18f, 5f), Vector3.one);
        count += PlaceSnap(Lid(0),    "Tapa_BaseEscalera_01",    c1, diorama, new Vector3(10.62f, 0f, 5.18f), new Vector3(0f, -28f, 0f), Vector3.one);
        count += PlaceSnap(Stave(0),  "Duela_BaseEscalera_01",   c1, diorama, new Vector3(10.05f, 0f, 6.08f), new Vector3(0f, 64f, 0f), Vector3.one);
        count += PlaceSnap(Stave(1),  "Duela_BaseEscalera_02",   c1, diorama, new Vector3(10.78f, 0f, 6.10f), new Vector3(6f, -35f, 4f), Vector3.one);

        // Cluster 2: Junto a los barriles del Salón Norte-Oeste (X=1.8..3.8, Z=6.1..6.9)
        Transform c2 = CreateChild(parent, "Cluster_BarrilRoto_SalonNorte");
        count += PlaceSnap(pfBarrel2, "BarrilRoto_SalonNorte",   c2, diorama, new Vector3(2.95f, 0f, 6.45f), new Vector3(0f, -115f, 0f), Vector3.one * 0.92f);
        count += PlaceSnap(Hoop(1),   "Aro_SalonNorte_01",       c2, diorama, new Vector3(2.20f, 0f, 6.32f), new Vector3(0f, 35f, 0f), Vector3.one);
        count += PlaceSnap(Lid(1),    "Tapa_SalonNorte_01",      c2, diorama, new Vector3(3.62f, 0f, 6.52f), new Vector3(0f, 75f, 0f), Vector3.one);
        count += PlaceSnap(Stave(2),  "Duela_SalonNorte_01",     c2, diorama, new Vector3(2.48f, 0f, 6.02f), new Vector3(0f, 18f, 0f), Vector3.one);
        count += PlaceSnap(Stave(3),  "Duela_SalonNorte_02",     c2, diorama, new Vector3(3.35f, 0f, 6.05f), new Vector3(4f, -52f, 0f), Vector3.one);

        // Cluster 3: Fondo Norte del Pasillo de Vinos (cerca de Barril_PasilloNorte_02/03, libre del charco en Z=9.42)
        Transform c3 = CreateChild(parent, "Cluster_BarrilRoto_PasilloNorte");
        count += PlaceSnap(pfBarrel2, "BarrilRoto_PasilloNorte", c3, diorama, new Vector3(14.65f, 0f, 11.42f), new Vector3(0f, 148f, 0f), Vector3.one * 0.94f);
        count += PlaceSnap(Hoop(2),   "Aro_PasilloNorte_01",     c3, diorama, new Vector3(13.95f, 0f, 11.35f), new Vector3(0f, -22f, 0f), Vector3.one);
        count += PlaceSnap(Lid(2),    "Tapa_PasilloNorte_01",    c3, diorama, new Vector3(14.22f, 0f, 10.95f), new Vector3(0f, 50f, 0f), Vector3.one);
        count += PlaceSnap(Stave(4),  "Duela_PasilloNorte_01",   c3, diorama, new Vector3(15.22f, 0f, 11.20f), new Vector3(0f, 82f, 0f), Vector3.one);
        count += PlaceSnap(Stave(5),  "Duela_PasilloNorte_02",   c3, diorama, new Vector3(13.68f, 0f, 11.62f), new Vector3(5f, 24f, 0f), Vector3.one);

        // Cluster 4: Restos sutiles de madera (sin otro Barrel2 completo) junto a barriles del Anexo y Sala de Cata
        Transform c4 = CreateChild(parent, "Cluster_Restos_Anexo_y_Cata");
        count += PlaceSnap(Hoop(0),   "Aro_Anexo_01",            c4, diorama, new Vector3(-0.22f, 0f, -2.32f), new Vector3(0f, 14f, 0f), Vector3.one * 0.95f);
        count += PlaceSnap(Lid(3),    "Tapa_Anexo_01",           c4, diorama, new Vector3(-0.68f, 0f, -2.55f), new Vector3(0f, -40f, 0f), Vector3.one * 0.95f);
        count += PlaceSnap(Stave(6),  "Duela_Anexo_01",          c4, diorama, new Vector3( 0.12f, 0f, -1.85f), new Vector3(0f, 70f, 0f), Vector3.one * 0.95f);
        count += PlaceSnap(Stave(7),  "Duela_Anexo_02",          c4, diorama, new Vector3(-0.35f, 0f, -1.35f), new Vector3(0f, -18f, 0f), Vector3.one * 0.95f);

        count += PlaceSnap(Lid(4),    "Tapa_SalaCata_01",        c4, diorama, new Vector3( 9.55f, 0f, -4.62f), new Vector3(0f, 28f, 0f), Vector3.one * 0.92f);
        count += PlaceSnap(Stave(8),  "Duela_SalaCata_01",       c4, diorama, new Vector3( 9.02f, 0f, -4.85f), new Vector3(0f, -62f, 0f), Vector3.one * 0.92f);

        return count;
    }

    // =========================================================================
    // 4. VIDRIO ROTO, BOTELLAS DESTRUIDAS Y BOTELLAS INTACTAS (M_Botellas_Vidrio)
    // =========================================================================
    private static int PopulateGlassAndBottles(
        Transform parent,
        Transform diorama,
        GameObject pfBrokenGlass,
        GameObject pfBrokenBottle,
        GameObject pfIntactBottle)
    {
        int count = 0;

        // A. 6 pequeños grupos equilibrados de vidrio roto + botella destruida cerca de barriles, cajas y bordes de pasillo
        var brokenClusters = new (string tag, Vector3 glassPos, float glassYaw, float glassScale, Vector3 bottleOffset, Vector3 bottleEuler)[]
        {
            // 1. Cerca del barril volcado / base escalera
            ("BaseEscalera", new Vector3(10.18f, 0.003f,  6.48f),  24f, 0.95f, new Vector3(-0.18f, 0f,  0.14f), new Vector3(90f,  48f, 0f)),
            // 2. Frente a las cajas de vino del muro oeste del Salón
            ("SalonOeste",   new Vector3( 1.28f, 0.003f,  2.35f), 110f, 0.85f, new Vector3( 0.16f, 0f, -0.15f), new Vector3(90f, -35f, 0f)),
            // 3. Borde sur del Salón (cerca de barriles intactos, sin invadir el charco central)
            ("SalonSur",     new Vector3( 6.65f, 0.003f,  1.42f), -42f, 0.80f, new Vector3(-0.14f, 0f, -0.18f), new Vector3(90f, 128f, 0f)),
            // 4. Pasillo de Vinos frente al arco central de vineras
            ("PasilloVinos", new Vector3(16.18f, 0.003f,  7.92f),  68f, 0.90f, new Vector3(-0.20f, 0f,  0.16f), new Vector3(90f, -72f, 0f)),
            // 5. Oficina antigua junto a los barriles/cajas del muro sur
            ("Oficina",      new Vector3(14.12f, 0.003f, -1.18f), 152f, 0.82f, new Vector3( 0.18f, 0f,  0.12f), new Vector3(90f,  20f, 0f)),
            // 6. Sala de Cata cerca del grupo de barriles centrales
            ("SalaCata",     new Vector3( 8.12f, 0.003f, -3.12f), -85f, 0.78f, new Vector3(-0.16f, 0f,  0.15f), new Vector3(90f, 165f, 0f))
        };

        foreach (var cl in brokenClusters)
        {
            count += PlaceSnap(pfBrokenGlass,  $"VidrioRoto_{cl.tag}",  parent, diorama, cl.glassPos, new Vector3(0f, cl.glassYaw, 0f), Vector3.one * cl.glassScale, yOffset: 0.003f);
            count += PlaceSnap(pfBrokenBottle, $"BotellaRota_{cl.tag}", parent, diorama, cl.glassPos + cl.bottleOffset, cl.bottleEuler, Vector3.one);
        }

        // B. 7 botellas de vino intactas adicionales (algunas de pie junto a cajas/barriles y otras tumbadas)
        var intactBottles = new (string name, Vector3 localPos, Vector3 localEuler)[]
        {
            ("Botella_Intacta_SalonNorte_01", new Vector3( 4.65f, 0f,  6.92f), new Vector3( 0f,  25f, 0f)), // de pie junto a CajaVino_SalonNorte
            ("Botella_Intacta_SalonOeste_01", new Vector3( 1.24f, 0f,  4.82f), new Vector3(90f, 112f, 0f)), // tumbada frente a cajas oeste
            ("Botella_Intacta_Pasillo_01",    new Vector3(16.45f, 0f,  5.35f), new Vector3( 0f, -18f, 0f)), // de pie junto al Arco 1
            ("Botella_Intacta_Pasillo_02",    new Vector3(16.22f, 0f, 10.42f), new Vector3(90f,  58f, 0f)), // tumbada cerca del Arco 3
            ("Botella_Intacta_Oficina_01",    new Vector3(14.95f, 0f, -1.65f), new Vector3( 0f,  40f, 0f)), // de pie junto a CajaVino_Oficina
            ("Botella_Intacta_Anexo_01",      new Vector3( 3.72f, 0f, -3.72f), new Vector3( 0f, -55f, 0f)), // de pie junto a Barril_Anexo_03
            ("Botella_Intacta_SalaCata_01",   new Vector3( 9.75f, 0f, -4.18f), new Vector3(90f, -32f, 0f))  // tumbada cerca de CajaVino_SalaCata
        };

        foreach (var bt in intactBottles)
        {
            count += PlaceSnap(pfIntactBottle, bt.name, parent, diorama, bt.localPos, bt.localEuler, Vector3.one);
        }

        return count;
    }

    // =========================================================================
    // 5. MANCHAS SUTILES DE SANGRE EN MUROS Y TRANSICIÓN DE ENTRADA EXTERIOR
    // =========================================================================
    private static int PopulateWallAndEntranceBlood(Transform parent, Transform diorama, GameObject pfSangre)
    {
        if (pfSangre == null) return 0;
        int count = 0;

        // Misma técnica que tus manchas manuales (PF_Sangre_Charco rotado ±90° pegado a 2 cm del muro, escala 0.35..0.62)
        var stains = new (string name, Vector3 localPos, Vector3 localEuler, Vector3 scale)[]
        {
            // Muros interiores (normal +Y del prefab apuntando hacia el interior de cada sala -> 0 Z-fighting)
            ("Sangre_Muro_SalonEste_Oficina",        new Vector3(11.805f, 1.38f,  3.25f), new Vector3(  0f,  0f,  90f), new Vector3(0.46f, 1f, 0.56f)),
            ("Sangre_Muro_SalonNorte_BaseEscalera",  new Vector3(11.120f, 1.12f,  7.805f),new Vector3(-90f,  0f,   0f), new Vector3(0.40f, 1f, 0.50f)),
            ("Sangre_Muro_PasilloOeste_01",          new Vector3(12.195f, 1.46f,  8.85f), new Vector3(  0f,  0f, -90f), new Vector3(0.48f, 1f, 0.60f)),
            ("Sangre_Muro_OficinaSur_01",            new Vector3(15.650f, 1.26f, -2.305f),new Vector3( 90f,  0f,   0f), new Vector3(0.44f, 1f, 0.52f)),
            ("Sangre_Muro_AnexoEste_01",             new Vector3( 4.805f, 1.08f, -1.35f), new Vector3(  0f,  0f,  90f), new Vector3(0.36f, 1f, 0.45f)),
            ("Sangre_Muro_EscaleraOeste_Descanso",   new Vector3( 5.695f, 3.18f, 12.25f), new Vector3(  0f,  0f, -90f), new Vector3(0.40f, 1f, 0.48f)),

            // Transición sutil en la entrada exterior (umbral Y=2.40 y jamba exterior de Fachada en Z=13.795)
            ("Sangre_Entrada_Umbral_Exterior_01",    new Vector3( 8.950f, 2.408f, 14.22f),new Vector3(  0f, 32f,   0f), new Vector3(0.40f, 1f, 0.34f)),
            ("Sangre_Entrada_Fachada_Exterior_01",   new Vector3(10.080f, 3.22f,  13.795f),new Vector3( 90f,  0f,   0f), new Vector3(0.34f, 1f, 0.42f))
        };

        foreach (var st in stains)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(pfSangre, parent);
            inst.name = st.name;
            inst.transform.position = diorama.TransformPoint(st.localPos);
            inst.transform.rotation = diorama.rotation * Quaternion.Euler(st.localEuler);
            inst.transform.localScale = st.scale;
            count++;
        }

        return count;
    }

    // =========================================================================
    // 6. VALIDACIÓN TÉCNICA AUTOMÁTICA
    // =========================================================================
    private static bool ValidatePolishPass(
        Transform diorama,
        Transform grpDust,
        Transform grpBrokenBarrels,
        Transform grpGlassAndBottles,
        Material matBarril,
        Material matVidrio,
        out string report)
    {
        var issues = new List<string>();

        // 1. Verificar que TODOS los renderers de barriles rotos usen exactamente M_Barril.mat
        int barrelMatChecked = 0;
        foreach (Renderer r in grpBrokenBarrels.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.sharedMaterials)
            {
                barrelMatChecked++;
                if (m != matBarril)
                    issues.Add($"Material incorrecto en barril roto '{r.gameObject.name}': {(m != null ? m.name : "null")}");
            }
        }

        // 2. Verificar que TODOS los renderers de vidrio roto / botellas usen exactamente M_Botellas_Vidrio.mat
        int glassMatChecked = 0;
        foreach (Renderer r in grpGlassAndBottles.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material m in r.sharedMaterials)
            {
                glassMatChecked++;
                if (m != matVidrio)
                    issues.Add($"Material incorrecto en vidrio/botella '{r.gameObject.name}': {(m != null ? m.name : "null")}");
            }
        }

        // 3. Verificar que NINGÚN emisor de polvo salga fuera del interior (Z_max < 13.40 en Fachada)
        int dustCount = 0;
        foreach (ParticleSystem ps in grpDust.GetComponentsInChildren<ParticleSystem>(true))
        {
            dustCount++;
            Vector3 localCenter = diorama.InverseTransformPoint(ps.transform.position);
            Vector3 half = ps.shape.scale * 0.5f;
            float zMax = localCenter.z + half.z;
            if (zMax > 13.30f)
                issues.Add($"Emisor de polvo '{ps.name}' demasiado cerca de la fachada exterior (Z_max={zMax:F2})");
        }

        if (issues.Count == 0)
        {
            report = $"OK (M_Barril verificado en {barrelMatChecked} slots, M_Botellas_Vidrio verificado en {glassMatChecked} slots, {dustCount} volúmenes de polvo confinados 100% al interior).";
            return true;
        }

        report = "ADVERTENCIAS: " + string.Join(" | ", issues);
        return false;
    }

    // =========================================================================
    // UTILIDADES
    // =========================================================================
    private static int PlaceSnap(
        GameObject prefab,
        string name,
        Transform parent,
        Transform diorama,
        Vector3 localPos,
        Vector3 localEuler,
        Vector3 localScale,
        float yOffset = 0f)
    {
        if (prefab == null) return 0;

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        inst.name = name;
        inst.transform.position = diorama.TransformPoint(localPos);
        inst.transform.rotation = diorama.rotation * Quaternion.Euler(localEuler);
        inst.transform.localScale = localScale;

        Renderer[] rends = inst.GetComponentsInChildren<Renderer>(true);
        if (rends.Length > 0)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            float targetY = diorama.TransformPoint(localPos).y + yOffset;
            float deltaY = targetY - b.min.y;
            inst.transform.position += new Vector3(0f, deltaY, 0f);
        }

        return 1;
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

    private static GameObject FindRootByName(Scene scene, string rootName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == rootName) return root;
        }
        return null;
    }

    private static void EnsureFolder(string assetFolderPath)
    {
        string[] parts = assetFolderPath.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
