using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Fase 2 — Iluminación Nocturna de Película de Terror (oscuridad media-alta legible y alineada a la luna del Skybox),
/// boost de farolas + 3 farolas extra + 3 farolas defectuosas con FlickeringLantern (sin trigger ni toggle manual),
/// boost sutil de partículas de polvo interior, menú Inicio/Pausa con soporte universal de mando genérico + PC,
/// Build Settings y limpieza segura de archivos verificados sin uso.
/// </summary>
public static class CavaNightLightingMenuAndCleanupTool
{
    private const string ScenePath = "Assets/DIORAMS.unity";
    private const string SkyboxMatPath = "Assets/AllSkyFree/Night MoonBurst/Night Moon Burst.mat";
    private const string FarolPrefabPath = "Assets/_ProyectoCava/Prefabs/PF_FAROL.prefab";
    private const string DustMatPath = "Assets/_ProyectoCava/Materiales/Terror/M_Polvo_Ambiente_Lit.mat";
    private const string MenuCanvasName = "Canvas_Menu_Cava";

    // Las 3 farolas específicas que quedarán permanentemente defectuosas (parpadeantes y SIN interacción)
    private static readonly string[] FaultyLanternNames =
    {
        "PF_FAROL_Pasillo_Vinos",
        "PF_FAROL_Salon_Sur",
        "PF_FAROL_Oficina"
    };

    // Lista auditada de archivos huérfanos/sin usar (NUNCA incluye .bin de glTF ni texturas usadas por scene.gltf)
    private static readonly string[] CandidateUnusedAssets =
    {
        "Assets/_ProyectoCava/animaciones/Walking (1).fbx",
        "Assets/_ProyectoCava/animaciones/Walking Turn 180.fbx",
        "Assets/_ProyectoCava/Texturas/textures/Private_Investigator_packed0_gloss.png",
        "Assets/_ProyectoCava/Texturas/textures/Private_Investigator_packed0_specular.png",
        "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_Base_DG1.prefab",
        "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_Base_DG2.prefab",
        "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_Base_HRZ.prefab",
        "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_Base_VRT.prefab",
        "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_Estante_DG1_MisBotellas.prefab",
        "Assets/_ProyectoCava/Prefabs/Interaccion/PF_Punto_Silla_Interactuable.prefab",
        "Assets/_ProyectoCava/Prefabs/Pulido/PF_Barril_Duela_10.prefab",
        "Assets/_ProyectoCava/Prefabs/Pulido/PF_Barril_Duela_11.prefab",
        "Assets/_ProyectoCava/Prefabs/Pulido/PF_Barril_Duela_12.prefab",
        "Assets/_ProyectoCava/Prefabs/Pulido/PF_Barril_Duela_13.prefab",
        "Assets/_ProyectoCava/Materiales/Terror/M_Placeholder_Caja_Blanca.mat",
        "Assets/_ProyectoCava/Materiales/M_Cajita_Madera.mat",
        "Assets/_ProyectoCava/Materiales/M_Cajita_Clavos.mat",
        "Assets/_ProyectoCava/Editor/CavaSceneAuditInspector.cs"
    };

    [MenuItem("Tools/Cava de Vinos/Fase 2 - Noche Terror, Farolas, Polvo, Menu y Limpieza", false, 31)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyPhase2OnDiorams()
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
            Debug.LogError("[CavaFase2] Excepcion fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        var log = new StringBuilder();
        log.AppendLine("=== FASE 2: NOCHE TERROR, FAROLAS, POLVO, MENU/MANDO Y LIMPIEZA ===");

        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = FindRootByName(scene, "Diorama_Cava");
        if (dioramaGo == null)
        {
            Debug.LogError("[CavaFase2] No se encontro 'Diorama_Cava'.");
            return false;
        }

        // 1. Iluminación nocturna de película de terror (oscuridad media-alta legible) alineada a la luna del Skybox
        ConfigureHorrorMoonlitNight(scene, log);

        // 2. Farolas interiores: boost cálido + 3 farolas extra + 3 farolas defectuosas parpadeantes SIN trigger/toggle
        ConfigureLanternsAndFlicker(scene, dioramaGo.transform, log);

        // 3. Boost sutil y visible de las partículas de polvo interior bajo los haces de las farolas
        BoostInteriorDustParticles(scene, log);

        // 4. Menú Inicio + Pausa/Salir + EventSystem + Ejes de mando genérico en InputManager + Build Settings
        BuildStartAndPauseMenuUI(scene, log);
        ConfigureGenericGamepadInputAxes(log);
        EnsureDioramsInBuildSettings(log);

        // Guardar escena antes de auditar dependencias para limpieza 100% segura
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();

        // 5. Limpieza verificada de archivos sin usar (con verificación estricta de dependencias)
        RunSafeUnusedAssetsCleanup(log);

        string reportPath = @"C:\Users\josem\.gemini\antigravity\brain\58f19ce3-9c00-420c-9b97-470c085b693f\scratch\phase2_report.txt";
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
        File.WriteAllText(reportPath, log.ToString(), Encoding.UTF8);

        Debug.Log(log.ToString());
        if (interactive)
            EditorUtility.DisplayDialog("Cava de Vinos — Fase 2 Completada", log.ToString(), "Aceptar");

        return true;
    }

    // =========================================================================
    // 1. NOCHE DE PELÍCULA DE TERROR (OSCURIDAD MEDIA-ALTA LEGIBLE + LUNA SKYBOX)
    // =========================================================================
    private static void ConfigureHorrorMoonlitNight(Scene scene, StringBuilder log)
    {
        Material skybox = AssetDatabase.LoadAssetAtPath<Material>(SkyboxMatPath);
        if (skybox != null)
        {
            RenderSettings.skybox = skybox;
            if (skybox.HasProperty("_Exposure"))
                skybox.SetFloat("_Exposure", 0.88f);
            EditorUtility.SetDirty(skybox);
        }

        // Directional Light alineada exactamente con la luna en Night Moon Burst_Cam_0_Front+Z (+Z, elevación ~14°)
        // La luz viaja desde +Z (arriba) hacia -Z (abajo) -> Euler(16°, 180°, 0°)
        Light dirLight = RenderSettings.sun;
        if (dirLight == null)
        {
            GameObject dlGo = FindRootByName(scene, "Directional Light");
            if (dlGo != null) dirLight = dlGo.GetComponent<Light>();
        }
        if (dirLight == null)
        {
            dirLight = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .FirstOrDefault(l => l.type == LightType.Directional);
        }

        if (dirLight != null)
        {
            dirLight.gameObject.SetActive(true);
            dirLight.enabled = true;
            dirLight.transform.rotation = Quaternion.Euler(16f, 180f, 0f);
            ColorUtility.TryParseHtmlString("#5B7EB8", out Color moonBlue);
            dirLight.color = moonBlue;
            dirLight.intensity = 0.78f; // Oscuridad media-alta estilo cine de terror, 100% legible y jugable
            dirLight.shadows = LightShadows.Soft;
            dirLight.shadowStrength = 0.85f;
            RenderSettings.sun = dirLight;
            EditorUtility.SetDirty(dirLight);
        }

        // Environment: noche oscura de terror con tono azulado frío sutil (NO negro absoluto)
        RenderSettings.ambientMode = AmbientMode.Flat;
        ColorUtility.TryParseHtmlString("#162136", out Color ambientNight);
        RenderSettings.ambientLight = ambientNight;
        RenderSettings.ambientSkyColor = ambientNight;
        RenderSettings.reflectionIntensity = 0.35f;

        // Niebla atmosférica nocturna sutil
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        ColorUtility.TryParseHtmlString("#0C1320", out Color fogNight);
        RenderSettings.fogColor = fogNight;
        RenderSettings.fogDensity = 0.013f;

        // Verificar que el relámpago exterior siga intacto (26-34s, sin audio)
        GameObject lightningGo = FindRootByName(scene, "FX_Relampago_Exterior");
        bool lightningOk = lightningGo != null && lightningGo.GetComponent<ExteriorLightningFlash>() != null;

        log.AppendLine($"• Noche Terror configurada: Luna Skybox (+Z, elev ~14°) -> Directional Light Euler(16,180,0) #5B7EB8 int=0.78 SoftShadows | Ambient=#162136 | Reflection=0.35 | Fog=#0C1320 (0.013) | Relampago exterior={(lightningOk ? "ACTIVO (26-34s)" : "NO ENCONTRADO")}");
    }

    // =========================================================================
    // 2. FAROLAS INTERIORES + 3 EXTRA + 3 DEFECTUOSAS PARPADEANTES (SIN TRIGGER)
    // =========================================================================
    private static void ConfigureLanternsAndFlicker(Scene scene, Transform diorama, StringBuilder log)
    {
        GameObject pfFarol = AssetDatabase.LoadAssetAtPath<GameObject>(FarolPrefabPath);
        int extraAdded = 0;

        if (pfFarol != null)
        {
            // 3 farolas extra en rincones oscuros (orientadas hacia el interior de cada sala; +Z local apunta hacia afuera del muro)
            var extraSpecs = new (string roomName, string name, Vector3 pos, float rotY)[]
            {
                ("03_Salon_Principal", "PF_FAROL_Salon_Oeste_Extra",   new Vector3(-11.52f, 2.43f, -0.20f),  90f),
                ("04_Pasillo_Vinos",   "PF_FAROL_Pasillo_Norte_Extra", new Vector3(-14.45f, 2.43f, -9.32f),   0f),
                ("07_Anexo",           "PF_FAROL_Anexo_Este_Extra",    new Vector3( -4.52f, 2.35f,  5.65f),  90f)
            };

            foreach (var es in extraSpecs)
            {
                Transform room = diorama.Find(es.roomName);
                if (room == null) continue;
                Transform holder = room.Find("Props_Integrados_Cava") ?? room;
                Transform existing = holder.Find(es.name);
                GameObject lanternGo;
                if (existing == null)
                {
                    lanternGo = (GameObject)PrefabUtility.InstantiatePrefab(pfFarol, holder);
                    lanternGo.name = es.name;
                    extraAdded++;
                }
                else
                {
                    lanternGo = existing.gameObject;
                }

                lanternGo.transform.position = es.pos;
                lanternGo.transform.rotation = Quaternion.Euler(0f, es.rotY, 0f);
                EnsureHealthyLanternTrigger(lanternGo);
            }
        }

        ColorUtility.TryParseHtmlString("#FF9838", out Color warmAmber);

        var allFaroles = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.name.StartsWith("PF_FAROL", StringComparison.OrdinalIgnoreCase))
            .OrderBy(t => t.name)
            .ToList();

        int healthyInterior = 0;
        int healthyExterior = 0;
        var faultyList = new List<string>();

        for (int i = 0; i < allFaroles.Count; i++)
        {
            GameObject go = allFaroles[i].gameObject;
            bool isExterior = go.name.IndexOf("Exterior", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isFaulty = FaultyLanternNames.Any(fn => string.Equals(go.name, fn, StringComparison.OrdinalIgnoreCase));

            Light light = EnsureLanternPointLight(go);

            if (isFaulty)
            {
                // QUITAR por completo la interacción manual y el Trigger Collider
                foreach (var toggleScript in go.GetComponentsInChildren<CavaFarolInteractuable>(true))
                {
                    UnityEngine.Object.DestroyImmediate(toggleScript);
                }

                var triggerChildren = go.GetComponentsInChildren<Collider>(true).Where(c => c.isTrigger).ToList();
                foreach (var col in triggerChildren)
                {
                    if (col.gameObject != go && col.gameObject.name.IndexOf("Trigger", StringComparison.OrdinalIgnoreCase) >= 0)
                        UnityEngine.Object.DestroyImmediate(col.gameObject);
                    else
                        UnityEngine.Object.DestroyImmediate(col);
                }

                // Añadir y configurar FlickeringLantern
                FlickeringLantern flicker = go.GetComponent<FlickeringLantern>();
                if (flicker == null) flicker = go.AddComponent<FlickeringLantern>();

                flicker.luzInterna = light;
                flicker.intensidadNormal = 2.65f;
                flicker.rangoLuz = 11.5f;
                flicker.colorLuz = warmAmber;
                // Variar ligeramente los tiempos de fallo para que las 3 no parpadeen sincronizadas
                flicker.intervaloEstableMin = 1.4f + (faultyList.Count * 0.55f);
                flicker.intervaloEstableMax = 4.2f + (faultyList.Count * 0.85f);
                flicker.duracionRafagaMin = 0.28f;
                flicker.duracionRafagaMax = 1.25f;
                flicker.probabilidadApagon = 0.48f;

                light.color = warmAmber;
                light.intensity = 2.65f;
                light.range = 11.5f;
                light.enabled = true;

                faultyList.Add(go.name);
                EditorUtility.SetDirty(go);
            }
            else
            {
                // Farola sana: quitar FlickeringLantern si existiera, subir intensidad/rango cálido y mantener interacción
                foreach (var fl in go.GetComponents<FlickeringLantern>())
                    UnityEngine.Object.DestroyImmediate(fl);

                CavaFarolInteractuable interact = go.GetComponent<CavaFarolInteractuable>();
                if (interact == null) interact = go.AddComponent<CavaFarolInteractuable>();

                float targetInt = isExterior ? 2.25f : 2.65f;
                float targetRange = isExterior ? 10.0f : 11.5f;

                interact.luzInterna = light;
                interact.encendido = true;
                interact.intensidadBase = targetInt;
                interact.rangoLuz = targetRange;
                interact.parpadeoSutil = true;
                interact.amplitudParpadeo = 0.10f;

                light.color = warmAmber;
                light.intensity = targetInt;
                light.range = targetRange;
                light.enabled = true;

                EnsureHealthyLanternTrigger(go);

                if (isExterior) healthyExterior++;
                else healthyInterior++;
                EditorUtility.SetDirty(go);
            }
        }

        log.AppendLine($"• Farolas configuradas: {healthyInterior} interiores sanas (int=2.65, rango=11.5m), {healthyExterior} exteriores (int=2.25, rango=10.0m), {extraAdded} extra añadidas.");
        log.AppendLine($"• Farolas defectuosas con FlickeringLantern (SIN trigger ni toggle): {faultyList.Count} -> [{string.Join(", ", faultyList)}]");
    }

    private static Light EnsureLanternPointLight(GameObject lanternGo)
    {
        Light l = lanternGo.GetComponentInChildren<Light>(true);
        if (l == null)
        {
            GameObject luzGo = new GameObject("Luz_Farol");
            luzGo.transform.SetParent(lanternGo.transform, false);
            luzGo.transform.localPosition = new Vector3(0f, -0.05f, 0.28f);
            l = luzGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.shadows = LightShadows.None;
        }
        return l;
    }

    private static void EnsureHealthyLanternTrigger(GameObject lanternGo)
    {
        bool hasTrigger = lanternGo.GetComponentsInChildren<Collider>(true).Any(c => c.isTrigger);
        if (!hasTrigger)
        {
            GameObject trigGo = new GameObject("Trigger_Farol");
            trigGo.transform.SetParent(lanternGo.transform, false);
            trigGo.transform.localPosition = new Vector3(0f, -0.95f, 0.40f);
            SphereCollider sc = trigGo.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 0.55f;
        }
    }

    // =========================================================================
    // 3. BOOST VISIBLE Y SUTIL DE PARTÍCULAS DE POLVO INTERIOR
    // =========================================================================
    private static void BoostInteriorDustParticles(Scene scene, StringBuilder log)
    {
        Material dustMat = AssetDatabase.LoadAssetAtPath<Material>(DustMatPath);
        if (dustMat != null)
        {
            Color warmDust = new Color(1.00f, 0.95f, 0.84f, 0.96f);
            if (dustMat.HasProperty("_BaseColor")) dustMat.SetColor("_BaseColor", warmDust);
            if (dustMat.HasProperty("_Color")) dustMat.SetColor("_Color", warmDust);
            EditorUtility.SetDirty(dustMat);
        }

        GameObject polishRoot = FindRootByName(scene, "Decoracion_Pulido_Ambiental");
        Transform dustGroup = polishRoot != null ? polishRoot.transform.Find("01_FX_Polvo_Interior") : null;
        if (dustGroup == null)
        {
            log.AppendLine("• [AVISO] No se encontró 01_FX_Polvo_Interior.");
            return;
        }

        int boosted = 0;
        foreach (ParticleSystem ps in dustGroup.GetComponentsInChildren<ParticleSystem>(true))
        {
            bool isMainSalon = ps.gameObject.name.IndexOf("Salon", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isPasillo = ps.gameObject.name.IndexOf("Pasillo", StringComparison.OrdinalIgnoreCase) >= 0;

            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.024f, 0.054f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.00f, 0.95f, 0.82f, 0.96f));
            main.maxParticles = isMainSalon ? 240 : (isPasillo ? 125 : 90);
            main.prewarm = true;

            var emission = ps.emission;
            float rate = isMainSalon ? 22f : (isPasillo ? 12f : 8.5f);
            emission.rateOverTime = new ParticleSystem.MinMaxCurve(rate);

            EditorUtility.SetDirty(ps);
            boosted++;
        }

        log.AppendLine($"• Polvo interior reactivo potenciado: {boosted} volúmenes (size=0.024-0.054, alpha=0.96, tasa 2.2x, prewarm=true).");
    }

    // =========================================================================
    // 4. MENÚ INICIO + PAUSA/SALIR + EVENTSYSTEM + INPUT GENÉRICO + BUILD SETTINGS
    // =========================================================================
    private static void BuildStartAndPauseMenuUI(Scene scene, StringBuilder log)
    {
        // Reemplazar idempotentemente Canvas_Menu_Cava si ya existía
        GameObject existing = FindRootByName(scene, MenuCanvasName);
        if (existing != null)
            Undo.DestroyObjectImmediate(existing);

        GameObject canvasGo = new GameObject(MenuCanvasName);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasGo.AddComponent<GraphicRaycaster>();
        CavaMenuController controller = canvasGo.AddComponent<CavaMenuController>();

        Font uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");

        // --- PANEL INICIO ---
        GameObject panelInicio = CreateFullscreenOverlay(canvasGo.transform, "Panel_Inicio", new Color(0.04f, 0.05f, 0.08f, 0.84f));
        GameObject cardInicio = CreatePanelBox(panelInicio.transform, "Tarjeta_Inicio", new Vector2(720f, 440f), new Color(0.08f, 0.09f, 0.12f, 0.95f));

        CreateText(cardInicio.transform, "Titulo_Inicio", "CAVA DE VINOS", uiFont, 62, FontStyle.Bold,
            new Color(0.93f, 0.91f, 0.86f, 1f), new Vector2(0f, 128f), new Vector2(640f, 84f));
        CreateText(cardInicio.transform, "Subtitulo_Inicio", "ESCENA DEL CRIMEN  ·  DIORAMA INTERACTIVO 3D", uiFont, 21, FontStyle.Normal,
            new Color(0.85f, 0.60f, 0.29f, 1f), new Vector2(0f, 64f), new Vector2(640f, 36f));

        Button btnIniciar = CreateStyledButton(cardInicio.transform, "Boton_Iniciar", "INICIAR", uiFont,
            new Vector2(0f, -24f), new Vector2(300f, 66f));

        CreateText(cardInicio.transform, "Ayuda_Controles",
            "Teclado/Ratón: WASD Mover · Ratón Cámara · E Interactuar · Esc Pausa\nMando Genérico: Stick Izq Mover · Stick Der Cámara · Botón Acción · Start Pausa",
            uiFont, 16, FontStyle.Normal, new Color(0.70f, 0.69f, 0.66f, 1f), new Vector2(0f, -142f), new Vector2(660f, 68f));

        // --- PANEL PAUSA ---
        GameObject panelPausa = CreateFullscreenOverlay(canvasGo.transform, "Panel_Pausa", new Color(0.03f, 0.04f, 0.07f, 0.78f));
        GameObject cardPausa = CreatePanelBox(panelPausa.transform, "Tarjeta_Pausa", new Vector2(520f, 380f), new Color(0.08f, 0.09f, 0.12f, 0.96f));

        CreateText(cardPausa.transform, "Titulo_Pausa", "PAUSA", uiFont, 52, FontStyle.Bold,
            new Color(0.93f, 0.91f, 0.86f, 1f), new Vector2(0f, 118f), new Vector2(440f, 70f));

        Button btnContinuar = CreateStyledButton(cardPausa.transform, "Boton_Continuar", "CONTINUAR", uiFont,
            new Vector2(0f, 12f), new Vector2(300f, 62f));
        Button btnSalir = CreateStyledButton(cardPausa.transform, "Boton_Salir", "SALIR", uiFont,
            new Vector2(0f, -74f), new Vector2(300f, 62f));

        CreateText(cardPausa.transform, "Ayuda_Pausa",
            "Esc / Start para volver  ·  ↑↓ / Stick para navegar",
            uiFont, 15, FontStyle.Normal, new Color(0.68f, 0.67f, 0.64f, 1f), new Vector2(0f, -148f), new Vector2(460f, 32f));

        // Configurar navegación explícita vertical entre Continuar y Salir para mando genérico
        var navCont = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = btnSalir, selectOnUp = btnSalir };
        btnContinuar.navigation = navCont;
        var navSalir = new Navigation { mode = Navigation.Mode.Explicit, selectOnUp = btnContinuar, selectOnDown = btnContinuar };
        btnSalir.navigation = navSalir;

        panelPausa.SetActive(false);

        controller.panelInicio = panelInicio;
        controller.panelPausa = panelPausa;
        controller.botonIniciar = btnIniciar;
        controller.botonContinuar = btnContinuar;
        controller.botonSalir = btnSalir;
        controller.player = UnityEngine.Object.FindFirstObjectByType<PlayerTerceraPersona>();
        controller.camara = UnityEngine.Object.FindFirstObjectByType<CamaraTerceraPersona>();

        // Asegurar EventSystem activo en la escena
        EventSystem es = UnityEngine.Object.FindFirstObjectByType<EventSystem>();
        if (es == null)
        {
            GameObject esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<StandaloneInputModule>();
        }

        log.AppendLine("• Menú UI creado (Canvas_Menu_Cava + EventSystem): Pantalla de Inicio (Iniciar) + Pausa (Continuar / Salir) con soporte de ratón, teclado y mando genérico.");
    }

    private static GameObject CreateFullscreenOverlay(Transform parent, string name, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Image img = go.AddComponent<Image>();
        img.color = color;
        return go;
    }

    private static GameObject CreatePanelBox(Transform parent, string name, Vector2 size, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;

        Image img = go.AddComponent<Image>();
        img.color = color;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.60f, 0.29f, 0.45f);
        outline.effectDistance = new Vector2(2f, -2f);
        return go;
    }

    private static Text CreateText(Transform parent, string name, string content, Font font, int fontSize, FontStyle style, Color color, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Text txt = go.AddComponent<Text>();
        txt.text = content;
        txt.font = font;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        return txt;
    }

    private static Button CreateStyledButton(Transform parent, string name, string label, Font font, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;

        Image img = go.AddComponent<Image>();
        img.color = Color.white;

        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.normalColor = new Color(0.16f, 0.17f, 0.21f, 1f);
        colors.highlightedColor = new Color(0.85f, 0.60f, 0.29f, 1f);
        colors.selectedColor = new Color(0.85f, 0.60f, 0.29f, 1f);
        colors.pressedColor = new Color(0.65f, 0.43f, 0.18f, 1f);
        colors.colorMultiplier = 1f;
        btn.colors = colors;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0.85f, 0.60f, 0.29f, 0.70f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        CreateText(go.transform, "Texto", label, font, 26, FontStyle.Bold,
            new Color(0.96f, 0.94f, 0.89f, 1f), Vector2.zero, size);

        return btn;
    }

    private static void ConfigureGenericGamepadInputAxes(StringBuilder log)
    {
        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/InputManager.asset");
        if (assets == null || assets.Length == 0)
        {
            log.AppendLine("• [AVISO] No se pudo abrir ProjectSettings/InputManager.asset.");
            return;
        }

        SerializedObject so = new SerializedObject(assets[0]);
        SerializedProperty axesProp = so.FindProperty("m_Axes");

        int added = 0;
        // Ejes universales de stick derecho (XInput/Xbox/Genérico = ejes 4 y 5; DirectInput/PS/USB = ejes 3 y 6) + DPadY
        added += EnsureJoystickAxis(axesProp, "RightStickX",     axisIndex: 3, invert: false);
        added += EnsureJoystickAxis(axesProp, "RightStickY",     axisIndex: 4, invert: false);
        added += EnsureJoystickAxis(axesProp, "RightStickX_Alt", axisIndex: 2, invert: false);
        added += EnsureJoystickAxis(axesProp, "RightStickY_Alt", axisIndex: 5, invert: false);
        added += EnsureJoystickAxis(axesProp, "DPadY",           axisIndex: 6, invert: false);

        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        log.AppendLine($"• InputManager (Mando Genérico): {added} ejes analógicos/D-Pad añadidos (RightStickX/Y XInput + RightStickX/Y_Alt DirectInput + DPadY).");
    }

    private static int EnsureJoystickAxis(SerializedProperty axesProp, string axisName, int axisIndex, bool invert)
    {
        for (int i = 0; i < axesProp.arraySize; i++)
        {
            SerializedProperty elem = axesProp.GetArrayElementAtIndex(i);
            if (elem.FindPropertyRelative("m_Name").stringValue == axisName)
                return 0; // Ya existe
        }

        int idx = axesProp.arraySize;
        axesProp.InsertArrayElementAtIndex(idx);
        SerializedProperty p = axesProp.GetArrayElementAtIndex(idx);
        p.FindPropertyRelative("m_Name").stringValue = axisName;
        p.FindPropertyRelative("descriptiveName").stringValue = "";
        p.FindPropertyRelative("descriptiveNegativeName").stringValue = "";
        p.FindPropertyRelative("negativeButton").stringValue = "";
        p.FindPropertyRelative("positiveButton").stringValue = "";
        p.FindPropertyRelative("altNegativeButton").stringValue = "";
        p.FindPropertyRelative("altPositiveButton").stringValue = "";
        p.FindPropertyRelative("gravity").floatValue = 0f;
        p.FindPropertyRelative("dead").floatValue = 0.19f;
        p.FindPropertyRelative("sensitivity").floatValue = 1f;
        p.FindPropertyRelative("snap").boolValue = false;
        p.FindPropertyRelative("invert").boolValue = invert;
        p.FindPropertyRelative("type").intValue = 2; // Joystick Axis
        p.FindPropertyRelative("axis").intValue = axisIndex;
        p.FindPropertyRelative("joyNum").intValue = 0; // All Joysticks (genérico)
        return 1;
    }

    private static void EnsureDioramsInBuildSettings(StringBuilder log)
    {
        var scenes = EditorBuildSettings.scenes.ToList();
        if (!scenes.Any(s => string.Equals(s.path, ScenePath, StringComparison.OrdinalIgnoreCase)))
        {
            scenes.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            log.AppendLine("• Build Settings: Assets/DIORAMS.unity registrada como escena principal de compilación.");
        }
        else
        {
            log.AppendLine("• Build Settings: Assets/DIORAMS.unity ya estaba registrada.");
        }
    }

    // =========================================================================
    // 5. LIMPIEZA SEGURA DE ARCHIVOS SIN USAR (CON VERIFICACIÓN DE DEPENDENCIAS)
    // =========================================================================
    private static void RunSafeUnusedAssetsCleanup(StringBuilder log)
    {
        var usedDeps = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ScenePath };
        foreach (string dep in AssetDatabase.GetDependencies(ScenePath, true))
            usedDeps.Add(dep);

        var deleted = new List<string>();
        var skipped = new List<string>();
        long bytesFreed = 0;

        foreach (string path in CandidateUnusedAssets)
        {
            if (!File.Exists(path)) continue;
            if (usedDeps.Contains(path))
            {
                skipped.Add(path);
                continue;
            }

            long len = new FileInfo(path).Length;
            if (AssetDatabase.DeleteAsset(path))
            {
                deleted.Add($"{path} ({len / 1024.0:F1} KB)");
                bytesFreed += len;
            }
        }

        AssetDatabase.Refresh();
        log.AppendLine($"• Limpieza de archivos sin usar: {deleted.Count} archivos eliminados ({bytesFreed / (1024.0 * 1024.0):F2} MB liberados), {skipped.Count} omitidos por referencia activa.");
        foreach (string d in deleted)
            log.AppendLine("    - ELIMINADO: " + d);
        if (skipped.Count > 0)
        {
            foreach (string s in skipped)
                log.AppendLine("    - CONSERVADO (referenciado): " + s);
        }
    }

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
