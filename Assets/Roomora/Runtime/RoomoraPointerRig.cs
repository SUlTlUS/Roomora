using UnityEngine;

namespace Roomora
{
    public sealed class RoomoraPointerRig : MonoBehaviour
    {
        public Camera fallbackCamera;
        public LineRenderer lineRenderer;
        public float rayLength = 12f;
        public bool showControllerModels = true;
        public bool preferMetaXrSdk = true;
        public bool useOfficialInteractionSdkRay = true;
        public bool useMetaRuntimeControllerModels = true;
        public bool useMetaHandTracking = true;
        public GameObject metaLeftHandPrefab;
        public GameObject metaRightHandPrefab;
        public float heightOffset;
        public Vector3 controllerModelRotationOffset = Vector3.zero;
        public Vector3 leftControllerModelPositionOffset = new Vector3(0f, -0.015f, -0.015f);
        public Vector3 rightControllerModelPositionOffset = new Vector3(0f, -0.015f, -0.015f);

        private bool wasActionPressed;
        private bool wasPanelTogglePressed;
        private GameObject leftControllerModel;
        private GameObject rightControllerModel;
        private Material controllerWhite;
        private Material controllerDark;
        private Material pointerMaterial;
        private GameObject pointerDot;
        private OVRHand leftMetaHand;
        private OVRHand rightMetaHand;
        private GameObject leftMetaHandObject;
        private GameObject rightMetaHandObject;
        private Transform trackingSpace;
        private Transform leftHandAnchor;
        private Transform rightHandAnchor;
        private Transform leftControllerAnchor;
        private Transform rightControllerAnchor;

        private void Awake()
        {
            UpgradeSerializedDefaults();
            EnsureMetaAnchorHierarchy();
            EnsureMetaHands();
        }

        private void UpgradeSerializedDefaults()
        {
            if (Mathf.Abs(controllerModelRotationOffset.x - 25f) < 0.01f &&
                Mathf.Abs(controllerModelRotationOffset.y) < 0.01f &&
                Mathf.Abs(controllerModelRotationOffset.z) < 0.01f)
            {
                controllerModelRotationOffset = Vector3.zero;
            }

            if (preferMetaXrSdk && useOfficialInteractionSdkRay)
            {
                showControllerModels = false;
                useMetaRuntimeControllerModels = false;
            }

            if (leftControllerModelPositionOffset == Vector3.zero)
            {
                leftControllerModelPositionOffset = new Vector3(0f, -0.015f, -0.015f);
            }

            if (rightControllerModelPositionOffset == Vector3.zero)
            {
                rightControllerModelPositionOffset = new Vector3(0f, -0.015f, -0.015f);
            }
        }

        private void LateUpdate()
        {
            EnsureMetaAnchorHierarchy();
            UpdateControllerAnchor(true);
            UpdateControllerAnchor(false);
            EnsureMetaHands();
            UpdateControllerModel(true);
            UpdateControllerModel(false);
        }

        public bool TryGetRay(out Ray ray)
        {
            if (preferMetaXrSdk && IsOvrControllerConnected(OVRInput.Controller.RTouch) &&
                TryGetControllerRay(out ray))
            {
                return true;
            }

            if (TryGetMetaHandRay(false, out ray))
            {
                return true;
            }

            if (TryGetControllerRay(out ray))
            {
                return true;
            }

            if (fallbackCamera == null)
            {
                fallbackCamera = Camera.main;
            }

            if (fallbackCamera == null)
            {
                ray = default;
                return false;
            }

            if (TryGetMousePosition(out var mousePosition))
            {
                ray = fallbackCamera.ScreenPointToRay(mousePosition);
            }
            else
            {
                ray = new Ray(fallbackCamera.transform.position, fallbackCamera.transform.forward);
            }

            return true;
        }

        public bool WasPressedThisFrame()
        {
            var pressed = IsRightActionHeld();

            var pressedThisFrame = pressed && !wasActionPressed;
            wasActionPressed = pressed;
            return pressedThisFrame || GetMouseButtonDown(0);
        }

        public bool IsHeld()
        {
            return IsRightActionHeld() || GetMouseButton(0);
        }

        public bool IsPointerHeld()
        {
            return IsHeld();
        }

        public bool ShouldShowRay()
        {
            if (preferMetaXrSdk && useOfficialInteractionSdkRay)
            {
                return false;
            }

            return IsHeld();
        }

        public void HideRay()
        {
            if (lineRenderer != null)
            {
                lineRenderer.enabled = false;
            }

            if (pointerDot != null)
            {
                pointerDot.SetActive(false);
            }
        }

        private bool IsRightActionHeld()
        {
            if (TryGetMetaHandPinch(false, OVRHand.HandFinger.Index, out var handPinch) && handPinch)
            {
                return true;
            }

            if (preferMetaXrSdk && IsOvrControllerConnected(OVRInput.Controller.RTouch))
            {
                return OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch) ||
                    OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.RTouch) ||
                    OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.RTouch);
            }

            return false;
        }

        public void SetHeightOffset(float offset)
        {
            heightOffset = Mathf.Clamp(
                offset,
                RoomoraMetaTeleportLocomotion.MinHeightOffset,
                RoomoraMetaTeleportLocomotion.MaxHeightOffset);
            ApplyTrackingSpaceHeightOffset();
        }

        public bool WasPanelTogglePressedThisFrame()
        {
            var pressed = false;
            if (TryGetMetaHandPinch(true, OVRHand.HandFinger.Middle, out var leftMiddlePinch) && leftMiddlePinch)
            {
                pressed = true;
            }

            if (preferMetaXrSdk && IsOvrControllerConnected(OVRInput.Controller.LTouch))
            {
                pressed = pressed ||
                    OVRInput.Get(OVRInput.Button.Start, OVRInput.Controller.LTouch) ||
                    OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.LTouch) ||
                    OVRInput.Get(OVRInput.Button.Two, OVRInput.Controller.LTouch) ||
                    OVRInput.Get(OVRInput.RawButton.Start) ||
                    OVRInput.Get(OVRInput.RawButton.X) ||
                    OVRInput.Get(OVRInput.RawButton.Y);
            }

            var pressedThisFrame = pressed && !wasPanelTogglePressed;
            wasPanelTogglePressed = pressed;
            return pressedThisFrame || GetKeyDown(KeyCode.Tab);
        }

        public bool TryGetLeftHandPose(out Vector3 position, out Quaternion rotation)
        {
            if (TryGetMetaHandPose(true, out position, out rotation))
            {
                return true;
            }

            return TryGetControllerPose(true, out position, out rotation);
        }

        public bool TryGetRightHandPose(out Vector3 position, out Quaternion rotation)
        {
            if (TryGetMetaHandPose(false, out position, out rotation))
            {
                return true;
            }

            return TryGetControllerPose(false, out position, out rotation);
        }

        public void DrawRay(Ray ray)
        {
            if (preferMetaXrSdk && useOfficialInteractionSdkRay)
            {
                HideRay();
                return;
            }

            if (lineRenderer == null)
            {
                var lineObject = new GameObject("RoomoraPointerLine");
                lineObject.transform.SetParent(transform, false);
                lineRenderer = lineObject.AddComponent<LineRenderer>();
                lineRenderer.positionCount = 2;
                lineRenderer.startWidth = 0.01f;
                lineRenderer.endWidth = 0.006f;
                pointerMaterial = new Material(Shader.Find("Sprites/Default"));
                pointerMaterial.color = new Color(1f, 1f, 1f, 0.92f);
                lineRenderer.material = pointerMaterial;
            }

            EnsurePointerDot();

            var end = ray.origin + ray.direction * rayLength;
            var hasHit = Physics.Raycast(ray, out var hit, rayLength, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            if (hasHit)
            {
                end = hit.point;
            }

            lineRenderer.enabled = true;
            lineRenderer.SetPosition(0, ray.origin);
            lineRenderer.SetPosition(1, end);

            if (pointerDot != null)
            {
                pointerDot.SetActive(hasHit);
                if (hasHit)
                {
                    pointerDot.transform.position = hit.point + hit.normal * 0.008f;
                    pointerDot.transform.localScale = Vector3.one * (IsRightActionHeld() ? 0.026f : 0.034f);
                }
            }
        }

        private bool TryGetControllerRay(out Ray ray)
        {
            ray = default;
            if (!TryGetControllerPose(false, out var position, out var rotation))
            {
                return false;
            }

            ray = new Ray(position, rotation * Vector3.forward);
            return true;
        }

        private bool TryGetMetaHandRay(bool left, out Ray ray)
        {
            ray = default;
            if (!TryGetMetaHand(left, out var hand) || !hand.IsTracked || !hand.IsDataValid ||
                !hand.IsPointerPoseValid || hand.PointerPose == null)
            {
                return false;
            }

            ray = new Ray(hand.PointerPose.position, hand.PointerPose.forward);
            return true;
        }

        private bool TryGetMetaHandPose(bool left, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;
            if (!TryGetMetaHand(left, out var hand) || !hand.IsTracked)
            {
                return false;
            }

            var source = hand.PointerPose != null && hand.IsPointerPoseValid ? hand.PointerPose : hand.transform;
            position = source.position;
            rotation = source.rotation;
            return true;
        }

        private bool TryGetMetaHandPinch(bool left, OVRHand.HandFinger finger, out bool isPinching)
        {
            isPinching = false;
            if (!TryGetMetaHand(left, out var hand) || !hand.IsDataValid || !hand.IsTracked)
            {
                return false;
            }

            isPinching = hand.GetFingerIsPinching(finger);
            return true;
        }

        private bool TryGetMetaHand(bool left, out OVRHand hand)
        {
            EnsureMetaHands();
            hand = left ? leftMetaHand : rightMetaHand;
            return useMetaHandTracking && hand != null;
        }

        public bool TryGetControllerPose(bool left, out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;

            if (preferMetaXrSdk)
            {
                var anchor = GetControllerAnchor(left);
                if (anchor != null && IsOvrControllerConnected(left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch))
                {
                    position = anchor.position;
                    rotation = anchor.rotation;
                    return true;
                }

                var ovrController = left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
                if (IsOvrControllerConnected(ovrController))
                {
                    var ovrLocalPosition = OVRInput.GetLocalControllerPosition(ovrController);
                    var ovrLocalRotation = OVRInput.GetLocalControllerRotation(ovrController);
                    position = transform.TransformPoint(ovrLocalPosition);
                    rotation = transform.rotation * ovrLocalRotation;
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetMousePosition(out Vector3 mousePosition)
        {
            mousePosition = default;
            try
            {
                if (!Input.mousePresent)
                {
                    return false;
                }

                mousePosition = Input.mousePosition;
                return true;
            }
            catch (System.InvalidOperationException)
            {
                return false;
            }
        }

        private static bool GetMouseButtonDown(int button)
        {
            try
            {
                return Input.GetMouseButtonDown(button);
            }
            catch (System.InvalidOperationException)
            {
                return false;
            }
        }

        private static bool GetMouseButton(int button)
        {
            try
            {
                return Input.GetMouseButton(button);
            }
            catch (System.InvalidOperationException)
            {
                return false;
            }
        }

        private static bool GetKeyDown(KeyCode key)
        {
            try
            {
                return Input.GetKeyDown(key);
            }
            catch (System.InvalidOperationException)
            {
                return false;
            }
        }

        private void UpdateControllerModel(bool left)
        {
            if (IsMetaHandActive(left))
            {
                SetControllerModelVisible(left, false);
                return;
            }

            if (!showControllerModels)
            {
                SetControllerModelVisible(left, false);
                return;
            }

            if (!TryGetControllerPose(left, out var position, out var rotation))
            {
                SetControllerModelVisible(left, false);
                return;
            }

            var model = EnsureControllerModel(left);
            model.SetActive(true);
            if (preferMetaXrSdk && useMetaRuntimeControllerModels)
            {
                // OVRRuntimeController applies its own OpenXR grip-pose visual offset to this child.
                // Keep the child local transform untouched after creation and drive only the anchor.
                return;
            }

            var positionOffset = left ? leftControllerModelPositionOffset : rightControllerModelPositionOffset;
            model.transform.SetPositionAndRotation(
                position + rotation * positionOffset,
                rotation * Quaternion.Euler(controllerModelRotationOffset));
        }

        private void SetControllerModelVisible(bool left, bool visible)
        {
            var model = left ? leftControllerModel : rightControllerModel;
            if (model != null)
            {
                model.SetActive(visible);
            }
        }

        private GameObject EnsureControllerModel(bool left)
        {
            var model = left ? leftControllerModel : rightControllerModel;
            if (model != null)
            {
                return model;
            }

            if (preferMetaXrSdk && useMetaRuntimeControllerModels)
            {
                model = CreateMetaRuntimeControllerModel(left);
                if (left)
                {
                    leftControllerModel = model;
                }
                else
                {
                    rightControllerModel = model;
                }

                return model;
            }

            EnsureControllerMaterials();

            model = new GameObject(left ? "RoomoraQuest3LeftController" : "RoomoraQuest3RightController");
            model.transform.SetParent(GetControllerAnchor(left) ?? transform, false);

            var side = left ? -1f : 1f;
            var body = RoomoraPrimitive.Cube("Quest3ControllerBody", model.transform, new Vector3(0f, -0.02f, 0.02f), new Vector3(0.065f, 0.18f, 0.07f), controllerWhite);
            body.transform.localRotation = Quaternion.Euler(8f, 0f, side * 3f);
            DestroyCollider(body);

            var face = RoomoraPrimitive.Cube("Quest3ControllerFace", model.transform, new Vector3(side * 0.018f, 0.065f, 0.055f), new Vector3(0.082f, 0.072f, 0.018f), controllerDark);
            face.transform.localRotation = Quaternion.Euler(18f, 0f, side * 4f);
            DestroyCollider(face);

            var grip = RoomoraPrimitive.Cylinder("Quest3ControllerGrip", model.transform, new Vector3(0f, -0.095f, -0.005f), new Vector3(0.035f, 0.095f, 0.035f), controllerWhite);
            grip.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            DestroyCollider(grip);

            var trigger = RoomoraPrimitive.Cube("Quest3ControllerTrigger", model.transform, new Vector3(0f, 0.018f, 0.092f), new Vector3(0.038f, 0.052f, 0.018f), controllerDark);
            trigger.transform.localRotation = Quaternion.Euler(-14f, 0f, 0f);
            DestroyCollider(trigger);

            var thumbstick = RoomoraPrimitive.Cylinder("Quest3ControllerThumbstick", model.transform, new Vector3(side * 0.027f, 0.092f, 0.073f), new Vector3(0.018f, 0.012f, 0.018f), controllerDark);
            thumbstick.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            DestroyCollider(thumbstick);

            if (left)
            {
                leftControllerModel = model;
            }
            else
            {
                rightControllerModel = model;
            }

            return model;
        }

        private GameObject CreateMetaRuntimeControllerModel(bool left)
        {
            var model = new GameObject(left ? "RoomoraMetaLeftController" : "RoomoraMetaRightController");
            model.transform.SetParent(GetControllerAnchor(left) ?? transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            var runtimeController = model.AddComponent<OVRRuntimeController>();
            runtimeController.m_controller = left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
            runtimeController.m_supportAnimation = true;
            runtimeController.m_controllerModelShader = Shader.Find("Universal Render Pipeline/Lit");
            if (runtimeController.m_controllerModelShader == null)
            {
                runtimeController.m_controllerModelShader = Shader.Find("Standard");
            }

            return model;
        }

        private void EnsureMetaHands()
        {
            if (!useMetaHandTracking)
            {
                SetMetaHandVisible(true, false);
                SetMetaHandVisible(false, false);
                return;
            }

            EnsureMetaHand(true);
            EnsureMetaHand(false);
        }

        private void EnsureMetaHand(bool left)
        {
            var currentHand = left ? leftMetaHand : rightMetaHand;
            if (currentHand != null)
            {
                return;
            }

            var existing = FindExistingMetaHand(left);
            if (existing != null)
            {
                AssignMetaHand(left, existing.gameObject, existing);
                return;
            }

            var prefab = left ? metaLeftHandPrefab : metaRightHandPrefab;
            if (prefab == null)
            {
                return;
            }

            var instance = Instantiate(prefab, transform);
            instance.name = left ? "RoomoraMetaLeftHand" : "RoomoraMetaRightHand";
            instance.transform.SetParent(GetHandAnchor(left) ?? transform, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one;
            SetLayerRecursively(instance, 2);

            var hand = instance.GetComponentInChildren<OVRHand>(true);
            AssignMetaHand(left, instance, hand);
        }

        private OVRHand FindExistingMetaHand(bool left)
        {
            var hands = GetComponentsInChildren<OVRHand>(true);
            for (var i = 0; i < hands.Length; i++)
            {
                if (hands[i] == null)
                {
                    continue;
                }

                var lowerName = hands[i].name.ToLowerInvariant();
                if (left && (lowerName.Contains("_l") || lowerName.Contains("left")))
                {
                    return hands[i];
                }

                if (!left && (lowerName.Contains("_r") || lowerName.Contains("right")))
                {
                    return hands[i];
                }
            }

            return null;
        }

        private void AssignMetaHand(bool left, GameObject root, OVRHand hand)
        {
            if (root != null)
            {
                SetLayerRecursively(root, 2);
            }

            if (left)
            {
                leftMetaHandObject = root;
                leftMetaHand = hand;
            }
            else
            {
                rightMetaHandObject = root;
                rightMetaHand = hand;
            }
        }

        private bool IsMetaHandActive(bool left)
        {
            var hand = left ? leftMetaHand : rightMetaHand;
            return useMetaHandTracking && hand != null && hand.IsTracked && hand.IsDataValid;
        }

        private void SetMetaHandVisible(bool left, bool visible)
        {
            var target = left ? leftMetaHandObject : rightMetaHandObject;
            if (target != null)
            {
                target.SetActive(visible);
            }
        }

        private static void SetLayerRecursively(GameObject target, int layer)
        {
            target.layer = layer;
            for (var i = 0; i < target.transform.childCount; i++)
            {
                SetLayerRecursively(target.transform.GetChild(i).gameObject, layer);
            }
        }

        private void EnsureControllerMaterials()
        {
            if (controllerWhite == null)
            {
                controllerWhite = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                controllerWhite.color = new Color(0.88f, 0.86f, 0.82f);
            }

            if (controllerDark == null)
            {
                controllerDark = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                controllerDark.color = new Color(0.035f, 0.035f, 0.04f);
            }
        }

        private void EnsurePointerDot()
        {
            if (pointerDot != null)
            {
                return;
            }

            pointerDot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            pointerDot.name = "RoomoraMetaHandPointerDot";
            pointerDot.transform.SetParent(transform, false);
            var collider = pointerDot.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }

            var renderer = pointerDot.GetComponent<Renderer>();
            if (renderer != null)
            {
                if (pointerMaterial == null)
                {
                    pointerMaterial = new Material(Shader.Find("Sprites/Default"));
                    pointerMaterial.color = new Color(1f, 1f, 1f, 0.92f);
                }

                renderer.sharedMaterial = pointerMaterial;
            }

            pointerDot.SetActive(false);
        }

        private static void DestroyCollider(GameObject target)
        {
            var collider = target.GetComponent<Collider>();
            if (collider != null)
            {
                Destroy(collider);
            }
        }

        private void EnsureMetaAnchorHierarchy()
        {
            trackingSpace = EnsureChild(transform, "TrackingSpace", trackingSpace);
            ApplyTrackingSpaceHeightOffset();
            leftHandAnchor = EnsureChild(trackingSpace, "LeftHandAnchor", leftHandAnchor);
            rightHandAnchor = EnsureChild(trackingSpace, "RightHandAnchor", rightHandAnchor);
            leftControllerAnchor = EnsureChild(leftHandAnchor, "LeftControllerAnchor", leftControllerAnchor);
            rightControllerAnchor = EnsureChild(rightHandAnchor, "RightControllerAnchor", rightControllerAnchor);
        }

        private void ApplyTrackingSpaceHeightOffset()
        {
            if (trackingSpace == null)
            {
                return;
            }

            var localPosition = trackingSpace.localPosition;
            localPosition.y = heightOffset;
            trackingSpace.localPosition = localPosition;
        }

        private void UpdateControllerAnchor(bool left)
        {
            var anchor = GetControllerAnchor(left);
            if (anchor == null || !preferMetaXrSdk)
            {
                return;
            }

            var controller = left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
            if (!IsOvrControllerConnected(controller))
            {
                return;
            }

            anchor.localPosition = OVRInput.GetLocalControllerPosition(controller);
            anchor.localRotation = OVRInput.GetLocalControllerRotation(controller);
        }

        private Transform GetHandAnchor(bool left)
        {
            EnsureMetaAnchorHierarchy();
            return left ? leftHandAnchor : rightHandAnchor;
        }

        private Transform GetControllerAnchor(bool left)
        {
            EnsureMetaAnchorHierarchy();
            return left ? leftControllerAnchor : rightControllerAnchor;
        }

        private static Transform EnsureChild(Transform parent, string name, Transform cached)
        {
            if (cached != null)
            {
                return cached;
            }

            var existing = parent.Find(name);
            if (existing != null)
            {
                return existing;
            }

            var child = new GameObject(name).transform;
            child.SetParent(parent, false);
            child.localPosition = Vector3.zero;
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;
            return child;
        }

        private static bool IsOvrControllerConnected(OVRInput.Controller controller)
        {
            try
            {
                return OVRInput.IsControllerConnected(controller);
            }
            catch (System.Exception)
            {
                return false;
            }
        }
    }
}
