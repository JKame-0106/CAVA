using System;
using System.Collections.Generic;
using CavaDiorama.Editor;
using UnityEditor;
using UnityEditor.ProBuilder;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

/// <summary>
/// Herramienta quirúrgica para:
/// 1) Ajustar la altura del Player a 1.72 m (CharacterController + Visual_Capsule + PuntoCamara + CamaraTerceraPersona).
/// 2) Expandir a nivel de vértices/caras en ProBuilder (sin Transform.localScale, manteniendo UVs World Space POM
///    y grosor de muro 0.35 m / techo 5.60 m intactos) únicamente las 4 zonas laterales y pasillo:
///    04_Pasillo_Vinos, 05_Oficina, 06_Sala_Cata y 07_Anexo, reubicando suavemente los props anclados a muros desplazados.
/// 3) Configurar colliders sólidos (Is Trigger = false) ajustados a Puerta_Izquierda y Puerta_Derecha en PF_puerta_Entrada_Principal
///    para bloquear físicamente al Player estando cerrada y desactivarse al abrir.
///
/// PROTEGE ESTRICTAMENTE: 03_Salon_Principal, 01_Exterior, 02_Entrada_Escalera (salvo collider de puerta),
/// Diorama_Cava.transform, exterrior, FX_Lluvia_Exterior, Directional Light, Skybox/Lighting y PF_Arco (0..2).
/// </summary>
public static class CavaExpansionAndPolishTool
{
    private const string DioramaRootName = "Diorama_Cava";
    private const float WallThickness = 0.35f;
    private const float HalfWall = WallThickness * 0.5f;
    private const float WallTopY = 5.60f;
    private const float RoofTopY = 5.90f;
    private const float FloorBottomY = -0.30f;

    [MenuItem("Tools/Cava de Vinos/Aplicar Expansión Lateral, Player 1.72m y Colisión Puerta", false, 24)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyExpansionOnDiorams()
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
            Debug.LogError($"[CavaExpansion] Excepción fatal: {ex}");
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = FindRootByName(scene, DioramaRootName);
        if (dioramaGo == null)
        {
            Debug.LogError("[CavaExpansion] No se encontró 'Diorama_Cava' en la escena activa.");
            return false;
        }

        Transform diorama = dioramaGo.transform;
        Vector3 savedPos = diorama.position;
        Quaternion savedRot = diorama.rotation;
        Vector3 savedScale = diorama.localScale;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Expansión Lateral ProBuilder + Player 1.72m + Colisión Puerta");

        CavaMaterialSet mats = CavaProBuilderUtils.EnsureSharedMaterials();

        // 1. Ajustar altura del Player a 1.72 m + recalibrar cámara en tercera persona
        string playerReport = AdjustPlayerToHumanHeight(scene);

        // 2. Expandir SOLO las 4 zonas laterales/pasillo a nivel de vértices ProBuilder (sin Transform.localScale)
        int reshapedCount = 0;
        int movedPropsCount = 0;
        ExpandPasilloVinos(scene, diorama, mats, ref reshapedCount, ref movedPropsCount);
        ExpandOficina(diorama, mats, ref reshapedCount, ref movedPropsCount);
        ExpandSalaCata(diorama, mats, ref reshapedCount, ref movedPropsCount);
        ExpandAnexo(diorama, mats, ref reshapedCount, ref movedPropsCount);

        // 3. Configurar colisión sólida (Is Trigger = false) en ambas hojas de PF_puerta_Entrada_Principal
        string doorReport = ConfigureSolidDoorLeafColliders(diorama, out bool doorBlocksWhenClosed);

        // 4. Validaciones físicas y de integridad (suelo/techo en zonas ampliadas, 0 deformaciones de escala, 5 arcos libres)
        string validationReport = RunExpansionValidation(diorama, out bool validationOk);

        bool dioramaIntact =
            Vector3.Distance(diorama.position, savedPos) < 1e-5f &&
            Quaternion.Angle(diorama.rotation, savedRot) < 1e-4f &&
            Vector3.Distance(diorama.localScale, savedScale) < 1e-5f;

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        bool allOk = dioramaIntact && doorBlocksWhenClosed && validationOk;
        string summary =
            "=== EXPANSIÓN LATERAL, PLAYER 1.72m Y COLISIÓN DE PUERTA ===\n" +
            $"• Diorama_Cava (sección central + transform) intacto: {dioramaIntact}\n" +
            $"• Player (1.72 m) y Cámara 3a Persona: {playerReport}\n" +
            $"• Mallas ProBuilder editadas a nivel de vértices (Scale=1,1,1 / UVs POM): {reshapedCount} | Props anclados reubicados: {movedPropsCount}\n" +
            $"• Puerta doble sólida: {doorReport}\n" +
            $"• Validación física (suelos/techos ampliados + 5 accesos libres + bloqueo puerta): {validationReport}";

        if (allOk)
            Debug.Log(summary);
        else
            Debug.LogError(summary);

        if (interactive)
            UnityEditor.EditorUtility.DisplayDialog("Cava de Vinos — Ajustes Quirúrgicos", summary, "Aceptar");

        return allOk;
    }

    // -------------------------------------------------------------------------
    // 1. AJUSTE DEL PLAYER A ALTURA HUMANA REALISTA (1.72 m) Y CÁMARA 3A PERSONA
    // -------------------------------------------------------------------------
    private static string AdjustPlayerToHumanHeight(Scene scene)
    {
        GameObject player = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.CompareTag("Player") || root.name == "Player")
            {
                player = root;
                break;
            }
        }

        if (player == null)
            return "NO ENCONTRADO (revisar Tag 'Player')";

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null)
        {
            Undo.RecordObject(cc, "Ajustar CharacterController a 1.72 m");
            cc.height = 1.72f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, 0.86f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 45f;
            cc.skinWidth = 0.04f;
        }

        Transform capsule = player.transform.Find("Visual_Capsule");
        if (capsule == null) capsule = player.transform.Find("Capsula_Visual");
        if (capsule != null)
        {
            Undo.RecordObject(capsule, "Ajustar Visual_Capsule a 1.72 m");
            capsule.name = "Visual_Capsule";
            capsule.localPosition = new Vector3(0f, 0.86f, 0f);
            capsule.localRotation = Quaternion.identity;
            capsule.localScale = new Vector3(0.64f, 0.86f, 0.64f); // 0.86 * 2 = 1.72 m exactos
            Collider capCol = capsule.GetComponent<Collider>();
            if (capCol != null) Undo.DestroyObjectImmediate(capCol);
        }

        Transform puntoCam = player.transform.Find("PuntoCamara");
        if (puntoCam != null)
        {
            Undo.RecordObject(puntoCam, "Ajustar PuntoCamara para 1.72 m");
            puntoCam.localPosition = new Vector3(0f, 1.44f, 0f);
        }

        Camera mainCam = Camera.main;
        if (mainCam == null)
        {
            GameObject camGo = FindRootByName(scene, "Main Camera");
            if (camGo != null) mainCam = camGo.GetComponent<Camera>();
        }

        if (mainCam != null)
        {
            CamaraTerceraPersona camScript = mainCam.GetComponent<CamaraTerceraPersona>();
            if (camScript != null)
            {
                Undo.RecordObject(camScript, "Recalibrar CamaraTerceraPersona");
                camScript.distancia = 2.85f;
                camScript.distanciaMin = 1.45f;
                camScript.distanciaMax = 4.20f;
                camScript.radioCamara = 0.24f;
                camScript.margenPared = 0.14f;
                if (puntoCam != null) camScript.objetivo = puntoCam;
            }
        }

        return "Height=1.72m, Radius=0.32m, Center=(0,0.86,0), Visual_Capsule=(0.64,0.86,0.64), PuntoCamara=Y1.44, CamDist=2.85m";
    }

    // -------------------------------------------------------------------------
    // 2A. EXPANDIR 04_Pasillo_Vinos (X: 12.0..15.5 -> 12.0..17.5, +2.0m hacia +X)
    // -------------------------------------------------------------------------
    private static void ExpandPasilloVinos(Scene scene, Transform diorama, CavaMaterialSet mats, ref int reshaped, ref int movedProps)
    {
        Transform z04 = diorama.Find("04_Pasillo_Vinos");
        if (z04 == null) return;

        const float xMin = 12.0f;
        const float xMax = 17.5f; // +2.0 m hacia afuera
        const float zMin = 3.0f;
        const float zMax = 13.0f;

        if (ReshapeByName(z04, "Suelo_Pasillo", diorama, new Vector3(xMin, FloorBottomY, zMin), new Vector3(xMax, 0f, zMax), true)) reshaped++;
        if (ReshapeByName(z04, "Techo_Pasillo", diorama, new Vector3(xMin - 0.18f, WallTopY, zMin - 0.18f), new Vector3(xMax + 0.18f, RoofTopY, zMax + 0.18f), true)) reshaped++;
        if (ReshapeByName(z04, "Muro_Pasillo_E", diorama, new Vector3(xMax - HalfWall, 0f, zMin - HalfWall), new Vector3(xMax + HalfWall, WallTopY, zMax + HalfWall), true)) reshaped++;
        if (ReshapeByName(z04, "Muro_Pasillo_N", diorama, new Vector3(xMin - HalfWall, 0f, zMax - HalfWall), new Vector3(xMax + HalfWall, WallTopY, zMax + HalfWall), true)) reshaped++;

        // Reajustar volumen arquitectónico del techo del pasillo al nuevo claro X = 12.18..17.32
        Transform roofVol = z04.Find("Volumen_Techo_ProBuilder");
        if (roofVol != null)
        {
            // Mantener Cornisa_Pasillo_Oeste y desplazar/rehacer Cornisa_Pasillo_Este + los 4 arcos fajones
            if (ReshapeByName(roofVol, "Cornisa_Pasillo_Este", diorama, new Vector3(xMax - HalfWall - 0.20f, 4.39f, zMin + 0.18f), new Vector3(xMax - HalfWall, 4.61f, zMax - 0.18f), false)) reshaped++;

            // Eliminar segmentos viejos de ArcoFajon_Pasillo_* y recrearlos exactos para X = 12.18..17.32
            var oldRibs = new List<GameObject>();
            foreach (Transform t in roofVol)
            {
                if (t.name.StartsWith("ArcoFajon_Pasillo_", StringComparison.Ordinal))
                    oldRibs.Add(t.gameObject);
            }
            foreach (GameObject go in oldRibs) Undo.DestroyObjectImmediate(go);

            float[] ribZs = { 4.5f, 7.0f, 9.5f, 11.8f };
            for (int i = 0; i < ribZs.Length; i++)
            {
                reshaped += CreateLocalVaultRib(
                    $"ArcoFajon_Pasillo_{i + 1:00}",
                    roofVol,
                    diorama,
                    localXMin: xMin + HalfWall,
                    localXMax: xMax - HalfWall,
                    localZ: ribZs[i],
                    springY: 4.55f,
                    crownY: 5.36f,
                    ceilingTopY: 5.58f,
                    ribDepthZ: 0.32f,
                    segments: 8,
                    material: mats.WallsPom);
            }
        }

        // Desplazar los 3 arcos decorativos raíz (PF_Arco (3), (4), (5)) apoyados en Muro_Pasillo_E para que sigan pegados al muro en X_local = 17.17
        string[] eastWallArcos = { "PF_Arco (3)", "PF_Arco (4)", "PF_Arco (5)" };
        foreach (string arcoName in eastWallArcos)
        {
            GameObject arcoGo = FindRootByName(scene, arcoName);
            if (arcoGo == null) continue;

            Vector3 localPos = diorama.InverseTransformPoint(arcoGo.transform.position);
            // Solo mover si estaba apoyado cerca del muro este anterior (~15.17)
            if (Mathf.Abs(localPos.x - 15.17f) < 0.60f || Mathf.Abs(localPos.x - 17.17f) < 0.15f)
            {
                Undo.RecordObject(arcoGo.transform, "Reubicar " + arcoName + " contra Muro_Pasillo_E");
                localPos.x = xMax - HalfWall - 0.155f; // 17.17 m exacto (mismo offset de 0.33 m desde eje del muro que tenía en 15.5 -> 15.17)
                arcoGo.transform.position = diorama.TransformPoint(localPos);
                movedProps++;
            }
        }
    }

    // -------------------------------------------------------------------------
    // 2B. EXPANDIR 05_Oficina (X: 12..17 -> 12..19 [+2.0m], Z: -1..3 -> -2.5..3 [+1.5m])
    // -------------------------------------------------------------------------
    private static void ExpandOficina(Transform diorama, CavaMaterialSet mats, ref int reshaped, ref int movedProps)
    {
        Transform z05 = diorama.Find("05_Oficina");
        if (z05 == null) return;

        const float xMin = 12.0f;
        const float xMax = 19.0f; // +2.0 m hacia +X
        const float zMin = -2.5f; // +1.5 m hacia -Z
        const float zMax = 3.0f;

        if (ReshapeByName(z05, "Suelo_Oficina", diorama, new Vector3(xMin, FloorBottomY, zMin), new Vector3(xMax, 0f, zMax), true)) reshaped++;
        if (ReshapeByName(z05, "Techo_Oficina", diorama, new Vector3(xMin - 0.18f, WallTopY, zMin - 0.18f), new Vector3(xMax + 0.18f, RoofTopY, zMax + 0.18f), true)) reshaped++;
        if (ReshapeByName(z05, "Muro_Oficina_O", diorama, new Vector3(xMin - HalfWall, 0f, zMin - HalfWall), new Vector3(xMin + HalfWall, WallTopY, 0.0f + HalfWall), true)) reshaped++;
        if (ReshapeByName(z05, "Muro_Oficina_S", diorama, new Vector3(xMin - HalfWall, 0f, zMin - HalfWall), new Vector3(xMax + HalfWall, WallTopY, zMin + HalfWall), true)) reshaped++;
        if (ReshapeByName(z05, "Muro_Oficina_E", diorama, new Vector3(xMax - HalfWall, 0f, zMin - HalfWall), new Vector3(xMax + HalfWall, WallTopY, zMax + HalfWall), true)) reshaped++;
        if (ReshapeByName(z05, "Muro_Oficina_N_Tramo_01", diorama, new Vector3(xMin - HalfWall, 0f, zMax - HalfWall), new Vector3(13.0f, WallTopY, zMax + HalfWall), true)) reshaped++;
        if (ReshapeByName(z05, "Muro_Oficina_N_Tramo_02", diorama, new Vector3(14.5f, 0f, zMax - HalfWall), new Vector3(xMax + HalfWall, WallTopY, zMax + HalfWall), true)) reshaped++;

        Transform roofVol = z05.Find("Volumen_Techo_ProBuilder");
        if (roofVol != null)
        {
            if (ReshapeByName(roofVol, "Viga_Oficina_01", diorama, new Vector3(xMin + HalfWall, 5.30f, -0.93f), new Vector3(xMax - HalfWall, 5.58f, -0.67f), false)) reshaped++;
            if (ReshapeByName(roofVol, "Viga_Oficina_02", diorama, new Vector3(xMin + HalfWall, 5.30f,  1.07f), new Vector3(xMax - HalfWall, 5.58f,  1.33f), false)) reshaped++;
        }

        // Reubicar PF_FAROL_Oficina contra el nuevo Muro_Oficina_S (Z_local = -2.5 -> cara interior -2.325)
        Transform farol = z05.Find("Props_Integrados_Cava/PF_FAROL_Oficina");
        if (farol != null)
        {
            Undo.RecordObject(farol, "Reubicar PF_FAROL_Oficina");
            Vector3 lp = diorama.InverseTransformPoint(farol.position);
            lp.z = zMin + 0.1585f; // conserva el offset exacto original (-1.0 -> -0.8415 => +0.1585)
            farol.position = diorama.TransformPoint(lp);
            movedProps++;
        }

        // Reubicar suavemente Mesa_Oficina y CrimeClue_Office dentro del espacio ampliado
        Transform mesa = diorama.Find("08_Placeholders/Mesa_Oficina");
        if (mesa != null)
        {
            Undo.RecordObject(mesa, "Reubicar Mesa_Oficina");
            mesa.position = diorama.TransformPoint(new Vector3(17.2f, 0.45f, -1.1f));
            movedProps++;
        }
        Transform clue = diorama.Find("10_Marcadores/CrimeClue_Office");
        if (clue != null)
        {
            Undo.RecordObject(clue, "Reubicar CrimeClue_Office");
            clue.position = diorama.TransformPoint(new Vector3(17.2f, 0.90f, -1.1f));
            movedProps++;
        }
    }

    // -------------------------------------------------------------------------
    // 2C. EXPANDIR 06_Sala_Cata (X: 7..11 -> 6.4..11 [+0.6m], Z: -4..0 -> -6..0 [+2.0m])
    // -------------------------------------------------------------------------
    private static void ExpandSalaCata(Transform diorama, CavaMaterialSet mats, ref int reshaped, ref int movedProps)
    {
        Transform z06 = diorama.Find("06_Sala_Cata");
        if (z06 == null) return;

        const float xMin = 6.4f;  // +0.6 m hacia -X (deja separación limpia de 1.4 m respecto a Anexo X=5.0)
        const float xMax = 11.0f; // mantiene separación de 1.0 m respecto a Oficina X=12.0
        const float zMin = -6.0f; // +2.0 m hacia -Z
        const float zMax = 0.0f;

        if (ReshapeByName(z06, "Suelo_Cata", diorama, new Vector3(xMin, FloorBottomY, zMin), new Vector3(xMax, 0f, zMax), true)) reshaped++;
        if (ReshapeByName(z06, "Techo_Cata", diorama, new Vector3(xMin - 0.18f, WallTopY, zMin - 0.18f), new Vector3(xMax + 0.18f, RoofTopY, zMax + 0.18f), true)) reshaped++;
        if (ReshapeByName(z06, "Muro_Cata_O", diorama, new Vector3(xMin - HalfWall, 0f, zMin - HalfWall), new Vector3(xMin + HalfWall, WallTopY, zMax + HalfWall), true)) reshaped++;
        if (ReshapeByName(z06, "Muro_Cata_E", diorama, new Vector3(xMax - HalfWall, 0f, zMin - HalfWall), new Vector3(xMax + HalfWall, WallTopY, zMax + HalfWall), true)) reshaped++;
        if (ReshapeByName(z06, "Muro_Cata_S", diorama, new Vector3(xMin - HalfWall, 0f, zMin - HalfWall), new Vector3(xMax + HalfWall, WallTopY, zMin + HalfWall), true)) reshaped++;

        Transform roofVol = z06.Find("Volumen_Techo_ProBuilder");
        if (roofVol != null)
        {
            if (ReshapeByName(roofVol, "Viga_Cata_01", diorama, new Vector3(xMin + HalfWall, 5.30f, -2.13f), new Vector3(xMax - HalfWall, 5.58f, -1.87f), false)) reshaped++;
            if (ReshapeByName(roofVol, "Viga_Cata_02", diorama, new Vector3(xMin + HalfWall, 5.30f, -4.33f), new Vector3(xMax - HalfWall, 5.58f, -4.07f), false)) reshaped++;
        }

        // Reubicar PF_FAROL_Sala_Cata contra el nuevo Muro_Cata_S (Z_local = -6.0 -> -5.8415)
        Transform farol = z06.Find("Props_Integrados_Cava/PF_FAROL_Sala_Cata");
        if (farol != null)
        {
            Undo.RecordObject(farol, "Reubicar PF_FAROL_Sala_Cata");
            Vector3 lp = diorama.InverseTransformPoint(farol.position);
            lp.x = 8.7f;
            lp.z = zMin + 0.1585f;
            farol.position = diorama.TransformPoint(lp);
            movedProps++;
        }

        // Recentrar Mesa_Cata en el nuevo centro de la sala ampliada
        Transform mesaCata = diorama.Find("08_Placeholders/Mesa_Cata");
        if (mesaCata != null)
        {
            Undo.RecordObject(mesaCata, "Reubicar Mesa_Cata");
            mesaCata.position = diorama.TransformPoint(new Vector3(8.7f, 0.45f, -3.2f));
            movedProps++;
        }
    }

    // -------------------------------------------------------------------------
    // 2D. EXPANDIR 07_Anexo (X: 0..5 -> -1.5..5 [+1.5m], Z: -3..0 -> -5..0 [+2.0m])
    // -------------------------------------------------------------------------
    private static void ExpandAnexo(Transform diorama, CavaMaterialSet mats, ref int reshaped, ref int movedProps)
    {
        Transform z07 = diorama.Find("07_Anexo");
        if (z07 == null) return;

        const float xMin = -1.5f; // +1.5 m hacia -X
        const float xMax =  5.0f;
        const float zMin = -5.0f; // +2.0 m hacia -Z
        const float zMax =  0.0f;

        if (ReshapeByName(z07, "Suelo_Vestibulo", diorama, new Vector3(xMin, FloorBottomY, zMin), new Vector3(xMax, 0f, zMax), true)) reshaped++;
        if (ReshapeByName(z07, "Techo_Vestibulo", diorama, new Vector3(xMin - 0.18f, WallTopY, zMin - 0.18f), new Vector3(xMax + 0.18f, RoofTopY, zMax + 0.18f), true)) reshaped++;
        if (ReshapeByName(z07, "Muro_Anexo_O", diorama, new Vector3(xMin - HalfWall, 0f, zMin - HalfWall), new Vector3(xMin + HalfWall, WallTopY, zMax + HalfWall), true)) reshaped++;
        if (ReshapeByName(z07, "Muro_Anexo_E", diorama, new Vector3(xMax - HalfWall, 0f, zMin - HalfWall), new Vector3(xMax + HalfWall, WallTopY, zMax + HalfWall), true)) reshaped++;
        if (ReshapeByName(z07, "Muro_Anexo_S", diorama, new Vector3(xMin - HalfWall, 0f, zMin - HalfWall), new Vector3(xMax + HalfWall, WallTopY, zMin + HalfWall), true)) reshaped++;

        // Cierre norte de la extensión del Anexo en Z = 0.0 (X = -1.675..-0.175, a tope contra Muro_Salon_O sin solapar!)
        Transform northExt = z07.Find("Muro_Anexo_N_Ext");
        if (northExt == null)
        {
            ProBuilderMesh newWall = CavaProBuilderUtils.CreateBox(
                "Muro_Anexo_N_Ext",
                z07,
                diorama.TransformPoint(new Vector3(-0.925f, WallTopY * 0.5f, 0.0f)),
                new Vector3(1.50f, WallTopY, WallThickness),
                mats.WallsPom,
                addCollider: true,
                useBoxCollider: true);
            newWall.transform.rotation = diorama.rotation;
            newWall.transform.localScale = Vector3.one;
            newWall.Refresh(RefreshMask.UV);
            reshaped++;
        }
        else
        {
            if (ReshapeByName(z07, "Muro_Anexo_N_Ext", diorama, new Vector3(xMin - HalfWall, 0f, -HalfWall), new Vector3(-HalfWall, WallTopY, HalfWall), true)) reshaped++;
        }

        Transform roofVol = z07.Find("Volumen_Techo_ProBuilder");
        if (roofVol != null)
        {
            if (ReshapeByName(roofVol, "Viga_Anexo_01", diorama, new Vector3(xMin + HalfWall, 5.30f, -1.93f), new Vector3(xMax - HalfWall, 5.58f, -1.67f), false)) reshaped++;
            if (roofVol.Find("Viga_Anexo_02") == null)
            {
                ProBuilderMesh v2 = CavaProBuilderUtils.CreateBox(
                    "Viga_Anexo_02",
                    roofVol,
                    diorama.TransformPoint(new Vector3(0.5f * (xMin + xMax), 5.44f, -3.60f)),
                    new Vector3((xMax - xMin) - WallThickness, 0.28f, 0.26f),
                    mats.WallsPom,
                    addCollider: false);
                v2.transform.rotation = diorama.rotation;
                v2.transform.localScale = Vector3.one;
                v2.Refresh(RefreshMask.UV);
                reshaped++;
            }
            else
            {
                if (ReshapeByName(roofVol, "Viga_Anexo_02", diorama, new Vector3(xMin + HalfWall, 5.30f, -3.73f), new Vector3(xMax - HalfWall, 5.58f, -3.47f), false)) reshaped++;
            }
        }

        // Reubicar PF_FAROL_Anexo contra el nuevo Muro_Anexo_S (Z_local = -5.0 -> -4.8415)
        Transform farol = z07.Find("Props_Integrados_Cava/PF_FAROL_Anexo");
        if (farol != null)
        {
            Undo.RecordObject(farol, "Reubicar PF_FAROL_Anexo");
            Vector3 lp = diorama.InverseTransformPoint(farol.position);
            lp.z = zMin + 0.1585f;
            farol.position = diorama.TransformPoint(lp);
            movedProps++;
        }
    }

    // -------------------------------------------------------------------------
    // 3. COLISIÓN SÓLIDA EN PF_puerta_Entrada_Principal (BLOQUEA CERRADA / LIBERA AL ABRIR)
    // -------------------------------------------------------------------------
    private static string ConfigureSolidDoorLeafColliders(Transform diorama, out bool blocksWhenClosed)
    {
        blocksWhenClosed = false;
        Transform doorRoot = diorama.Find("02_Entrada_Escalera/Props_Integrados_Cava/PF_puerta_Entrada_Principal");
        if (doorRoot == null)
            return "NO SE ENCONTRÓ PF_puerta_Entrada_Principal";

        CavaPuertaDobleInteractuable doorScript = doorRoot.GetComponent<CavaPuertaDobleInteractuable>();
        if (doorScript == null)
            doorScript = Undo.AddComponent<CavaPuertaDobleInteractuable>(doorRoot.gameObject);

        // Localizar las dos hojas por nombre
        Transform hojaIzq = null;
        Transform hojaDer = null;
        foreach (Transform t in doorRoot.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (hojaIzq == null && (n.Contains("izquierda") || n.Contains("left"))) hojaIzq = t;
            else if (hojaDer == null && (n.Contains("derecha") || n.Contains("right"))) hojaDer = t;
        }

        var solidColliders = new List<Collider>();
        if (hojaIzq != null) solidColliders.Add(EnsureTightSolidLeafCollider(hojaIzq));
        if (hojaDer != null) solidColliders.Add(EnsureTightSolidLeafCollider(hojaDer));

        // Asegurar que Trigger_Interaccion_Puerta siga siendo un Trigger amplio (Is Trigger = true)
        Transform trigTr = doorRoot.Find("Trigger_Interaccion_Puerta");
        if (trigTr != null)
        {
            BoxCollider trigBox = trigTr.GetComponent<BoxCollider>();
            if (trigBox != null)
            {
                trigBox.isTrigger = true;
                trigBox.enabled = true;
            }
        }

        Undo.RecordObject(doorScript, "Vincular colliders sólidos de puerta doble");
        doorScript.hojaIzquierda = hojaIzq;
        doorScript.hojaDerecha = hojaDer;
        doorScript.colisionadoresSolidos = solidColliders.ToArray();
        doorScript.estaAbierta = false;

        foreach (Collider c in solidColliders)
        {
            if (c != null)
            {
                c.isTrigger = false;
                c.enabled = true; // Activados por defecto mientras la puerta inicia cerrada
            }
        }

        // Probar físicamente que la puerta cerrada BLOQUEA el vano (Z_local=13.6, X_local=8.8, Y_local=3.4)
        Physics.SyncTransforms();
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        int mask = ignoreLayer >= 0 ? ~(1 << ignoreLayer) : ~0;
        Vector3 doorCenterWorld = diorama.TransformPoint(new Vector3(8.80f, 3.40f, 13.60f));
        Collider[] hits = Physics.OverlapBox(doorCenterWorld, new Vector3(0.45f, 0.70f, 0.35f), diorama.rotation, mask, QueryTriggerInteraction.Ignore);
        int solidHits = 0;
        foreach (Collider h in hits)
        {
            if (h != null && solidColliders.Contains(h))
                solidHits++;
        }

        blocksWhenClosed = solidHits >= 1 && solidColliders.Count == 2;
        return $"hojas configuradas={solidColliders.Count}/2 (BoxCollider sólido IsTrigger=false) | Trigger de proximidad intacto | Bloqueo física cerrada={(blocksWhenClosed ? "SÍ (" + solidHits + " hojas detectadas)" : "NO")}";
    }

    private static BoxCollider EnsureTightSolidLeafCollider(Transform leaf)
    {
        BoxCollider bc = leaf.GetComponent<BoxCollider>();
        if (bc == null)
            bc = Undo.AddComponent<BoxCollider>(leaf.gameObject);

        Undo.RecordObject(bc, "Ajustar BoxCollider sólido de hoja");
        bc.isTrigger = false;
        bc.enabled = true;

        MeshFilter mf = leaf.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Bounds mb = mf.sharedMesh.bounds;
            bc.center = mb.center;
            // Garantizar un grosor mínimo sólido de 0.14 m en su eje más delgado para que el CharacterController no lo atraviese
            Vector3 sz = mb.size;
            if (sz.x < 0.14f) sz.x = 0.14f;
            if (sz.y < 0.14f) sz.y = 0.14f;
            if (sz.z < 0.14f) sz.z = 0.14f;
            bc.size = sz;
        }

        return bc;
    }

    // -------------------------------------------------------------------------
    // EDICIÓN REAL DE VÉRTICES/CARAS EN PROBUILDER (SIN Transform.localScale)
    // -------------------------------------------------------------------------
    private static bool ReshapeByName(Transform parent, string childName, Transform diorama, Vector3 localMin, Vector3 localMax, bool updateBoxCollider)
    {
        Transform tr = parent.Find(childName);
        if (tr == null) return false;
        ProBuilderMesh pb = tr.GetComponent<ProBuilderMesh>();
        if (pb == null) return false;

        ReshapeProBuilderBoxInDioramaSpace(pb, diorama, localMin, localMax, updateBoxCollider);
        return true;
    }

    /// <summary>
    /// Modifica un ProBuilderMesh a nivel de vértices (localScale siempre (1,1,1)), conservando su material original,
    /// recalculando AutoUV en espacio mundo (1m = 1UV), normales, tangentes (POM) y su BoxCollider exacto.
    /// </summary>
    private static void ReshapeProBuilderBoxInDioramaSpace(
        ProBuilderMesh pb,
        Transform diorama,
        Vector3 localMin,
        Vector3 localMax,
        bool updateBoxCollider)
    {
        Undo.RecordObject(pb, "Editar vértices ProBuilder " + pb.name);
        Undo.RecordObject(pb.transform, "Actualizar centro " + pb.name);

        Vector3 size = new Vector3(
            Mathf.Max(0.02f, localMax.x - localMin.x),
            Mathf.Max(0.02f, localMax.y - localMin.y),
            Mathf.Max(0.02f, localMax.z - localMin.z));
        Vector3 localCenter = 0.5f * (localMin + localMax);
        Vector3 h = size * 0.5f;

        // Conservar material actual asignado por el usuario
        MeshRenderer mr = pb.GetComponent<MeshRenderer>();
        Material keptMat = mr != null ? mr.sharedMaterial : null;

        // Actualizar posición/rotación y garantizar escala exacta (1, 1, 1) — CERO escalado por Transform!
        pb.transform.position = diorama.TransformPoint(localCenter);
        pb.transform.rotation = diorama.rotation;
        pb.transform.localScale = Vector3.one;

        // 24 vértices (4 por cara) para normales limpias y AutoUV en World Space sin distorsión
        var positions = new List<Vector3>(24)
        {
            // Front (-Z)
            new Vector3(-h.x, -h.y, -h.z), new Vector3(-h.x,  h.y, -h.z), new Vector3( h.x,  h.y, -h.z), new Vector3( h.x, -h.y, -h.z),
            // Back (+Z)
            new Vector3( h.x, -h.y,  h.z), new Vector3( h.x,  h.y,  h.z), new Vector3(-h.x,  h.y,  h.z), new Vector3(-h.x, -h.y,  h.z),
            // Left (-X)
            new Vector3(-h.x, -h.y,  h.z), new Vector3(-h.x,  h.y,  h.z), new Vector3(-h.x,  h.y, -h.z), new Vector3(-h.x, -h.y, -h.z),
            // Right (+X)
            new Vector3( h.x, -h.y, -h.z), new Vector3( h.x,  h.y, -h.z), new Vector3( h.x,  h.y,  h.z), new Vector3( h.x, -h.y,  h.z),
            // Top (+Y)
            new Vector3(-h.x,  h.y, -h.z), new Vector3(-h.x,  h.y,  h.z), new Vector3( h.x,  h.y,  h.z), new Vector3( h.x,  h.y, -h.z),
            // Bottom (-Y)
            new Vector3(-h.x, -h.y,  h.z), new Vector3(-h.x, -h.y, -h.z), new Vector3( h.x, -h.y, -h.z), new Vector3( h.x, -h.y,  h.z)
        };

        var faces = new List<Face>(6);
        var worldUv = new AutoUnwrapSettings
        {
            useWorldSpace = true,
            fill = AutoUnwrapSettings.Fill.Tile,
            scale = Vector2.one,
            offset = Vector2.zero,
            rotation = 0f,
            anchor = AutoUnwrapSettings.Anchor.None
        };

        for (int f = 0; f < 6; f++)
        {
            int b = f * 4;
            Face face = new Face(new int[] { b, b + 1, b + 2, b, b + 2, b + 3 });
            face.manualUV = false;
            face.uv = worldUv;
            faces.Add(face);
        }

        pb.RebuildWithPositionsAndFaces(positions, faces);
        if (keptMat != null)
            pb.SetMaterial(pb.faces, keptMat);

        pb.ToMesh();
        pb.Refresh(RefreshMask.All);
        EditorMeshUtility.Optimize(pb, false);

        MeshFilter mf = pb.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            mf.sharedMesh.RecalculateNormals();
            mf.sharedMesh.RecalculateTangents();
        }

        if (updateBoxCollider)
        {
            BoxCollider bc = pb.GetComponent<BoxCollider>();
            if (bc == null) bc = pb.gameObject.AddComponent<BoxCollider>();
            bc.center = Vector3.zero;
            bc.size = size;
        }
    }

    private static int CreateLocalVaultRib(
        string baseName,
        Transform parent,
        Transform diorama,
        float localXMin,
        float localXMax,
        float localZ,
        float springY,
        float crownY,
        float ceilingTopY,
        float ribDepthZ,
        int segments,
        Material material)
    {
        float midX = 0.5f * (localXMin + localXMax);
        float halfSpan = 0.5f * (localXMax - localXMin);
        float rise = Mathf.Max(0.25f, crownY - springY);
        float halfDepth = ribDepthZ * 0.5f;
        int created = 0;

        for (int i = 0; i < segments; i++)
        {
            float a0 = Mathf.PI * (i / (float)segments);
            float a1 = Mathf.PI * ((i + 1) / (float)segments);

            float x0 = midX + Mathf.Cos(a0) * halfSpan;
            float y0 = springY + Mathf.Sin(a0) * rise;
            float x1 = midX + Mathf.Cos(a1) * halfSpan;
            float y1 = springY + Mathf.Sin(a1) * rise;

            Vector3 localPivot = new Vector3(0.5f * (x0 + x1), 0.25f * (y0 + y1 + ceilingTopY * 2f), localZ);
            Vector3 P(float lx, float ly, float dz) => new Vector3(lx - localPivot.x, ly - localPivot.y, dz);

            Vector3[] front = { P(x0, y0, -halfDepth), P(x0, ceilingTopY, -halfDepth), P(x1, ceilingTopY, -halfDepth), P(x1, y1, -halfDepth) };
            Vector3[] back = { P(x0, y0, +halfDepth), P(x0, ceilingTopY, +halfDepth), P(x1, ceilingTopY, +halfDepth), P(x1, y1, +halfDepth) };

            ProBuilderMesh seg = CavaProBuilderUtils.CreateHexahedron(
                $"{baseName}_Seg_{i + 1:00}",
                parent,
                diorama.TransformPoint(localPivot),
                front,
                back,
                material,
                addCollider: false);

            seg.transform.rotation = diorama.rotation;
            seg.transform.localScale = Vector3.one;
            seg.Refresh(RefreshMask.UV);
            created++;
        }

        return created;
    }

    // -------------------------------------------------------------------------
    // 4. VALIDACIÓN FÍSICA DE SUELOS/TECHOS AMPLIADOS, ESCALA (1,1,1) Y 5 ARCOS
    // -------------------------------------------------------------------------
    private static string RunExpansionValidation(Transform diorama, out bool allOk)
    {
        // Si el usuario tiene los Techo_* temporalmente desactivados para trabajar desde arriba,
        // los activamos solo durante la prueba Raycast de sellado y luego restauramos su estado exacto.
        var toggledRoofs = new List<GameObject>();
        foreach (Transform t in diorama.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("Techo_", StringComparison.Ordinal) && !t.gameObject.activeSelf)
            {
                t.gameObject.SetActive(true);
                toggledRoofs.Add(t.gameObject);
            }
        }

        Physics.SyncTransforms();
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        int mask = ignoreLayer >= 0 ? ~(1 << ignoreLayer) : ~0;

        var errors = new List<string>();

        // A. Verificar suelo Y techo sellados en los nuevos extremos ampliados de cada sala
        var expandedSpots = new (string name, Vector3 localMid)[]
        {
            ("Pasillo_Ampliado_Este",   new Vector3(16.8f, 1.5f,  8.0f)),
            ("Oficina_Ampliada_SE",     new Vector3(18.2f, 1.5f, -2.0f)),
            ("Sala_Cata_Ampliada_SO",   new Vector3( 6.9f, 1.5f, -5.4f)),
            ("Anexo_Ampliado_SO",       new Vector3(-1.0f, 1.5f, -4.4f)),
            ("Anexo_Ampliado_NO",       new Vector3(-1.0f, 1.5f, -0.5f))
        };

        int sealedCount = 0;
        foreach (var sp in expandedSpots)
        {
            Vector3 wp = diorama.TransformPoint(sp.localMid);
            bool hasFloor = Physics.Raycast(wp, Vector3.down, out RaycastHit fh, 3.0f, mask, QueryTriggerInteraction.Ignore);
            bool hasRoof = Physics.Raycast(wp, Vector3.up, out RaycastHit rh, 5.5f, mask, QueryTriggerInteraction.Ignore);
            if (hasFloor && hasRoof)
            {
                sealedCount++;
                Debug.Log($"[CavaExpansion][Sellado OK] {sp.name}: suelo='{fh.collider.name}', techo='{rh.collider.name}'");
            }
            else
            {
                errors.Add($"{sp.name}(floor={hasFloor},roof={hasRoof})");
            }
        }

        // Restaurar el estado activo/inactivo original de los Techo_* del usuario
        foreach (GameObject roofGo in toggledRoofs)
        {
            if (roofGo != null) roofGo.SetActive(false);
        }

        // B. Verificar que los 5 arcos interiores siguen 100% libres para el Player (height=1.72, radius=0.32)
        var archCenters = new (string id, Vector3 localFoot)[]
        {
            ("Acceso_anexo",           new Vector3( 2.50f, 0.05f, 0.00f)),
            ("Acceso_cata",            new Vector3( 9.00f, 0.05f, 0.00f)),
            ("Acceso_oficina",         new Vector3(12.00f, 0.05f, 1.50f)),
            ("Acceso_pasillo",         new Vector3(12.00f, 0.05f, 6.25f)),
            ("Acceso_oficina_pasillo", new Vector3(13.75f, 0.05f, 3.00f))
        };

        int freeArches = 0;
        foreach (var a in archCenters)
        {
            Vector3 p0 = diorama.TransformPoint(a.localFoot + Vector3.up * 0.34f);
            Vector3 p1 = diorama.TransformPoint(a.localFoot + Vector3.up * 1.38f);
            Collider[] hits = Physics.OverlapCapsule(p0, p1, 0.32f, mask, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            foreach (Collider h in hits)
            {
                if (h == null || h.name.StartsWith("Suelo_", StringComparison.Ordinal)) continue;
                blocked = true;
                errors.Add($"Arco {a.id} bloqueado por '{h.name}'");
            }
            if (!blocked) freeArches++;
        }

        // C. Verificar que los ProBuilderMesh dentro de las 4 zonas editadas tengan localScale == (1,1,1) y tangentes POM
        string[] editedZones = { "04_Pasillo_Vinos", "05_Oficina", "06_Sala_Cata", "07_Anexo" };
        int badScale = 0;
        int badPom = 0;
        foreach (string zName in editedZones)
        {
            Transform z = diorama.Find(zName);
            if (z == null) continue;
            foreach (ProBuilderMesh pb in z.GetComponentsInChildren<ProBuilderMesh>(true))
            {
                if ((pb.transform.localScale - Vector3.one).sqrMagnitude > 1e-4f) badScale++;
                MeshFilter mf = pb.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.uv.Length == 0 || mf.sharedMesh.tangents.Length == 0) badPom++;
            }
        }
        if (badScale > 0) errors.Add($"ProBuilder con escala!=1: {badScale}");
        if (badPom > 0) errors.Add($"ProBuilder sin UV/Tangentes: {badPom}");

        allOk = errors.Count == 0;
        return allOk
            ? $"APROBADA (sellado suelo+techo={sealedCount}/5, arcos libres={freeArches}/5, escala 1:1=OK, POM UV/Tangentes=OK)"
            : $"CON OBSERVACIONES: {string.Join(" | ", errors)}";
    }

    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.name == name) return go;
        }
        return null;
    }
}
