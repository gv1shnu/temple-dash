using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Menu: Tools > Runner > Add Robot Character.
/// Configures Robot.fbx clips, builds an Animator Controller (Run / Jump / Death),
/// and swaps the Player's capsule visual for the robot. Safe to run again.
/// </summary>
public static class RunnerCharacterSetup
{
    const string Folder         = "Assets/Runner/Characters";
    const string ModelPath      = Folder + "/Robot.fbx";
    const string ControllerPath = Folder + "/Robot.controller";
    const string ModelChildName = "RobotModel";
    const float  TargetHeight   = 2f;   // matches the CharacterController height

    [MenuItem("Tools/Runner/Add Robot Character")]
    static void AddCharacter()
    {
        var runner = Object.FindAnyObjectByType<PlayerRunner>();
        if (runner == null)
        {
            if (!EditorUtility.DisplayDialog("Runner", "No Player in this scene yet. Build the runner scene first?", "Build it", "Cancel"))
                return;
            EditorApplication.ExecuteMenuItem("Tools/Runner/Build Runner Scene");
            runner = Object.FindAnyObjectByType<PlayerRunner>();
            if (runner == null) return;
        }

        if (!ConfigureClips()) return;
        AnimatorController controller = BuildController();
        if (controller == null) return;

        AttachModel(runner, controller);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Debug.Log("Robot character added to the Player. Press Play.");
    }

    // ---------- import settings ----------

    static bool ConfigureClips()
    {
        var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (importer == null)
        {
            Debug.LogError($"Couldn't find {ModelPath}. Put Robot.fbx there and try again.");
            return false;
        }

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importAnimation = true;

        // Keep only the skeleton takes ("RobotArmature|RobotArmature|Running" -> "Running").
        var clips = importer.defaultClipAnimations
            .Where(c => !c.takeName.StartsWith("Key|"))
            .Select(c =>
            {
                string shortName = c.takeName.Split('|').Last();
                c.name = shortName;
                c.loopTime = shortName is "Running" or "Idle" or "Walking" or "Dance";
                c.loopPose = c.loopTime;
                return c;
            })
            .ToArray();

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
        return true;
    }

    static AnimationClip Clip(string name)
    {
        return AssetDatabase.LoadAllAssetsAtPath(ModelPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));
    }

    // ---------- animator controller ----------

    static AnimatorController BuildController()
    {
        AnimationClip run = Clip("Running"), jump = Clip("Jump"), death = Clip("Death"), idle = Clip("Idle");
        if (run == null || jump == null || death == null || idle == null)
        {
            Debug.LogError("Robot.fbx is missing the Running, Jump, Death or Idle clip.");
            return null;
        }

        AssetDatabase.DeleteAsset(ControllerPath);   // rebuild cleanly on re-run
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Dead",     AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("RunSpeed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Running",  AnimatorControllerParameterType.Bool);
        ctrl.parameters = ctrl.parameters.Select(p =>
        {
            if (p.name == "Grounded") p.defaultBool = true;
            if (p.name == "RunSpeed") p.defaultFloat = 1f;
            return p;
        }).ToArray();

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;

        AnimatorState runState = sm.AddState("Run", new Vector3(300, 0));
        runState.motion = run;
        runState.speedParameterActive = true;
        runState.speedParameter = "RunSpeed";

        AnimatorState jumpState = sm.AddState("Jump", new Vector3(300, 120));
        jumpState.motion = jump;
        jumpState.speed = 1.4f;   // the clip is a bit slower than our ~0.8 s hang time

        AnimatorState deathState = sm.AddState("Death", new Vector3(560, 60));
        deathState.motion = death;

        AnimatorState idleState = sm.AddState("Idle", new Vector3(40, 0));
        idleState.motion = idle;
        sm.defaultState = idleState;

        var toRunning = idleState.AddTransition(runState);
        toRunning.hasExitTime = false;
        toRunning.duration = 0.15f;
        toRunning.AddCondition(AnimatorConditionMode.If, 0, "Running");

        var toIdle = runState.AddTransition(idleState);
        toIdle.hasExitTime = false;
        toIdle.duration = 0.2f;
        toIdle.AddCondition(AnimatorConditionMode.IfNot, 0, "Running");

        // Run -> Jump when we leave the ground
        var toJump = runState.AddTransition(jumpState);
        toJump.hasExitTime = false;
        toJump.duration = 0.08f;
        toJump.AddCondition(AnimatorConditionMode.IfNot, 0, "Grounded");

        // Jump -> Run on landing
        var toRun = jumpState.AddTransition(runState);
        toRun.hasExitTime = false;
        toRun.duration = 0.12f;
        toRun.AddCondition(AnimatorConditionMode.If, 0, "Grounded");

        // Any -> Death
        var toDeath = sm.AddAnyStateTransition(deathState);
        toDeath.hasExitTime = false;
        toDeath.duration = 0.1f;
        toDeath.canTransitionToSelf = false;
        toDeath.AddCondition(AnimatorConditionMode.If, 0, "Dead");

        AssetDatabase.SaveAssets();
        return ctrl;
    }

    // ---------- scene ----------

    static void AttachModel(PlayerRunner runner, AnimatorController controller)
    {
        Transform player = runner.transform;

        Transform old = player.Find(ModelChildName);
        if (old != null) Undo.DestroyObjectImmediate(old.gameObject);

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab, player);
        Undo.RegisterCreatedObjectUndo(model, "Add Robot Character");
        model.name = ModelChildName;
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one;

        // Scale to the controller's height and stand the feet on the bottom of the capsule.
        var cc = player.GetComponent<CharacterController>();
        float height = cc != null ? cc.height : TargetHeight;
        float bottom = cc != null ? cc.center.y - cc.height * 0.5f : -1f;

        Bounds b = WorldBounds(model);
        if (b.size.y > 0.001f)
        {
            float s = height / b.size.y;
            model.transform.localScale = Vector3.one * s;
            b = WorldBounds(model);
            float feetLocal = player.InverseTransformPoint(new Vector3(0f, b.min.y, 0f)).y;
            model.transform.localPosition = new Vector3(0f, bottom - feetLocal, 0f);
        }

        var animator = model.GetComponent<Animator>();
        if (animator == null) animator = model.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

        var drive = model.AddComponent<RunnerAnimator>();
        drive.runner = runner;

        // Hide the capsule, keep its CharacterController.
        var capsuleRenderer = player.GetComponent<MeshRenderer>();
        if (capsuleRenderer != null)
        {
            Undo.RecordObject(capsuleRenderer, "Add Robot Character");
            capsuleRenderer.enabled = false;
        }

        Selection.activeGameObject = model;
    }

    static Bounds WorldBounds(GameObject go)
    {
        var renderers = go.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        return b;
    }
}
