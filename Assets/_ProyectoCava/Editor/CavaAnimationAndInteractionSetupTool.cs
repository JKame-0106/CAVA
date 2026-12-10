using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CavaDiorama.Editor;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Herramienta de configuración automática de Animaciones Mixamo (Humanoid + Blend Tree 2D sin salto)
/// e Interacciones de la Cava de Vinos (2 sillas con sentado en 2 fases, triggers exactos en estantes de botellas
/// con RightHand_Socket, y ajuste compacto de triggers de farolas).
/// </summary>
public static class CavaAnimationAndInteractionSetupTool
{
    private const string IdleFbxPath = "Assets/_ProyectoCava/Modelos/Idle.fbx";
    private const string AnimFolder = "Assets/_ProyectoCava/animaciones";
    private const string ControllerPath = "Assets/_ProyectoCava/animaciones/AC_Player_Cava.controller";
    private const string BotellaPrefabPath = "Assets/_ProyectoCava/Prefabs/Estantes_Botellas/PF_BotellaVino.prefab";
    private const string InteraccionPrefabsFolder = "Assets/_ProyectoCava/Prefabs/Interaccion";
    private const string SillaPrefabPath = "Assets/_ProyectoCava/Prefabs/Interaccion/PF_Punto_Silla_Interactuable.prefab";
    private const string InteraccionesRootName = "Interacciones_Cava";

    [MenuItem("Tools/Cava de Vinos/Configurar Animaciones Mixamo e Interacciones (Sin Salto)", false, 28)]
    public static void ApplyMenu()
    {
        ExecuteInActiveScene(interactive: true);
    }

    public static void BatchApplyAnimationAndInteractionOnDiorams()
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
            Debug.LogError("[CavaAnim] Excepción fatal: " + ex);
            EditorApplication.Exit(1);
        }
    }

    public static bool ExecuteInActiveScene(bool interactive)
    {
        var log = new StringBuilder();
        log.AppendLine("=== INTEGRACIÓN DE ANIMACIONES MIXAMO E INTERACCIONES ===");

        // 1. Configurar Rig Humanoid en Idle.fbx y obtener su Avatar maestro
        Avatar masterAvatar = ConfigureMasterHumanoidAvatar(IdleFbxPath, out AnimationClip idleClip);
        if (masterAvatar == null || idleClip == null)
        {
            Debug.LogError("[CavaAnim] No se pudo generar el Avatar Humanoid o clip Idle desde " + IdleFbxPath);
            return false;
        }
        log.AppendLine($"• Avatar Humanoid maestro: '{masterAvatar.name}' | Clip Idle: '{idleClip.name}' ({idleClip.length:F2}s)");

        // 2. Configurar Rig Humanoid (copiando el Avatar del Player) en todos los FBX de Assets/_ProyectoCava/animaciones/
        Dictionary<string, AnimationClip> clips = ConfigureAllMixamoClips(masterAvatar, log);

        // Detectar automáticamente cuál clip de Sitting baja caderas (SitDown) y cuál es loop sentado (SittingLoop)
        DetectSittingClips(clips, out AnimationClip sitDownClip, out AnimationClip sitLoopClip, out string sitDownFile, out string sitLoopFile);
        log.AppendLine($"• Sentado 2 fases detectado: Fase 1 (SitDown) = '{sitDownFile}' ({sitDownClip?.length:F2}s) -> Fase 2 (SittingLoop) = '{sitLoopFile}' ({sitLoopClip?.length:F2}s)");

        // Seleccionar el mejor clip de caminar adelante (Walking vs Walking (1))
        AnimationClip walkForward = SelectForwardWalkClip(clips, out string walkForwardFile);
        AnimationClip walkBack = GetClip(clips, "Walking Backwards");
        AnimationClip strafeLeft = GetClip(clips, "Left Strafe Walking");
        AnimationClip strafeRight = GetClip(clips, "Right Strafe Walking");
        AnimationClip pickUpClip = GetClip(clips, "Picking Up Object");
        AnimationClip dropClip = GetClip(clips, "soltar");

        // Reaplicar loopTime exacto según la detección de SitDown (false) vs SittingLoop (true)
        if (!string.IsNullOrEmpty(sitDownFile))
            SetClipImportFlags($"{AnimFolder}/{sitDownFile}.fbx", "SitDown", loopTime: false, masterAvatar);
        if (!string.IsNullOrEmpty(sitLoopFile))
            SetClipImportFlags($"{AnimFolder}/{sitLoopFile}.fbx", "SittingLoop", loopTime: true, masterAvatar);

        // Recargar clips finales tras ajustar loopTime
        AssetDatabase.Refresh();
        idleClip = LoadMainClip(IdleFbxPath);
        sitDownClip = LoadMainClip($"{AnimFolder}/{sitDownFile}.fbx");
        sitLoopClip = LoadMainClip($"{AnimFolder}/{sitLoopFile}.fbx");
        walkForward = LoadMainClip($"{AnimFolder}/{walkForwardFile}.fbx");
        walkBack = LoadMainClip($"{AnimFolder}/Walking Backwards.fbx");
        strafeLeft = LoadMainClip($"{AnimFolder}/Left Strafe Walking.fbx");
        strafeRight = LoadMainClip($"{AnimFolder}/Right Strafe Walking.fbx");
        pickUpClip = LoadMainClip($"{AnimFolder}/Picking Up Object.fbx");
        dropClip = LoadMainClip($"{AnimFolder}/soltar.fbx");

        // 3. Construir Animator Controller fluido (Idle default + Blend Tree 2D + Sitting 2 fases + PickUp->Drop, SIN JUMP)
        AnimatorController controller = BuildPlayerAnimatorController(
            idleClip, walkForward, walkBack, strafeLeft, strafeRight,
            sitDownClip, sitLoopClip, pickUpClip, dropClip);

        // 4. Configurar Player, Animator, RightHand_Socket y scripts en la escena activa
        Scene scene = SceneManager.GetActiveScene();
        GameObject player = FindRootByName(scene, "Player");
        if (player == null)
        {
            Debug.LogError("[CavaAnim] No se encontró el GameObject 'Player' en la escena.");
            return false;
        }

        GameObject pfBotella = AssetDatabase.LoadAssetAtPath<GameObject>(BotellaPrefabPath);
        Transform rightHandSocket = ConfigurePlayerRigAndScripts(player, masterAvatar, controller, pfBotella);
        log.AppendLine($"• Player configurado: Animator='{controller.name}', ApplyRootMotion=false, Salto=ELIMINADO, RightHand_Socket={(rightHandSocket != null ? rightHandSocket.parent.name + "/RightHand_Socket" : "ERROR")}");

        // 5. Crear contenedor limpio de interacciones de estantes de botellas
        GameObject existingInter = FindRootByName(scene, InteraccionesRootName);
        if (existingInter != null) UnityEngine.Object.DestroyImmediate(existingInter);
        GameObject interRoot = new GameObject(InteraccionesRootName);
        Transform grpEstantes = new GameObject("01_Triggers_Estantes_Botellas").transform;
        grpEstantes.SetParent(interRoot.transform, false);

        int wineRackTriggers = BuildWineRackTriggers(scene, grpEstantes, pfBotella, log);
        log.AppendLine($"• Triggers compactos en estantes de botellas: {wineRackTriggers} bloques ajustados al tamaño exacto de cada estante.");

        // 6. Configurar las dos bancas/sillas más cercanas a la entrada + prefab reutilizable para sillas interiores
        EnsureFolder(InteraccionPrefabsFolder);
        BuildReusableChairInteractionPrefab();
        int chairsConfigured = ConfigureTwoInteractiveChairs(scene, log);
        log.AppendLine($"• Sillas/bancas interactuables configuradas (SitAnchor + StandAnchor + Trigger compacto): {chairsConfigured}");

        // 7. Achicar ligeramente los triggers de todas las farolas (PF_FAROL) para un rango cómodo de videojuego
        int lanternsAdjusted = TightenLanternTriggers(scene, targetRadius: 0.55f);
        log.AppendLine($"• Triggers de farolas (PF_FAROL -> Trigger_Farol): {lanternsAdjusted} ajustados a radio 0.55 m.");

        // 8. Validación final
        bool valid = ValidateSetup(player, controller, wineRackTriggers, lanternsAdjusted, out string valMsg);
        log.AppendLine($"• Validación técnica: {valMsg}");

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();

        if (valid) Debug.Log(log.ToString());
        else Debug.LogWarning(log.ToString());

        if (interactive)
            UnityEditor.EditorUtility.DisplayDialog("Cava de Vinos — Animaciones e Interacciones", log.ToString(), "Aceptar");

        return valid;
    }

    // =========================================================================
    // 1. RIG HUMANOID Y CLIPS MIXAMO
    // =========================================================================
    private static Avatar ConfigureMasterHumanoidAvatar(string fbxPath, out AnimationClip idleClip)
    {
        idleClip = null;
        ModelImporter imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (imp == null) return null;

        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.importAnimation = true;

        var clipAnims = imp.defaultClipAnimations;
        if (clipAnims != null && clipAnims.Length > 0)
        {
            for (int i = 0; i < clipAnims.Length; i++)
            {
                clipAnims[i].name = "Idle";
                clipAnims[i].loopTime = true;
                clipAnims[i].loopPose = true;
                clipAnims[i].lockRootRotation = true;
                clipAnims[i].lockRootHeightY = true;
                clipAnims[i].lockRootPositionXZ = true;
                clipAnims[i].keepOriginalOrientation = true;
                clipAnims[i].keepOriginalPositionY = true;
                clipAnims[i].keepOriginalPositionXZ = true;
            }
            imp.clipAnimations = clipAnims;
        }

        imp.SaveAndReimport();

        UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(fbxPath);
        Avatar avatar = assets.OfType<Avatar>().FirstOrDefault();
        idleClip = assets.OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        return avatar;
    }

    private static Dictionary<string, AnimationClip> ConfigureAllMixamoClips(Avatar masterAvatar, StringBuilder log)
    {
        var result = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { AnimFolder });

        var loopFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Walking",
            "Walking (1)",
            "Walking Backwards",
            "Left Strafe Walking",
            "Right Strafe Walking",
            "Kneeling Inspecting"
        };

        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase)) continue;

            string fileBase = Path.GetFileNameWithoutExtension(path);
            bool shouldLoop = loopFiles.Contains(fileBase);

            SetClipImportFlags(path, fileBase, shouldLoop, masterAvatar);
            AnimationClip clip = LoadMainClip(path);
            if (clip != null)
            {
                result[fileBase] = clip;
                log.AppendLine($"  [FBX Humanoid] {fileBase}.fbx -> Clip='{clip.name}', dur={clip.length:F2}s, loop={clip.isLooping}");
            }
        }

        return result;
    }

    private static void SetClipImportFlags(string fbxPath, string clipName, bool loopTime, Avatar masterAvatar)
    {
        ModelImporter imp = AssetImporter.GetAtPath(fbxPath) as ModelImporter;
        if (imp == null) return;

        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        imp.sourceAvatar = masterAvatar;
        imp.importAnimation = true;

        var clips = imp.defaultClipAnimations;
        if (clips != null && clips.Length > 0)
        {
            for (int i = 0; i < clips.Length; i++)
            {
                clips[i].name = clipName;
                clips[i].loopTime = loopTime;
                clips[i].loopPose = loopTime;
                clips[i].lockRootRotation = true;
                clips[i].lockRootHeightY = true;
                clips[i].lockRootPositionXZ = true;
                clips[i].keepOriginalOrientation = true;
                clips[i].keepOriginalPositionY = true;
                clips[i].keepOriginalPositionXZ = true;
            }
            imp.clipAnimations = clips;
        }

        imp.SaveAndReimport();
    }

    private static AnimationClip LoadMainClip(string fbxPath)
    {
        return AssetDatabase.LoadAllAssetsAtPath(fbxPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    private static AnimationClip GetClip(Dictionary<string, AnimationClip> clips, string key)
    {
        return clips.TryGetValue(key, out AnimationClip c) ? c : null;
    }

    private static void DetectSittingClips(
        Dictionary<string, AnimationClip> clips,
        out AnimationClip sitDownClip,
        out AnimationClip sitLoopClip,
        out string sitDownFile,
        out string sitLoopFile)
    {
        AnimationClip c1 = GetClip(clips, "Sitting");
        AnimationClip c2 = GetClip(clips, "Sitting02");

        float drop1 = MeasureRootYRange(c1);
        float drop2 = MeasureRootYRange(c2);
        Debug.Log($"[CavaAnim] Curva RootT.y Sitting={drop1:F3}m (dur={c1?.length:F2}s) | Sitting02={drop2:F3}m (dur={c2?.length:F2}s)");

        // El clip con mayor variación vertical de caderas es la acción de ir y sentarse (SitDown); el más estable es sentado en loop
        if (drop1 >= drop2)
        {
            sitDownClip = c1; sitDownFile = "Sitting";
            sitLoopClip = c2; sitLoopFile = "Sitting02";
        }
        else
        {
            sitDownClip = c2; sitDownFile = "Sitting02";
            sitLoopClip = c1; sitLoopFile = "Sitting";
        }
    }

    private static AnimationClip SelectForwardWalkClip(Dictionary<string, AnimationClip> clips, out string chosenFile)
    {
        AnimationClip w0 = GetClip(clips, "Walking");
        AnimationClip w1 = GetClip(clips, "Walking (1)");
        Debug.Log($"[CavaAnim] Walking dur={w0?.length:F2}s | Walking (1) dur={w1?.length:F2}s");
        if (w0 != null && w0.length >= 0.7f && w0.length <= 2.2f)
        {
            chosenFile = "Walking";
            return w0;
        }
        if (w1 != null)
        {
            chosenFile = "Walking (1)";
            return w1;
        }
        chosenFile = "Walking";
        return w0;
    }

    private static float MeasureRootYRange(AnimationClip clip)
    {
        if (clip == null) return 0f;
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(clip))
        {
            if (b.propertyName == "RootT.y" || b.propertyName == "m_LocalPosition.y")
            {
                AnimationCurve curve = AnimationUtility.GetEditorCurve(clip, b);
                if (curve == null || curve.length < 2) continue;
                float min = float.MaxValue, max = float.MinValue;
                for (int i = 0; i < curve.length; i++)
                {
                    float v = curve.keys[i].value;
                    if (v < min) min = v;
                    if (v > max) max = v;
                }
                return max - min;
            }
        }
        return 0f;
    }

    // =========================================================================
    // 2. ANIMATOR CONTROLLER FLUIDO (IDLE DEFAULT + BLEND TREE 2D + INTERACCIONES, SIN JUMP)
    // =========================================================================
    private static AnimatorController BuildPlayerAnimatorController(
        AnimationClip idleClip,
        AnimationClip walkForward,
        AnimationClip walkBack,
        AnimationClip strafeLeft,
        AnimationClip strafeRight,
        AnimationClip sitDownClip,
        AnimationClip sitLoopClip,
        AnimationClip pickUpClip,
        AnimationClip dropClip)
    {
        if (File.Exists(Path.GetFullPath(Path.Combine(Application.dataPath, "..", ControllerPath))))
            AssetDatabase.DeleteAsset(ControllerPath);

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        // Parámetros limpios (SIN Jump / SIN IsGrounded / SIN Fall)
        controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
        controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
        controller.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);

        var speedParam = new AnimatorControllerParameter
        {
            name = "LocomotionSpeed",
            type = AnimatorControllerParameterType.Float,
            defaultFloat = 1f
        };
        controller.AddParameter(speedParam);

        controller.AddParameter("IsSitting", AnimatorControllerParameterType.Bool);
        controller.AddParameter("SitDown", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("PickUpBottle", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        sm.entryPosition = new Vector3(-300, 0, 0);
        sm.anyStatePosition = new Vector3(-300, -140, 0);
        sm.exitPosition = new Vector3(680, 0, 0);

        // A. Estado por defecto: Idle
        AnimatorState stIdle = sm.AddState("Idle", new Vector3(0, 0, 0));
        stIdle.motion = idleClip;
        stIdle.writeDefaultValues = true;
        sm.defaultState = stIdle;

        // B. Blend Tree 2D Freeform Directional: Locomotion
        AnimatorState stLoco = controller.CreateBlendTreeInController("Locomotion", out BlendTree locoTree, 0);
        sm.states = sm.states.Select(cs =>
        {
            if (cs.state == stLoco) cs.position = new Vector3(0, 140, 0);
            return cs;
        }).ToArray();

        locoTree.name = "Locomotion_2D_BlendTree";
        locoTree.blendType = BlendTreeType.FreeformDirectional2D;
        locoTree.blendParameter = "MoveX";
        locoTree.blendParameterY = "MoveZ";
        locoTree.useAutomaticThresholds = false;

        locoTree.AddChild(idleClip, new Vector2(0f, 0f));
        if (walkForward != null) locoTree.AddChild(walkForward, new Vector2(0f, 1f));
        if (walkBack != null) locoTree.AddChild(walkBack, new Vector2(0f, -1f));
        if (strafeLeft != null)
        {
            locoTree.AddChild(strafeLeft, new Vector2(-1f, 0f));
            locoTree.AddChild(strafeLeft, new Vector2(-0.707f, 0.707f));
        }
        if (strafeRight != null)
        {
            locoTree.AddChild(strafeRight, new Vector2(1f, 0f));
            locoTree.AddChild(strafeRight, new Vector2(0.707f, 0.707f));
        }

        stLoco.speedParameterActive = true;
        stLoco.speedParameter = "LocomotionSpeed";
        stLoco.writeDefaultValues = true;

        // Transiciones suaves Idle <-> Locomotion
        var tIdleToLoco = stIdle.AddTransition(stLoco);
        tIdleToLoco.hasExitTime = false;
        tIdleToLoco.hasFixedDuration = true;
        tIdleToLoco.duration = 0.16f;
        tIdleToLoco.AddCondition(AnimatorConditionMode.Greater, 0.05f, "Speed");

        var tLocoToIdle = stLoco.AddTransition(stIdle);
        tLocoToIdle.hasExitTime = false;
        tLocoToIdle.hasFixedDuration = true;
        tLocoToIdle.duration = 0.22f;
        tLocoToIdle.AddCondition(AnimatorConditionMode.Less, 0.04f, "Speed");

        // C. Sentarse en 2 fases: SitDown -> SittingLoop -> Idle
        AnimatorState stSitDown = sm.AddState("SitDown", new Vector3(310, -70, 0));
        stSitDown.motion = sitDownClip != null ? sitDownClip : sitLoopClip;
        stSitDown.writeDefaultValues = true;

        AnimatorState stSitLoop = sm.AddState("SittingLoop", new Vector3(560, -70, 0));
        stSitLoop.motion = sitLoopClip != null ? sitLoopClip : sitDownClip;
        stSitLoop.writeDefaultValues = true;

        var tIdleToSit = stIdle.AddTransition(stSitDown);
        tIdleToSit.hasExitTime = false;
        tIdleToSit.hasFixedDuration = true;
        tIdleToSit.duration = 0.22f;
        tIdleToSit.AddCondition(AnimatorConditionMode.If, 0f, "SitDown");

        var tLocoToSit = stLoco.AddTransition(stSitDown);
        tLocoToSit.hasExitTime = false;
        tLocoToSit.hasFixedDuration = true;
        tLocoToSit.duration = 0.22f;
        tLocoToSit.AddCondition(AnimatorConditionMode.If, 0f, "SitDown");

        // Transición automática suave de SitDown -> SittingLoop
        var tSitDownToLoop = stSitDown.AddTransition(stSitLoop);
        tSitDownToLoop.hasExitTime = true;
        tSitDownToLoop.exitTime = 0.86f;
        tSitDownToLoop.hasFixedDuration = true;
        tSitDownToLoop.duration = 0.26f;
        tSitDownToLoop.AddCondition(AnimatorConditionMode.If, 0f, "IsSitting");

        // Salida limpia al levantarse
        var tSitLoopToIdle = stSitLoop.AddTransition(stIdle);
        tSitLoopToIdle.hasExitTime = false;
        tSitLoopToIdle.hasFixedDuration = true;
        tSitLoopToIdle.duration = 0.30f;
        tSitLoopToIdle.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSitting");

        var tSitDownCancel = stSitDown.AddTransition(stIdle);
        tSitDownCancel.hasExitTime = false;
        tSitDownCancel.hasFixedDuration = true;
        tSitDownCancel.duration = 0.24f;
        tSitDownCancel.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsSitting");

        // D. Recoger botella -> Soltar botella -> Idle (sin clip de beber en proyecto, flujo continuo fluido)
        AnimatorState stPickUp = sm.AddState("PickUpBottle", new Vector3(310, 110, 0));
        stPickUp.motion = pickUpClip;
        stPickUp.writeDefaultValues = true;

        AnimatorState stDrop = sm.AddState("DropBottle", new Vector3(560, 110, 0));
        stDrop.motion = dropClip;
        stDrop.writeDefaultValues = true;

        var tIdleToPick = stIdle.AddTransition(stPickUp);
        tIdleToPick.hasExitTime = false;
        tIdleToPick.hasFixedDuration = true;
        tIdleToPick.duration = 0.20f;
        tIdleToPick.AddCondition(AnimatorConditionMode.If, 0f, "PickUpBottle");

        var tLocoToPick = stLoco.AddTransition(stPickUp);
        tLocoToPick.hasExitTime = false;
        tLocoToPick.hasFixedDuration = true;
        tLocoToPick.duration = 0.20f;
        tLocoToPick.AddCondition(AnimatorConditionMode.If, 0f, "PickUpBottle");

        var tPickToDrop = stPickUp.AddTransition(stDrop);
        tPickToDrop.hasExitTime = true;
        tPickToDrop.exitTime = 0.85f;
        tPickToDrop.hasFixedDuration = true;
        tPickToDrop.duration = 0.22f;

        var tDropToIdle = stDrop.AddTransition(stIdle);
        tDropToIdle.hasExitTime = true;
        tDropToIdle.exitTime = 0.88f;
        tDropToIdle.hasFixedDuration = true;
        tDropToIdle.duration = 0.24f;

        UnityEditor.EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    // =========================================================================
    // 3. PLAYER, ANIMATOR Y RIGHTHAND_SOCKET
    // =========================================================================
    private static Transform ConfigurePlayerRigAndScripts(
        GameObject player,
        Avatar masterAvatar,
        AnimatorController controller,
        GameObject pfBotella)
    {
        Animator anim = player.GetComponentInChildren<Animator>(true);
        if (anim == null)
        {
            Transform idleChild = player.transform.Find("Idle");
            if (idleChild != null) anim = idleChild.gameObject.AddComponent<Animator>();
        }

        Transform rightHandSocket = null;
        if (anim != null)
        {
            anim.avatar = masterAvatar;
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.updateMode = AnimatorUpdateMode.Normal;

            Transform rightHandBone = FindDeepChild(anim.transform, "mixamorig:RightHand");
            if (rightHandBone == null && anim.isHuman)
                rightHandBone = anim.GetBoneTransform(HumanBodyBones.RightHand);

            if (rightHandBone != null)
            {
                rightHandSocket = rightHandBone.Find("RightHand_Socket");
                if (rightHandSocket == null)
                {
                    GameObject socketGo = new GameObject("RightHand_Socket");
                    socketGo.transform.SetParent(rightHandBone, false);
                    rightHandSocket = socketGo.transform;
                }
                rightHandSocket.localPosition = new Vector3(0.0f, 0.075f, 0.030f);
                rightHandSocket.localRotation = Quaternion.identity;
                rightHandSocket.localScale = Vector3.one;
            }
        }

        PlayerTerceraPersona mov = player.GetComponent<PlayerTerceraPersona>();
        if (mov != null)
        {
            mov.animator = anim;
            mov.velocidadCaminar = 1.65f;
            mov.velocidadRapida = 2.35f;
            mov.suavizadoGiro = 10f;
            mov.dampLocomocion = 0.14f;
            mov.fuerzaPegadoSuelo = -4.5f;
        }

        CavaInteractor inter = player.GetComponent<CavaInteractor>();
        if (inter != null)
        {
            inter.radioInteraccion = 1.75f;
            inter.alturaDeteccion = 1.15f;
        }

        CavaPlayerAcciones acciones = player.GetComponent<CavaPlayerAcciones>();
        if (acciones == null) acciones = player.AddComponent<CavaPlayerAcciones>();
        acciones.animator = anim;
        acciones.rightHandSocket = rightHandSocket;
        acciones.prefabBotellaVino = pfBotella;

        return rightHandSocket;
    }

    // =========================================================================
    // 4. TRIGGERS COMPACTOS EN LOS 6 BLOQUES DE ESTANTES DE BOTELLAS
    // =========================================================================
    private static int BuildWineRackTriggers(Scene scene, Transform parent, GameObject pfBotella, StringBuilder log)
    {
        var allRacks = new List<(GameObject go, Bounds bounds)>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            CollectWineRackBounds(root.transform, allRacks);
        }

        // Separar por bloques físicos:
        // - Muro Oeste Salón (X > -5) -> agrupar por cercanía en Z (3 nichos)
        // - Pasillo de Vinos (X < -10) -> agrupar por cercanía en Z (3 arcos)
        var westSalon = allRacks.Where(r => r.bounds.center.x > -5f).OrderBy(r => r.bounds.center.z).ToList();
        var eastPasillo = allRacks.Where(r => r.bounds.center.x <= -5f).OrderBy(r => r.bounds.center.z).ToList();

        int count = 0;
        count += CreateTightBayTriggers(westSalon, "Trigger_Estante_SalonOeste", parent, pfBotella, log);
        count += CreateTightBayTriggers(eastPasillo, "Trigger_Estante_Pasillo", parent, pfBotella, log);
        return count;
    }

    private static void CollectWineRackBounds(Transform tr, List<(GameObject go, Bounds bounds)> list)
    {
        string n = tr.name;
        bool isRack = n.StartsWith("PF_Estante_", StringComparison.OrdinalIgnoreCase) ||
                      n.StartsWith("Vinera_Pasillo_", StringComparison.OrdinalIgnoreCase);

        if (isRack)
        {
            Renderer[] rends = tr.GetComponentsInChildren<Renderer>(false);
            if (rends.Length > 0)
            {
                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
                list.Add((tr.gameObject, b));
            }
            return;
        }

        for (int i = 0; i < tr.childCount; i++)
            CollectWineRackBounds(tr.GetChild(i), list);
    }

    private static int CreateTightBayTriggers(
        List<(GameObject go, Bounds bounds)> racks,
        string prefix,
        Transform parent,
        GameObject pfBotella,
        StringBuilder log)
    {
        if (racks.Count == 0) return 0;

        // Agrupar estantes contiguos en bancos/arcos (brecha en Z > 0.65 m separa cada arco/bloque)
        var clusters = new List<List<(GameObject go, Bounds bounds)>>();
        var current = new List<(GameObject go, Bounds bounds)> { racks[0] };
        clusters.Add(current);

        for (int i = 1; i < racks.Count; i++)
        {
            float prevMaxZ = current.Max(r => r.bounds.max.z);
            if (racks[i].bounds.min.z - prevMaxZ > 0.65f)
            {
                current = new List<(GameObject go, Bounds bounds)>();
                clusters.Add(current);
            }
            current.Add(racks[i]);
        }

        int created = 0;
        for (int c = 0; c < clusters.Count; c++)
        {
            var group = clusters[c];
            Bounds total = group[0].bounds;
            for (int i = 1; i < group.Count; i++) total.Encapsulate(group[i].bounds);

            // Trigger ajustado exactamente al ancho, alto y profundidad del bloque de estantes (margen mínimo de 0.08 m)
            GameObject trigGo = new GameObject($"{prefix}_{c + 1:00}");
            trigGo.transform.SetParent(parent, false);
            trigGo.transform.position = total.center;
            trigGo.transform.rotation = Quaternion.identity;
            trigGo.transform.localScale = Vector3.one;

            BoxCollider box = trigGo.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = Vector3.zero;
            box.size = new Vector3(
                total.size.x + 0.08f,
                total.size.y + 0.08f,
                total.size.z + 0.08f);

            var comp = trigGo.AddComponent<CavaEstanteBotellasInteractuable>();
            comp.prefabBotellaOpcional = pfBotella;
            comp.textoInteraccion = "Tomar botella de vino";

            log.AppendLine($"  [Estante Trigger] {trigGo.name} ({group.Count} módulos) | Center={total.center} | Size={box.size}");
            created++;
        }

        return created;
    }

    // =========================================================================
    // 5. DOS SILLAS / BANCAS INTERACTUABLES + PREFAB REUTILIZABLE
    // =========================================================================
    private static int ConfigureTwoInteractiveChairs(Scene scene, StringBuilder log)
    {
        GameObject exterrior = FindRootByName(scene, "exterrior");
        if (exterrior == null) return 0;

        // Las dos bancas más cercanas a la entrada de la cava
        string[] targetNames = { "bench (3)", "bench (2)" };
        int configured = 0;

        foreach (string targetName in targetNames)
        {
            Transform chairTr = FindDeepChild(exterrior.transform, targetName);
            if (chairTr == null) continue;

            // Eliminar hijos previos de interacción si se re-ejecuta la herramienta
            Transform oldNode = chairTr.Find("Interaccion_Silla");
            if (oldNode != null) UnityEngine.Object.DestroyImmediate(oldNode.gameObject);

            Renderer[] rends = chairTr.GetComponentsInChildren<Renderer>(false);
            if (rends.Length == 0) continue;

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            GameObject node = new GameObject("Interaccion_Silla");
            node.transform.SetParent(chairTr, false);
            // Posicionar el nodo exactamente en el centro base mundial del asiento
            node.transform.position = new Vector3(b.center.x, b.min.y, b.center.z);
            // Alinear orientación horizontal con la banca (eje +Z hacia el frente de la banca)
            Vector3 flatForward = chairTr.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f) flatForward = Vector3.forward;
            node.transform.rotation = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
            node.transform.localScale = Vector3.one;

            // Trigger compacto ajustado al tamaño real de la silla/banca en su espacio local
            BoxCollider trig = node.AddComponent<BoxCollider>();
            trig.isTrigger = true;
            Vector3 extLocal = node.transform.InverseTransformVector(b.size);
            Vector3 localSize = new Vector3(
                Mathf.Clamp(Mathf.Abs(extLocal.x) + 0.30f, 0.75f, 2.20f),
                Mathf.Clamp(Mathf.Abs(extLocal.y) + 0.35f, 0.90f, 1.60f),
                Mathf.Clamp(Mathf.Abs(extLocal.z) + 0.40f, 0.75f, 2.20f));
            trig.size = localSize;
            trig.center = new Vector3(0f, localSize.y * 0.5f, 0.08f);

            // SitAnchor exacto al frente del asiento (para que la animación SitDown baje limpiamente sobre el asiento)
            GameObject sitAnchorGo = new GameObject("SitAnchor");
            sitAnchorGo.transform.SetParent(node.transform, false);
            sitAnchorGo.transform.localPosition = new Vector3(0f, 0.0f, 0.22f);
            sitAnchorGo.transform.localRotation = Quaternion.identity;

            // StandAnchor frente al asiento para levantarse sin chocar
            GameObject standAnchorGo = new GameObject("StandAnchor");
            standAnchorGo.transform.SetParent(node.transform, false);
            standAnchorGo.transform.localPosition = new Vector3(0f, 0.0f, 0.72f);
            standAnchorGo.transform.localRotation = Quaternion.identity;

            CavaSillaInteractuable silla = node.AddComponent<CavaSillaInteractuable>();
            silla.sitAnchor = sitAnchorGo.transform;
            silla.standAnchor = standAnchorGo.transform;

            log.AppendLine($"  [Silla/Banca] '{targetName}' | SeatBase={node.transform.position} | TriggerSize={trig.size}");
            configured++;
        }

        return configured;
    }

    private static void BuildReusableChairInteractionPrefab()
    {
        GameObject root = new GameObject("PF_Punto_Silla_Interactuable");

        BoxCollider trig = root.AddComponent<BoxCollider>();
        trig.isTrigger = true;
        trig.size = new Vector3(0.85f, 1.10f, 0.95f);
        trig.center = new Vector3(0f, 0.55f, 0.10f);

        GameObject sit = new GameObject("SitAnchor");
        sit.transform.SetParent(root.transform, false);
        sit.transform.localPosition = new Vector3(0f, 0f, 0.12f);

        GameObject stand = new GameObject("StandAnchor");
        stand.transform.SetParent(root.transform, false);
        stand.transform.localPosition = new Vector3(0f, 0f, 0.65f);

        var silla = root.AddComponent<CavaSillaInteractuable>();
        silla.sitAnchor = sit.transform;
        silla.standAnchor = stand.transform;

        PrefabUtility.SaveAsPrefabAsset(root, SillaPrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
    }

    // =========================================================================
    // 6. AJUSTE COMPACTO DE TRIGGERS DE FAROLAS ("FAROLA")
    // =========================================================================
    private static int TightenLanternTriggers(Scene scene, float targetRadius)
    {
        int adjusted = 0;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            CavaFarolInteractuable[] faroles = root.GetComponentsInChildren<CavaFarolInteractuable>(true);
            foreach (CavaFarolInteractuable farol in faroles)
            {
                Transform trigTr = FindDeepChild(farol.transform, "Trigger_Farol");
                if (trigTr != null)
                {
                    SphereCollider sc = trigTr.GetComponent<SphereCollider>();
                    if (sc != null)
                    {
                        sc.isTrigger = true;
                        sc.radius = targetRadius;
                        adjusted++;
                    }
                }
            }
        }
        return adjusted;
    }

    // =========================================================================
    // 7. VALIDACIÓN FINAL
    // =========================================================================
    private static bool ValidateSetup(
        GameObject player,
        AnimatorController controller,
        int wineRackTriggers,
        int lanternsAdjusted,
        out string report)
    {
        var issues = new List<string>();

        Animator anim = player.GetComponentInChildren<Animator>(true);
        if (anim == null || anim.avatar == null || !anim.avatar.isHuman)
            issues.Add("El Animator del Player no tiene un Avatar Humanoid válido.");
        if (anim == null || anim.runtimeAnimatorController != controller)
            issues.Add("El Animator del Player no tiene asignado AC_Player_Cava.");

        // Verificar que NO exista ningún estado de Jump o Fall en el Animator Controller
        var states = controller.layers[0].stateMachine.states;
        foreach (var cs in states)
        {
            string n = cs.state.name;
            if (n.IndexOf("Jump", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Fall", StringComparison.OrdinalIgnoreCase) >= 0)
                issues.Add($"Estado prohibido detectado en Animator: {n}");
        }

        if (FindDeepChild(player.transform, "RightHand_Socket") == null)
            issues.Add("No se encontró RightHand_Socket en el hueso RightHand.");
        if (wineRackTriggers < 2)
            issues.Add("Faltan triggers en los estantes de botellas.");
        if (lanternsAdjusted < 1)
            issues.Add("No se ajustaron triggers de farolas.");

        if (issues.Count == 0)
        {
            report = $"OK (Avatar Humanoid activo, {states.Length} estados sin Jump/Fall, RightHand_Socket listo, {wineRackTriggers} triggers de estantes, {lanternsAdjusted} farolas ajustadas).";
            return true;
        }

        report = "ADVERTENCIAS: " + string.Join(" | ", issues);
        return false;
    }

    // =========================================================================
    // UTILIDADES
    // =========================================================================
    private static GameObject FindRootByName(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name) return root;
        }
        return null;
    }

    private static Transform FindDeepChild(Transform parent, string targetName)
    {
        if (parent == null) return null;
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform c = parent.GetChild(i);
            if (c.name == targetName) return c;
            Transform found = FindDeepChild(c, targetName);
            if (found != null) return found;
        }
        return null;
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
}
