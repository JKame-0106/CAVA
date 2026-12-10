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
using UnityEngine.SceneManagement;

/// <summary>
/// Expande los tragaluces ProBuilder a TODOS los cuartos con muros exteriores (total 19 tragaluces,
/// manteniendo UVs POM 1m=1UV y marcos colisionables) y conecta 8 SpotLights sincronizadas en los tragaluces
/// junto con la Directional Light y el Skybox dentro de ExteriorLightningFlash, para que el relampago exterior
/// sea visible a traves de los tragaluces y recorra con luz fria el interior de cada sala.
/// </summary>
public static class CavaTragalucesStormExpansionTool
{
    private const string ScenePath = "Assets/DIORAMS.unity";
    private const string MatMurosPomPath = "Assets/CavaDiorama/Materials/M_Cava_Muros_POM_Base.mat";

    private struct SlitSpec
    {
        public float CenterAlong;
        public float Width;
        public float SillY;
        public float TopY;
    }

    [MenuItem("Tools/Cava de Vinos/Expandir Tragaluces y Relampago Interior", false, 32)]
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
            Debug.LogError("[CavaTragalucesStorm] Excepcion fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        var log = new StringBuilder();
        log.AppendLine("=== EXPANSION DE TRAGALUCES Y RELAMPAGO HACIA EL INTERIOR ===");

        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = FindRootByName(scene, "Diorama_Cava");
        if (dioramaGo == null)
        {
            Debug.LogError("[CavaTragalucesStorm] No se encontro 'Diorama_Cava'.");
            return false;
        }

        Material matMurosPom = AssetDatabase.LoadAssetAtPath<Material>(MatMurosPomPath);
        Transform diorama = dioramaGo.transform;

        const float sillY = 3.72f;
        const float topY = 4.42f;
        int newOpenings = 0;

        // 1. Muro_Salon_N1 (X in [-5.36, 0.47], Z=-4.50 — da directo al patio lluvioso exterior!)
        newOpenings += CutWallClerestoryOpenings(
            diorama.Find("03_Salon_Principal"), "Muro_Salon_N1", runsAlongX: true, matMurosPom,
            new[]
            {
                new SlitSpec { CenterAlong = -3.65f, Width = 1.50f, SillY = sillY, TopY = topY },
                new SlitSpec { CenterAlong = -1.25f, Width = 1.50f, SillY = sillY, TopY = topY }
            }, log);

        // 2. Muro_Pasillo_N (X in [-17.38, -11.53], Z=-9.50 — da directo al frente exterior de tormenta!)
        newOpenings += CutWallClerestoryOpenings(
            diorama.Find("04_Pasillo_Vinos"), "Muro_Pasillo_N", runsAlongX: true, matMurosPom,
            new[]
            {
                new SlitSpec { CenterAlong = -15.75f, Width = 1.45f, SillY = sillY, TopY = topY },
                new SlitSpec { CenterAlong = -13.15f, Width = 1.45f, SillY = sillY, TopY = topY }
            }, log);

        // 3. Muro_Escalera_O (X=-5.20, Z in [-10.20, -4.35] — lejos del farol en Z=-8.70)
        newOpenings += CutWallClerestoryOpenings(
            diorama.Find("02_Entrada_Escalera"), "Muro_Escalera_O", runsAlongX: false, matMurosPom,
            new[]
            {
                new SlitSpec { CenterAlong = -6.30f, Width = 1.50f, SillY = sillY, TopY = topY }
            }, log);

        // 4. Muro_Oficina_S (X in [-18.88, -11.53], Z=6.00)
        newOpenings += CutWallClerestoryOpenings(
            diorama.Find("05_Oficina"), "Muro_Oficina_S", runsAlongX: true, matMurosPom,
            new[]
            {
                new SlitSpec { CenterAlong = -16.80f, Width = 1.50f, SillY = sillY, TopY = topY },
                new SlitSpec { CenterAlong = -13.70f, Width = 1.50f, SillY = sillY, TopY = topY }
            }, log);

        // 5. Muro_Cata_E (X=-10.70, Z in [3.33, 9.68] — tramo sur despejado de la Oficina)
        newOpenings += CutWallClerestoryOpenings(
            diorama.Find("06_Sala_Cata"), "Muro_Cata_E", runsAlongX: false, matMurosPom,
            new[]
            {
                new SlitSpec { CenterAlong = 7.75f, Width = 1.45f, SillY = sillY, TopY = topY }
            }, log);

        // 6. Muro_Anexo_S (X in [-4.88, 1.98], Z=8.50)
        newOpenings += CutWallClerestoryOpenings(
            diorama.Find("07_Anexo"), "Muro_Anexo_S", runsAlongX: true, matMurosPom,
            new[]
            {
                new SlitSpec { CenterAlong = -3.00f, Width = 1.50f, SillY = sillY, TopY = topY },
                new SlitSpec { CenterAlong =  0.10f, Width = 1.50f, SillY = sillY, TopY = topY }
            }, log);

        // 7. Muro_Anexo_O (X=1.80, Z in [3.33, 8.68])
        newOpenings += CutWallClerestoryOpenings(
            diorama.Find("07_Anexo"), "Muro_Anexo_O", runsAlongX: false, matMurosPom,
            new[]
            {
                new SlitSpec { CenterAlong = 6.00f, Width = 1.60f, SillY = sillY, TopY = topY }
            }, log);

        // Contar el total de tragaluces en toda la escena
        int totalTragaluces = UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Count(t => t.name.StartsWith("Tragaluz_", StringComparison.OrdinalIgnoreCase));

        // 8. Crear y sincronizar las 8 SpotLights de barrido de relampago por tragaluces en ExteriorLightningFlash
        int stormSpillLights = SetupInteriorLightningThroughTragaluces(scene, log);

        log.AppendLine($"• Resumen final: {newOpenings} tragaluces nuevos añadidos ({totalTragaluces} tragaluces totales en los 6 cuartos) + {stormSpillLights} haces de relampago interior sincronizados.");

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        string reportPath = @"C:\Users\josem\.gemini\antigravity\brain\58f19ce3-9c00-420c-9b97-470c085b693f\scratch\tragaluces_storm_report.txt";
        Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
        File.WriteAllText(reportPath, log.ToString(), Encoding.UTF8);

        Debug.Log(log.ToString());
        if (interactive)
            EditorUtility.DisplayDialog("Cava de Vinos — Tragaluces y Relámpago Interior", log.ToString(), "Aceptar");

        return true;
    }

    private static int SetupInteriorLightningThroughTragaluces(Scene scene, StringBuilder log)
    {
        GameObject lightningGo = FindRootByName(scene, "FX_Relampago_Exterior");
        if (lightningGo == null)
        {
            log.AppendLine("• [AVISO] No se encontró FX_Relampago_Exterior.");
            return 0;
        }

        ExteriorLightningFlash flash = lightningGo.GetComponent<ExteriorLightningFlash>();
        if (flash == null) flash = lightningGo.AddComponent<ExteriorLightningFlash>();

        Transform oldGroup = lightningGo.transform.Find("Luces_Relampago_Tragaluces");
        if (oldGroup != null)
            Undo.DestroyObjectImmediate(oldGroup.gameObject);

        GameObject group = new GameObject("Luces_Relampago_Tragaluces");
        group.transform.SetParent(lightningGo.transform, false);

        // 8 SpotLights colocadas justo en los tragaluces apuntando diagonalmente HACIA ADENTRO de cada cuarto
        // Permanecen apagadas (enabled=false, intensity=0) y solo destellan durante el pulso doble del relámpago!
        var beamSpecs = new (string name, Vector3 pos, Vector3 aimTarget, float range, float spotAngle)[]
        {
            ("Relampago_Tragaluz_Salon_Norte",   new Vector3( -2.45f, 4.10f, -4.20f), new Vector3( -5.20f, 0.30f,  0.80f), 14.5f, 96f),
            ("Relampago_Tragaluz_Salon_Oeste",   new Vector3(  0.02f, 4.10f, -0.55f), new Vector3( -6.20f, 0.30f, -0.55f), 14.5f, 98f),
            ("Relampago_Tragaluz_Pasillo_Norte", new Vector3(-14.45f, 4.10f, -9.20f), new Vector3(-14.45f, 0.50f, -3.00f), 14.0f, 94f),
            ("Relampago_Tragaluz_Pasillo_Este",  new Vector3(-16.92f, 4.10f, -4.41f), new Vector3(-12.20f, 0.50f, -4.41f), 12.0f, 96f),
            ("Relampago_Tragaluz_Oficina",       new Vector3(-15.25f, 4.10f,  5.70f), new Vector3(-15.25f, 0.30f,  2.20f), 12.5f, 96f),
            ("Relampago_Tragaluz_SalaCata",      new Vector3( -8.40f, 4.10f,  9.20f), new Vector3( -8.40f, 0.30f,  5.20f), 12.0f, 94f),
            ("Relampago_Tragaluz_Anexo",         new Vector3( -1.45f, 4.10f,  8.20f), new Vector3( -1.45f, 0.30f,  4.40f), 12.0f, 96f),
            ("Relampago_Tragaluz_Escalera",      new Vector3( -5.48f, 4.10f, -6.30f), new Vector3( -8.40f, 0.80f, -6.90f), 11.0f, 92f)
        };

        var list = new List<Light>();
        ColorUtility.TryParseHtmlString("#C2DEFF", out Color stormColor);

        foreach (var bs in beamSpecs)
        {
            GameObject go = new GameObject(bs.name);
            go.transform.SetParent(group.transform, false);
            go.transform.position = bs.pos;
            go.transform.LookAt(bs.aimTarget);

            Light l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = stormColor;
            l.intensity = 0f;
            l.range = bs.range;
            l.spotAngle = bs.spotAngle;
            l.innerSpotAngle = bs.spotAngle * 0.45f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            list.Add(l);
        }

        flash.lucesTragalucesInterior = list;
        flash.luzDireccionalPrincipal = RenderSettings.sun;
        flash.intensidadPicoTragaluz = 34f;
        flash.extraIntensidadDireccional = 3.2f;
        flash.destellarSkybox = true;
        flash.extraExposicionSkybox = 1.65f;
        EditorUtility.SetDirty(flash);

        log.AppendLine($"• Relámpago interior conectado: {list.Count} SpotLights en tragaluces + pulso de Directional Light (+3.2) + destello de Skybox (+1.65 exposición) sincronizados cada 26-34s.");
        return list.Count;
    }

    private static int CutWallClerestoryOpenings(
        Transform roomParent,
        string wallName,
        bool runsAlongX,
        Material fallbackMat,
        SlitSpec[] openings,
        StringBuilder log)
    {
        if (roomParent == null) return 0;

        string assemblyName = wallName + "_Con_Tragaluces";
        Transform existingAssembly = roomParent.Find(assemblyName);
        Transform origWall = roomParent.Find(wallName);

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
            log.AppendLine($"  [AVISO] No se encontró {wallName} en {roomParent.name}");
            return 0;
        }

        if (existingAssembly != null && origWall != null)
            Undo.DestroyObjectImmediate(existingAssembly.gameObject);

        GameObject assembly = new GameObject(assemblyName);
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

        CreateWallSegmentPB($"{wallName}_FranjaInferior", assembly.transform, runsAlongX, fixedCenter, thickness, alongMin, alongMax, minY, sillY, wallMat);
        CreateWallSegmentPB($"{wallName}_DintelSuperior", assembly.transform, runsAlongX, fixedCenter, thickness, alongMin, alongMax, topY, maxY, wallMat);

        float cursor = alongMin;
        int pillarIdx = 1;
        for (int i = 0; i < sorted.Length; i++)
        {
            var op = sorted[i];
            float oMin = Mathf.Max(alongMin + 0.15f, op.CenterAlong - op.Width * 0.5f);
            float oMax = Mathf.Min(alongMax - 0.15f, op.CenterAlong + op.Width * 0.5f);

            if (oMin - cursor > 0.04f)
            {
                CreateWallSegmentPB($"{wallName}_Pilar_{pillarIdx:00}", assembly.transform, runsAlongX, fixedCenter, thickness, cursor, oMin, sillY, topY, wallMat);
                pillarIdx++;
            }

            CreateTragaluzFrameColliders($"Tragaluz_{wallName}_{i + 1:00}", assembly.transform, runsAlongX, fixedCenter, thickness, oMin, oMax, sillY, topY);
            cursor = oMax;
        }

        if (alongMax - cursor > 0.04f)
        {
            CreateWallSegmentPB($"{wallName}_Pilar_{pillarIdx:00}", assembly.transform, runsAlongX, fixedCenter, thickness, cursor, alongMax, sillY, topY, wallMat);
        }

        log.AppendLine($"• Tragaluces en {wallName}: {sorted.Length} aberturas ({sorted[0].Width:F2}m x {topY - sillY:F2}m, Y={sillY:F2}..{topY:F2}m).");
        return sorted.Length;
    }

    private static void CreateWallSegmentPB(string name, Transform parent, bool runsAlongX, float fixedCenter, float thickness, float alongMin, float alongMax, float yMin, float yMax, Material mat)
    {
        float len = Mathf.Max(0.02f, alongMax - alongMin);
        float h = Mathf.Max(0.02f, yMax - yMin);
        float alongCenter = (alongMin + alongMax) * 0.5f;
        float yCenter = (yMin + yMax) * 0.5f;

        Vector3 center = runsAlongX ? new Vector3(alongCenter, yCenter, fixedCenter) : new Vector3(fixedCenter, yCenter, alongCenter);
        Vector3 size = runsAlongX ? new Vector3(len, h, thickness) : new Vector3(thickness, h, len);

        ProBuilderMesh pb = CavaProBuilderUtils.CreateBox(name, parent, center, size, mat, addCollider: true, useBoxCollider: true);
        pb.gameObject.isStatic = true;
    }

    private static void CreateTragaluzFrameColliders(string name, Transform parent, bool runsAlongX, float fixedCenter, float thickness, float oMin, float oMax, float sillY, float topY)
    {
        GameObject frame = new GameObject(name);
        frame.transform.SetParent(parent, false);
        float cAlong = (oMin + oMax) * 0.5f;
        float cY = (sillY + topY) * 0.5f;
        float w = oMax - oMin;
        float h = topY - sillY;
        frame.transform.position = runsAlongX ? new Vector3(cAlong, cY, fixedCenter) : new Vector3(fixedCenter, cY, cAlong);

        const float rim = 0.04f;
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

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == name) return root;
        return null;
    }
}
