using System;
using System.Collections.Generic;
using CavaDiorama.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Herramienta quirúrgica exclusiva para ajustar los 5 arcos interiores entre habitaciones
/// usando Assets/_ProyectoCava/Prefabs/PF_Arco.prefab en espacio local de Diorama_Cava.
///
/// NO toca: Transform de Diorama_Cava, entorno exterior, Player, Main Camera,
/// PF_puerta, PF_FAROL, Pf_cartel, PF_CajaVino, Skybox, Lighting ni FX_Lluvia_Exterior.
/// </summary>
public static class CavaArcosInterioresTool
{
    private const string DioramaRootName = "Diorama_Cava";
    private const string PrefabArcoPath = "Assets/_ProyectoCava/Prefabs/PF_Arco.prefab";

    private struct InteriorOpeningSpec
    {
        public string Id;
        public string ZonePath;
        public string ProBuilderArchGroupName;
        public bool RunsAlongX;
        public float FixedCoord;
        public float Start;
        public float End;
        public float ClearHeight;

        public InteriorOpeningSpec(
            string id,
            string zonePath,
            string pbArchGroup,
            bool runsAlongX,
            float fixedCoord,
            float start,
            float end,
            float clearHeight)
        {
            Id = id;
            ZonePath = zonePath;
            ProBuilderArchGroupName = pbArchGroup;
            RunsAlongX = runsAlongX;
            FixedCoord = fixedCoord;
            Start = start;
            End = end;
            ClearHeight = clearHeight;
        }
    }

    // Los 5 accesos interiores exactos entre habitaciones (en coordenadas locales de Diorama_Cava)
    private static readonly InteriorOpeningSpec[] FiveInteriorOpenings =
    {
        new InteriorOpeningSpec("Acceso_anexo",           "03_Salon_Principal", "Arco_Acceso_anexo",           runsAlongX: true,  fixedCoord:  0.0f, start:  1.5f, end:  3.5f, clearHeight: 3.0f),
        new InteriorOpeningSpec("Acceso_cata",            "03_Salon_Principal", "Arco_Acceso_cata",            runsAlongX: true,  fixedCoord:  0.0f, start:  8.0f, end: 10.0f, clearHeight: 3.0f),
        new InteriorOpeningSpec("Acceso_oficina",         "03_Salon_Principal", "Arco_Acceso_oficina",         runsAlongX: false, fixedCoord: 12.0f, start:  0.6f, end:  2.4f, clearHeight: 2.8f),
        new InteriorOpeningSpec("Acceso_pasillo",         "03_Salon_Principal", "Arco_Acceso_pasillo",         runsAlongX: false, fixedCoord: 12.0f, start:  5.0f, end:  7.5f, clearHeight: 3.0f),
        new InteriorOpeningSpec("Acceso_oficina_pasillo", "05_Oficina",         "Arco_Acceso_oficina_pasillo", runsAlongX: true,  fixedCoord:  3.0f, start: 13.0f, end: 14.5f, clearHeight: 2.6f)
    };

    [MenuItem("Tools/Cava de Vinos/Ajustar 5 Arcos Interiores (PF_Arco)", false, 22)]
    public static void FixInteriorArchesMenu()
    {
        ApplyToActiveScene(interactive: true);
    }

    public static void BatchFixInteriorArchesOnDiorams()
    {
        try
        {
            EditorSceneManager.OpenScene(CavaBlockoutGenerator.DioramsScenePath, OpenSceneMode.Single);
            bool ok = ApplyToActiveScene(interactive: false);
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
            Debug.LogError($"[CavaArcos] Excepción fatal: {ex}");
            EditorApplication.Exit(1);
        }
    }

    public static bool ApplyToActiveScene(bool interactive)
    {
        Scene scene = SceneManager.GetActiveScene();
        GameObject dioramaGo = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == DioramaRootName)
            {
                dioramaGo = root;
                break;
            }
        }

        if (dioramaGo == null)
        {
            Debug.LogError("[CavaArcos] No se encontró 'Diorama_Cava' en la escena activa.");
            return false;
        }

        GameObject pfArco = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabArcoPath);
        if (pfArco == null)
        {
            Debug.LogError($"[CavaArcos] No se encontró el prefab en '{PrefabArcoPath}'.");
            return false;
        }

        Transform diorama = dioramaGo.transform;
        Vector3 savedPos = diorama.position;
        Quaternion savedRot = diorama.rotation;

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Ajustar 5 Arcos Interiores PF_Arco");

        // 1. Eliminar todas las instancias previas / mal ubicadas / duplicadas de PF_Arco dentro de Diorama_Cava
        int removedOldArcos = RemoveAllExistingPfArcoInDiorama(diorama);

        // 2. En cada uno de los 5 vanos interiores:
        //    - Desactivar las dovelas y pilastras provisionales de ProBuilder (manteniendo Enjuta_01..12 hasta el techo Y=5.60)
        //    - Colocar y escalar PF_Arco al ancho/alto exactos del vano (sobresaliendo ~4 cm en grosor y costados -> 0 Z-fighting y 0 rendijas)
        //    - Quitar cualquier Collider de PF_Arco para paso 100% libre del CharacterController
        int disabledPbPieces = 0;
        int placedArcos = 0;

        foreach (InteriorOpeningSpec op in FiveInteriorOpenings)
        {
            Transform zone = diorama.Find(op.ZonePath);
            if (zone == null)
            {
                Debug.LogError($"[CavaArcos] No se encontró la zona '{op.ZonePath}' dentro de Diorama_Cava.");
                continue;
            }

            // 2a. Desactivar dovelas y pilastras provisionales de ProBuilder en este vano (conservar Enjuta_* para cerrar hasta Y=5.60 sin huecos)
            Transform pbArchGroup = zone.Find(op.ProBuilderArchGroupName);
            if (pbArchGroup != null)
            {
                for (int i = 0; i < pbArchGroup.childCount; i++)
                {
                    Transform child = pbArchGroup.GetChild(i);
                    bool isProvisionalArchOrJamb =
                        child.name.Contains("_Dovela_") ||
                        child.name.Contains("_Pilastra_");

                    if (isProvisionalArchOrJamb && child.gameObject.activeSelf)
                    {
                        Undo.RecordObject(child.gameObject, "Ocultar arco/jamba provisional ProBuilder");
                        child.gameObject.SetActive(false);
                        disabledPbPieces++;
                    }
                    else if (child.name.Contains("_Enjuta_") && !child.gameObject.activeSelf)
                    {
                        // Asegurar que las enjutas superiores (dintel curvo hasta Y=5.60 m) permanezcan activas
                        Undo.RecordObject(child.gameObject, "Mantener enjuta superior");
                        child.gameObject.SetActive(true);
                    }
                }
            }

            // 2b. Calcular dimensiones objetivo del vano para encajar PF_Arco a ras sin Z-fighting
            float openWidth = op.End - op.Start;
            float openCenterAlong = 0.5f * (op.Start + op.End);
            float ringThick = Mathf.Clamp(openWidth * 0.16f, 0.20f, 0.34f);

            // Ancho exterior: +0.08 m (+4 cm por lado abrazando el canto del muro -> 0 caras coplanares, 0 rendijas)
            // Alto exterior: clearHeight + ringThick + 0.04 m (envuelve 4 cm el arranque de Enjuta_* -> 0 huecos triangulares)
            // Grosor: 0.43 m (sobresale ~4 cm por cada cara del muro de 0.35 m -> 0 Z-fighting en caras frontales/traseras)
            float targetSpanWidth = openWidth + 0.08f;
            float targetOuterHeight = op.ClearHeight + ringThick + 0.04f;
            float targetThickness = 0.43f;

            Vector3 targetLocalBaseCenter = op.RunsAlongX
                ? new Vector3(openCenterAlong, 0.0f, op.FixedCoord)
                : new Vector3(op.FixedCoord, 0.0f, openCenterAlong);

            float localYaw = op.RunsAlongX ? 0f : 90f;

            Transform container = EnsureGroup(zone, "Arcos_Interiores_PF");
            GameObject arcoInst = PlaceScaledPfArcoInLocalSpace(
                pfArco,
                $"PF_Arco_{op.Id}",
                container,
                diorama,
                targetLocalBaseCenter,
                localYaw,
                targetSpanWidth,
                targetOuterHeight,
                targetThickness);

            if (arcoInst != null)
            {
                // Garantizar 0 colliders bloqueando o enganchando al CharacterController
                foreach (Collider col in arcoInst.GetComponentsInChildren<Collider>(true))
                {
                    Undo.DestroyObjectImmediate(col);
                }

                placedArcos++;
                Debug.Log($"[CavaArcos] Colocado 'PF_Arco_{op.Id}' en local={targetLocalBaseCenter}, yaw={localYaw}°, objetivo=({targetSpanWidth:F2}m ancho x {targetOuterHeight:F2}m alto x {targetThickness:F2}m grosor)");
            }
        }

        // 3. Validar físicamente que el CharacterController (radio=0.34, alto=1.80) pasa 100% libre por los 5 accesos
        Physics.SyncTransforms();
        int ignoreLayer = LayerMask.NameToLayer("Ignore Raycast");
        int mask = ignoreLayer >= 0 ? ~(1 << ignoreLayer) : ~0;
        int clearPassages = 0;
        var blockedList = new List<string>();

        foreach (InteriorOpeningSpec op in FiveInteriorOpenings)
        {
            float midAlong = 0.5f * (op.Start + op.End);
            Vector3 localFoot = op.RunsAlongX
                ? new Vector3(midAlong, 0.05f, op.FixedCoord)
                : new Vector3(op.FixedCoord, 0.05f, midAlong);

            Vector3 p0 = diorama.TransformPoint(localFoot + Vector3.up * 0.36f);
            Vector3 p1 = diorama.TransformPoint(localFoot + Vector3.up * 1.44f);
            Collider[] hits = Physics.OverlapCapsule(p0, p1, 0.34f, mask, QueryTriggerInteraction.Ignore);

            bool blocked = false;
            foreach (Collider h in hits)
            {
                if (h == null) continue;
                // Ignorar el suelo sobre el que camina
                if (h.name.StartsWith("Suelo_", StringComparison.Ordinal)) continue;
                blocked = true;
                blockedList.Add($"{op.Id} bloqueado por '{h.name}'");
            }

            if (!blocked)
            {
                clearPassages++;
                Debug.Log($"[CavaArcos][Paso OK] {op.Id}: paso 100% libre para CharacterController (r=0.34, h=1.80).");
            }
        }

        // Confirmar que Diorama_Cava NO se movió
        bool dioramaIntact =
            Vector3.Distance(diorama.position, savedPos) < 1e-5f &&
            Quaternion.Angle(diorama.rotation, savedRot) < 1e-4f;

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);

        bool allGood = dioramaIntact && placedArcos == 5 && clearPassages == 5;
        string report =
            "=== AJUSTE DE 5 ARCOS INTERIORES (PF_Arco) ===\n" +
            $"• Instancias viejas/mal ubicadas de PF_Arco eliminadas: {removedOldArcos}\n" +
            $"• Piezas provisionales de ProBuilder desactivadas (dovelas/pilastras): {disabledPbPieces} (Enjutas superiores conservadas hasta Y=5.60 m)\n" +
            $"• Nuevos PF_Arco colocados en las 5 entradas interiores: {placedArcos}/5\n" +
            $"• Validación física de paso libre (CharacterController r=0.34, h=1.80): {clearPassages}/5 libres" +
            (blockedList.Count > 0 ? $" | BLOQUEOS: {string.Join("; ", blockedList)}" : "") + "\n" +
            $"• Diorama_Cava preservado intacto: {dioramaIntact}";

        if (allGood)
            Debug.Log(report);
        else
            Debug.LogError(report);

        if (interactive)
        {
            UnityEditor.EditorUtility.DisplayDialog("Cava de Vinos — 5 Arcos Interiores", report, "Aceptar");
        }

        return allGood;
    }

    private static int RemoveAllExistingPfArcoInDiorama(Transform diorama)
    {
        var toDelete = new List<GameObject>();
        foreach (Transform t in diorama.GetComponentsInChildren<Transform>(true))
        {
            if (t == null || t == diorama) continue;

            bool isPfArcoPrefab = false;
            if (PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject))
            {
                string path = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                if (!string.IsNullOrEmpty(path) && path.EndsWith("PF_Arco.prefab", StringComparison.OrdinalIgnoreCase))
                    isPfArcoPrefab = true;
            }
            else if (t.name.StartsWith("PF_Arco", StringComparison.OrdinalIgnoreCase))
            {
                isPfArcoPrefab = true;
            }

            if (isPfArcoPrefab)
                toDelete.Add(t.gameObject);
        }

        int removed = 0;
        foreach (GameObject go in toDelete)
        {
            if (go != null)
            {
                Undo.DestroyObjectImmediate(go);
                removed++;
            }
        }
        return removed;
    }

    /// <summary>
    /// Instancia PF_Arco, mide sus dimensiones nativas SIN rotar (ancho X, alto Y, grosor Z),
    /// aplica la escala exacta en sus propios ejes locales, luego aplica la rotación (0° o 90°)
    /// y alinea su centro-base exactamente al vano en espacio local de Diorama_Cava.
    /// </summary>
    private static GameObject PlaceScaledPfArcoInLocalSpace(
        GameObject prefab,
        string instanceName,
        Transform parent,
        Transform diorama,
        Vector3 targetLocalBaseCenter,
        float localYawDeg,
        float targetSpanWidth,
        float targetOuterHeight,
        float targetThickness)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        if (inst == null) return null;

        inst.name = instanceName;
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;

        // 1. Medir tamaño nativo en el sistema sin rotar (X=ancho, Y=alto, Z=grosor)
        if (TryComputeLocalBounds(inst, diorama, out Bounds nativeBounds))
        {
            float sx = nativeBounds.size.x > 0.05f ? targetSpanWidth / nativeBounds.size.x : 1f;
            float sy = nativeBounds.size.y > 0.05f ? targetOuterHeight / nativeBounds.size.y : 1f;
            float sz = nativeBounds.size.z > 0.05f ? targetThickness / nativeBounds.size.z : 1f;
            inst.transform.localScale = new Vector3(sx, sy, sz);
        }

        // 2. Aplicar orientación del vano (0° para muros en X, 90° para muros en Z)
        inst.transform.localRotation = Quaternion.Euler(0f, localYawDeg, 0f);

        // 3. Medir bounds ya escalados y rotados en el espacio local de Diorama_Cava y encajar exacto al vano
        if (TryComputeLocalBounds(inst, diorama, out Bounds alignedBounds))
        {
            Vector3 currentLocalBaseCenter = new Vector3(alignedBounds.center.x, alignedBounds.min.y, alignedBounds.center.z);
            Vector3 localDelta = targetLocalBaseCenter - currentLocalBaseCenter;
            inst.transform.position += diorama.TransformVector(localDelta);
        }
        else
        {
            inst.transform.position = diorama.TransformPoint(targetLocalBaseCenter);
        }

        return inst;
    }

    private static bool TryComputeLocalBounds(GameObject obj, Transform referenceSpace, out Bounds localBounds)
    {
        Renderer[] renderers = obj.GetComponentsInChildren<Renderer>(true);
        bool hasAny = false;
        localBounds = new Bounds(Vector3.zero, Vector3.zero);

        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            Bounds wb = r.bounds;
            Vector3 min = wb.min;
            Vector3 max = wb.max;

            Vector3[] corners =
            {
                new Vector3(min.x, min.y, min.z), new Vector3(max.x, min.y, min.z),
                new Vector3(min.x, max.y, min.z), new Vector3(max.x, max.y, min.z),
                new Vector3(min.x, min.y, max.z), new Vector3(max.x, min.y, max.z),
                new Vector3(min.x, max.y, max.z), new Vector3(max.x, max.y, max.z)
            };

            for (int c = 0; c < 8; c++)
            {
                Vector3 lp = referenceSpace.InverseTransformPoint(corners[c]);
                if (!hasAny)
                {
                    localBounds = new Bounds(lp, Vector3.zero);
                    hasAny = true;
                }
                else
                {
                    localBounds.Encapsulate(lp);
                }
            }
        }

        return hasAny;
    }

    private static Transform EnsureGroup(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing;

        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Crear " + name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }
}
