using System.IO;
using Roomora;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Roomora.Editor
{
    public static class RoomoraBootstrap
    {
        private const string ScenePath = "Assets/Roomora/Scenes/RoomoraMain.unity";
        private const float EditorHeadHeight = 1.62f;

        public static void CreateFreshRoomoraScene()
        {
            EnsureFolders();
            ConfigurePlayer();
            CreateScene();
            WriteAttributions();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Roomora bootstrap completed.");
        }

        public static void BuildProject()
        {
            EnsureFolders();
            ConfigurePlayer();
            WriteAttributions();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
            AssetDatabase.SaveAssets();
        }

        private static void EnsureFolders()
        {
            CreateFolder("Assets", "Roomora");
            CreateFolder("Assets/Roomora", "Scenes");
            CreateFolder("Assets/Roomora", "ThirdParty");
        }

        private static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "RoomoraMain";

            CreateCameraRig();
            CreateAppRoot();
            CreateComfortLights();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };
        }

        private static void CreateCameraRig()
        {
            const string MetaInteractionRigPath = "Packages/com.meta.xr.sdk.interaction.ovr/Runtime/Prefabs/Legacy/OVRCameraRigInteraction.prefab";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(MetaInteractionRigPath);
            if (prefab == null)
            {
                Debug.LogError("Meta XR Interaction SDK rig prefab was not found. Install com.meta.xr.sdk.interaction.ovr before bootstrapping Roomora.");
                return;
            }

            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            rig.name = "OVRCameraRigInteraction";
            rig.transform.position = Vector3.zero;
            rig.transform.rotation = Quaternion.identity;
            rig.transform.localScale = Vector3.one;

            var ovrCameraRig = rig.GetComponentInChildren<OVRCameraRig>(true);
            ApplyEditorPreviewPose(ovrCameraRig);
            var centerEye = ovrCameraRig != null ? ovrCameraRig.centerEyeAnchor : null;
            var camera = centerEye != null ? centerEye.GetComponent<Camera>() : null;
            if (camera != null)
            {
                camera.tag = "MainCamera";
                camera.nearClipPlane = 0.03f;
                camera.farClipPlane = 80f;
                camera.clearFlags = CameraClearFlags.Skybox;
            }

            var pointer = rig.AddComponent<RoomoraPointerRig>();
            pointer.fallbackCamera = camera;
            pointer.preferMetaXrSdk = true;
            pointer.showControllerModels = false;
            pointer.useMetaRuntimeControllerModels = false;
            ConfigureMetaHands(pointer);
            var teleport = rig.AddComponent<RoomoraMetaTeleportLocomotion>();
            teleport.pointerRig = pointer;
            teleport.headCamera = camera;
            teleport.preferMetaXrSdk = true;
        }

        private static void ApplyEditorPreviewPose(OVRCameraRig rig)
        {
            if (rig == null)
            {
                return;
            }

            SetLocalPose(rig.centerEyeAnchor, new Vector3(0f, EditorHeadHeight, 0f), Quaternion.identity);
            SetLocalPose(rig.leftHandAnchor, new Vector3(-0.28f, 1.22f, 0.45f), Quaternion.Euler(22f, 10f, -8f));
            SetLocalPose(rig.rightHandAnchor, new Vector3(0.28f, 1.22f, 0.45f), Quaternion.Euler(22f, -10f, 8f));
            SetLocalPose(rig.leftControllerAnchor, Vector3.zero, Quaternion.identity);
            SetLocalPose(rig.rightControllerAnchor, Vector3.zero, Quaternion.identity);
            SetLocalPose(rig.transform.Find("OVRInteractionComprehensive/OVRControllers/LeftController"), new Vector3(-0.28f, 1.22f, 0.45f), Quaternion.Euler(22f, 10f, -8f));
            SetLocalPose(rig.transform.Find("OVRInteractionComprehensive/OVRControllers/RightController"), new Vector3(0.28f, 1.22f, 0.45f), Quaternion.Euler(22f, -10f, 8f));
        }

        private static void SetLocalPose(Transform target, Vector3 localPosition, Quaternion localRotation)
        {
            if (target == null)
            {
                return;
            }

            target.localPosition = localPosition;
            target.localRotation = localRotation;
            target.localScale = Vector3.one;
        }

        private static void ConfigureMetaHands(RoomoraPointerRig pointer)
        {
            pointer.useMetaHandTracking = true;
            pointer.metaLeftHandPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.meta.xr.sdk.core/Prefabs/OVRCustomHandPrefab_L.prefab");
            pointer.metaRightHandPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Packages/com.meta.xr.sdk.core/Prefabs/OVRCustomHandPrefab_R.prefab");
        }

        private static void CreateAppRoot()
        {
            var app = new GameObject("RoomoraApp");
            var builder = app.AddComponent<RoomoraBuilder>();
            var ambience = app.AddComponent<RoomoraAmbienceController>();
            var controller = app.AddComponent<RoomoraEditorController>();
            app.AddComponent<RoomoraApp>();

            controller.builder = builder;
            controller.ambienceController = ambience;
            controller.pointerRig = Object.FindAnyObjectByType<RoomoraPointerRig>();

            var panel = new GameObject("RoomoraFloatingPanel");
            panel.transform.SetParent(null, false);
            controller.floatingPanel = panel.AddComponent<RoomoraFloatingPanel>();

            controller.layout = RoomoraBuilder.HasImportedNightRoomAsset()
                ? RoomLayoutData.CreateImportedNightRoomDefault()
                : RoomLayoutData.CreateDefault();
            builder.Build(controller.layout);
            ambience.Apply(controller.layout, builder.Palette);
            controller.floatingPanel.Build(controller, builder.Palette);
        }

        private static void CreateComfortLights()
        {
            var fill = new GameObject("RoomoraSoftFill");
            fill.transform.position = new Vector3(-1.2f, 2.2f, -1.4f);
            var light = fill.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.66f, 0.42f);
            light.intensity = 0.05f;
            light.range = 3.4f;
            light.shadows = LightShadows.None;
        }

        private static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Roomora";
            PlayerSettings.productName = "Roomora";
            PlayerSettings.bundleVersion = "0.1.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.roomora.focusroom");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.MTRendering = true;
            EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        }

        private static void WriteAttributions()
        {
            const string path = "Assets/Roomora/ThirdParty/ATTRIBUTIONS.md";
            if (File.Exists(path))
            {
                return;
            }

            var text =
                "# Roomora Third-Party Asset Notes\n\n" +
                "Roomora uses original scene layout, room-editing code, lighting, ambience, and UI.\n\n" +
                "Do not copy scenes, characters, screenshots, UI, or assets from Chill with You : Lo-Fi Story. Roomora only targets an original lo-fi focus-room mood.\n";
            File.WriteAllText(path, text);
        }

        private static void CreateFolder(string parent, string child)
        {
            var path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path))
            {
                AssetDatabase.CreateFolder(parent, child);
            }
        }
    }
}

