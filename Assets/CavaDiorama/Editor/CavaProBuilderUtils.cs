using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.ProBuilder;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.Rendering;

namespace CavaDiorama.Editor
{
    public struct CavaMaterialSet
    {
        public Material WallsPom;
        public Material Floors;
        public Material Props;
        public Material RainParticle;
    }

    public static class CavaProBuilderUtils
    {
        public const string MaterialsFolder = "Assets/CavaDiorama/Materials";
        public const string WallsMatPath = MaterialsFolder + "/M_Cava_Muros_POM_Base.mat";
        public const string FloorsMatPath = MaterialsFolder + "/M_Cava_Suelos_Base.mat";
        public const string PropsMatPath = MaterialsFolder + "/M_Cava_Props_Base.mat";
        public const string RainMatPath = MaterialsFolder + "/M_Cava_Lluvia.mat";

        public static string DetectRenderPipelineName()
        {
            var srp = GraphicsSettings.currentRenderPipeline;
            if (srp == null)
                return "Built-in Render Pipeline (Standard)";
            string typeName = srp.GetType().Name;
            if (typeName.Contains("Universal"))
                return "Universal Render Pipeline (URP)";
            if (typeName.Contains("HD"))
                return "High Definition Render Pipeline (HDRP)";
            return $"Custom SRP ({typeName})";
        }

        public static CavaMaterialSet EnsureSharedMaterials()
        {
            EnsureFolder(MaterialsFolder);

            Shader litShader = ResolveNativeLitShader();
            var set = new CavaMaterialSet
            {
                WallsPom = CreateOrLoadNeutralMaterial(WallsMatPath, litShader, new Color(0.58f, 0.58f, 0.58f, 1f), 0.25f, configurePom: true),
                Floors = CreateOrLoadNeutralMaterial(FloorsMatPath, litShader, new Color(0.45f, 0.45f, 0.45f, 1f), 0.22f, configurePom: true),
                Props = CreateOrLoadNeutralMaterial(PropsMatPath, litShader, new Color(0.66f, 0.63f, 0.58f, 1f), 0.25f, configurePom: false),
                RainParticle = CreateOrLoadRainMaterial(RainMatPath)
            };

            AssetDatabase.SaveAssets();
            return set;
        }

        private static Material CreateOrLoadRainMaterial(string assetPath)
        {
            Shader rainShader = Shader.Find("Particles/Standard Unlit");
            if (rainShader == null)
                rainShader = Shader.Find("Legacy Shaders/Particles/Alpha Blended");
            if (rainShader == null)
                rainShader = Shader.Find("Sprites/Default");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (mat == null)
            {
                mat = new Material(rainShader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
            {
                mat.shader = rainShader;
            }

            if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 2f); // Fade / Alpha
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_ALPHABLEND_ON");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            mat.renderQueue = (int)RenderQueue.Transparent;

            Color rainColor = new Color(0.72f, 0.82f, 0.94f, 0.34f);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", rainColor);
            if (mat.HasProperty("_TintColor")) mat.SetColor("_TintColor", rainColor);

            UnityEditor.EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Shader ResolveNativeLitShader()
        {
            var srp = GraphicsSettings.currentRenderPipeline;
            if (srp != null)
            {
                string typeName = srp.GetType().Name;
                if (typeName.Contains("Universal"))
                {
                    var urp = Shader.Find("Universal Render Pipeline/Lit");
                    if (urp != null) return urp;
                }
                else if (typeName.Contains("HD"))
                {
                    var hdrp = Shader.Find("HDRP/Lit");
                    if (hdrp != null) return hdrp;
                }
            }

            var std = Shader.Find("Standard");
            return std != null ? std : Shader.Find("Diffuse");
        }

        private static Material CreateOrLoadNeutralMaterial(string assetPath, Shader shader, Color neutralGray, float smoothness, bool configurePom)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            bool isNew = mat == null;
            if (isNew)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, assetPath);
            }
            else if (mat.shader == null || mat.shader.name == "Hidden/InternalErrorShader")
            {
                mat.shader = shader;
            }

            // Preservar texturas/colores que el usuario haya asignado manualmente si el material ya existía
            bool hasUserAlbedo = mat.HasProperty("_MainTex") && mat.GetTexture("_MainTex") != null;
            if (isNew || !hasUserAlbedo)
            {
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", neutralGray);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", neutralGray);
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0f);
                if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            }

            // Prepare POM / Height Map parameters without overwriting user-assigned maps
            if (configurePom)
            {
                if (mat.HasProperty("_BumpScale") && (isNew || mat.GetFloat("_BumpScale") <= 0.001f))
                    mat.SetFloat("_BumpScale", 1.0f);
                if (mat.HasProperty("_Parallax") && (isNew || mat.GetFloat("_Parallax") <= 0.001f))
                    mat.SetFloat("_Parallax", 0.035f);
                if (mat.HasProperty("_HeightAmplitude") && (isNew || mat.GetFloat("_HeightAmplitude") <= 0.001f))
                    mat.SetFloat("_HeightAmplitude", 0.035f);
            }

            UnityEditor.EditorUtility.SetDirty(mat);
            return mat;
        }

        public static void EnsureFolder(string assetFolderPath)
        {
            string[] parts = assetFolderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = current + "/" + parts[i];
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        public static ProBuilderMesh CreateBox(
            string name,
            Transform parent,
            Vector3 worldCenter,
            Vector3 size,
            Material material,
            bool addCollider = true,
            bool useBoxCollider = false)
        {
            Vector3 safeSize = new Vector3(
                Mathf.Max(0.01f, Mathf.Abs(size.x)),
                Mathf.Max(0.01f, Mathf.Abs(size.y)),
                Mathf.Max(0.01f, Mathf.Abs(size.z)));

            ProBuilderMesh pb = ShapeGenerator.GenerateCube(PivotLocation.Center, safeSize);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.position = worldCenter;
            pb.transform.rotation = Quaternion.identity;
            pb.transform.localScale = Vector3.one;

            FinalizeProBuilderMesh(pb, material, addCollider, useBoxCollider);
            return pb;
        }

        public static ProBuilderMesh CreateBoxWithCustomPivot(
            string name,
            Transform parent,
            Vector3 worldPivot,
            Vector3 worldMin,
            Vector3 worldMax,
            Material material,
            bool addCollider = true)
        {
            Vector3 min = worldMin - worldPivot;
            Vector3 max = worldMax - worldPivot;

            // Front (-Z) and Back (+Z) corners
            Vector3[] front = new Vector3[]
            {
                new Vector3(min.x, min.y, min.z),
                new Vector3(min.x, max.y, min.z),
                new Vector3(max.x, max.y, min.z),
                new Vector3(max.x, min.y, min.z)
            };
            Vector3[] back = new Vector3[]
            {
                new Vector3(min.x, min.y, max.z),
                new Vector3(min.x, max.y, max.z),
                new Vector3(max.x, max.y, max.z),
                new Vector3(max.x, min.y, max.z)
            };

            return CreateHexahedron(name, parent, worldPivot, front, back, material, addCollider);
        }

        public static ProBuilderMesh CreateCylinder(
            string name,
            Transform parent,
            Vector3 worldCenter,
            float radius,
            float height,
            int axisDivisions,
            Material material,
            bool addCollider = true)
        {
            ProBuilderMesh pb = ShapeGenerator.GenerateCylinder(
                PivotLocation.Center,
                Mathf.Max(8, axisDivisions),
                Mathf.Max(0.02f, radius),
                Mathf.Max(0.02f, height),
                0,
                1);

            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.position = worldCenter;
            pb.transform.rotation = Quaternion.identity;
            pb.transform.localScale = Vector3.one;

            FinalizeProBuilderMesh(pb, material, addCollider, useBoxCollider: false);
            return pb;
        }

        /// <summary>
        /// Creates a solid 6-sided ProBuilderMesh hexahedron from 4 front and 4 back local vertices around worldPivot.
        /// Winding order of every face is automatically verified to point outward from the hexahedron centroid.
        /// </summary>
        public static ProBuilderMesh CreateHexahedron(
            string name,
            Transform parent,
            Vector3 worldPivot,
            Vector3[] front4,
            Vector3[] back4,
            Material material,
            bool addCollider = true)
        {
            Vector3[] verts = new Vector3[8]
            {
                front4[0], front4[1], front4[2], front4[3],
                back4[0],  back4[1],  back4[2],  back4[3]
            };

            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < 8; i++) centroid += verts[i];
            centroid /= 8f;

            int[][] quads = new int[][]
            {
                new[] { 0, 1, 2, 3 }, // Front
                new[] { 7, 6, 5, 4 }, // Back
                new[] { 4, 5, 1, 0 }, // Side 0-1
                new[] { 1, 5, 6, 2 }, // Side 1-2
                new[] { 2, 6, 7, 3 }, // Side 2-3
                new[] { 3, 7, 4, 0 }  // Side 3-0
            };

            // Build non-shared vertices per face (24 verts) for crisp normals & clean world-space AutoUVs
            var positions = new List<Vector3>(24);
            var faces = new List<Face>(6);

            foreach (int[] q in quads)
            {
                Vector3 a = verts[q[0]];
                Vector3 b = verts[q[1]];
                Vector3 c = verts[q[2]];
                Vector3 d = verts[q[3]];

                Vector3 faceCenter = (a + b + c + d) * 0.25f;
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (normal.sqrMagnitude < 1e-8f)
                    normal = Vector3.Cross(c - a, d - a);

                int baseIdx = positions.Count;
                if (Vector3.Dot(normal, faceCenter - centroid) >= 0f)
                {
                    positions.Add(a); positions.Add(b); positions.Add(c); positions.Add(d);
                }
                else
                {
                    positions.Add(a); positions.Add(d); positions.Add(c); positions.Add(b);
                }

                faces.Add(new Face(new int[]
                {
                    baseIdx + 0, baseIdx + 1, baseIdx + 2,
                    baseIdx + 0, baseIdx + 2, baseIdx + 3
                }));
            }

            ProBuilderMesh pb = ProBuilderMesh.Create(positions, faces);
            pb.gameObject.name = name;
            pb.transform.SetParent(parent, false);
            pb.transform.position = worldPivot;
            pb.transform.rotation = Quaternion.identity;
            pb.transform.localScale = Vector3.one;

            FinalizeProBuilderMesh(pb, material, addCollider, useBoxCollider: false);
            return pb;
        }

        /// <summary>
        /// Builds a semicircular arch with 12 wedge voussoirs + solid spandrel fill up to wallTopY + jamb trim.
        /// Never creates colliders across the open arch passage.
        /// </summary>
        public static GameObject CreateSemicircularArchAssembly(
            string name,
            Transform parent,
            bool runsAlongX,
            float fixedCoord,
            float openStart,
            float openEnd,
            float baseY,
            float clearHeight,
            float wallTopY,
            float wallThickness,
            Material material,
            int archSegments = 12,
            bool includeSpandrelFill = true,
            bool includeJambPilasters = true,
            bool addColliders = true)
        {
            GameObject group = new GameObject(name);
            group.transform.SetParent(parent, false);
            float centerAlong = 0.5f * (openStart + openEnd);
            float width = openEnd - openStart;
            float innerR = width * 0.5f;
            float springY = baseY + clearHeight - innerR;

            Vector3 groupOrigin = runsAlongX
                ? new Vector3(centerAlong, baseY, fixedCoord)
                : new Vector3(fixedCoord, baseY, centerAlong);
            group.transform.position = groupOrigin;
            group.transform.rotation = Quaternion.identity;
            group.transform.localScale = Vector3.one;

            float ringThick = Mathf.Clamp(width * 0.16f, 0.20f, 0.34f);
            float outerR = innerR + ringThick;
            float halfDepth = wallThickness * 0.5f;
            float trimHalfDepth = halfDepth + 0.03f; // subtle architectural relief

            // 1. Straight jamb pilasters framing the opening (strictly OUTSIDE the clear opening width)
            if (includeJambPilasters && springY > baseY + 0.05f)
            {
                float pilW = 0.18f;
                float pilH = springY - baseY;
                float pilY = baseY + pilH * 0.5f;
                float leftCenter = openStart - pilW * 0.5f;
                float rightCenter = openEnd + pilW * 0.5f;

                Vector3 sizePil = runsAlongX
                    ? new Vector3(pilW, pilH, trimHalfDepth * 2f)
                    : new Vector3(trimHalfDepth * 2f, pilH, pilW);

                CreateBox(
                    name + "_Pilastra_A",
                    group.transform,
                    runsAlongX ? new Vector3(leftCenter, pilY, fixedCoord) : new Vector3(fixedCoord, pilY, leftCenter),
                    sizePil,
                    material,
                    addCollider: false);

                CreateBox(
                    name + "_Pilastra_B",
                    group.transform,
                    runsAlongX ? new Vector3(rightCenter, pilY, fixedCoord) : new Vector3(fixedCoord, pilY, rightCenter),
                    sizePil,
                    material,
                    addCollider: false);
            }

            // 2. 12 Semicircular ProBuilder arch voussoir wedges + matching spandrel fill up to wallTopY
            int segs = Mathf.Clamp(archSegments, 10, 12);
            float halfWidth = width * 0.5f;

            for (int i = 0; i < segs; i++)
            {
                float a0 = Mathf.PI * (i / (float)segs);
                float a1 = Mathf.PI * ((i + 1) / (float)segs);

                // Angle 0 is +along (+halfWidth), Angle PI is -along (-halfWidth)
                float in0_u = Mathf.Cos(a0) * innerR;
                float in0_y = springY + Mathf.Sin(a0) * innerR;
                float in1_u = Mathf.Cos(a1) * innerR;
                float in1_y = springY + Mathf.Sin(a1) * innerR;

                // Clamp outer arch ring horizontally within opening bounds if filling spandrel, or use proud ring for decorative arch
                float out0_u = includeSpandrelFill ? Mathf.Clamp(Mathf.Cos(a0) * outerR, -halfWidth, halfWidth) : Mathf.Cos(a0) * outerR;
                float out0_y = Mathf.Min(wallTopY, springY + Mathf.Sin(a0) * outerR);
                float out1_u = includeSpandrelFill ? Mathf.Clamp(Mathf.Cos(a1) * outerR, -halfWidth, halfWidth) : Mathf.Cos(a1) * outerR;
                float out1_y = Mathf.Min(wallTopY, springY + Mathf.Sin(a1) * outerR);

                // Avoid degenerate zero-area wedge near wallTopY
                if (out0_y <= in0_y + 0.02f) out0_y = Mathf.Min(wallTopY, in0_y + 0.08f);
                if (out1_y <= in1_y + 0.02f) out1_y = Mathf.Min(wallTopY, in1_y + 0.08f);

                // Wedge center pivot in world space
                float midU = (in0_u + in1_u + out0_u + out1_u) * 0.25f;
                float midY = (in0_y + in1_y + out0_y + out1_y) * 0.25f;
                Vector3 wedgePivot = runsAlongX
                    ? new Vector3(centerAlong + midU, midY, fixedCoord)
                    : new Vector3(fixedCoord, midY, centerAlong + midU);

                Vector3 ToLocal(float u, float y, float d)
                {
                    Vector3 world = runsAlongX
                        ? new Vector3(centerAlong + u, y, fixedCoord + d)
                        : new Vector3(fixedCoord + d, y, centerAlong + u);
                    return world - wedgePivot;
                }

                float wd = includeSpandrelFill ? trimHalfDepth : halfDepth;
                Vector3[] wf = { ToLocal(in0_u, in0_y, -wd), ToLocal(out0_u, out0_y, -wd), ToLocal(out1_u, out1_y, -wd), ToLocal(in1_u, in1_y, -wd) };
                Vector3[] wb = { ToLocal(in0_u, in0_y, +wd), ToLocal(out0_u, out0_y, +wd), ToLocal(out1_u, out1_y, +wd), ToLocal(in1_u, in1_y, +wd) };

                CreateHexahedron(
                    $"{name}_Dovela_{i + 1:00}",
                    group.transform,
                    wedgePivot,
                    wf,
                    wb,
                    material,
                    addCollider: addColliders);

                // Spandrel fill from the outer curve of this wedge straight up to wallTopY
                if (includeSpandrelFill && (wallTopY - Mathf.Min(out0_y, out1_y) > 0.03f))
                {
                    float spTop0 = wallTopY;
                    float spTop1 = wallTopY;
                    float sMidU = (out0_u + out1_u) * 0.5f;
                    float sMidY = (out0_y + out1_y + spTop0 + spTop1) * 0.25f;

                    Vector3 spPivot = runsAlongX
                        ? new Vector3(centerAlong + sMidU, sMidY, fixedCoord)
                        : new Vector3(fixedCoord, sMidY, centerAlong + sMidU);

                    Vector3 ToSpLocal(float u, float y, float d)
                    {
                        Vector3 world = runsAlongX
                            ? new Vector3(centerAlong + u, y, fixedCoord + d)
                            : new Vector3(fixedCoord + d, y, centerAlong + u);
                        return world - spPivot;
                    }

                    Vector3[] sf = { ToSpLocal(out0_u, out0_y, -halfDepth), ToSpLocal(out0_u, spTop0, -halfDepth), ToSpLocal(out1_u, spTop1, -halfDepth), ToSpLocal(out1_u, out1_y, -halfDepth) };
                    Vector3[] sb = { ToSpLocal(out0_u, out0_y, +halfDepth), ToSpLocal(out0_u, spTop0, +halfDepth), ToSpLocal(out1_u, spTop1, +halfDepth), ToSpLocal(out1_u, out1_y, +halfDepth) };

                    CreateHexahedron(
                        $"{name}_Enjuta_{i + 1:00}",
                        group.transform,
                        spPivot,
                        sf,
                        sb,
                        material,
                        addCollider: addColliders);
                }
            }

            return group;
        }

        /// <summary>
        /// Applies world-scale 1m = 1 UV unit AutoUVs (POM-ready), normals, tangents, optimization, and collider.
        /// </summary>
        public static void FinalizeProBuilderMesh(ProBuilderMesh pb, Material material, bool addCollider, bool useBoxCollider)
        {
            if (pb == null) return;

            var worldUv = new AutoUnwrapSettings
            {
                useWorldSpace = true,
                fill = AutoUnwrapSettings.Fill.Tile,
                scale = Vector2.one,
                offset = Vector2.zero,
                rotation = 0f,
                anchor = AutoUnwrapSettings.Anchor.None,
                flipU = false,
                flipV = false,
                swapUV = false
            };

            foreach (Face face in pb.faces)
            {
                face.manualUV = false;
                face.uv = worldUv;
            }

            if (material != null)
            {
                pb.SetMaterial(pb.faces, material);
            }

            pb.ToMesh();
            pb.Refresh(RefreshMask.All);
            EditorMeshUtility.Optimize(pb, false);

            var mf = pb.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
            {
                if (mf.sharedMesh.normals == null || mf.sharedMesh.normals.Length == 0)
                    mf.sharedMesh.RecalculateNormals();
                if (mf.sharedMesh.tangents == null || mf.sharedMesh.tangents.Length == 0)
                    mf.sharedMesh.RecalculateTangents();
            }

            // Ensure clean collider setup
            var existingColliders = pb.GetComponents<Collider>();
            for (int i = 0; i < existingColliders.Length; i++)
            {
                Object.DestroyImmediate(existingColliders[i]);
            }

            if (addCollider)
            {
                if (useBoxCollider)
                {
                    pb.gameObject.AddComponent<BoxCollider>();
                }
                else
                {
                    var mc = pb.gameObject.AddComponent<MeshCollider>();
                    if (mf != null)
                        mc.sharedMesh = mf.sharedMesh;
                }
            }
        }
    }
}
