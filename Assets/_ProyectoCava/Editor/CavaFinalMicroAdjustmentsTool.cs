using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Ajustes finales de precision en DIORAMS.unity:
/// 1. Particulas de polvo 100% redondas (textura circular + _EmissionMap enmascarado + RenderType Transparent),
///    tamano pequeno y densidad sutil-visible (punto medio), estrictamente confinadas dentro de la cava
///    (volumenes retraidos de muros + colision 3D con lifetimeLoss=1 para que JAMAS salga polvo afuera).
/// 2. Reajuste exacto de SitAnchor/StandAnchor en todas las sillas/bancas exteriores analizando los vertices
///    reales del respaldo vs el asiento plano para que el personaje se siente en la parte plana sin atravesar el respaldo.
/// 3. Cuarto farol con fallo electrico parpadeante (PF_FAROL_Sala_Cata, sin trigger ni toggle manual).
/// </summary>
public static class CavaFinalMicroAdjustmentsTool
{
    private const string ScenePath = "Assets/DIORAMS.unity";
    private const string DustTexturePath = "Assets/_ProyectoCava/Texturas/T_Polvo_Particula_Suave.png";
    private const string DustMatPath = "Assets/_ProyectoCava/Materiales/Terror/M_Polvo_Ambiente_Lit.mat";
    private const string FourthFlickerLanternName = "PF_FAROL_Sala_Cata";

    [MenuItem("Tools/Cava de Vinos/Ajustes Finales (Polvo Redondo Interior, Asientos y 4to Farol)", false, 34)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyOnDiorams()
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
            Debug.LogError("[CavaAjustesFinales] Excepcion fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        var log = new StringBuilder();
        log.AppendLine("=== AJUSTES FINALES: POLVO CIRCULAR INTERIOR, ASIENTOS Y 4TO FAROL ===");

        Scene scene = SceneManager.GetActiveScene();

        // 1. Polvo circular sutil-visible y estrictamente confinado al interior
        RefineCircularInteriorDust(scene, log);

        // 2. Corregir SitAnchor de todas las bancas/sillas analizando vertices reales (respaldo vs asiento plano)
        RefineBenchSitAnchorsFromMesh(scene, log);

        // 3. Añadir 4to farol con parpadeo electrico (PF_FAROL_Sala_Cata, sin trigger ni toggle)
        AddFourthFlickeringLantern(scene, log);

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        string reportPath = @"C:\Users\josem\.gemini\antigravity\brain\58f19ce3-9c00-420c-9b97-470c085b693f\scratch\micro_adjustments_report.txt";
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
        File.WriteAllText(reportPath, log.ToString(), Encoding.UTF8);

        Debug.Log(log.ToString());
        if (interactive)
            EditorUtility.DisplayDialog("Cava de Vinos — Ajustes Finales", log.ToString(), "Aceptar");

        return true;
    }

    // =========================================================================
    // 1. POLVO 100% CIRCULAR, SUTIL-VISIBLE Y CONFINADO ESTRICTAMENTE ADENTRO
    // =========================================================================
    private static void RefineCircularInteriorDust(Scene scene, StringBuilder log)
    {
        // 1A. Textura circular limpia (alpha = 0 estricto en bordes r >= 0.85 -> IMPOSIBLE que se vea cuadrada!)
        const int size = 128;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.85f)
                {
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                }
                else
                {
                    float t = Mathf.Clamp01(1f - r / 0.85f);
                    // Circulito suave con centro ligeramente mas nitido y caida suave a 0
                    float a = t * t * (3f - 2f * t); // smoothstep circular perfecto
                    tex.SetPixel(x, y, new Color(1f, 0.97f, 0.90f, a));
                }
            }
        }
        tex.Apply();
        File.WriteAllBytes(DustTexturePath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(DustTexturePath, ImportAssetOptions.ForceUpdate);

        var importer = AssetImporter.GetAtPath(DustTexturePath) as TextureImporter;
        if (importer != null)
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }
        Texture2D circleTex = AssetDatabase.LoadAssetAtPath<Texture2D>(DustTexturePath);

        // 1B. Material URP/Particles/Lit correctamente transparente Y con _EmissionMap = circleTex
        //     (si _EmissionMap es null, URP emite color sobre TODO el cuadrado del billboard!)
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

        mat.SetOverrideTag("RenderType", "Transparent");
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);     // Alpha
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f); // Multiply

        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;

        if (circleTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", circleTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", circleTex);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", circleTex); // CRITICO: enmascara emision al circulo!
        }

        Color dustColor = new Color(1.00f, 0.95f, 0.84f, 0.85f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", dustColor);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", dustColor);
        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.28f, 0.23f, 0.15f, 1f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.1f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);

        // 1C. Volúmenes retraídos >0.85m de muros exteriores/techos + densidad equilibrada + colisión 3D (lifetimeLoss=1)
        GameObject polishRoot = FindRootByName(scene, "Decoracion_Pulido_Ambiental");
        Transform dustGroup = polishRoot != null ? polishRoot.transform.Find("01_FX_Polvo_Interior") : null;
        if (dustGroup == null)
        {
            log.AppendLine("• [AVISO] No se encontró 01_FX_Polvo_Interior.");
            return;
        }

        // Volúmenes estrictamente interiores con amplio margen respecto a muros exteriores, fachada y techos
        var volumeSpecs = new Dictionary<string, (Vector3 pos, Vector3 scale, float rate, int maxP)>
        {
            { "Polvo_Salon_Principal", (new Vector3( -5.70f, 2.05f, -0.50f), new Vector3( 9.20f, 3.00f, 5.40f), 18.0f, 150) },
            { "Polvo_Pasillo_Vinos",   (new Vector3(-14.45f, 2.05f, -4.50f), new Vector3( 3.10f, 3.00f, 7.20f), 10.5f,  90) },
            { "Polvo_Oficina",         (new Vector3(-15.20f, 2.05f,  3.25f), new Vector3( 4.40f, 3.00f, 3.20f),  7.5f,  65) },
            { "Polvo_Sala_Cata",       (new Vector3( -8.40f, 2.05f,  6.50f), new Vector3( 2.60f, 3.00f, 3.60f),  7.0f,  60) },
            { "Polvo_Anexo",           (new Vector3( -1.45f, 2.05f,  6.00f), new Vector3( 4.00f, 3.00f, 2.80f),  7.5f,  65) },
            // Escalera: bien retraído detrás de la fachada (Z=-10.10) para que NUNCA salga ni una mota al patio exterior!
            { "Polvo_Escalera",        (new Vector3( -7.70f, 2.15f, -6.50f), new Vector3( 2.60f, 2.40f, 2.60f),  5.5f,  48) }
        };

        int updated = 0;
        foreach (ParticleSystem ps in dustGroup.GetComponentsInChildren<ParticleSystem>(true))
        {
            if (volumeSpecs.TryGetValue(ps.gameObject.name, out var spec))
            {
                ps.transform.position = spec.pos;
                var sh = ps.shape;
                sh.shapeType = ParticleSystemShapeType.Box;
                sh.scale = spec.scale;

                var em = ps.emission;
                em.enabled = true;
                em.rateOverTime = new ParticleSystem.MinMaxCurve(spec.rate);

                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(5.0f, 8.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.015f, 0.055f); // Deriva muy suave
                main.startSize = new ParticleSystem.MinMaxCurve(0.016f, 0.036f);  // Circulitos pequeños y delicados!
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(1.00f, 0.95f, 0.84f, 0.72f));
                main.gravityModifier = new ParticleSystem.MinMaxCurve(-0.003f, 0.002f);
                main.maxParticles = spec.maxP;
                main.prewarm = true;

                var col = ps.colorOverLifetime;
                col.enabled = true;
                Gradient g = new Gradient();
                g.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                    new[]
                    {
                        new GradientAlphaKey(0.00f, 0.00f),
                        new GradientAlphaKey(0.64f, 0.18f),
                        new GradientAlphaKey(0.60f, 0.78f),
                        new GradientAlphaKey(0.00f, 1.00f)
                    });
                col.color = new ParticleSystem.MinMaxGradient(g);

                var noise = ps.noise;
                noise.enabled = true;
                noise.strength = 0.055f; // Muy controlado para que no cruce muros
                noise.frequency = 0.35f;
                noise.scrollSpeed = 0.08f;
                noise.damping = true;

                // Colisión 3D contra muros/techos/puerta: si una mota toca una pared, desaparece al instante (0 fugas al exterior!)
                var collision = ps.collision;
                collision.enabled = true;
                collision.type = ParticleSystemCollisionType.World;
                collision.mode = ParticleSystemCollisionMode.Collision3D;
                collision.lifetimeLoss = 1.0f;
                collision.bounce = 0f;
                collision.radiusScale = 0.5f;
                collision.quality = ParticleSystemCollisionQuality.Low;

                var rend = ps.GetComponent<ParticleSystemRenderer>();
                if (rend != null)
                {
                    rend.sharedMaterial = mat;
                    rend.renderMode = ParticleSystemRenderMode.Billboard;
                    rend.minParticleSize = 0.0015f;
                    rend.maxParticleSize = 0.018f;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }

                EditorUtility.SetDirty(ps);
                updated++;
            }
        }

        log.AppendLine($"• Polvo interior circular y sutil: {updated} sistemas (size=0.016-0.036m, tasa 5.5-18/s, _EmissionMap circular, volúmenes retraídos + colisión 3D lifetimeLoss=1 -> 0 fugas afuera).");
    }

    // =========================================================================
    // 2. ASIENTO PLANO REAL EN TODAS LAS SILLAS/BANCAS (CERO CLIPPING EN RESPALDO)
    // =========================================================================
    private static void RefineBenchSitAnchorsFromMesh(Scene scene, StringBuilder log)
    {
        GameObject exterrior = FindRootByName(scene, "exterrior");
        if (exterrior == null)
        {
            log.AppendLine("• [AVISO] No se encontró 'exterrior'.");
            return;
        }

        string[] benchNames = { "bench", "bench (1)", "bench (2)", "bench (3)" };
        int fixedCount = 0;

        foreach (string bName in benchNames)
        {
            Transform chairTr = FindDeepChild(exterrior.transform, bName);
            if (chairTr == null) continue;

            Transform interNode = chairTr.Find("Interaccion_Silla");
            if (interNode == null) continue;
            Transform sitAnchor = interNode.Find("SitAnchor");
            Transform standAnchor = interNode.Find("StandAnchor");
            if (sitAnchor == null || standAnchor == null) continue;

            // Recopilar todos los vértices reales de la banca en espacio mundo
            var worldVerts = new List<Vector3>();
            Bounds wb = new Bounds();
            bool hasBounds = false;

            foreach (MeshFilter mf in chairTr.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                Vector3[] verts = mf.sharedMesh.vertices;
                Transform t = mf.transform;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 wp = t.TransformPoint(verts[i]);
                    worldVerts.Add(wp);
                    if (!hasBounds) { wb = new Bounds(wp, Vector3.zero); hasBounds = true; }
                    else wb.Encapsulate(wp);
                }
            }

            if (!hasBounds || worldVerts.Count < 8) continue;

            float minY = wb.min.y;
            float height = Mathf.Max(0.01f, wb.size.y);

            // 1) Centroide XZ de los vértices altos (relY > 0.65) = RESPALDO real de la banca!
            Vector3 backrestSum = Vector3.zero;
            int backrestCount = 0;
            // 2) Centroide XZ de los vértices de asiento (relY entre 0.36 y 0.56) = ASIENTO PLANO!
            Vector3 seatSum = Vector3.zero;
            int seatCount = 0;

            foreach (Vector3 v in worldVerts)
            {
                float relY = (v.y - minY) / height;
                if (relY > 0.65f)
                {
                    backrestSum += v;
                    backrestCount++;
                }
                else if (relY >= 0.36f && relY <= 0.56f)
                {
                    seatSum += v;
                    seatCount++;
                }
            }

            Vector3 seatForward = interNode.forward;
            seatForward.y = 0f;
            if (backrestCount > 0 && seatCount > 0)
            {
                Vector3 backAvg = backrestSum / backrestCount;
                Vector3 seatAvg = seatSum / seatCount;
                Vector3 dirFromBackToSeat = seatAvg - backAvg;
                dirFromBackToSeat.y = 0f;
                if (dirFromBackToSeat.sqrMagnitude > 0.0004f)
                {
                    // Alinear al eje horizontal más cercano de la banca (forward/-forward/right/-right) para perfección ortogonal
                    Vector3[] candidates =
                    {
                        FlattenNorm(chairTr.forward),
                        FlattenNorm(-chairTr.forward),
                        FlattenNorm(chairTr.right),
                        FlattenNorm(-chairTr.right)
                    };
                    float bestDot = -2f;
                    foreach (Vector3 c in candidates)
                    {
                        float d = Vector3.Dot(c, dirFromBackToSeat.normalized);
                        if (d > bestDot) { bestDot = d; seatForward = c; }
                    }
                }
            }
            seatForward.Normalize();

            // Medir a lo largo de seatForward: borde delantero del respaldo vs borde delantero del asiento plano
            float backrestFrontProj = float.MinValue;
            float seatFrontProj = float.MinValue;

            foreach (Vector3 v in worldVerts)
            {
                float relY = (v.y - minY) / height;
                float proj = Vector3.Dot(v - wb.center, seatForward);
                if (relY > 0.65f && proj > backrestFrontProj)
                    backrestFrontProj = proj;
                if (relY >= 0.36f && relY <= 0.56f && proj > seatFrontProj)
                    seatFrontProj = proj;
            }

            // Si los datos son válidos, colocar SitAnchor firmemente ADELANTADO sobre el plano del asiento
            // (72% hacia el borde delantero desde el respaldo, dejando espalda libre del respaldo con Mixamo Sitting!)
            float sitOffsetProj = (backrestFrontProj > float.MinValue * 0.5f && seatFrontProj > backrestFrontProj + 0.12f)
                ? Mathf.Lerp(backrestFrontProj, seatFrontProj, 0.72f)
                : 0.14f;

            // Posición exacta en el suelo sobre la proyección del asiento plano (las animaciones Mixamo Sitting bajan la pelvis desde el suelo!)
            Vector3 sitWorldPos = new Vector3(wb.center.x, minY, wb.center.z) + seatForward * sitOffsetProj;
            Vector3 standWorldPos = new Vector3(wb.center.x, minY, wb.center.z) + seatForward * (Mathf.Max(seatFrontProj, 0.28f) + 0.52f);
            Quaternion seatRot = Quaternion.LookRotation(seatForward, Vector3.up);

            // Reorientar SitAnchor y StandAnchor en espacio mundo
            sitAnchor.position = sitWorldPos;
            sitAnchor.rotation = seatRot;
            standAnchor.position = standWorldPos;
            standAnchor.rotation = seatRot;

            EditorUtility.SetDirty(sitAnchor);
            EditorUtility.SetDirty(standAnchor);

            log.AppendLine($"  - Silla '{bName}': seatForward={seatForward:F2} | backrestFront={backrestFrontProj:F2}m, seatFront={seatFrontProj:F2}m -> SitAnchor adelantado a +{sitOffsetProj:F2}m (en la parte plana, sin tocar el respaldo).");
            fixedCount++;
        }

        log.AppendLine($"• Sillas/bancas recalibradas por vértices reales: {fixedCount}/4.");
    }

    // =========================================================================
    // 3. AÑADIR 4TO FAROL CON FALLO DE PARPADEO (PF_FAROL_Sala_Cata)
    // =========================================================================
    private static void AddFourthFlickeringLantern(Scene scene, StringBuilder log)
    {
        Transform target = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(t => string.Equals(t.name, FourthFlickerLanternName, StringComparison.OrdinalIgnoreCase));

        if (target == null)
        {
            log.AppendLine($"• [AVISO] No se encontró {FourthFlickerLanternName}.");
            return;
        }

        GameObject go = target.gameObject;

        // Quitar interacción manual y Trigger_Farol (igual que los otros 3 faroles defectuosos)
        foreach (var toggle in go.GetComponentsInChildren<CavaFarolInteractuable>(true))
            UnityEngine.Object.DestroyImmediate(toggle);

        var triggers = go.GetComponentsInChildren<Collider>(true).Where(c => c.isTrigger).ToList();
        foreach (var col in triggers)
        {
            if (col.gameObject != go && col.gameObject.name.IndexOf("Trigger", StringComparison.OrdinalIgnoreCase) >= 0)
                UnityEngine.Object.DestroyImmediate(col.gameObject);
            else
                UnityEngine.Object.DestroyImmediate(col);
        }

        Light l = go.GetComponentInChildren<Light>(true);
        ColorUtility.TryParseHtmlString("#FF9838", out Color warmAmber);

        FlickeringLantern flicker = go.GetComponent<FlickeringLantern>();
        if (flicker == null) flicker = go.AddComponent<FlickeringLantern>();

        flicker.luzInterna = l;
        flicker.intensidadNormal = 2.65f;
        flicker.rangoLuz = 11.5f;
        flicker.colorLuz = warmAmber;
        flicker.intervaloEstableMin = 1.8f;
        flicker.intervaloEstableMax = 4.9f;
        flicker.duracionRafagaMin = 0.30f;
        flicker.duracionRafagaMax = 1.30f;
        flicker.probabilidadApagon = 0.50f;

        if (l != null)
        {
            l.shadows = LightShadows.Soft;
            l.shadowResolution = LightShadowResolution.Medium;
            l.shadowStrength = 0.84f;
            l.shadowBias = 0.025f;
            l.shadowNormalBias = 0.22f;
            l.shadowNearPlane = 0.24f;
            EditorUtility.SetDirty(l);
        }

        EditorUtility.SetDirty(go);

        int totalFlickering = UnityEngine.Object.FindObjectsByType<FlickeringLantern>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        log.AppendLine($"• 4to farol defectuoso añadido: {FourthFlickerLanternName} (sin trigger ni toggle, con SoftShadows) -> Total faroles parpadeantes: {totalFlickering}.");
    }

    // =========================================================================
    // HELPERS
    // =========================================================================
    private static Vector3 FlattenNorm(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
    }

    private static Transform FindDeepChild(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (Transform c in parent)
        {
            if (c.name == name) return c;
            Transform f = FindDeepChild(c, name);
            if (f != null) return f;
        }
        return null;
    }

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
