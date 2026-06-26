using System;
using UnityEngine;

namespace Roomora
{
    public enum RoomoraTool
    {
        Select
    }

    public sealed class RoomoraEditorController : MonoBehaviour
    {
        public RoomoraBuilder builder;
        public RoomoraAmbienceController ambienceController;
        public RoomoraFloatingPanel floatingPanel;
        public RoomoraPointerRig pointerRig;
        public RoomoraMetaTeleportLocomotion locomotion;
        public RoomLayoutData layout;
        public float rayLength = 12f;

        private const string SceneChairName = "chair";
        private RoomoraEditable selected;
        private RoomoraEditable dragTarget;
        private string activePanelAction = "tool.select";
        private bool penVisible = true;
        private Color penInkColor = new Color(1f, 0.72f, 0.18f, 1f);
        private float penLineWidth = 0.02f;

        public RoomoraTool CurrentTool => RoomoraTool.Select;
        public RoomoraEditable Selected => selected;

        private void Start()
        {
            EnsureReferences();
            if (layout == null)
            {
                layout = RoomoraSaveService.TryLoad(out var saved) ? saved : RoomLayoutData.CreateImportedNightRoomDefault();
            }

            EnsureFocusLayout();
            if (GameObject.Find("Imported_NightRoomWhiteModel") == null)
            {
                Rebuild();
            }
            else
            {
                EnsureSceneFocusObjects();
                ApplyAmbience();
            }

            floatingPanel.Build(this, builder.Palette);
            floatingPanel.SetActiveAction(activePanelAction);
        }

        private void Update()
        {
            if (builder == null || layout == null || pointerRig == null)
            {
                return;
            }

            if (floatingPanel != null && pointerRig.WasPanelTogglePressedThisFrame())
            {
                floatingPanel.ToggleVisible();
            }

            if (!pointerRig.TryGetRay(out var ray))
            {
                dragTarget = null;
                pointerRig.HideRay();
                return;
            }

            if (!pointerRig.IsPointerHeld())
            {
                dragTarget = null;
                pointerRig.HideRay();
                return;
            }

            if (pointerRig.ShouldShowRay())
            {
                pointerRig.DrawRay(ray);
            }
            else
            {
                pointerRig.HideRay();
            }

            if (pointerRig.WasPressedThisFrame())
            {
                HandleRayClick(ray);
            }

            if (pointerRig.IsHeld() && dragTarget != null)
            {
                DragSelected(ray);
            }
        }

        public void HandlePanelAction(string action)
        {
            if (string.IsNullOrEmpty(action))
            {
                return;
            }

            switch (action)
            {
                case "chair.select":
                    SelectChair();
                    break;
                case "chair.rotate":
                    RotateSelected();
                    break;
                case "pen.toggle":
                    TogglePen();
                    break;
                case "pen.color":
                    CyclePenInkColor();
                    break;
                case "window.scenery":
                    layout.windowScenery = NextEnum(layout.windowScenery);
                    ApplyAmbience();
                    break;
                case "window.weather":
                    layout.weatherTheme = NextEnum(layout.weatherTheme);
                    ApplyAmbience();
                    break;
                case "window.time":
                    ChangeWindowHour(1f);
                    ApplyAmbience();
                    break;
                case "window.time.down":
                    ChangeWindowHour(-1f);
                    ApplyAmbience();
                    break;
                case "window.time.flow":
                    layout.windowTimeFlow = !layout.windowTimeFlow;
                    ApplyAmbience();
                    break;

                case "save":
                    RoomoraSaveService.Save(layout);
                    break;
            }

            if (floatingPanel != null)
            {
                floatingPanel.SetActiveAction(activePanelAction);
                floatingPanel.RefreshStatus();
            }
        }

        public void SetWindowHour(float hour)
        {
            if (layout == null)
            {
                return;
            }

            layout.windowHour = Mathf.Repeat(hour, 24f);
            layout.timeOfDay = TimeThemeFromHour(layout.windowHour);
            layout.musicTheme = MusicTheme.Custom;
            ApplyAmbience();
            if (floatingPanel != null)
            {
                floatingPanel.RefreshStatus();
            }
        }

        public void SetHeightOffset(float offset)
        {
            if (locomotion != null)
            {
                locomotion.SetHeightOffset(offset);
            }

            if (floatingPanel != null)
            {
                floatingPanel.RefreshStatus();
            }
        }

        public float GetHeightOffset()
        {
            return locomotion != null ? locomotion.GetActiveHeightOffset() : 0f;
        }

        public bool IsSeated()
        {
            return locomotion != null && locomotion.seatedLock;
        }

        public float GetPenLineWidth()
        {
            var pen = FindVirtualPen();
            return pen != null ? pen.lineWidth : penLineWidth;
        }

        public Color GetPenInkColor()
        {
            var pen = FindVirtualPen();
            return pen != null ? pen.inkColor : penInkColor;
        }

        public string GetPenStatusText()
        {
            return "Pen: " + GetPenColorName(GetPenInkColor()) + " / " + GetPenLineWidth().ToString("0.000");
        }

        public void SetPenLineWidth(float width)
        {
            penLineWidth = Mathf.Clamp(width, 0.004f, 0.08f);
            ApplyPenStyle();

            if (floatingPanel != null)
            {
                floatingPanel.RefreshStatus();
            }
        }

        public void Rebuild()
        {
            if (builder == null || layout == null)
            {
                return;
            }

            EnsureFocusLayout();
            builder.Build(layout);
            EnsureSceneFocusObjects();
            ApplyAmbience();
            SetPenVisible(penVisible);
            ApplyPenStyle();
        }

        private void EnsureReferences()
        {
            if (builder == null)
            {
                builder = GetComponent<RoomoraBuilder>();
            }

            if (ambienceController == null)
            {
                ambienceController = GetComponent<RoomoraAmbienceController>();
            }

            if (pointerRig == null)
            {
                pointerRig = FindAnyObjectByType<RoomoraPointerRig>();
                if (pointerRig == null)
                {
                    pointerRig = gameObject.AddComponent<RoomoraPointerRig>();
                }
            }

            if (locomotion == null)
            {
                locomotion = FindAnyObjectByType<RoomoraMetaTeleportLocomotion>();
            }

            if (floatingPanel == null)
            {
                var panel = new GameObject("RoomoraFloatingPanel");
                panel.transform.SetParent(null, false);
                floatingPanel = panel.AddComponent<RoomoraFloatingPanel>();
            }
        }

        private void EnsureFocusLayout()
        {
            if (layout.openings == null)
            {
                layout.openings = new System.Collections.Generic.List<RoomOpeningData>();
            }

            if (layout.furniture == null)
            {
                layout.furniture = new System.Collections.Generic.List<FurnitureInstanceData>();
            }

            layout.openings.Clear();
            layout.furniture.Clear();

            layout.windowHour = Mathf.Repeat(layout.windowHour, 24f);
            layout.timeOfDay = TimeThemeFromHour(layout.windowHour);
            layout.musicTheme = MusicTheme.Custom;
        }

        private void HandleRayClick(Ray ray)
        {
            if (!Physics.Raycast(ray, out var hit, rayLength))
            {
                return;
            }

            var editable = hit.collider.GetComponentInParent<RoomoraEditable>();
            var chairSitButton = hit.collider.GetComponentInParent<RoomoraChairSitButton>();
            if (chairSitButton != null)
            {
                chairSitButton.Sit();
                dragTarget = null;
                return;
            }

            if (editable != null && editable.category == RoomoraEditableCategory.Furniture && editable.id == SceneChairName)
            {
                Select(editable);
                dragTarget = null;
                return;
            }

            dragTarget = null;
        }

        private void DragSelected(Ray ray)
        {
            if (dragTarget == null || dragTarget.category != RoomoraEditableCategory.Furniture || dragTarget.id != SceneChairName)
            {
                return;
            }

            if (!TryGetFloorPoint(ray, out var floorPoint))
            {
                return;
            }

            var snapped = RoomoraValidation.SnapFloorPosition(floorPoint, layout);
            dragTarget.transform.position = new Vector3(snapped.x, dragTarget.transform.position.y, snapped.z);
        }

        private void Select(RoomoraEditable editable)
        {
            selected = editable;
            activePanelAction = "chair.select";
            if (floatingPanel != null)
            {
                floatingPanel.SetActiveAction(activePanelAction);
            }
        }

        private void SelectChair()
        {
            var target = FindSceneChair();
            if (target != null)
            {
                selected = target.GetComponent<RoomoraEditable>();
                activePanelAction = "chair.select";
            }
        }

        private void RotateSelected()
        {
            var chair = FindSceneChair();
            if (chair == null)
            {
                return;
            }

            var yaw = RoomoraValidation.SnapYaw(chair.transform.eulerAngles.y + RoomoraValidation.RotationStep);
            chair.transform.rotation = Quaternion.Euler(chair.transform.eulerAngles.x, yaw, chair.transform.eulerAngles.z);
            SelectChair();
        }

        private GameObject FindSceneChair()
        {
            var chair = GameObject.Find(SceneChairName);
            if (chair == null)
            {
                chair = CreateSceneChair();
            }

            var editable = chair.GetComponent<RoomoraEditable>();
            if (editable == null)
            {
                editable = chair.AddComponent<RoomoraEditable>();
            }

            editable.id = SceneChairName;
            editable.category = RoomoraEditableCategory.Furniture;
            editable.furnitureKind = FurnitureKind.Chair;
            EnsureCollider(chair);
            DisableChairGrab(chair);
            EnsureChairSitButton(chair);
            return chair;
        }

        private GameObject CreateSceneChair()
        {
            if (builder == null)
            {
                return null;
            }

            var chairData = new FurnitureInstanceData
            {
                id = SceneChairName,
                kind = FurnitureKind.Chair,
                position = new Vector3(-0.72f, 0f, 0.42f),
                yaw = 180f,
                colorVariant = 0
            };

            var chair = RoomoraFurnitureFactory.Create(chairData, null, builder.Palette);
            chair.name = SceneChairName;
            chair.transform.SetPositionAndRotation(chairData.position, Quaternion.Euler(0f, chairData.yaw, 0f));
            return chair;
        }

        private void EnsureChairSitButton(GameObject chair)
        {
            if (chair == null)
            {
                return;
            }

            var sitButton = chair.GetComponent<RoomoraChairSitButton>();
            if (sitButton == null)
            {
                sitButton = chair.AddComponent<RoomoraChairSitButton>();
            }

            sitButton.controller = this;
            sitButton.locomotion = locomotion;
            sitButton.pointerRig = pointerRig;
            sitButton.seatedHeadHeight = 1.08f;
            sitButton.seatForwardOffset = 0f;
            sitButton.seatLateralOffset = 0f;
            sitButton.seatedYawOffset = 0f;
        }

        private static void DisableChairGrab(GameObject chair)
        {
            RemoveComponentsInChildren<Oculus.Interaction.GrabInteractable>(chair);
            RemoveComponentsInChildren<Oculus.Interaction.HandGrab.HandGrabInteractable>(chair);
            RemoveComponentsInChildren<Oculus.Interaction.Grabbable>(chair);
            RemoveComponentsInChildren<Rigidbody>(chair);

            var handGrabChild = chair.transform.Find("HandGrabInteractable");
            if (handGrabChild != null)
            {
                DestroyUnityObject(handGrabChild.gameObject);
            }
        }

        private static void RemoveComponentsInChildren<T>(GameObject target) where T : Component
        {
            var components = target.GetComponentsInChildren<T>(true);
            for (var i = 0; i < components.Length; i++)
            {
                DestroyUnityObject(components[i]);
            }
        }

        private static void DestroyUnityObject(UnityEngine.Object target)
        {
            if (target == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }

        private void EnsureSceneFocusObjects()
        {
            FindSceneChair();
            SetPenVisible(penVisible);
            ApplyPenStyle();
        }

        private static void EnsureCollider(GameObject target)
        {
            if (target.GetComponent<Collider>() != null)
            {
                return;
            }

            var renderers = target.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return;
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            var collider = target.AddComponent<BoxCollider>();
            collider.center = target.transform.InverseTransformPoint(bounds.center);
            var localSize = target.transform.InverseTransformVector(bounds.size);
            collider.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
        }

        private void TogglePen()
        {
            penVisible = !penVisible;
            SetPenVisible(penVisible);
        }

        private void SetPenVisible(bool visible)
        {
            var pen = FindVirtualPen();
            if (pen != null)
            {
                pen.gameObject.SetActive(visible);
            }
        }

        private void CyclePenInkColor()
        {
            penInkColor = GetNextPenInkColor(GetPenInkColor());
            ApplyPenStyle();
        }

        private void ApplyPenStyle()
        {
            var pen = FindVirtualPen();
            if (pen == null)
            {
                return;
            }

            pen.SetInkStyle(penInkColor, penLineWidth);
        }

        private static RoomoraVirtualPen FindVirtualPen()
        {
            var pens = FindObjectsByType<RoomoraVirtualPen>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            return pens.Length > 0 ? pens[0] : null;
        }

        private static Color GetNextPenInkColor(Color current)
        {
            if (IsSimilarColor(current, new Color(1f, 0.72f, 0.18f, 1f)))
            {
                return new Color(0.25f, 0.62f, 1f, 1f);
            }

            if (IsSimilarColor(current, new Color(0.25f, 0.62f, 1f, 1f)))
            {
                return Color.white;
            }

            if (IsSimilarColor(current, Color.white))
            {
                return new Color(1f, 0.2f, 0.16f, 1f);
            }

            if (IsSimilarColor(current, new Color(1f, 0.2f, 0.16f, 1f)))
            {
                return new Color(0.2f, 1f, 0.42f, 1f);
            }

            return new Color(1f, 0.72f, 0.18f, 1f);
        }

        private static string GetPenColorName(Color color)
        {
            if (IsSimilarColor(color, new Color(0.25f, 0.62f, 1f, 1f)))
            {
                return "Blue";
            }

            if (IsSimilarColor(color, Color.white))
            {
                return "White";
            }

            if (IsSimilarColor(color, new Color(1f, 0.2f, 0.16f, 1f)))
            {
                return "Red";
            }

            if (IsSimilarColor(color, new Color(0.2f, 1f, 0.42f, 1f)))
            {
                return "Green";
            }

            return "Yellow";
        }

        private static bool IsSimilarColor(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.08f &&
                Mathf.Abs(a.g - b.g) < 0.08f &&
                Mathf.Abs(a.b - b.b) < 0.08f;
        }

        private void ChangeWindowHour(float delta)
        {
            layout.windowHour = Mathf.Repeat(layout.windowHour + delta, 24f);
            layout.timeOfDay = TimeThemeFromHour(layout.windowHour);
            layout.musicTheme = MusicTheme.Custom;
        }

        private void ApplyAmbience()
        {
            if (ambienceController != null)
            {
                ambienceController.Apply(layout, builder != null ? builder.Palette : null);
            }
        }

        private bool TryGetFloorPoint(Ray ray, out Vector3 point)
        {
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (plane.Raycast(ray, out var enter))
            {
                point = ray.GetPoint(enter);
                return true;
            }

            point = default;
            return false;
        }

        private static TimeOfDayTheme TimeThemeFromHour(float hour)
        {
            if (hour >= 6f && hour < 16.5f)
            {
                return TimeOfDayTheme.Morning;
            }

            if (hour >= 16.5f && hour < 20f)
            {
                return TimeOfDayTheme.Dusk;
            }

            return TimeOfDayTheme.Night;
        }

        private static T NextEnum<T>(T value) where T : struct, Enum
        {
            var values = (T[])Enum.GetValues(typeof(T));
            var index = Array.IndexOf(values, value);
            return values[(index + 1) % values.Length];
        }
    }
}


