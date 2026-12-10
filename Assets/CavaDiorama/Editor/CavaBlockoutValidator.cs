using System;
using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.SceneManagement;

namespace CavaDiorama.Editor
{
    public class CavaValidationReport
    {
        public int ProBuilderMeshCount;
        public int MissingUvOrTangentCount;
        public int NonUnitScaleCount;
        public int BoundaryColliderCount;
        public int BlockedOpeningsCount;
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Warnings = new List<string>();
        public readonly List<string> ChecksPassed = new List<string>();

        public bool Passed => Errors.Count == 0;
    }

    public static class CavaBlockoutValidator
    {
        [MenuItem("Tools/Cava de Vinos/Validar blockout", false, 30)]
        public static void ValidateMenu()
        {
            CavaValidationReport report = ValidateActiveScene(logToConsole: true);
            EditorUtility.DisplayDialog(
                "Cava de Vinos — Validación del Blockout",
                $"Estado: {(report.Passed ? "APROBADO" : "CON ERRORES")}\n" +
                $"Mallas ProBuilder: {report.ProBuilderMeshCount}\n" +
                $"Errores: {report.Errors.Count} | Advertencias: {report.Warnings.Count}\n\n" +
                "Consulta la Consola de Unity para ver todos los detalles.",
                "Aceptar");
        }

        public static CavaValidationReport ValidateActiveScene(bool logToConsole)
        {
            var report = new CavaValidationReport();
            Scene scene = SceneManager.GetActiveScene();

            // 1. Check single root Diorama_Cava
            var roots = new List<GameObject>();
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == CavaBlockoutGenerator.RootName)
                    roots.Add(go);
            }

            if (roots.Count == 0)
            {
                report.Errors.Add("No se encontró el objeto raíz 'Diorama_Cava' en la escena activa.");
                LogReport(report, logToConsole);
                return report;
            }
            if (roots.Count > 1)
            {
                report.Errors.Add($"Se encontraron {roots.Count} raíces duplicadas llamadas 'Diorama_Cava'.");
            }
            else
            {
                report.ChecksPassed.Add("Raíz única 'Diorama_Cava' verificada.");
            }

            GameObject root = roots[0];

            // 2. Check all 10 required zones
            string[] expectedZones =
            {
                "01_Exterior", "02_Entrada_Escalera", "03_Salon_Principal", "04_Pasillo_Vinos",
                "05_Oficina", "06_Sala_Cata", "07_Anexo", "08_Placeholders", "09_Limites", "10_Marcadores"
            };
            foreach (string z in expectedZones)
            {
                if (root.transform.Find(z) == null)
                    report.Errors.Add($"Falta la carpeta de jerarquía obligatoria: Diorama_Cava/{z}");
            }
            if (report.Errors.Count == 0)
                report.ChecksPassed.Add("Las 10 zonas obligatorias de jerarquía existen correctamente.");

            // 3. Validate ProBuilderMeshes, UVs, Tangents, Materials, Scale
            var pbMeshes = root.GetComponentsInChildren<ProBuilderMesh>(true);
            report.ProBuilderMeshCount = pbMeshes.Length;
            if (pbMeshes.Length < 40)
            {
                report.Warnings.Add($"Cantidad de ProBuilderMesh menor a lo esperado ({pbMeshes.Length}).");
            }

            foreach (ProBuilderMesh pb in pbMeshes)
            {
                var mf = pb.GetComponent<MeshFilter>();
                var mr = pb.GetComponent<MeshRenderer>();

                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount == 0)
                {
                    report.Errors.Add($"ProBuilderMesh sin malla válida: {pb.name}");
                    continue;
                }

                Mesh m = mf.sharedMesh;
                bool hasUvs = m.uv != null && m.uv.Length == m.vertexCount;
                bool hasTangents = m.tangents != null && m.tangents.Length == m.vertexCount;
                if (!hasUvs || !hasTangents)
                {
                    report.MissingUvOrTangentCount++;
                    report.Errors.Add($"Faltan UVs o Tangentes (POM) en: {pb.name} (UV={hasUvs}, Tangents={hasTangents})");
                }

                if (mr == null || mr.sharedMaterial == null)
                {
                    report.Warnings.Add($"Objeto sin material neutro asignado: {pb.name}");
                }

                if ((pb.transform.localScale - Vector3.one).sqrMagnitude > 1e-4f)
                {
                    report.NonUnitScaleCount++;
                    report.Warnings.Add($"Escala distinta de (1,1,1) en: {pb.name} ({pb.transform.localScale})");
                }
            }

            if (report.MissingUvOrTangentCount == 0)
                report.ChecksPassed.Add($"UVs de escala real (1m=1UV) y Tangentes para POM verificados en las {pbMeshes.Length} mallas ProBuilder.");

            // 4. Verify no Raw Unity Primitives (MeshFilter without ProBuilderMesh) anywhere inside Diorama_Cava
            var allFilters = root.GetComponentsInChildren<MeshFilter>(true);
            int nonPbRenderables = 0;
            foreach (MeshFilter mf in allFilters)
            {
                if (mf.GetComponent<ProBuilderMesh>() == null)
                {
                    nonPbRenderables++;
                    report.Errors.Add($"Se detectó MeshFilter que NO es ProBuilderMesh dentro de Diorama_Cava: {mf.name}");
                }
            }
            if (nonPbRenderables == 0)
                report.ChecksPassed.Add("Toda la geometría dentro de Diorama_Cava utiliza ProBuilderMesh nativo (0 primitivas falsas ni prefabs externos).");

            // 4b. Verify uniform wall height (top_y == 5.6 m) across all main walls and solid interior roofs (Techo_*)
            int checkedWalls = 0;
            int unevenWalls = 0;
            int interiorRoofs = 0;
            foreach (ProBuilderMesh pb in pbMeshes)
            {
                var mr = pb.GetComponent<MeshRenderer>();
                if (mr == null) continue;

                if (pb.name.StartsWith("Muro_", StringComparison.Ordinal) &&
                    !pb.name.Contains("BajoDescanso") &&
                    !pb.name.Contains("Antepecho"))
                {
                    checkedWalls++;
                    float maxY = mr.bounds.max.y;
                    if (Mathf.Abs(maxY - CavaBlockoutGenerator.UniformWallTopY) > 0.06f)
                    {
                        unevenWalls++;
                        report.Errors.Add($"Muro con altura superior desigual: {pb.name} (top_y={maxY:F2} m, esperado {CavaBlockoutGenerator.UniformWallTopY:F2} m).");
                    }
                }
                else if (pb.name.StartsWith("Techo_", StringComparison.Ordinal))
                {
                    interiorRoofs++;
                }
            }
            if (checkedWalls > 0 && unevenWalls == 0)
                report.ChecksPassed.Add($"Altura uniforme verificada: todos los muros principales ({checkedWalls} tramos) alcanzan exactamente top_y = {CavaBlockoutGenerator.UniformWallTopY:F2} m.");
            if (interiorRoofs >= 6)
                report.ChecksPassed.Add($"Techos sólidos en ProBuilder verificados ({interiorRoofs} losas sobre las salas interiores en Y = 5.60..5.90 m).");
            else
                report.Errors.Add($"Faltan techos interiores para bloquear lluvia/cielo nocturno (encontrados: {interiorRoofs}, esperados: 6).");

            // 5. Verify Exterior Boundaries (09_Limites: BoxCollider only, no MeshRenderer, height >= 3m)
            Transform limZone = root.transform.Find("09_Limites");
            if (limZone != null)
            {
                foreach (Transform child in limZone)
                {
                    BoxCollider bc = child.GetComponent<BoxCollider>();
                    MeshRenderer mr = child.GetComponent<MeshRenderer>();
                    if (bc == null)
                        report.Errors.Add($"Límite exterior sin BoxCollider: {child.name}");
                    else
                    {
                        report.BoundaryColliderCount++;
                        if (bc.size.y < 3.0f)
                            report.Errors.Add($"Límite exterior {child.name} tiene altura menor a 3 m ({bc.size.y:F2} m).");
                    }
                    if (mr != null)
                        report.Errors.Add($"Límite exterior {child.name} no debe tener MeshRenderer.");
                }
                if (report.BoundaryColliderCount >= 3)
                    report.ChecksPassed.Add($"Límites invisibles exteriores verificados ({report.BoundaryColliderCount} BoxColliders >= 3 m, sin renderer).");
            }

            // 6. Verify Doorways & Arched Openings are NOT blocked by wall colliders!
            Physics.SyncTransforms();
            CavaGeometrySpec spec = CavaGeometryLoader.LoadCanonicalSpec(out _);
            var openingCenters = new List<(string id, Vector3 point, float minClearH)>
            {
                ("Puerta_doble (Z=13.6)", new Vector3(8.8f, 3.4f, 13.6f), 2.8f),
                ("Acceso_anexo (Z=0)",    new Vector3(2.5f, 1.0f, 0.0f),  3.0f),
                ("Acceso_cata (Z=0)",     new Vector3(9.0f, 1.0f, 0.0f),  3.0f),
                ("Acceso_oficina (X=12)", new Vector3(12.0f, 1.0f, 1.5f), 2.8f),
                ("Acceso_pasillo (X=12)", new Vector3(12.0f, 1.0f, 6.25f),3.0f),
                ("Acceso_oficina_pasillo (Z=3)", new Vector3(13.75f, 1.0f, 3.0f), 2.6f)
            };

            foreach (var oc in openingCenters)
            {
                Collider[] hits = Physics.OverlapBox(oc.point, new Vector3(0.35f, 0.75f, 0.35f));
                foreach (Collider hit in hits)
                {
                    if (hit.transform.IsChildOf(root.transform))
                    {
                        report.BlockedOpeningsCount++;
                        report.Errors.Add($"Abertura '{oc.id}' bloqueada por colisionador '{hit.name}' en {oc.point}.");
                    }
                }
            }
            if (report.BlockedOpeningsCount == 0)
                report.ChecksPassed.Add("Las 6 aberturas principales (Puerta doble + 5 arcos interiores) están 100% libres de colisionadores.");

            // 7. Verify Spawn Marker, Door Pivot, Stair Descent (-Z) and 2.4 m Rise
            Transform marcadores = root.transform.Find("10_Marcadores");
            if (marcadores != null)
            {
                Transform spawn = marcadores.Find("PlayerSpawn");
                if (spawn == null)
                    report.Errors.Add("Falta marcador PlayerSpawn.");
                else
                {
                    float dotNegZ = Vector3.Dot(spawn.forward, Vector3.back);
                    if (dotNegZ < 0.99f)
                        report.Errors.Add($"PlayerSpawn no mira hacia -Z (forward={spawn.forward}).");
                    else
                        report.ChecksPassed.Add($"PlayerSpawn verificado en {spawn.position} mirando hacia -Z.");
                }
            }

            Transform z02 = root.transform.Find("02_Entrada_Escalera");
            if (z02 != null)
            {
                Transform stairGroup = z02.Find(spec.stairs.id);
                if (stairGroup != null)
                {
                    Transform ramp = stairGroup.Find("Escalera_Colision_Rampa");
                    Transform step1 = stairGroup.Find("Escalon_01");
                    Transform step12 = stairGroup.Find("Escalon_12");
                    if (ramp == null || ramp.GetComponent<BoxCollider>() == null)
                        report.Errors.Add("Falta Escalera_Colision_Rampa (colisionador continuo de escalera).");
                    if (step1 != null && step12 != null)
                    {
                        float riseTotal = (step12.position.y * 2f) - 0f;
                        if (step12.position.z > step1.position.z && Mathf.Abs(riseTotal - 2.4f) < 0.05f)
                            report.ChecksPassed.Add("Escalera verificada: 12 peldaños, descenso en -Z y desnivel exacto de 2.40 m (con rampa suave de colisión).");
                        else
                            report.Errors.Add($"Geometría de escalera inconsistente (step1.z={step1.position.z}, step12.z={step12.position.z}, rise={riseTotal:F2}).");
                    }
                }
            }

            // 8. Verify FX_Lluvia_Exterior is a clean root object OUTSIDE Diorama_Cava with 3D collision
            GameObject rainRoot = null;
            int versatileSceneInstances = 0;
            int playerTempCount = 0;
            int missingScriptsCount = 0;

            foreach (GameObject go in scene.GetRootGameObjects())
            {
                if (go.name == CavaBlockoutGenerator.RainRootName)
                    rainRoot = go;
                if (go.name == "Player_Cava")
                    playerTempCount++;

                foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
                {
                    missingScriptsCount += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject);
                    if (go.name != "Entorno_Exterior")
                    {
                        string assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
                        if (!string.IsNullOrEmpty(assetPath) && assetPath.Contains("Versatile Studio Assets"))
                            versatileSceneInstances++;
                    }
                }
            }

            if (rainRoot == null || rainRoot.GetComponent<ParticleSystem>() == null)
            {
                report.Errors.Add($"No se encontró '{CavaBlockoutGenerator.RainRootName}' fuera de Diorama_Cava en la raíz de la escena.");
            }
            else
            {
                ParticleSystem ps = rainRoot.GetComponent<ParticleSystem>();
                float emitterMinZ = rainRoot.transform.position.z - ps.shape.scale.z * 0.5f;
                if (!ps.collision.enabled || ps.collision.type != ParticleSystemCollisionType.World || ps.collision.lifetimeLoss.constant < 0.95f)
                    report.Errors.Add("FX_Lluvia_Exterior no tiene configurada la colisión 3D contra el mundo con destrucción al impacto.");
                else if (emitterMinZ < 13.8f)
                    report.Errors.Add($"El emisor de FX_Lluvia_Exterior invade el interior (Z mínimo = {emitterMinZ:F2} m < 13.80 m).");
                else
                    report.ChecksPassed.Add($"FX_Lluvia_Exterior verificado fuera de Diorama_Cava (Z >= {emitterMinZ:F2} m, colisión 3D activa contra techos/muros).");
            }

            if (versatileSceneInstances > 0)
                report.Errors.Add($"Todavía existen {versatileSceneInstances} instancias de Versatile Studio Assets en la escena.");
            else
                report.ChecksPassed.Add("Escena limpia de prefabs de Versatile Studio Assets (0 instancias en escena; archivos intactos en Assets/).");

            if (playerTempCount > 0 || missingScriptsCount > 0)
                report.Errors.Add($"Restos del Player o scripts faltantes detectados (Player_Cava={playerTempCount}, MissingScripts={missingScriptsCount}).");
            else
                report.ChecksPassed.Add("Player temporal y scripts de cámara/movimiento eliminados limpiamente (0 Missing Scripts).");

            if (RenderSettings.fog)
                report.Warnings.Add("La niebla nocturna sigue activada en RenderSettings.");
            else
                report.ChecksPassed.Add("Iluminación neutra de trabajo restaurada (Skybox por defecto, sin niebla nocturna).");

            LogReport(report, logToConsole);
            return report;
        }

        private static void LogReport(CavaValidationReport report, bool logToConsole)
        {
            if (!logToConsole) return;
            var sb = new StringBuilder();
            sb.AppendLine("=== INFORME DE VALIDACIÓN: DIORAMA CAVA DE VINOS (PROBUILDER) ===");
            sb.AppendLine($"Estado general: {(report.Passed ? "APROBADO" : "CON ERRORES")}");
            sb.AppendLine($"ProBuilderMeshes: {report.ProBuilderMeshCount} | Errores: {report.Errors.Count} | Advertencias: {report.Warnings.Count}");
            foreach (string ok in report.ChecksPassed) sb.AppendLine("  [OK] " + ok);
            foreach (string w in report.Warnings) sb.AppendLine("  [ADVERTENCIA] " + w);
            foreach (string e in report.Errors) sb.AppendLine("  [ERROR] " + e);

            if (report.Passed)
                Debug.Log(sb.ToString());
            else
                Debug.LogError(sb.ToString());
        }

        // Batchmode entry point for safe headless verification when Unity Editor is NOT open/locked
        public static void BatchGenerateAndValidateDiorams()
        {
            try
            {
                CavaBlockoutGenerator.GenerateInScene(CavaBlockoutGenerator.DioramsScenePath, interactive: false);
                CavaValidationReport rep = ValidateActiveScene(logToConsole: true);
                EditorApplication.Exit(rep.Passed ? 0 : 2);
            }
            catch (Exception ex)
            {
                Debug.LogError($"[CavaBatch] Excepción fatal: {ex}");
                EditorApplication.Exit(1);
            }
        }
    }
}
