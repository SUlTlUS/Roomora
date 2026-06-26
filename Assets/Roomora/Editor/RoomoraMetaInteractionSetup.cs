using System;
using System.Linq;
using Oculus.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Roomora.Editor
{
    public static class RoomoraMetaInteractionSetup
    {
        private const float EditorHeadHeight = 1.62f;

        [MenuItem("Roomora/Internal/Configure Meta Interaction SDK UI")]
        public static void ConfigureActiveScene()
        {
            EnsurePointableCanvasModule();
            EnsureOfficialInteractionRig();
            EnsureFloatingPanelCanvas();
            EnsureRuntimeBridge();
            EnsureOfficialRenderCamera();

            var scene = EditorSceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Roomora Meta Interaction SDK UI configured.");
        }

        private static void EnsurePointableCanvasModule()
        {
            var eventSystem = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var eventSystemObject = new GameObject("EventSystem");
                eventSystem = eventSystemObject.AddComponent<EventSystem>();
            }

            var standalone = eventSystem.GetComponent<StandaloneInputModule>();
            if (standalone != null)
            {
                UnityEngine.Object.DestroyImmediate(standalone);
            }

            var inputSystem = eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (inputSystem != null)
            {
                UnityEngine.Object.DestroyImmediate(inputSystem);
            }

            var module = eventSystem.GetComponent<PointableCanvasModule>();
            if (module == null)
            {
                module = eventSystem.gameObject.AddComponent<PointableCanvasModule>();
            }

            module.ExclusiveMode = true;
            EditorUtility.SetDirty(eventSystem.gameObject);
            EditorUtility.SetDirty(module);
        }

        private static void EnsureOfficialInteractionRig()
        {
            var officialRig = FindOvrCameraRigInteraction();
            if (officialRig == null)
            {
                RemoveExistingOvrCameraRigs();
                officialRig = InstantiateOvrCameraRigInteraction();
            }

            if (officialRig == null)
            {
                Debug.LogWarning("OVRCameraRigInteraction prefab was not found. Pointable canvas was configured, but no official interaction rig was created.");
                return;
            }

            ResetRigTransform(officialRig.transform.root);
            ResetRigTransform(officialRig.transform);
            ConfigureOfficialTrackingOrigin(officialRig);
            ApplyEditorPreviewPose(officialRig);
            ConfigureRoomoraComponents(officialRig.gameObject);
            RemoveLegacyRoomoraRig(officialRig.gameObject);
        }

        private static void ConfigureOfficialTrackingOrigin(OVRCameraRig rig)
        {
            var manager = rig.GetComponent<OVRManager>();
            if (manager == null)
            {
                manager = rig.GetComponentInParent<OVRManager>();
            }

            if (manager == null)
            {
                return;
            }

            Undo.RecordObject(manager, "Configure Roomora floor-level tracking");
            manager.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
            manager.usePositionTracking = true;
            manager.useRotationTracking = true;
            manager.headPoseRelativeOffsetTranslation = Vector3.zero;
            manager.headPoseRelativeOffsetRotation = Vector3.zero;
            EditorUtility.SetDirty(manager);
        }

        private static void EnsureFloatingPanelCanvas()
        {
            var panel = UnityEngine.Object.FindObjectsByType<RoomoraFloatingPanel>(FindObjectsInactive.Include).FirstOrDefault();
            if (panel == null)
            {
                return;
            }

            panel.startsVisible = true;
            panel.followCamera = false;
            panel.useHandGrabExamplePanel = true;
            panel.wristScale = 0.0024f;
            panel.fallbackCameraOffset = new Vector3(0f, -0.18f, 1.05f);
            panel.gameObject.SetActive(true);

            var canvas = panel.GetComponentInChildren<Canvas>(true);
            if (canvas == null)
            {
                return;
            }

            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 100;
            canvas.overrideSorting = true;
            canvas.worldCamera = Camera.main;

            if (canvas.GetComponent<GraphicRaycaster>() == null)
            {
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            }

            EditorUtility.SetDirty(panel);
            EditorUtility.SetDirty(panel.gameObject);
            EditorUtility.SetDirty(canvas);
        }

        private static void EnsureRuntimeBridge()
        {
            var bridgeType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("Roomora.RoomoraMetaInteractionBridge", false))
                .FirstOrDefault(type => type != null);
            if (bridgeType == null)
            {
                Debug.LogWarning("RoomoraMetaInteractionBridge runtime type was not found yet; it will be added after the next compile.");
                return;
            }

            if (UnityEngine.Object.FindAnyObjectByType(bridgeType) != null)
            {
                return;
            }

            var app = GameObject.Find("RoomoraApp");
            if (app == null)
            {
                app = new GameObject("RoomoraApp");
            }

            app.AddComponent(bridgeType);
            EditorUtility.SetDirty(app);
        }

        private static void EnsureOfficialRenderCamera()
        {
            var officialRig = FindOfficialOvrCameraRig();
            var officialCamera = officialRig != null ? officialRig.centerEyeAnchor.GetComponent<Camera>() : null;
            if (officialCamera == null)
            {
                return;
            }

            officialCamera.enabled = true;
            officialCamera.tag = "MainCamera";
            var officialListener = officialCamera.GetComponent<AudioListener>();
            if (officialListener != null)
            {
                officialListener.enabled = true;
            }

            foreach (var camera in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            {
                if (camera == null || camera == officialCamera)
                {
                    continue;
                }

                if (camera.CompareTag("MainCamera"))
                {
                    camera.tag = "Untagged";
                }

                if (camera.name == "CenterEyeAnchor" ||
                    camera.name == "LeftEyeAnchor" ||
                    camera.name == "RightEyeAnchor")
                {
                    camera.enabled = false;
                    var listener = camera.GetComponent<AudioListener>();
                    if (listener != null)
                    {
                        listener.enabled = false;
                    }
                }
            }

            var pointer = officialRig.GetComponent<RoomoraPointerRig>() ?? UnityEngine.Object.FindAnyObjectByType<RoomoraPointerRig>();
            if (pointer != null)
            {
                pointer.fallbackCamera = officialCamera;
                EditorUtility.SetDirty(pointer);
            }

            var locomotion = officialRig.GetComponent<RoomoraMetaTeleportLocomotion>() ?? UnityEngine.Object.FindAnyObjectByType<RoomoraMetaTeleportLocomotion>();
            if (locomotion != null)
            {
                locomotion.headCamera = officialCamera;
                locomotion.pointerRig = pointer;
                EditorUtility.SetDirty(locomotion);
            }

            EditorUtility.SetDirty(officialCamera);
        }

        private static OVRCameraRig FindOfficialOvrCameraRig()
        {
            return FindOvrCameraRigInteraction() ??
                UnityEngine.Object.FindAnyObjectByType<OVRCameraRig>(FindObjectsInactive.Include);
        }

        private static OVRCameraRig FindOvrCameraRigInteraction()
        {
            return UnityEngine.Object.FindObjectsByType<OVRCameraRig>(FindObjectsInactive.Include)
                .FirstOrDefault(rig => rig != null && rig.transform.root.name == "OVRCameraRigInteraction");
        }

        private static OVRCameraRig InstantiateOvrCameraRigInteraction()
        {
            var sampleScenePath = FindHandGrabExamplesScenePath();
            if (string.IsNullOrEmpty(sampleScenePath))
            {
                Debug.LogError("HandGrabExamples scene was not found. Import Meta XR Interaction SDK samples first.");
                return null;
            }

            var activeScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            var sampleScene = EditorSceneManager.OpenScene(sampleScenePath, OpenSceneMode.Additive);
            var sampleRigRoot = sampleScene.GetRootGameObjects()
                .FirstOrDefault(root => root != null && root.GetComponentInChildren<OVRCameraRig>(true) != null);
            if (sampleRigRoot == null)
            {
                EditorSceneManager.CloseScene(sampleScene, true);
                return null;
            }

            var instance = UnityEngine.Object.Instantiate(sampleRigRoot);
            instance.name = "OVRCameraRigInteraction";
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(instance, activeScene);
            EditorSceneManager.CloseScene(sampleScene, true);
            ResetRigTransform(instance.transform);
            EditorUtility.SetDirty(instance);
            return instance.GetComponentInChildren<OVRCameraRig>(true);
        }

        private static string FindHandGrabExamplesScenePath()
        {
            var guids = AssetDatabase.FindAssets("HandGrabExamples t:Scene");
            for (var i = 0; i < guids.Length; i++)
            {
                var path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (path.EndsWith("HandGrabExamples.unity", StringComparison.Ordinal))
                {
                    return path;
                }
            }

            return null;
        }

        private static void ResetRigTransform(Transform target)
        {
            target.localPosition = Vector3.zero;
            target.localRotation = Quaternion.identity;
            target.localScale = Vector3.one;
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
            EditorUtility.SetDirty(target);
        }

        private static void RemoveExistingOvrCameraRigs()
        {
            foreach (var rig in UnityEngine.Object.FindObjectsByType<OVRCameraRig>(FindObjectsInactive.Include))
            {
                if (rig == null)
                {
                    continue;
                }

                UnityEngine.Object.DestroyImmediate(rig.transform.root.gameObject);
            }
        }

        private static void ConfigureRoomoraComponents(GameObject rigObject)
        {
            var pointer = rigObject.GetComponent<RoomoraPointerRig>();
            if (pointer == null)
            {
                pointer = rigObject.AddComponent<RoomoraPointerRig>();
            }

            pointer.preferMetaXrSdk = true;
            pointer.showControllerModels = false;
            pointer.useMetaRuntimeControllerModels = false;

            var centerEye = rigObject.GetComponentInChildren<OVRCameraRig>(true)?.centerEyeAnchor;
            var centerCamera = centerEye != null ? centerEye.GetComponent<Camera>() : Camera.main;
            pointer.fallbackCamera = centerCamera;

            var locomotion = rigObject.GetComponent<RoomoraMetaTeleportLocomotion>();
            if (locomotion == null)
            {
                locomotion = rigObject.AddComponent<RoomoraMetaTeleportLocomotion>();
            }

            locomotion.pointerRig = pointer;
            locomotion.headCamera = centerCamera;
            locomotion.preferMetaXrSdk = true;

            var controller = UnityEngine.Object.FindAnyObjectByType<RoomoraEditorController>(FindObjectsInactive.Include);
            if (controller != null)
            {
                controller.pointerRig = pointer;
                controller.locomotion = locomotion;
                EditorUtility.SetDirty(controller);
            }

            EditorUtility.SetDirty(pointer);
            EditorUtility.SetDirty(locomotion);
        }

        private static void RemoveLegacyRoomoraRig(GameObject officialRigObject)
        {
            foreach (var rig in UnityEngine.Object.FindObjectsByType<OVRCameraRig>(FindObjectsInactive.Include))
            {
                if (rig == null || rig.gameObject == officialRigObject)
                {
                    continue;
                }

                if (rig.gameObject.name == "OVRCameraRig")
                {
                    UnityEngine.Object.DestroyImmediate(rig.gameObject);
                }
            }

            var legacyRoomoraRig = GameObject.Find("RoomoraCameraRig");
            if (legacyRoomoraRig != null && legacyRoomoraRig != officialRigObject)
            {
                UnityEngine.Object.DestroyImmediate(legacyRoomoraRig);
            }
        }
    }
}

