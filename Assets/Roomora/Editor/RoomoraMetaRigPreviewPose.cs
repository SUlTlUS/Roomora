using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Roomora.Editor
{
    [InitializeOnLoad]
    public static class RoomoraMetaRigPreviewPose
    {
        private const float EditorHeadHeight = 1.62f;

        static RoomoraMetaRigPreviewPose()
        {
            EditorApplication.playModeStateChanged += HandlePlayModeStateChanged;
            EditorApplication.delayCall += ApplyDelayed;
        }

        [MenuItem("Roomora/Internal/Apply Meta Rig Preview Pose")]
        public static void ApplyToActiveScene()
        {
            if (Application.isPlaying)
            {
                return;
            }

            var changed = false;
            var rigs = Object.FindObjectsByType<OVRCameraRig>(FindObjectsInactive.Include);
            for (var i = 0; i < rigs.Length; i++)
            {
                var rig = rigs[i];
                if (rig == null || rig.transform.root.name != "OVRCameraRigInteraction")
                {
                    continue;
                }

                ApplyToRig(rig);
                changed = true;
            }

            if (changed)
            {
                EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            }
        }

        private static void HandlePlayModeStateChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.delayCall += ApplyDelayed;
            }
        }

        private static void ApplyDelayed()
        {
            if (!Application.isPlaying && !EditorApplication.isPlayingOrWillChangePlaymode)
            {
                ApplyToActiveScene();
            }
        }

        private static void ApplyToRig(OVRCameraRig rig)
        {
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
    }
}
