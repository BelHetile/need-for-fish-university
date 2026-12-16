using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;

public static class NffQuestSetup
{
    const string ScenePath = "Assets/Scenes/Lake.unity", MenuScenePath = "Assets/Scenes/MainMenu.unity";

    public static readonly Vector3 DriverEye = new Vector3(0.42f, 1.08f, 0.13f);


    [MenuItem("NFF/Quest/1. Prepare Scene For Quest Link")]
    public static void PrepareLink()
    {
        EnableControllerProfiles(BuildTargetGroup.Standalone);
        PlayerSettings.runInBackground = true;
        if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        BuildRig();

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MenuScenePath, true), new EditorBuildSettingsScene(ScenePath, true) };
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("NFF: Quest Link scene ready (XR rig in the boat, OpenXR Touch profiles)");
    }

    static void EnableControllerProfiles(BuildTargetGroup group)
    {
        var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
        if (settings == null) { Debug.LogWarning($"NFF: no OpenXR settings for {group}"); return; }
        foreach (var f in settings.GetFeatures<OpenXRInteractionFeature>())
            if (f is OculusTouchControllerProfile || f is MetaQuestTouchPlusControllerProfile) f.enabled = true;

        settings.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
        EditorUtility.SetDirty(settings);
    }

    static void BuildRig()
    {
        foreach (var name in new[] { "Main Camera", "XR Origin (Seated)" })
        {
            var old = GameObject.Find(name);
            if (old) Object.DestroyImmediate(old);
        }
        var boat = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name.StartsWith("Boat_Kazanka") && t.parent == null);
        var origin = new GameObject("XR Origin (Seated)");
        if (boat)
        {
            origin.transform.SetParent(boat, false);
            origin.transform.localPosition = DriverEye; origin.transform.localRotation = Quaternion.identity;
        }
        var offset = new GameObject("Camera Offset"); offset.transform.SetParent(origin.transform, false);
        var camGo = new GameObject("Main Camera"); camGo.tag = "MainCamera"; camGo.transform.SetParent(offset.transform, false);
        var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.farClipPlane = 9500f;
        camGo.AddComponent<AudioListener>();
        var hmd = camGo.AddComponent<TrackedPoseDriver>();
        hmd.positionInput = new UnityEngine.InputSystem.InputActionProperty(new UnityEngine.InputSystem.InputAction("HMD Position", binding: "<XRHMD>/centerEyePosition"));
        hmd.rotationInput = new UnityEngine.InputSystem.InputActionProperty(new UnityEngine.InputSystem.InputAction("HMD Rotation", binding: "<XRHMD>/centerEyeRotation"));
        hmd.trackingStateInput = new UnityEngine.InputSystem.InputActionProperty(new UnityEngine.InputSystem.InputAction("HMD Tracking", binding: "<XRHMD>/trackingState"));
        var xr = origin.AddComponent<XROrigin>();
        xr.Origin = origin; xr.CameraFloorOffsetObject = offset; xr.Camera = cam;
        xr.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;
        xr.CameraYOffset = 0f;
        foreach (var (side, tag) in new[] { ("Left", "LeftHand"), ("Right", "RightHand") })
        {
            var hand = new GameObject($"{side} Controller"); hand.transform.SetParent(offset.transform, false);
            var tpd = hand.AddComponent<TrackedPoseDriver>();
            tpd.positionInput = new UnityEngine.InputSystem.InputActionProperty(new UnityEngine.InputSystem.InputAction($"{side} Position", binding: $"<XRController>{{{tag}}}/devicePosition"));
            tpd.rotationInput = new UnityEngine.InputSystem.InputActionProperty(new UnityEngine.InputSystem.InputAction($"{side} Rotation", binding: $"<XRController>{{{tag}}}/deviceRotation"));
            tpd.trackingStateInput = new UnityEngine.InputSystem.InputActionProperty(new UnityEngine.InputSystem.InputAction($"{side} Tracking", binding: $"<XRController>{{{tag}}}/trackingState"));
        }

        foreach (var ws in Object.FindObjectsByType<AKI.Water.WaterSurface>(FindObjectsSortMode.None)) { ws.followTarget = null; ws.followMainCamera = true; }

        var rod = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Tackle/Rod_Spinning.prefab");
        var oldRod = GameObject.Find("Test_Rod"); if (oldRod) Object.DestroyImmediate(oldRod);
        if (rod && boat)
        {
            var r = (GameObject)PrefabUtility.InstantiatePrefab(rod, boat); r.name = "Test_Rod";
            r.transform.localPosition = new Vector3(0.9f, 0.62f, -0.15f); r.transform.localRotation = Quaternion.Euler(-35f, 70f, 0f);
        }
    }


    [MenuItem("NFF/Quest/2. Configure Android (Standalone)")]
    public static void ConfigureAndroid()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
        {
            Debug.LogError("NFF: Android Build Support is not installed. Unity Hub -> Installs -> 6000.3.17f1 -> Add modules -> Android Build Support (+ OpenJDK, Android SDK & NDK).");
            return;
        }
        EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.lanbes.needforfish");
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
        PlayerSettings.colorSpace = ColorSpace.Linear;

        EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget perTarget);
        if (perTarget != null)
        {
            if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android)) perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
            if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android)) perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            var gs = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android); gs.InitManagerOnStart = true;
            XRPackageMetadataStore.AssignLoader(perTarget.ManagerSettingsForBuildTarget(BuildTargetGroup.Android), typeof(OpenXRLoader).FullName, BuildTargetGroup.Android);
            EditorUtility.SetDirty(perTarget);
        }
        var oxr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
        if (oxr != null)
        {
            foreach (var f in oxr.GetFeatures())
                if (f.GetType().Name == "MetaQuestFeature" || f is OculusTouchControllerProfile || f is MetaQuestTouchPlusControllerProfile) f.enabled = true;
            oxr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(oxr);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("NFF: Android configured for Quest 3 (OpenXR + Meta Quest, ARM64, IL2CPP, Vulkan, ASTC, API 32)");
    }

    [MenuItem("NFF/Quest/3. Build And Run APK")]
    public static void BuildAndRun()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) { ConfigureAndroid(); if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) return; }
        Directory.CreateDirectory("Builds/Quest");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { MenuScenePath, ScenePath }, locationPathName = "Builds/Quest/NeedForFish.apk", target = BuildTarget.Android,
            options = BuildOptions.Development | BuildOptions.AutoRunPlayer
        });
        Debug.Log($"NFF: APK build {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalTime}");
    }
}
