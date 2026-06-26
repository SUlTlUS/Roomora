using UnityEngine;

namespace Roomora
{
    public sealed class RoomoraMetaInteractionBridge : MonoBehaviour
    {
        private void Awake()
        {
            Apply();
        }

        private void Start()
        {
            Apply();
        }

        private void Apply()
        {
            var renderCamera = FindOfficialCenterEyeCamera() ?? Camera.main;

            if (renderCamera == null)
            {
                return;
            }

            ConfigureOfficialTrackingOrigin();
            DisableDuplicateCameras(renderCamera);
            renderCamera.enabled = true;
            renderCamera.tag = "MainCamera";
            var audioListener = renderCamera.GetComponent<AudioListener>();
            if (audioListener != null)
            {
                audioListener.enabled = true;
            }

            var pointer = FindAnyObjectByType<RoomoraPointerRig>();
            if (pointer != null)
            {
                pointer.fallbackCamera = renderCamera;
            }

            var locomotion = FindAnyObjectByType<RoomoraMetaTeleportLocomotion>();
            if (locomotion != null)
            {
                locomotion.headCamera = renderCamera;
            }

            var panel = FindAnyObjectByType<RoomoraFloatingPanel>(FindObjectsInactive.Include);
            if (panel != null)
            {
                panel.gameObject.SetActive(true);
                panel.startsVisible = true;
                panel.followCamera = false;
                panel.useMetaUiSetVisuals = true;
                panel.fallbackCameraOffset = new Vector3(0f, -0.05f, 1.15f);
                panel.wristScale = 0.0024f;
                panel.SetVisible(true);
            }
        }

        private static void ConfigureOfficialTrackingOrigin()
        {
            var manager = FindAnyObjectByType<OVRManager>(FindObjectsInactive.Include);
            if (manager == null)
            {
                return;
            }

            manager.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
            manager.usePositionTracking = true;
            manager.useRotationTracking = true;
            manager.headPoseRelativeOffsetTranslation = Vector3.zero;
            manager.headPoseRelativeOffsetRotation = Vector3.zero;
        }

        private static Camera FindOfficialCenterEyeCamera()
        {
            var cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
            for (var i = 0; i < cameras.Length; i++)
            {
                if (cameras[i] != null && cameras[i].name == "CenterEyeAnchor")
                {
                    return cameras[i];
                }
            }

            return null;
        }

        private static Camera FindRoomoraRenderCamera()
        {
            var rig = GameObject.Find("RoomoraCameraRig");
            if (rig != null)
            {
                var cameras = rig.GetComponentsInChildren<Camera>(true);
                for (var i = 0; i < cameras.Length; i++)
                {
                    if (cameras[i] != null && cameras[i].name == "Main Camera")
                    {
                        return cameras[i];
                    }
                }
            }

            var main = Camera.main;
            if (main != null && main.name == "Main Camera")
            {
                return main;
            }

            return null;
        }

        private static void DisableDuplicateCameras(Camera keep)
        {
            var cameras = FindObjectsByType<Camera>(FindObjectsInactive.Include);
            for (var i = 0; i < cameras.Length; i++)
            {
                var camera = cameras[i];
                if (camera == null || camera == keep)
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
        }
    }
}
