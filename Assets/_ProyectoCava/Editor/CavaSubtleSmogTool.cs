using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Añade una capa de smog/neblina tenue y muy sutil (05_FX_Smog_Tenue_Interior) acompañando
/// al polvo flotante dentro de los 6 cuartos interiores de la cava (estrictamente confinada adentro).
/// Usa una textura fractal orgánica circular (sin bordes cuadrados) y URP/Particles/Lit con
/// opacidad ultra-baja (~0.065) para dar atmósfera densa de sótano antiguo sin tapar visibilidad.
/// </summary>
public static class CavaSubtleSmogTool
{
    private const string ScenePath = "Assets/DIORAMS.unity";
    private const string SmogTexPath = "Assets/_ProyectoCava/Texturas/T_Smog_Tenue_Cava.png";
    private const string SmogMatPath = "Assets/_ProyectoCava/Materiales/Terror/M_Smog_Tenue_Interior.mat";
    private const string SmogGroupName = "05_FX_Smog_Tenue_Interior";

    [MenuItem("Tools/Cava de Vinos/Añadir Smog Tenue Interior (junto al Polvo)", false, 35)]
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
            Debug.LogError("[CavaSmog] Excepcion fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        var log = new StringBuilder();
        log.AppendLine("=== SMOG TENUE INTERIOR (ACOMPAÑANDO EL POLVO DE LA CAVA) ===");

        Scene scene = SceneManager.GetActiveScene();
        GameObject polishRoot = FindRootByName(scene, "Decoracion_Pulido_Ambiental");
        if (polishRoot == null)
        {
            polishRoot = new GameObject("Decoracion_Pulido_Ambiental");
        }

        // 1. Generar textura procedural de humo/smog wispy circular (0 bordes cuadrados)
        Texture2D smogTex = CreateOrUpdateOrganicSmogTexture();

        // 2. Crear material URP/Particles/Lit transparente y ultra-suave con _EmissionMap enmascarado
        Material smogMat = CreateOrUpdateSubtleSmogMaterial(smogTex);

        // 3. Reemplazar idempotentemente 05_FX_Smog_Tenue_Interior dentro de Decoracion_Pulido_Ambiental
        Transform oldGroup = polishRoot.transform.Find(SmogGroupName);
        if (oldGroup != null)
            Undo.DestroyObjectImmediate(oldGroup.gameObject);

        GameObject smogGroup = new GameObject(SmogGroupName);
        smogGroup.transform.SetParent(polishRoot.transform, false);

        // Volúmenes retraídos >1.1m de los muros exteriores/fachada/techos para confinamiento 100% interior
        var specs = new (string name, Vector3 pos, Vector3 scale, float rate, int maxP)[]
        {
            ("Smog_Salon_Principal", new Vector3( -5.70f, 1.55f, -0.50f), new Vector3(8.20f, 2.00f, 4.40f), 1.9f, 24),
            ("Smog_Pasillo_Vinos",   new Vector3(-14.45f, 1.55f, -4.50f), new Vector3(2.50f, 2.00f, 6.20f), 1.2f, 16),
            ("Smog_Oficina",         new Vector3(-15.20f, 1.55f,  3.25f), new Vector3(3.60f, 2.00f, 2.40f), 0.9f, 12),
            ("Smog_Sala_Cata",       new Vector3( -8.40f, 1.55f,  6.50f), new Vector3(2.10f, 2.00f, 2.90f), 0.8f, 11),
            ("Smog_Anexo",           new Vector3( -1.45f, 1.55f,  6.00f), new Vector3(3.20f, 2.00f, 2.10f), 0.9f, 12),
            ("Smog_Escalera",        new Vector3( -7.70f, 1.75f, -6.20f), new Vector3(1.90f, 1.70f, 1.90f), 0.6f,  8)
        };

        foreach (var sp in specs)
        {
            GameObject go = new GameObject(sp.name);
            go.transform.SetParent(smogGroup.transform, false);
            go.transform.position = sp.pos;

            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(11f, 17f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.055f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.65f, 2.85f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 360f * Mathf.Deg2Rad);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.84f, 0.85f, 0.88f, 1f));
            main.gravityModifier = new ParticleSystem.MinMaxCurve(-0.002f, 0.001f);
            main.maxParticles = sp.maxP;
            main.prewarm = true;

            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(sp.rate);

            var sh = ps.shape;
            sh.enabled = true;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = sp.scale;

            // Opacidad ultra-sutil (pico 0.068): neblina/smog casi imperceptible que se siente en la luz de farolas y relámpagos
            var col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[]
                {
                    new GradientAlphaKey(0.000f, 0.00f),
                    new GradientAlphaKey(0.068f, 0.25f),
                    new GradientAlphaKey(0.058f, 0.72f),
                    new GradientAlphaKey(0.000f, 1.00f)
                });
            col.color = new ParticleSystem.MinMaxGradient(g);

            // Expansión suave al disiparse
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            AnimationCurve sizeCurve = new AnimationCurve(
                new Keyframe(0f, 0.82f),
                new Keyframe(0.5f, 1.00f),
                new Keyframe(1f, 1.18f));
            sol.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            // Giro muy lento e imperceptible
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-4.5f * Mathf.Deg2Rad, 4.5f * Mathf.Deg2Rad);

            // Deriva orgánica muy tenue
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.05f;
            noise.frequency = 0.22f;
            noise.scrollSpeed = 0.05f;
            noise.damping = true;

            // Confinamiento interior estricto contra muros/techos
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.lifetimeLoss = 1.0f;
            collision.bounce = 0f;
            collision.radiusScale = 0.35f;
            collision.quality = ParticleSystemCollisionQuality.Low;

            var rend = go.GetComponent<ParticleSystemRenderer>();
            if (rend != null)
            {
                rend.sharedMaterial = smogMat;
                rend.renderMode = ParticleSystemRenderMode.Billboard;
                rend.sortMode = ParticleSystemSortMode.Distance;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
        }

        log.AppendLine($"• Smog tenue interior creado ({SmogGroupName}): {specs.Length} volúmenes estrictamente interiores (opacidad pico 0.068, textura wispy orgánica circular, soft-particles + colisión 3D interior).");

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        string reportPath = @"C:\Users\josem\.gemini\antigravity\brain\58f19ce3-9c00-420c-9b97-470c085b693f\scratch\smog_report.txt";
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
        File.WriteAllText(reportPath, log.ToString(), Encoding.UTF8);

        Debug.Log(log.ToString());
        if (interactive)
            EditorUtility.DisplayDialog("Cava de Vinos — Smog Tenue Interior", log.ToString(), "Aceptar");

        return true;
    }

    private static Texture2D CreateOrUpdateOrganicSmogTexture()
    {
        const int size = 256;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size * 2f - 1f;
                float v = (y + 0.5f) / size * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                if (r >= 0.86f)
                {
                    tex.SetPixel(x, y, new Color(0f, 0f, 0f, 0f));
                    continue;
                }

                // Máscara radial suave a 0 en el borde para cero esquinas cuadradas
                float radial = Mathf.Clamp01(1f - r / 0.86f);
                radial = radial * radial * (3f - 2f * radial);

                // Ruido fractal 3 octavas para aspecto wispy / neblina sutil orgánica
                float fx = x / (float)size;
                float fy = y / (float)size;
                float n1 = Mathf.PerlinNoise(fx * 3.2f + 11.4f, fy * 3.2f + 7.1f);
                float n2 = Mathf.PerlinNoise(fx * 6.8f + 29.2f, fy * 6.8f + 19.5f);
                float n3 = Mathf.PerlinNoise(fx * 13.5f + 53.7f, fy * 13.5f + 41.3f);
                float fbm = n1 * 0.56f + n2 * 0.30f + n3 * 0.14f;

                // Contraste suave para que se formen volutas tenues
                float wisp = Mathf.Clamp01((fbm - 0.18f) * 1.35f);
                float alpha = radial * Mathf.Lerp(0.45f, 1.0f, wisp);

                tex.SetPixel(x, y, new Color(0.92f, 0.93f, 0.96f, alpha));
            }
        }
        tex.Apply();

        File.WriteAllBytes(SmogTexPath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(SmogTexPath, ImportAssetOptions.ForceUpdate);

        var importer = AssetImporter.GetAtPath(SmogTexPath) as TextureImporter;
        if (importer != null)
        {
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Texture2D>(SmogTexPath);
    }

    private static Material CreateOrUpdateSubtleSmogMaterial(Texture2D smogTex)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Lit") ?? Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SmogMatPath);
        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, SmogMatPath);
        }
        else
        {
            mat.shader = shader;
        }

        mat.SetOverrideTag("RenderType", "Transparent");
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_ColorMode")) mat.SetFloat("_ColorMode", 0f);

        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = (int)RenderQueue.Transparent;

        // Soft particles para fundirse suavemente al tocar paredes, suelo o barriles
        if (mat.HasProperty("_SoftParticlesEnabled")) mat.SetFloat("_SoftParticlesEnabled", 1f);
        if (mat.HasProperty("_SoftParticlesNearFadeDistance")) mat.SetFloat("_SoftParticlesNearFadeDistance", 0.25f);
        if (mat.HasProperty("_SoftParticlesFarFadeDistance")) mat.SetFloat("_SoftParticlesFarFadeDistance", 1.6f);
        mat.EnableKeyword("_SOFTPARTICLES_ON");

        if (smogTex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", smogTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", smogTex);
            if (mat.HasProperty("_EmissionMap")) mat.SetTexture("_EmissionMap", smogTex);
        }

        Color baseCol = new Color(0.80f, 0.82f, 0.86f, 0.72f);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseCol);

        if (mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", new Color(0.055f, 0.052f, 0.048f, 1f));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
        if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
