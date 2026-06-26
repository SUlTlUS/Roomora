using Roomora;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Roomora.Editor
{
    public static class RoomoraMetaHandSetup
    {
        private const string LeftHandPrefabPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCustomHandPrefab_L.prefab";
        private const string RightHandPrefabPath = "Packages/com.meta.xr.sdk.core/Prefabs/OVRCustomHandPrefab_R.prefab";

        [MenuItem("Roomora/Internal/Configure Meta Hands")]
        public static void ConfigureActiveScene()
        {
            var pointer = Object.FindAnyObjectByType<RoomoraPointerRig>();
            if (pointer == null)
            {
                Debug.LogWarning("RoomoraPointerRig was not found in the active scene.");
                return;
            }

            var leftPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(LeftHandPrefabPath);
            var rightPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(RightHandPrefabPath);
            if (leftPrefab == null || rightPrefab == null)
            {
                Debug.LogError("Meta OVR custom hand prefabs were not found. Check com.meta.xr.sdk.core package installation.");
                return;
            }

            Undo.RecordObject(pointer, "Configure Roomora Meta Hands");
            pointer.useMetaHandTracking = true;
            pointer.metaLeftHandPrefab = leftPrefab;
            pointer.metaRightHandPrefab = rightPrefab;
            pointer.useMetaRuntimeControllerModels = true;
            pointer.controllerModelRotationOffset = Vector3.zero;
            EditorUtility.SetDirty(pointer);

            var panel = FindPanelIncludingInactive();
            if (panel != null)
            {
                Undo.RecordObject(panel, "Configure Roomora floating panel");
                Undo.RecordObject(panel.gameObject, "Activate Roomora floating panel");
                panel.gameObject.SetActive(true);
                panel.startsVisible = true;
                panel.followCamera = false;
                panel.useMetaUiSetVisuals = true;
                panel.wristScale = 0.0024f;
                panel.fallbackCameraOffset = new Vector3(0f, -0.18f, 1.05f);
                EditorUtility.SetDirty(panel);
                EditorUtility.SetDirty(panel.gameObject);
            }

            var config = OVRProjectConfig.CachedProjectConfig;
            if (config != null)
            {
                Undo.RecordObject(config, "Enable Meta hand tracking");
                config.handTrackingSupport = OVRProjectConfig.HandTrackingSupport.ControllersAndHands;
                EditorUtility.SetDirty(config);
            }

            var manager = Object.FindAnyObjectByType<OVRManager>(FindObjectsInactive.Include);
            if (manager != null)
            {
                Undo.RecordObject(manager, "Configure Roomora floor-level tracking");
                manager.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
                manager.usePositionTracking = true;
                manager.useRotationTracking = true;
                manager.headPoseRelativeOffsetTranslation = Vector3.zero;
                manager.headPoseRelativeOffsetRotation = Vector3.zero;
                EditorUtility.SetDirty(manager);
            }

            EditorSceneManager.MarkSceneDirty(pointer.gameObject.scene);
            EditorSceneManager.SaveScene(pointer.gameObject.scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Roomora Meta hand tracking configured.");
        }

        private static RoomoraFloatingPanel FindPanelIncludingInactive()
        {
            var panels = Object.FindObjectsByType<RoomoraFloatingPanel>(FindObjectsInactive.Include);
            return panels.Length > 0 ? panels[0] : null;
        }
    }
}
