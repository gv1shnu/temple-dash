using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Menu: Tools > Runner > Build Runner Scene. Sets up player, camera, track and game in the open scene.</summary>
public static class RunnerSceneBuilder
{
    [MenuItem("Tools/Runner/Build Runner Scene")]
    static void Build()
    {
        if (Object.FindAnyObjectByType<PlayerRunner>() != null)
        {
            Debug.LogWarning("Runner scene already set up (a PlayerRunner exists).");
            return;
        }

        // Player: capsule with a CharacterController instead of a CapsuleCollider
        GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Player";
        player.transform.position = new Vector3(0f, 1.1f, 0f);
        Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());
        var cc = player.AddComponent<CharacterController>();
        cc.height = 2f;
        cc.radius = 0.4f;
        cc.center = Vector3.zero;
        var runner = player.AddComponent<PlayerRunner>();
        Undo.RegisterCreatedObjectUndo(player, "Build Runner Scene");

        // Camera
        Camera cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = camGo.AddComponent<Camera>();
            Undo.RegisterCreatedObjectUndo(camGo, "Build Runner Scene");
        }
        var follow = cam.GetComponent<CameraFollow>();
        if (follow == null) follow = Undo.AddComponent<CameraFollow>(cam.gameObject);
        follow.target = player.transform;
        follow.runner = runner;
        cam.transform.position = player.transform.position + follow.followOffset;
        cam.transform.LookAt(player.transform.position + Vector3.forward * follow.aimAhead);

        // Light
        if (Object.FindAnyObjectByType<Light>() == null)
        {
            var lightGo = new GameObject("Directional Light");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            Undo.RegisterCreatedObjectUndo(lightGo, "Build Runner Scene");
        }

        // Track + game loop
        var track = new GameObject("Track").AddComponent<TrackManager>();
        track.player = runner;
        Undo.RegisterCreatedObjectUndo(track.gameObject, "Build Runner Scene");

        var game = new GameObject("Game").AddComponent<RunnerGame>();
        game.player = runner;
        game.track = track;
        Undo.RegisterCreatedObjectUndo(game.gameObject, "Build Runner Scene");

        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = player;
        RunnerProjectSettings.Apply();
        Debug.Log("Runner scene built. Press Play: A/D or arrows to switch lanes, Space/W/Up to jump, or swipe.");
    }
}
