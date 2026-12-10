using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Configura el sistema atmosférico por habitación (URP Volume Framework nativo):
/// 1. Capa dedicada 'PostProcessing' + Main Camera (UniversalAdditionalCameraData.renderPostProcessing = true,
///    volumeTrigger = Main Camera, volumeLayerMask = Everything) + Depth Texture activa en URP para Depth-Fade real.
/// 2. Volúmenes locales por habitación en 'VFX_PostProcess_Rooms' (Is Global = false, Blend Distance = 1.5, BoxCollider Is Trigger = true):
///    - Sala Principal: Bloom cálido natural en farolas, Vignette suave (0.28) y Color Grading contrastado legible.
///    - Cuartos laterales y pasillo de vinos (Pasillo, Oficina, Sala de Cata, Anexo, Escalera): tinte frío húmedo azul-pizarra.
///    - Perfil global exterior sutil de respaldo (ACES Tonemapping + Bloom moderado).
/// 3. Depth-Fade Haze Boxes (Technique 3, alpha ultra-sutil 0.018 - 0.024 con Soft Particles Depth Fade real)
///    + motas circulares finas ('VFX_Particulas_Polvo_Circular') estrictamente confinadas al interior.
/// 4. Auditoría exhaustiva de TODOS los archivos sin usar en Assets/ (listados por categoría ANTES de borrar nada).
/// </summary>
public static class CavaPostProcessHazeAndAuditTool
{
    private const string ScenePath = "Assets/DIORAMS.unity";
    private const string PostProcessFolder = "Assets/_ProyectoCava/PostProcessing";
    private const string PostProcessRootName = "VFX_PostProcess_Rooms";
    private const string HazeRootName = "VFX_Haze_Boxes_DepthFade";
    private const string DustGroupName = "VFX_Particulas_Polvo_Circular";

    private const string SmogTexPath = "Assets/_ProyectoCava/Texturas/T_Smog_Tenue_Cava.png";
    private const string SmogMatPath = "Assets/_ProyectoCava/Materiales/Terror/M_Smog_Tenue_Interior.mat";
    private const string DustMatPath = "Assets/_ProyectoCava/Materiales/Terror/M_Polvo_Ambiente_Lit.mat";

    [MenuItem("Tools/Cava de Vinos/Configurar Post-Processing Local, Depth-Fade Haze y Auditar Assets", false, 36)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyAndAuditOnDiorams()
    {
        try
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            bool ok = ExecuteInActiveScene(interactive: false);
            if (ok)
            {
                Scene active = SceneManager.GetActiveScene();
                EditorSceneManager.MarkSceneDirty(active);
                EditorSceneManager.SaveScene(active, ScenePath);
                AssetDatabase.SaveAssets();
            }
            EditorApplication.Exit(ok ? 0 : 2);
        }
        catch (Exception ex)
        {
            Debug.LogError("[CavaPP] Excepcion fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        var log = new StringBuilder();
        log.AppendLine("=== POST-PROCESSING LOCAL URP, DEPTH-FADE HAZE, POLVO Y AUDITORÍA ===");

        Scene scene = SceneManager.GetActiveScene();
        EnsureFolder(PostProcessFolder);

        // 1. Asegurar capa 'PostProcessing' en TagManager y habilitar Depth Texture en URP (necesaria para Soft Particles / Depth Fade)
        int ppLayer = EnsureLayerExists("PostProcessing", preferredSlot: 8);
        EnableUrpDepthTexture(log);

        // 2. Configurar Main Camera para Post-Processing URP y blends locales
        ConfigureMainCameraPostProcessing(scene, ppLayer, log);

        // 3. Crear VolumeProfiles y construir VFX_PostProcess_Rooms (Technique 4)
        BuildLocalPostProcessingRooms(scene, ppLayer, log);

        // 4. Configurar Depth-Fade Haze Boxes (Technique 3, alpha 0.018-0.024) y pulir VFX_Particulas_Polvo_Circular
        ConfigureDepthFadeHazeAndCircularDust(scene, log);

        // Guardar escena y assets ANTES de auditar dependencias para tener una lista 100% exacta
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        // 5. Auditoría completa y categorizada de archivos sin usar (NO borra todavía — imprime reporte para revisión)
        RunComprehensiveUnusedAssetsAudit(log);

        string reportPath = @"C:\Users\josem\.gemini\antigravity\brain\58f19ce3-9c00-420c-9b97-470c085b693f\scratch\postprocess_and_audit_report.txt";
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
        File.WriteAllText(reportPath, log.ToString(), Encoding.UTF8);

        Debug.Log(log.ToString());
        if (interactive)
            EditorUtility.DisplayDialog("Cava de Vinos — Post-Processing y Auditoría", log.ToString(), "Aceptar");

        return true;
    }

    // =========================================================================
    // 1. CAPA DEDICADA + URP DEPTH TEXTURE
    // =========================================================================
    private static int EnsureLayerExists(string layerName, int preferredSlot)
    {
        int existing = LayerMask.NameToLayer(layerName);
        if (existing >= 0) return existing;

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) return 0;

        SerializedObject so = new SerializedObject(assets[0]);
        SerializedProperty layersProp = so.FindProperty("layers");
        if (layersProp == null) return 0;

        int chosenSlot = -1;
        if (preferredSlot >= 8 && preferredSlot < layersProp.arraySize && string.IsNullOrEmpty(layersProp.GetArrayElementAtIndex(preferredSlot).stringValue))
        {
            chosenSlot = preferredSlot;
        }
        else
        {
            for (int i = 8; i < layersProp.arraySize; i++)
            {
                if (string.IsNullOrEmpty(layersProp.GetArrayElementAtIndex(i).stringValue))
                {
                    chosenSlot = i;
                    break;
                }
            }
        }

        if (chosenSlot >= 0)
        {
            layersProp.GetArrayElementAtIndex(chosenSlot).stringValue = layerName;
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            return chosenSlot;
        }
        return 0;
    }

    private static void EnableUrpDepthTexture(StringBuilder log)
    {
        string[] urpPaths =
        {
            "Assets/URPDefaultResources/Medium.asset",
            "Assets/URPDefaultResources/High.asset",
            "Assets/URPDefaultResources/Very High.asset",
            "Assets/URPDefaultResources/Ultra.asset"
        };
        int count = 0;
        foreach (string p in urpPaths)
        {
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(p);
            if (asset == null) continue;
            SerializedObject so = new SerializedObject(asset);
            var depthProp = so.FindProperty("m_RequireDepthTexture");
            if (depthProp != null && depthProp.intValue == 0)
            {
                depthProp.intValue = 1;
                so.ApplyModifiedProperties();
                EditorUtility.SetDirty(asset);
                count++;
            }
        }
        log.AppendLine($"• URP Depth Texture habilitada en {count} perfiles adicionales (Soft Particles / Depth-Fade activo en Medium/High/Very High/Ultra).");
    }

    // =========================================================================
    // 2. CÁMARA PRINCIPAL (URP POST-PROCESSING + VOLUME TRIGGER)
    // =========================================================================
    private static void ConfigureMainCameraPostProcessing(Scene scene, int ppLayer, StringBuilder log)
    {
        Camera cam = Camera.main ?? UnityEngine.Object.FindFirstObjectByType<Camera>();
        if (cam == null)
        {
            log.AppendLine("• [ERROR] No se encontró Main Camera.");
            return;
        }

        var camData = cam.GetUniversalAdditionalCameraData();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        camData.volumeTrigger = cam.transform;
        camData.volumeLayerMask = ~0; // Incluye capa PostProcessing y Default sin perder ningún volumen

        EditorUtility.SetDirty(cam);
        EditorUtility.SetDirty(camData);

        log.AppendLine($"• Main Camera ({cam.name}): URP renderPostProcessing=true, FXAA activo, VolumeTrigger={cam.name}, LayerMask=Everything (capa dedicada '{LayerMask.LayerToName(ppLayer)}' = {ppLayer}).");
    }

    // =========================================================================
    // 3. VOLÚMENES LOCALES POR HABITACIÓN (TECHNIQUE 4)
    // =========================================================================
    private static void BuildLocalPostProcessingRooms(Scene scene, int ppLayer, StringBuilder log)
    {
        // Crear/actualizar los 3 perfiles URP VolumeProfile
        VolumeProfile globalProf = CreateGlobalExteriorProfile($"{PostProcessFolder}/PP_Cava_Global_Exterior.asset");
        VolumeProfile mainHallProf = CreateMainHallProfile($"{PostProcessFolder}/PP_Sala_Principal.asset");
        VolumeProfile sideRoomProf = CreateSideRoomsProfile($"{PostProcessFolder}/PP_Cuartos_Laterales_Vinos.asset");

        GameObject oldRoot = FindRootByName(scene, PostProcessRootName);
        if (oldRoot != null)
            Undo.DestroyObjectImmediate(oldRoot);

        GameObject root = new GameObject(PostProcessRootName);
        root.layer = ppLayer;

        // A. Volumen Global base (exterior noche lluviosa, prioridad baja = 0)
        GameObject globalGo = new GameObject("Vol_Global_Exterior_Noche");
        globalGo.transform.SetParent(root.transform, false);
        globalGo.layer = ppLayer;
        Volume gVol = globalGo.AddComponent<Volume>();
        gVol.isGlobal = true;
        gVol.priority = 0f;
        gVol.weight = 1f;
        gVol.sharedProfile = globalProf;

        // B. Volúmenes Locales por habitación (Is Global = false, Blend Distance = 1.5, BoxCollider Is Trigger = true)
        var roomVolumes = new (string name, Vector3 center, Vector3 size, VolumeProfile profile, float priority)[]
        {
            // Sala Principal (escena del crimen — Bloom cálido 1.45, Vignette 0.28, contraste legible)
            ("Vol_Sala_Principal", new Vector3( -5.70f, 2.55f, -0.50f), new Vector3(12.00f, 5.70f,  8.00f), mainHallProf, 5f),

            // Cuartos laterales y pasillo de vinos (tinte frío húmedo azul-pizarra distintivo y legible)
            ("Vol_Pasillo_Vinos",  new Vector3(-14.45f, 2.55f, -4.50f), new Vector3( 5.50f, 5.70f, 10.00f), sideRoomProf, 6f),
            ("Vol_Oficina",        new Vector3(-15.20f, 2.55f,  3.25f), new Vector3( 7.00f, 5.70f,  5.50f), sideRoomProf, 6f),
            ("Vol_Sala_Cata",      new Vector3( -8.40f, 2.55f,  6.50f), new Vector3( 4.60f, 5.70f,  6.00f), sideRoomProf, 6f),
            ("Vol_Anexo",          new Vector3( -1.45f, 2.55f,  6.00f), new Vector3( 6.50f, 5.70f,  5.00f), sideRoomProf, 6f),
            ("Vol_Escalera",       new Vector3( -7.70f, 2.55f, -7.30f), new Vector3( 5.00f, 5.70f,  5.60f), sideRoomProf, 4f)
        };

        foreach (var rv in roomVolumes)
        {
            GameObject go = new GameObject(rv.name);
            go.transform.SetParent(root.transform, false);
            go.transform.position = rv.center;
            go.layer = ppLayer;

            BoxCollider bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = Vector3.zero;
            bc.size = rv.size;

            Volume v = go.AddComponent<Volume>();
            v.isGlobal = false;
            v.blendDistance = 1.5f;
            v.priority = rv.priority;
            v.weight = 1f;
            v.sharedProfile = rv.profile;
        }

        log.AppendLine($"• VFX_PostProcess_Rooms creado (capa '{LayerMask.LayerToName(ppLayer)}'): 1 Global Exterior + {roomVolumes.Length} Volúmenes Locales (IsGlobal=false, BlendDistance=1.5m, BoxCollider IsTrigger=true).");
        log.AppendLine("  - PP_Cava_Global_Exterior.asset: ACES Tonemapping, Bloom (thresh=1.20, int=0.65), Vignette (0.20).");
        log.AppendLine("  - PP_Sala_Principal.asset: ACES Tonemapping, Bloom cálido (thresh=1.10, int=1.45, tint=#FFE7C4), Vignette (0.28), ColorAdjustments (postExp=+0.12, contrast=+14, sat=+6, filter=#FFF7EC).");
        log.AppendLine("  - PP_Cuartos_Laterales_Vinos.asset: ACES Tonemapping, Bloom (thresh=1.10, int=1.15), Vignette (0.31), ColorAdjustments frío húmedo (postExp=+0.10, contrast=+12, sat=+2, filter=#D8E8FC).");
    }

    private static VolumeProfile CreateOrClearProfile(string path)
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        else
        {
            // Limpiar componentes previos para regeneración idempotente limpia
            foreach (var c in profile.components.ToList())
            {
                if (c != null) UnityEngine.Object.DestroyImmediate(c, allowDestroyingAssets: true);
            }
            profile.components.Clear();
        }
        return profile;
    }

    private static VolumeProfile CreateGlobalExteriorProfile(string path)
    {
        VolumeProfile p = CreateOrClearProfile(path);

        var tone = p.Add<Tonemapping>(true);
        tone.mode.overrideState = true;
        tone.mode.value = TonemappingMode.ACES;

        var bloom = p.Add<Bloom>(true);
        bloom.threshold.overrideState = true; bloom.threshold.value = 1.20f;
        bloom.intensity.overrideState = true; bloom.intensity.value = 0.65f;
        bloom.scatter.overrideState = true;   bloom.scatter.value = 0.62f;

        var vig = p.Add<Vignette>(true);
        vig.intensity.overrideState = true;  vig.intensity.value = 0.20f;
        vig.smoothness.overrideState = true; vig.smoothness.value = 0.45f;
        vig.color.overrideState = true;      vig.color.value = new Color(0.03f, 0.05f, 0.09f, 1f);

        var color = p.Add<ColorAdjustments>(true);
        color.postExposure.overrideState = true; color.postExposure.value = 0.08f;
        color.contrast.overrideState = true;     color.contrast.value = 8f;

        SaveSubAssets(p);
        return p;
    }

    private static VolumeProfile CreateMainHallProfile(string path)
    {
        VolumeProfile p = CreateOrClearProfile(path);

        var tone = p.Add<Tonemapping>(true);
        tone.mode.overrideState = true;
        tone.mode.value = TonemappingMode.ACES;

        var bloom = p.Add<Bloom>(true);
        bloom.threshold.overrideState = true; bloom.threshold.value = 1.10f;
        bloom.intensity.overrideState = true; bloom.intensity.value = 1.45f;
        bloom.scatter.overrideState = true;   bloom.scatter.value = 0.68f;
        bloom.tint.overrideState = true;      bloom.tint.value = new Color(1.00f, 0.905f, 0.77f, 1f); // brillo cálido natural de farolas

        var vig = p.Add<Vignette>(true);
        vig.intensity.overrideState = true;  vig.intensity.value = 0.28f;
        vig.smoothness.overrideState = true; vig.smoothness.value = 0.48f;
        vig.color.overrideState = true;      vig.color.value = new Color(0.04f, 0.035f, 0.045f, 1f);

        var color = p.Add<ColorAdjustments>(true);
        color.postExposure.overrideState = true; color.postExposure.value = 0.12f; // Mantiene claridad sin oscurecer
        color.contrast.overrideState = true;     color.contrast.value = 14f;
        color.saturation.overrideState = true;   color.saturation.value = 6f;
        color.colorFilter.overrideState = true;  color.colorFilter.value = new Color(1.00f, 0.97f, 0.925f, 1f);

        SaveSubAssets(p);
        return p;
    }

    private static VolumeProfile CreateSideRoomsProfile(string path)
    {
        VolumeProfile p = CreateOrClearProfile(path);

        var tone = p.Add<Tonemapping>(true);
        tone.mode.overrideState = true;
        tone.mode.value = TonemappingMode.ACES;

        var bloom = p.Add<Bloom>(true);
        bloom.threshold.overrideState = true; bloom.threshold.value = 1.10f;
        bloom.intensity.overrideState = true; bloom.intensity.value = 1.15f;
        bloom.scatter.overrideState = true;   bloom.scatter.value = 0.65f;

        var vig = p.Add<Vignette>(true);
        vig.intensity.overrideState = true;  vig.intensity.value = 0.31f;
        vig.smoothness.overrideState = true; vig.smoothness.value = 0.46f;
        vig.color.overrideState = true;      vig.color.value = new Color(0.03f, 0.05f, 0.09f, 1f);

        // Tinte frío húmedo azul-pizarra al entrar en los cuartos laterales y pasillo de vinos
        var color = p.Add<ColorAdjustments>(true);
        color.postExposure.overrideState = true; color.postExposure.value = 0.10f;
        color.contrast.overrideState = true;     color.contrast.value = 12f;
        color.saturation.overrideState = true;   color.saturation.value = 2f;
        color.colorFilter.overrideState = true;  color.colorFilter.value = new Color(0.85f, 0.91f, 0.99f, 1f); // #D8E8FC slate-blue húmedo

        SaveSubAssets(p);
        return p;
    }

    private static void SaveSubAssets(VolumeProfile profile)
    {
        foreach (var comp in profile.components)
        {
            if (comp != null && !AssetDatabase.IsSubAsset(comp))
                AssetDatabase.AddObjectToAsset(comp, profile);
        }
        EditorUtility.SetDirty(profile);
    }

    // =========================================================================
    // 4. DEPTH-FADE HAZE BOXES (TECHNIQUE 3, ALPHA 0.018-0.024) + POLVO CIRCULAR
    // =========================================================================
    private static void ConfigureDepthFadeHazeAndCircularDust(Scene scene, StringBuilder log)
    {
        GameObject polishRoot = FindRootByName(scene, "Decoracion_Pulido_Ambiental");
        if (polishRoot == null) return;

        // 4A. Refinar material M_Smog_Tenue_Interior con Depth-Fade Soft Particles agresivo (0 cortes contra muros/suelos)
        Material smogMat = AssetDatabase.LoadAssetAtPath<Material>(SmogMatPath);
        if (smogMat != null)
        {
            if (smogMat.HasProperty("_SoftParticlesEnabled")) smogMat.SetFloat("_SoftParticlesEnabled", 1f);
            if (smogMat.HasProperty("_SoftParticlesNearFadeDistance")) smogMat.SetFloat("_SoftParticlesNearFadeDistance", 0.40f);
            if (smogMat.HasProperty("_SoftParticlesFarFadeDistance")) smogMat.SetFloat("_SoftParticlesFarFadeDistance", 2.40f);
            smogMat.EnableKeyword("_SOFTPARTICLES_ON");

            Color subtleBase = new Color(0.78f, 0.82f, 0.88f, 0.60f);
            if (smogMat.HasProperty("_BaseColor")) smogMat.SetColor("_BaseColor", subtleBase);
            if (smogMat.HasProperty("_Color")) smogMat.SetColor("_Color", subtleBase);
            if (smogMat.HasProperty("_EmissionColor")) smogMat.SetColor("_EmissionColor", new Color(0.032f, 0.034f, 0.038f, 1f));
            EditorUtility.SetDirty(smogMat);
        }

        // 4B. Ajustar los Haze Boxes en la Sala Principal y zonas de barriles/pasillo a alpha ultra-sutil 0.018 - 0.024
        Transform smogGroup = polishRoot.transform.Find("05_FX_Smog_Tenue_Interior") ?? polishRoot.transform.Find(HazeRootName);
        int hazeCount = 0;
        if (smogGroup != null)
        {
            smogGroup.name = HazeRootName;
            foreach (ParticleSystem ps in smogGroup.GetComponentsInChildren<ParticleSystem>(true))
            {
                bool isMain = ps.gameObject.name.IndexOf("Salon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                              ps.gameObject.name.IndexOf("Pasillo", StringComparison.OrdinalIgnoreCase) >= 0;

                float peakAlpha = isMain ? 0.024f : 0.018f; // Estrictamente dentro de 0.015 - 0.025!
                var col = ps.colorOverLifetime;
                col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[]
                    {
                        new GradientAlphaKey(0.000f, 0.00f),
                        new GradientAlphaKey(peakAlpha, 0.25f),
                        new GradientAlphaKey(peakAlpha * 0.85f, 0.72f),
                        new GradientAlphaKey(0.000f, 1.00f)
                    });
                col.color = new ParticleSystem.MinMaxGradient(g);
                EditorUtility.SetDirty(ps);
                hazeCount++;
            }
        }

        // 4C. Renombrar y afinar motas circulares de polvo a VFX_Particulas_Polvo_Circular (finas, baja opacidad, 100% interiores)
        Transform dustGroup = polishRoot.transform.Find("01_FX_Polvo_Interior") ?? polishRoot.transform.Find(DustGroupName);
        int dustCount = 0;
        if (dustGroup != null)
        {
            dustGroup.name = DustGroupName;
            Material dustMat = AssetDatabase.LoadAssetAtPath<Material>(DustMatPath);
            if (dustMat != null)
            {
                if (dustMat.HasProperty("_SoftParticlesEnabled")) dustMat.SetFloat("_SoftParticlesEnabled", 1f);
                if (dustMat.HasProperty("_SoftParticlesNearFadeDistance")) dustMat.SetFloat("_SoftParticlesNearFadeDistance", 0.15f);
                if (dustMat.HasProperty("_SoftParticlesFarFadeDistance")) dustMat.SetFloat("_SoftParticlesFarFadeDistance", 0.90f);
                dustMat.EnableKeyword("_SOFTPARTICLES_ON");
                EditorUtility.SetDirty(dustMat);
            }

            foreach (ParticleSystem ps in dustGroup.GetComponentsInChildren<ParticleSystem>(true))
            {
                var main = ps.main;
                main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.032f); // Muy finas y circulares
                var col = ps.colorOverLifetime;
                col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[]
                    {
                        new GradientAlphaKey(0.00f, 0.00f),
                        new GradientAlphaKey(0.55f, 0.18f),
                        new GradientAlphaKey(0.50f, 0.78f),
                        new GradientAlphaKey(0.00f, 1.00f)
                    });
                col.color = new ParticleSystem.MinMaxGradient(g);
                EditorUtility.SetDirty(ps);
                dustCount++;
            }
        }

        log.AppendLine($"• Depth-Fade Haze Boxes ({HazeRootName}): {hazeCount} volúmenes (alpha 0.018–0.024, Soft Particles Depth Fade 0.4–2.4m).");
        log.AppendLine($"• Polvo Circular ({DustGroupName}): {dustCount} volúmenes finos (size=0.014–0.032m, alpha=0.55, Soft Particles + colisión 3D interior).");
    }

    // =========================================================================
    // 5. AUDITORÍA EXHAUSTIVA DE ARCHIVOS SIN USAR (CATEGORIZADA, SIN BORRAR AÚN)
    // =========================================================================
    private static void RunComprehensiveUnusedAssetsAudit(StringBuilder log)
    {
        var roots = new List<string>
        {
            ScenePath,
            "Assets/DefaultVolumeProfile.asset",
            "Assets/UniversalRenderPipelineGlobalSettings.asset",
            "Assets/URPDefaultResources/Default_Forward_Renderer.asset",
            "Assets/URPDefaultResources/Very Low.asset",
            "Assets/URPDefaultResources/Low.asset",
            "Assets/URPDefaultResources/Medium.asset",
            "Assets/URPDefaultResources/High.asset",
            "Assets/URPDefaultResources/Very High.asset",
            "Assets/URPDefaultResources/Ultra.asset"
        };

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string r in roots)
        {
            if (!File.Exists(r)) continue;
            used.Add(r);
            foreach (string dep in AssetDatabase.GetDependencies(r, true))
                used.Add(dep);
        }

        // Proteger archivos binarios/texturas que .gltf usados cargan internamente via JSON (glTFast no siempre los reporta en GetDependencies)
        var gltfProtected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string u in used.ToList())
        {
            if (u.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase))
            {
                string dir = Path.GetDirectoryName(u).Replace("\\", "/");
                foreach (string sibling in AssetDatabase.GetAllAssetPaths())
                {
                    if (sibling.StartsWith(dir + "/", StringComparison.OrdinalIgnoreCase) && !AssetDatabase.IsValidFolder(sibling))
                    {
                        gltfProtected.Add(sibling);
                    }
                }
            }
        }

        var unusedByCategory = new Dictionary<string, List<(string path, long bytes)>>
        {
            { "Escenas (.unity)", new List<(string, long)>() },
            { "Prefabs (.prefab)", new List<(string, long)>() },
            { "Modelos 3D (.fbx/.gltf/.obj/.blend)", new List<(string, long)>() },
            { "Animaciones (.anim/.controller)", new List<(string, long)>() },
            { "Materiales (.mat)", new List<(string, long)>() },
            { "Texturas (.png/.jpg/.tga/.psd/.exr)", new List<(string, long)>() },
            { "Scripts Runtime (.cs fuera de Editor)", new List<(string, long)>() },
            { "Scripts Editor (solo herramientas Editor, no entran al build)", new List<(string, long)>() },
            { "Otros archivos", new List<(string, long)>() }
        };

        var allAssets = AssetDatabase.GetAllAssetPaths()
            .Where(p => p.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) && !AssetDatabase.IsValidFolder(p))
            .OrderBy(p => p)
            .ToList();

        long totalDeletableBytes = 0;
        int totalDeletableCount = 0;

        foreach (string p in allAssets)
        {
            if (used.Contains(p) || gltfProtected.Contains(p)) continue;

            long len = File.Exists(p) ? new FileInfo(p).Length : 0;
            string ext = Path.GetExtension(p).ToLowerInvariant();
            bool isEditorPath = p.IndexOf("/Editor/", StringComparison.OrdinalIgnoreCase) >= 0;

            string cat;
            if (ext == ".unity") cat = "Escenas (.unity)";
            else if (ext == ".prefab") cat = "Prefabs (.prefab)";
            else if (ext == ".fbx" || ext == ".gltf" || ext == ".glb" || ext == ".obj" || ext == ".blend") cat = "Modelos 3D (.fbx/.gltf/.obj/.blend)";
            else if (ext == ".anim" || ext == ".controller") cat = "Animaciones (.anim/.controller)";
            else if (ext == ".mat") cat = "Materiales (.mat)";
            else if (ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".tga" || ext == ".psd" || ext == ".exr" || ext == ".tif") cat = "Texturas (.png/.jpg/.tga/.psd/.exr)";
            else if (ext == ".cs" || ext == ".asmdef") cat = isEditorPath ? "Scripts Editor (solo herramientas Editor, no entran al build)" : "Scripts Runtime (.cs fuera de Editor)";
            else cat = "Otros archivos";

            unusedByCategory[cat].Add((p, len));
            if (!isEditorPath)
            {
                totalDeletableBytes += len;
                totalDeletableCount++;
            }
        }

        // Detectar carpetas completamente vacías dentro de Assets/
        var emptyDirs = new List<string>();
        foreach (string dir in Directory.GetDirectories("Assets", "*", SearchOption.AllDirectories))
        {
            string norm = dir.Replace("\\", "/");
            if (!Directory.EnumerateFileSystemEntries(dir).Where(e => !e.EndsWith(".meta", StringComparison.OrdinalIgnoreCase)).Any())
            {
                emptyDirs.Add(norm);
            }
        }

        log.AppendLine("\n=== AUDITORÍA EXHAUSTIVA DE ARCHIVOS SIN USAR (PENDIENTE DE CONFIRMACIÓN) ===");
        foreach (var kv in unusedByCategory)
        {
            log.AppendLine($"  [{kv.Key}]: {kv.Value.Count}");
            foreach (var item in kv.Value)
            {
                log.AppendLine($"    - {item.path} ({item.bytes / 1024.0:F1} KB)");
            }
        }
        log.AppendLine($"  [Carpetas vacías]: {emptyDirs.Count}");
        foreach (string ed in emptyDirs) log.AppendLine($"    - {ed}");
        log.AppendLine($"  [Protegidos por glTFast (.bin/texturas de scene.gltf en uso)]: {gltfProtected.Count}");
        foreach (string gp in gltfProtected.OrderBy(x => x))
        {
            long len = File.Exists(gp) ? new FileInfo(gp).Length : 0;
            if (!used.Contains(gp))
                log.AppendLine($"    * PROTEGIDO glTF: {gp} ({len / 1024.0:F1} KB)");
        }
        log.AppendLine($"  TOTAL SIN USAR (excl. Editor/): {totalDeletableCount} archivos ({totalDeletableBytes / (1024.0 * 1024.0):F2} MB)");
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

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
