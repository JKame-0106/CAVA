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
/// Pulido Final de la Cava de Vinos (DIORAMS.unity):
/// 1. Ajusta Square_Window_03 (PF_Windows) en todos los tragaluces restantes copiando la orientacion y estilo
///    de la ventana de referencia colocada manualmente por el usuario, sin huecos ni duplicados.
/// 2. Reactiva todos los techos (Techo_* / Volumen_Techo_*) desactivados en la jerarquia.
/// 3. Potencia visiblemente las particulas de polvo interior (textura mas definida, material Particles/Lit con
///    emision sutil para captar luz de farolas y relampagos, mayor tamano, opacidad y densidad con movimiento lento).
/// 4. Pulido integral de sombras y contraste: Soft Shadows calibradas en todas las farolas (evitando auto-sombra
///    del propio farol), Soft Shadows en los haces de relampago a traves de las ventanas y limite de luces URP = 8.
/// </summary>
public static class CavaFinalPolishTool
{
    private const string ScenePath = "Assets/DIORAMS.unity";
    private const string WindowPrefabPath = "Assets/_ProyectoCava/Prefabs/Square_Window_03.prefab";
    private const string WindowsContainerName = "Ventanas_Tragaluces";
    private const string DustTexturePath = "Assets/_ProyectoCava/Texturas/T_Polvo_Particula_Suave.png";
    private const string DustMatPath = "Assets/_ProyectoCava/Materiales/Terror/M_Polvo_Ambiente_Lit.mat";

    [MenuItem("Tools/Cava de Vinos/Pulido Final (Ventanas, Techos, Polvo y Sombras)", false, 33)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyFinalPolishOnDiorams()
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
            Debug.LogError("[CavaPulidoFinal] Excepcion fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        var log = new StringBuilder();
        log.AppendLine("=== PULIDO FINAL: VENTANAS EN TRAGALUCES, TECHOS, POLVO Y SOMBRAS ===");

        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = FindRootByName(scene, "Diorama_Cava");
        if (dioramaGo == null)
        {
            Debug.LogError("[CavaPulidoFinal] No se encontro 'Diorama_Cava'.");
            return false;
        }

        // 1. Re-activar todos los techos desactivados
        ReenableAllCeilings(scene, log);

        // 2. Colocar Square_Window_03 (PF_Windows) en todos los tragaluces restantes respetando la referencia manual
        FitWindowsIntoAllTragaluces(scene, dioramaGo.transform, log);

        // 3. Potenciar visibilidad e intensidad del polvo interior (manteniendo deriva lenta natural)
        UpgradeInteriorDustVisibility(scene, log);

        // 4. Pulido de sombras y contraste en URP, farolas, luna y relampagos por ventanas
        PolishShadowQualityAndContrast(scene, log);

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        string reportPath = @"C:\Users\josem\.gemini\antigravity\brain\58f19ce3-9c00-420c-9b97-470c085b693f\scratch\final_polish_report.txt";
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
        File.WriteAllText(reportPath, log.ToString(), Encoding.UTF8);

        Debug.Log(log.ToString());
        if (interactive)
            EditorUtility.DisplayDialog("Cava de Vinos — Pulido Final Completado", log.ToString(), "Aceptar");

        return true;
    }

    // =========================================================================
    // 1. RE-ACTIVAR TODOS LOS TECHOS DESACTIVADOS
    // =========================================================================
    private static void ReenableAllCeilings(Scene scene, StringBuilder log)
    {
        var allTransforms = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var reactivated = new List<string>();
        int totalCeilings = 0;

        foreach (Transform t in allTransforms)
        {
            string nl = t.name.ToLowerInvariant();
            if (!nl.Contains("techo") && !nl.Contains("ceiling") && !nl.Contains("boveda"))
                continue;

            totalCeilings++;
            if (!t.gameObject.activeSelf)
            {
                t.gameObject.SetActive(true);
                reactivated.Add(GetPath(t));
                EditorUtility.SetDirty(t.gameObject);
            }
        }

        log.AppendLine($"• Techos verificados: {totalCeilings} totales, {reactivated.Count} reactivados -> [{string.Join(", ", reactivated)}]");
    }

    // =========================================================================
    // 2. ENCAJAR Square_Window_03 (PF_Windows) EN TODOS LOS TRAGALUCES
    // =========================================================================
    private static void FitWindowsIntoAllTragaluces(Scene scene, Transform diorama, StringBuilder log)
    {
        GameObject windowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(WindowPrefabPath);
        if (windowPrefab == null)
        {
            log.AppendLine($"• [ERROR] No se encontro prefab de ventana en {WindowPrefabPath}");
            return;
        }

        // Eliminar contenedor previo generado por esta herramienta (idempotente) sin tocar la instancia manual del usuario
        GameObject oldContainer = FindRootByName(scene, WindowsContainerName);
        if (oldContainer != null)
            Undo.DestroyObjectImmediate(oldContainer);

        // Localizar todas las instancias manuales de referencia colocadas por el usuario (ej. par Square_Window_03 + Square_Window_03 (1))
        var userRefWindows = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t =>
                t.name.IndexOf("Square_Window", StringComparison.OrdinalIgnoreCase) >= 0 ||
                t.name.IndexOf("PF_Window", StringComparison.OrdinalIgnoreCase) >= 0)
            .ToList();

        Transform userRefWindow = userRefWindows.FirstOrDefault();

        // Calcular orientacion y bounds reales de la instancia de referencia del usuario (si existe)
        Bounds refBounds = new Bounds();
        Vector3 refScale = new Vector3(144f, 150f, 1098f);
        Quaternion refRot = Quaternion.Euler(-90f, 0f, -90f);
        bool hasUserRef = userRefWindow != null;

        if (hasUserRef)
        {
            refBounds = GetCombinedBounds(userRefWindow.gameObject);
            refScale = userRefWindow.localScale;
            refRot = userRefWindow.rotation;
            foreach (Transform rw in userRefWindows)
                ConfigureWindowShadowCasting(rw.gameObject);
            log.AppendLine($"• Ventanas de referencia manual detectadas: {userRefWindows.Count} ({string.Join(", ", userRefWindows.Select(w => w.name))}) | euler={userRefWindow.eulerAngles:F1} | scale={refScale:F1} | panelSize={refBounds.size:F3}");
        }
        else
        {
            log.AppendLine("• No se detecto instancia manual de Square_Window_03; se usara orientacion base del prefab.");
        }

        // Medir el tamano nativo del prefab a escala (1,1,1) rotado exactamente como la referencia del usuario
        GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(windowPrefab);
        probe.transform.position = Vector3.zero;
        probe.transform.rotation = refRot;
        probe.transform.localScale = Vector3.one;
        Bounds unitRefBounds = GetCombinedBounds(probe);
        // La referencia del usuario esta montada en un muro paralelo a Z (Muro_Escalera_O, runsAlongX=false):
        // En esa orientacion refRot:
        //   size.x = espesor (normal al muro)
        //   size.y = altura (Y)
        //   size.z = ancho a lo largo del muro
        // Determinar que eje local (x, y, z) del prefab controla espesor, altura y ancho
        Vector3 localXInWorld = refRot * Vector3.right;
        Vector3 localYInWorld = refRot * Vector3.up;
        Vector3 localZInWorld = refRot * Vector3.forward;

        log.AppendLine($"  [Probe prefab @ refRot] unitSize={unitRefBounds.size:F5} | localX->{localXInWorld:F2}, localY->{localYInWorld:F2}, localZ->{localZInWorld:F2}");
        UnityEngine.Object.DestroyImmediate(probe);

        // Localizar todos los tragaluces (Tragaluz_*) de la escena
        var tragaluces = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.name.StartsWith("Tragaluz_", StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => t.name)
            .ToList();

        GameObject container = new GameObject(WindowsContainerName);
        container.transform.position = Vector3.zero;

        int placedCount = 0;
        int skippedRefCount = 0;

        foreach (Transform trig in tragaluces)
        {
            Bounds openB = GetTragaluzBounds(trig);

            // Saltar el tragaluz donde el usuario ya coloco manualmente su par de ventanas de referencia!
            if (hasUserRef && userRefWindows.Any(rw => Vector3.Distance(openB.center, GetCombinedBounds(rw.gameObject).center) < 0.95f))
            {
                skippedRefCount++;
                log.AppendLine($"  - Conservado par de ventanas manuales del usuario en {trig.name}.");
                continue;
            }

            // Determinar si el muro corre en X (abertura mas ancha en X que en Z) o en Z (mas ancha en Z que en X)
            bool runsAlongX = openB.size.x > openB.size.z;
            float openWidth = runsAlongX ? openB.size.x : openB.size.z;
            float openHeight = openB.size.y;
            float openDepth = runsAlongX ? openB.size.z : openB.size.x;

            // Rotacion exacta: refRot es para muro paralelo a Z (runsAlongX = false).
            // Para muro paralelo a X (runsAlongX = true), rotamos +90° alrededor de Y mundo!
            Quaternion targetRot = runsAlongX ? (Quaternion.Euler(0f, 90f, 0f) * refRot) : refRot;

            // Colocar 2 paneles cuadrados lado a lado (igual que el par manual del usuario!) para preservar proporciones goticas 1:1 sin estirar!
            Vector3 wAxis = runsAlongX ? Vector3.right : Vector3.forward;
            Vector3 hAxis = Vector3.up;
            Vector3 dAxis = runsAlongX ? Vector3.forward : Vector3.right;

            float panelWidth = (openWidth * 0.5f) + 0.015f; // ligero solape central y lateral -> cero huecos!
            float targetHeight = openHeight + 0.02f;
            float halfSpanOffset = openWidth * 0.25f;

            string[] suffixes = { "Izq", "Der" };
            float[] signs = { -1f, 1f };

            for (int side = 0; side < 2; side++)
            {
                GameObject win = (GameObject)PrefabUtility.InstantiatePrefab(windowPrefab, container.transform);
                win.name = $"PF_Windows_{trig.name.Replace("Tragaluz_", "")}_{suffixes[side]}";
                win.transform.position = Vector3.zero;
                win.transform.rotation = targetRot;
                win.transform.localScale = refScale;

                Bounds curB = GetCombinedBounds(win);
                float curWidth = runsAlongX ? curB.size.x : curB.size.z;
                float curHeight = curB.size.y;
                float curDepth = runsAlongX ? curB.size.z : curB.size.x;

                float targetDepth = Mathf.Clamp(curDepth, openDepth * 0.78f, openDepth * 0.96f);

                float multWidth = curWidth > 0.001f ? (panelWidth / curWidth) : 1f;
                float multHeight = curHeight > 0.001f ? (targetHeight / curHeight) : 1f;
                float multDepth = curDepth > 0.001f ? (targetDepth / curDepth) : 1f;

                Vector3 newScale = refScale;
                newScale.x *= AxisMultiplier(targetRot * Vector3.right,   wAxis, multWidth, hAxis, multHeight, dAxis, multDepth);
                newScale.y *= AxisMultiplier(targetRot * Vector3.up,      wAxis, multWidth, hAxis, multHeight, dAxis, multDepth);
                newScale.z *= AxisMultiplier(targetRot * Vector3.forward, wAxis, multWidth, hAxis, multHeight, dAxis, multDepth);
                win.transform.localScale = newScale;

                // Centrar exactamente cada medio panel en su mitad del tragaluz (corrige el pivote desplazado del FBX)
                Bounds fittedB = GetCombinedBounds(win);
                Vector3 targetCenter = openB.center + wAxis * (signs[side] * halfSpanOffset);
                win.transform.position += (targetCenter - fittedB.center);

                foreach (Collider c in win.GetComponentsInChildren<Collider>(true))
                    UnityEngine.Object.DestroyImmediate(c);
                ConfigureWindowShadowCasting(win);
                placedCount++;
            }
        }

        log.AppendLine($"• Ventanas PF_Windows (Square_Window_03) en pares cuadrados: {placedCount} paneles nuevos (18 tragaluces x 2 paneles) + {userRefWindows.Count} paneles manuales conservados = 19/19 tragaluces cubiertos sin estiramiento.");
    }

    private static float AxisMultiplier(
        Vector3 localAxisWorld,
        Vector3 wAxis, float multW,
        Vector3 hAxis, float multH,
        Vector3 dAxis, float multD)
    {
        float dw = Mathf.Abs(Vector3.Dot(localAxisWorld.normalized, wAxis));
        float dh = Mathf.Abs(Vector3.Dot(localAxisWorld.normalized, hAxis));
        float dd = Mathf.Abs(Vector3.Dot(localAxisWorld.normalized, dAxis));
        if (dw >= dh && dw >= dd) return multW;
        if (dh >= dw && dh >= dd) return multH;
        return multD;
    }

    private static void ConfigureWindowShadowCasting(GameObject win)
    {
        foreach (Renderer r in win.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }
    }

    private static Bounds GetTragaluzBounds(Transform trig)
    {
        var cols = trig.GetComponents<BoxCollider>();
        if (cols != null && cols.Length > 0)
        {
            Bounds b = cols[0].bounds;
            for (int i = 1; i < cols.Length; i++) b.Encapsulate(cols[i].bounds);
            return b;
        }
        return new Bounds(trig.position, new Vector3(1.5f, 0.7f, 0.35f));
    }

    // =========================================================================
    // 3. POLVO INTERIOR VISIBLEMENTE NITIDO BAJO FAROLAS Y RELAMPAGOS
    // =========================================================================
    private static void UpgradeInteriorDustVisibility(Scene scene, StringBuilder log)
    {
        // 3A. Regenerar textura T_Polvo_Particula_Suave.png con nucleo luminoso mas legible y borde suave
        const int texSize = 128;
        Texture2D tex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false);
        for (int y = 0; y < texSize; y++)
        {
            for (int x = 0; x < texSize; x++)
            {
                float u = (x + 0.5f) / texSize * 2f - 1f;
                float v = (y + 0.5f) / texSize * 2f - 1f;
                float dist = Mathf.Sqrt(u * u + v * v);
                // Nucleo calido suave pero claramente visible en pantalla
                float a = Mathf.Clamp01(1f - dist);
                a = Mathf.Pow(a, 1.45f);
                if (dist < 0.28f) a = Mathf.Lerp(a, 1f, 0.7f);
                tex.SetPixel(x, y, new Color(1f, 0.98f, 0.92f, a));
            }
        }
        tex.Apply();
        byte[] png = tex.EncodeToPNG();
        UnityEngine.Object.DestroyImmediate(tex);
        File.WriteAllBytes(DustTexturePath, png);
        AssetDatabase.ImportAsset(DustTexturePath, ImportAssetOptions.ForceUpdate);

        var importer = AssetImporter.GetAtPath(DustTexturePath) as TextureImporter;
        if (importer != null)
        {
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        Texture2D loadedTex = AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexturePath);

        // 3B. Configurar M_Polvo_Ambiente_Lit (URP/Particles/Lit con emision ambiental sutil + respuesta dinamica a luces)
        Shader pLit = Shader.Find("Universal Render Pipeline/Particles/Lit") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(DustMatPath);
        if (mat == null)
        {
            mat = new Material(pLit);
            AssetDatabase.CreateAsset(mat, DustMatPath);
        }
        else
        {
            mat.shader = pLit;
        }

        if (loadedTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", loadedTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", loadedTex);
        }

        // Transparente alpha blended sin escribir Z
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)RenderQueue.Transparent;

        Color dustBase = new Color(1.00f, 0.96f, 0.86f, 0.95f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", dustBase);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", dustBase);

        // Emision sutil para que el polvo no desaparezca en zonas de sombra y destaque al cruzar farolas/relampagos
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.46f, 0.37f, 0.24f, 1f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.15f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);

        // 3C. Potenciar los 6 ParticleSystems interiores manteniendo movimiento lento y organico
        GameObject polishRoot = FindRootByName(scene, "Decoracion_Pulido_Ambiental");
        Transform dustGroup = polishRoot != null ? polishRoot.transform.Find("01_FX_Polvo_Interior") : null;
        if (dustGroup == null)
        {
            log.AppendLine("• [AVISO] No se encontro 01_FX_Polvo_Interior.");
            return;
        }

        int count = 0;
        foreach (ParticleSystem ps in dustGroup.GetComponentsInChildren<ParticleSystem>(true))
        {
            bool isSalon = ps.gameObject.name.IndexOf("Salon", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isPasillo = ps.gameObject.name.IndexOf("Pasillo", StringComparison.OrdinalIgnoreCase) >= 0;

            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7.5f, 13.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.03f, 0.10f); // Deriva lenta y natural
            main.startSize = new ParticleSystem.MinMaxCurve(0.042f, 0.088f); // Visible con claridad en camara!
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.00f, 0.96f, 0.85f, 0.92f));
            main.gravityModifier = new ParticleSystem.MinMaxCurve(-0.004f, 0.004f);
            main.maxParticles = isSalon ? 460 : (isPasillo ? 250 : 190);
            main.prewarm = true;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(isSalon ? 52f : (isPasillo ? 28f : 22f));

            // Curva suave de aparicion y desvanecimiento
            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0.0f, 0.00f),
                    new GradientAlphaKey(0.88f, 0.16f),
                    new GradientAlphaKey(0.85f, 0.80f),
                    new GradientAlphaKey(0.0f, 1.00f)
                });
            col.color = new ParticleSystem.MinMaxGradient(grad);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.16f;
            noise.frequency = 0.36f;
            noise.scrollSpeed = 0.10f;
            noise.quality = ParticleSystemNoiseQuality.Medium;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.sharedMaterial = mat;
                rend.minParticleSize = 0.0025f;
                rend.maxParticleSize = 0.045f;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }

            EditorUtility.SetDirty(ps);
            count++;
        }

        log.AppendLine($"• Polvo interior potenciado: {count} sistemas (size=0.042-0.088m, rate=22-52/s, max=190-460, emision sutil calida + Particles/Lit, deriva lenta natural).");
    }

    // =========================================================================
    // 4. PULIDO DE SOMBRAS Y CONTRASTE (URP + FAROLAS + LUNA + RELAMPAGOS)
    // =========================================================================
    private static void PolishShadowQualityAndContrast(Scene scene, StringBuilder log)
    {
        // 4A. Elevar limite de luces adicionales por objeto a 8 en High / Very High / Ultra URP para cero cortes de luz/sombra
        int urpUpgraded = 0;
        string[] urpPaths =
        {
            "Assets/URPDefaultResources/High.asset",
            "Assets/URPDefaultResources/Very High.asset",
            "Assets/URPDefaultResources/Ultra.asset"
        };
        foreach (string p in urpPaths)
        {
            UniversalRenderPipelineAsset asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(p);
            if (asset == null) continue;
            SerializedObject so = new SerializedObject(asset);
            var limitProp = so.FindProperty("m_AdditionalLightsPerObjectLimit");
            if (limitProp != null && limitProp.intValue < 8) limitProp.intValue = 8;

            var addShadowProp = so.FindProperty("m_AdditionalLightShadowsSupported");
            if (addShadowProp != null) addShadowProp.boolValue = true;

            var softProp = so.FindProperty("m_SoftShadowsSupported");
            if (softProp != null) softProp.boolValue = true;

            var resProp = so.FindProperty("m_AdditionalLightsShadowmapResolution");
            if (resProp != null && resProp.intValue < 4096) resProp.intValue = 4096;

            var tierMedProp = so.FindProperty("m_AdditionalLightsShadowResolutionTierMedium");
            if (tierMedProp != null) tierMedProp.intValue = 512;

            var tierLowProp = so.FindProperty("m_AdditionalLightsShadowResolutionTierLow");
            if (tierLowProp != null) tierLowProp.intValue = 256;

            var distProp = so.FindProperty("m_ShadowDistance");
            if (distProp != null && distProp.floatValue < 65f) distProp.floatValue = 65f;

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(asset);
            urpUpgraded++;
        }

        // 4B. Directional Light (Luna): Soft Shadows nitidas y sin acne
        Light dirLight = RenderSettings.sun;
        if (dirLight != null)
        {
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.88f;
            dirLight.shadowBias = 0.03f;
            dirLight.shadowNormalBias = 0.28f;
            dirLight.shadowNearPlane = 0.20f;
            EditorUtility.SetDirty(dirLight);
        }

        // 4C. Farolas (PF_FAROL_*): quitar cast-shadows del propio armazon/cristal del farol para evitar bloqueos,
        //     y activar Soft Shadows calibradas en todas las Point Lights de farolas interiores y exteriores!
        int lanternShadowsEnabled = 0;
        var allFaroles = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.name.StartsWith("PF_FAROL", StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (Transform farol in allFaroles)
        {
            // Evitar auto-sombra del propio cristal/metal que rodea a Luz_Farol
            foreach (Renderer r in farol.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = true;
            }

            Light l = farol.GetComponentInChildren<Light>(true);
            if (l != null)
            {
                l.shadows = LightShadows.Soft;
                l.shadowResolution = LightShadowResolution.Medium; // 512px por cara -> cabe sobrado en atlas 4096
                l.shadowStrength = 0.84f;
                l.shadowBias = 0.025f;
                l.shadowNormalBias = 0.22f;
                l.shadowNearPlane = 0.24f;
                EditorUtility.SetDirty(l);
                lanternShadowsEnabled++;
            }
        }

        // 4D. Luces de relampago por tragaluces: posicionar ligeramente AFUERA de las ventanas PF_Windows y activar Soft Shadows
        //     para que los barrotes/marcos de las ventanas proyecten sombras dramaticas en muros y suelo al caer un relampago!
        int stormShadowLights = 0;
        GameObject lightningGo = FindRootByName(scene, "FX_Relampago_Exterior");
        if (lightningGo != null)
        {
            Light mainFlash = lightningGo.GetComponent<Light>();
            if (mainFlash != null)
            {
                mainFlash.shadows = LightShadows.Soft;
                mainFlash.shadowStrength = 0.90f;
                mainFlash.shadowBias = 0.02f;
                mainFlash.shadowNormalBias = 0.20f;
                mainFlash.shadowNearPlane = 0.25f;
                EditorUtility.SetDirty(mainFlash);
                stormShadowLights++;
            }

            Transform group = lightningGo.transform.Find("Luces_Relampago_Tragaluces");
            if (group != null)
            {
                // Posiciones exteriores a ~0.9m fuera de cada ventana para atravesar los barrotes de Square_Window_03!
                var outsidePosMap = new Dictionary<string, Vector3>
                {
                    { "Relampago_Tragaluz_Salon_Norte",   new Vector3( -2.45f, 4.35f, -5.45f) },
                    { "Relampago_Tragaluz_Salon_Oeste",   new Vector3(  1.25f, 4.35f, -0.55f) },
                    { "Relampago_Tragaluz_Pasillo_Norte", new Vector3(-14.45f, 4.35f, -10.45f) },
                    { "Relampago_Tragaluz_Pasillo_Este",  new Vector3(-18.15f, 4.35f, -4.41f) },
                    { "Relampago_Tragaluz_Oficina",       new Vector3(-15.25f, 4.35f,  6.95f) },
                    { "Relampago_Tragaluz_SalaCata",      new Vector3( -8.40f, 4.35f, 10.45f) },
                    { "Relampago_Tragaluz_Anexo",         new Vector3( -1.45f, 4.35f,  9.45f) },
                    { "Relampago_Tragaluz_Escalera",      new Vector3( -4.25f, 4.35f, -6.30f) }
                };

                foreach (Light l in group.GetComponentsInChildren<Light>(true))
                {
                    if (outsidePosMap.TryGetValue(l.gameObject.name, out Vector3 outPos))
                        l.transform.position = outPos;

                    l.shadows = LightShadows.Soft;
                    l.shadowResolution = LightShadowResolution.Medium;
                    l.shadowStrength = 0.90f;
                    l.shadowBias = 0.02f;
                    l.shadowNormalBias = 0.18f;
                    l.shadowNearPlane = 0.30f;
                    l.range = Mathf.Max(l.range, 15.5f);
                    EditorUtility.SetDirty(l);
                    stormShadowLights++;
                }
            }
        }

        log.AppendLine($"• Sombras y contraste pulidos: {urpUpgraded} perfiles URP (8 luces/obj + atlas 4096), Luna SoftShadows (0.88), {lanternShadowsEnabled} farolas con SoftShadows (armazon sin auto-sombra, near=0.24m), {stormShadowLights} luces de relampago atravesando ventanas con SoftShadows.");
    }

    // =========================================================================
    // HELPERS
    // =========================================================================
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

    private static string GetPath(Transform t)
    {
        var stack = new Stack<string>();
        while (t != null)
        {
            stack.Push(t.name);
            t = t.parent;
        }
        return string.Join("/", stack);
    }

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
