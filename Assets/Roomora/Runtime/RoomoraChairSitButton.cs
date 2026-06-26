using Oculus.Interaction;
using Oculus.Interaction.Surfaces;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Roomora
{
    [ExecuteAlways]
    public sealed class RoomoraChairSitButton : MonoBehaviour
    {
        public RoomoraEditorController controller;
        public RoomoraMetaTeleportLocomotion locomotion;
        public RoomoraPointerRig pointerRig;
        public Transform seatHeadAnchor;
        public Vector3 localSeatHeadOffset = new Vector3(0f, 1.05f, -0.18f);
        public float seatedHeadHeight = 1.08f;
        public float seatForwardOffset = 0f;
        public float seatLateralOffset = 0f;
        public float seatedYawOffset;
        public float buttonHeightOffset = 0.28f;
        public float canvasScale = 0.0018f;
        public float directRayLength = 12f;

        private const float ButtonWidth = 220f;
        private const float ButtonHeight = 64f;
        private GameObject buttonRoot;
        private Text buttonText;
        private bool isSeated;
        private bool hasStandingPose;
        private bool directSelectWasHeld;
        private bool standButtonWasHeld;
        private float lastDirectToggleTime = -10f;
        private float lastSdkToggleTime = -10f;
        private Vector3 standingPosition;
        private Quaternion standingRotation;

        private void Awake()
        {
            EnsureReferences();
            EnsureButton();
        }

        private void Start()
        {
            EnsureReferences();
            EnsureButton();
            UpdateButtonPose();
        }

        private void LateUpdate()
        {
            EnsureReferences();
            EnsureButton();
            HandleSeatedExit();
            HandleDirectRaySelection();
            UpdateButtonPose();
        }

        public void Sit()
        {
            EnsureReferences();
            if (locomotion == null)
            {
                return;
            }

            if (!hasStandingPose)
            {
                standingPosition = locomotion.transform.position;
                standingRotation = locomotion.transform.rotation;
                hasStandingPose = true;
            }

            var targetHeadPosition = ResolveSeatHeadPosition();
            var targetYaw = transform.eulerAngles.y + seatedYawOffset;
            locomotion.MoveRigForHeadPose(targetHeadPosition, targetYaw);
            locomotion.SetSeatedLock(true);
            isSeated = true;
            RefreshLabel();
        }

        public void Stand()
        {
            EnsureReferences();
            if (locomotion == null)
            {
                return;
            }

            locomotion.SetSeatedLock(false);
            if (hasStandingPose)
            {
                locomotion.transform.SetPositionAndRotation(standingPosition, standingRotation);
            }

            isSeated = false;
            hasStandingPose = false;
            RefreshLabel();
        }

        private void ToggleSit()
        {
            if (isSeated)
            {
                Stand();
            }
            else
            {
                Sit();
            }
        }

        private void EnsureReferences()
        {
            if (controller == null)
            {
                controller = FindAnyObjectByType<RoomoraEditorController>();
            }

            if (locomotion == null)
            {
                locomotion = FindAnyObjectByType<RoomoraMetaTeleportLocomotion>();
            }

            if (pointerRig == null)
            {
                pointerRig = FindAnyObjectByType<RoomoraPointerRig>();
            }

            if (seatHeadAnchor == null)
            {
                seatHeadAnchor = transform.Find("RoomoraSeatHeadAnchor");
            }
        }

        private void EnsureButton()
        {
            if (IsButtonConfigured())
            {
                return;
            }

            buttonRoot = transform.Find("RoomoraChairSitButton")?.gameObject;
            if (buttonRoot == null)
            {
                buttonRoot = new GameObject("RoomoraChairSitButton");
                buttonRoot.transform.SetParent(transform, false);
            }

            var rect = buttonRoot.GetComponent<RectTransform>();
            if (rect == null)
            {
                rect = buttonRoot.AddComponent<RectTransform>();
            }

            rect.sizeDelta = new Vector2(ButtonWidth, ButtonHeight);
            rect.localScale = Vector3.one * canvasScale;

            var canvas = buttonRoot.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = buttonRoot.AddComponent<Canvas>();
            }

            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 40;
            canvas.overrideSorting = true;
            canvas.worldCamera = Camera.main;

            var scaler = buttonRoot.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = buttonRoot.AddComponent<CanvasScaler>();
            }

            scaler.dynamicPixelsPerUnit = 64f;
            scaler.referencePixelsPerUnit = 100f;

            var graphicRaycaster = buttonRoot.GetComponent<GraphicRaycaster>();
            if (graphicRaycaster != null)
            {
                DestroyComponent(graphicRaycaster);
            }

            var image = buttonRoot.GetComponent<Image>();
            if (image == null)
            {
                image = buttonRoot.AddComponent<Image>();
            }

            image.color = new Color(0.34f, 0.24f, 0.18f, 0.96f);
            image.raycastTarget = true;

            var directCollider = buttonRoot.GetComponent<BoxCollider>();
            if (directCollider == null)
            {
                directCollider = buttonRoot.AddComponent<BoxCollider>();
            }

            directCollider.isTrigger = true;
            directCollider.center = Vector3.zero;
            directCollider.size = new Vector3(ButtonWidth, ButtonHeight, 20f);

            var button = buttonRoot.GetComponent<Button>();
            if (button != null)
            {
                DestroyComponent(button);
            }

            var textTransform = buttonRoot.transform.Find("Label") as RectTransform;
            if (textTransform == null)
            {
                var label = new GameObject("Label");
                label.transform.SetParent(buttonRoot.transform, false);
                textTransform = label.AddComponent<RectTransform>();
            }

            textTransform.anchorMin = Vector2.zero;
            textTransform.anchorMax = Vector2.one;
            textTransform.offsetMin = Vector2.zero;
            textTransform.offsetMax = Vector2.zero;
            buttonText = textTransform.GetComponent<Text>();
            if (buttonText == null)
            {
                buttonText = textTransform.gameObject.AddComponent<Text>();
            }

            buttonText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            buttonText.fontSize = 34;
            buttonText.fontStyle = FontStyle.Bold;
            buttonText.alignment = TextAnchor.MiddleCenter;
            buttonText.color = new Color(1f, 0.92f, 0.76f, 1f);
            buttonText.raycastTarget = false;

            EnsureMetaCanvasInteraction(canvas, rect);
            RefreshLabel();
        }

        private bool IsButtonConfigured()
        {
            if (buttonRoot == null || buttonText == null)
            {
                return false;
            }

            var pointables = buttonRoot.transform.Find("CanvasInteractables");
            if (pointables == null)
            {
                return false;
            }

            return pointables.Find("RaySelectEvents") != null && pointables.Find("PokeSelectEvents") != null;
        }

        private void HandleDirectRaySelection()
        {
            if (isSeated)
            {
                return;
            }

            var held = IsDirectSelectHeld();
            var pressedThisFrame = held && !directSelectWasHeld;
            directSelectWasHeld = held;
            if (!pressedThisFrame || Time.unscaledTime - lastDirectToggleTime < 0.35f)
            {
                return;
            }

            if (!TryGetDirectRay(out var ray))
            {
                return;
            }

            var hits = Physics.RaycastAll(ray, directRayLength, ~0, QueryTriggerInteraction.Collide);
            for (var i = 0; i < hits.Length; i++)
            {
                var hitTransform = hits[i].collider != null ? hits[i].collider.transform : null;
                if (hitTransform == null || buttonRoot == null)
                {
                    continue;
                }

                if (hitTransform == buttonRoot.transform || hitTransform.IsChildOf(buttonRoot.transform))
                {
                    lastDirectToggleTime = Time.unscaledTime;
                    ToggleSit();
                    return;
                }
            }
        }

        private bool IsDirectSelectHeld()
        {
            if (!Application.isPlaying)
            {
                return false;
            }

            return OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, OVRInput.Controller.RTouch) ||
                OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, OVRInput.Controller.RTouch);
        }

        private void HandleSeatedExit()
        {
            if (!isSeated || !Application.isPlaying)
            {
                standButtonWasHeld = false;
                return;
            }

            var held = OVRInput.Get(OVRInput.Button.One, OVRInput.Controller.RTouch);
            if (held && !standButtonWasHeld)
            {
                Stand();
            }

            standButtonWasHeld = held;
        }

        private bool TryGetDirectRay(out Ray ray)
        {
            if (pointerRig != null && pointerRig.TryGetRay(out ray))
            {
                return true;
            }

            var camera = Camera.main;
            if (camera == null)
            {
                ray = default;
                return false;
            }

            ray = new Ray(camera.transform.position, camera.transform.forward);
            return true;
        }

        private void EnsureMetaCanvasInteraction(Canvas canvas, RectTransform canvasRoot)
        {
            var eventSystem = FindAnyObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var eventSystemObject = new GameObject("EventSystem");
                eventSystem = eventSystemObject.AddComponent<EventSystem>();
            }

            var module = eventSystem.GetComponent<PointableCanvasModule>();
            if (module == null)
            {
                module = eventSystem.gameObject.AddComponent<PointableCanvasModule>();
            }

            module.ExclusiveMode = true;

            var planeSurface = canvasRoot.GetComponent<PlaneSurface>();
            if (planeSurface == null)
            {
                planeSurface = canvasRoot.gameObject.AddComponent<PlaneSurface>();
            }

            planeSurface.InjectAllPlaneSurface(PlaneSurface.NormalFacing.Forward, true);

            var pointableObject = canvasRoot.Find("CanvasInteractables")?.gameObject;
            if (pointableObject == null)
            {
                pointableObject = new GameObject("CanvasInteractables");
                pointableObject.transform.SetParent(canvasRoot, false);
            }

            pointableObject.transform.localPosition = Vector3.zero;
            pointableObject.transform.localRotation = Quaternion.identity;
            pointableObject.transform.localScale = Vector3.one;

            var surfaceObject = pointableObject.transform.Find("Surface")?.gameObject;
            if (surfaceObject == null)
            {
                surfaceObject = new GameObject("Surface");
                surfaceObject.transform.SetParent(pointableObject.transform, false);
            }

            surfaceObject.transform.localPosition = Vector3.zero;
            surfaceObject.transform.localRotation = Quaternion.identity;
            surfaceObject.transform.localScale = Vector3.one;

            var surfaceCollider = surfaceObject.GetComponent<BoxCollider>();
            if (surfaceCollider == null)
            {
                surfaceCollider = surfaceObject.AddComponent<BoxCollider>();
            }

            surfaceCollider.isTrigger = true;
            surfaceCollider.center = Vector3.zero;
            surfaceCollider.size = new Vector3(ButtonWidth, ButtonHeight, 16f);

            var boundsClipper = surfaceObject.GetComponent<BoundsClipper>();
            if (boundsClipper == null)
            {
                boundsClipper = surfaceObject.AddComponent<BoundsClipper>();
            }

            boundsClipper.Position = Vector3.zero;
            boundsClipper.Size = new Vector3(ButtonWidth, ButtonHeight, 18f);

            var clippedSurface = surfaceObject.GetComponent<ClippedPlaneSurface>();
            if (clippedSurface == null)
            {
                clippedSurface = surfaceObject.AddComponent<ClippedPlaneSurface>();
            }

            clippedSurface.InjectAllClippedPlaneSurface(planeSurface, new IBoundsClipper[] { boundsClipper });

            var rayInteractable = pointableObject.GetComponent<RayInteractable>();
            if (rayInteractable == null)
            {
                rayInteractable = pointableObject.AddComponent<RayInteractable>();
            }

            rayInteractable.InjectAllRayInteractable(clippedSurface);
            rayInteractable.InjectOptionalSelectSurface(planeSurface);

            var pokeInteractable = pointableObject.GetComponent<PokeInteractable>();
            if (pokeInteractable == null)
            {
                pokeInteractable = pointableObject.AddComponent<PokeInteractable>();
            }

            pokeInteractable.InjectAllPokeInteractable(clippedSurface);

            var pointableCanvas = pointableObject.GetComponent<PointableCanvas>();
            if (pointableCanvas == null)
            {
                pointableCanvas = pointableObject.AddComponent<PointableCanvas>();
            }

            pointableCanvas.InjectCanvas(canvas);
            ConfigurePointableCanvasWrapper(pointableObject, pointableCanvas);
            ConfigurePointableWrapper(pointableObject.transform, "RaySelectEvents", rayInteractable, OnSdkSelect);
            ConfigurePointableWrapper(pointableObject.transform, "PokeSelectEvents", pokeInteractable, OnSdkSelect);
        }

        private static void ConfigurePointableWrapper(
            Transform parent,
            string name,
            IPointable pointable,
            UnityAction<PointerEvent> onSelect)
        {
            if (pointable == null)
            {
                return;
            }

            var wrapperTransform = parent.Find(name);
            if (wrapperTransform == null)
            {
                wrapperTransform = new GameObject(name).transform;
                wrapperTransform.SetParent(parent, false);
            }

            var wrapper = wrapperTransform.GetComponent<PointableUnityEventWrapper>();
            if (wrapper == null)
            {
                wrapper = wrapperTransform.gameObject.AddComponent<PointableUnityEventWrapper>();
            }

            wrapper.InjectAllPointableUnityEventWrapper(pointable);
            EnsurePointableEvents(wrapper);
            var whenSelect = wrapper.WhenSelect;
            whenSelect.RemoveListener(onSelect);
            whenSelect.AddListener(onSelect);
        }

        private static void EnsurePointableEvents(PointableUnityEventWrapper wrapper)
        {
            EnsurePointableEvent(wrapper, "_whenRelease");
            EnsurePointableEvent(wrapper, "_whenHover");
            EnsurePointableEvent(wrapper, "_whenUnhover");
            EnsurePointableEvent(wrapper, "_whenSelect");
            EnsurePointableEvent(wrapper, "_whenUnselect");
            EnsurePointableEvent(wrapper, "_whenMove");
            EnsurePointableEvent(wrapper, "_whenCancel");
        }

        private static void EnsurePointableEvent(PointableUnityEventWrapper wrapper, string fieldName)
        {
            var field = typeof(PointableUnityEventWrapper).GetField(
                fieldName,
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (field != null && field.GetValue(wrapper) == null)
            {
                field.SetValue(wrapper, new UnityEvent<PointerEvent>());
            }
        }

        private void OnSdkSelect(PointerEvent pointerEvent)
        {
            if (Time.unscaledTime - lastSdkToggleTime < 0.35f)
            {
                return;
            }

            lastSdkToggleTime = Time.unscaledTime;
            ToggleSit();
        }

        private static void ConfigurePointableCanvasWrapper(GameObject pointableObject, PointableCanvas pointableCanvas)
        {
            var wrapper = pointableObject.GetComponent<PointableCanvasUnityEventWrapper>();
            if (wrapper == null)
            {
                wrapper = pointableObject.AddComponent<PointableCanvasUnityEventWrapper>();
            }

            var wrapperType = typeof(PointableCanvasUnityEventWrapper);
            var pointableObjectField = wrapperType.GetField("_pointableCanvas", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (pointableObjectField != null)
            {
                pointableObjectField.SetValue(wrapper, pointableCanvas);
            }

            var pointableCanvasField = wrapperType.GetField("PointableCanvas", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (pointableCanvasField != null)
            {
                pointableCanvasField.SetValue(wrapper, pointableCanvas);
            }
        }

        private void UpdateButtonPose()
        {
            if (buttonRoot == null)
            {
                return;
            }

            var bounds = CalculateBounds();
            buttonRoot.transform.position = new Vector3(bounds.center.x, bounds.max.y + buttonHeightOffset, bounds.center.z);
            buttonRoot.transform.localScale = Vector3.one * canvasScale;

            var camera = Camera.main;
            if (camera != null)
            {
                var awayFromCamera = buttonRoot.transform.position - camera.transform.position;
                if (awayFromCamera.sqrMagnitude > 0.0001f)
                {
                    buttonRoot.transform.rotation = Quaternion.LookRotation(awayFromCamera.normalized, Vector3.up);
                }

                var canvas = buttonRoot.GetComponent<Canvas>();
                if (canvas != null)
                {
                    canvas.worldCamera = camera;
                }
            }
        }

        private Bounds CalculateBounds()
        {
            if (TryCalculateChairBounds(out var bounds))
            {
                return bounds;
            }

            return new Bounds(transform.position + Vector3.up * 0.45f, new Vector3(0.6f, 0.9f, 0.6f));
        }

        private Vector3 ResolveSeatHeadPosition()
        {
            if (seatHeadAnchor != null)
            {
                return seatHeadAnchor.position;
            }

            var bounds = CalculateBounds();
            var forward = transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
            {
                forward = Vector3.forward;
            }

            forward.Normalize();
            var right = Vector3.Cross(Vector3.up, forward).normalized;
            var seatCenter = new Vector3(bounds.center.x, bounds.min.y + seatedHeadHeight, bounds.center.z);
            return seatCenter + forward * seatForwardOffset + right * seatLateralOffset;
        }

        private bool TryCalculateChairBounds(out Bounds bounds)
        {
            var renderers = GetComponentsInChildren<Renderer>(true);
            for (var i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null || (buttonRoot != null && renderers[i].transform.IsChildOf(buttonRoot.transform)))
                {
                    continue;
                }

                bounds = renderers[i].bounds;
                for (var j = i + 1; j < renderers.Length; j++)
                {
                    if (renderers[j] != null && (buttonRoot == null || !renderers[j].transform.IsChildOf(buttonRoot.transform)))
                    {
                        bounds.Encapsulate(renderers[j].bounds);
                    }
                }

                return true;
            }

            bounds = default;
            return false;
        }

        private void RefreshLabel()
        {
            if (buttonText != null)
            {
                buttonText.text = isSeated ? "Stand" : "Sit";
            }
        }

        private static void DestroyComponent(Component component)
        {
            if (component == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(component);
            }
            else
            {
                DestroyImmediate(component);
            }
        }
    }
}
