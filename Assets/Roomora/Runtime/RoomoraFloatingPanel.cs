using System.Collections.Generic;
using Oculus.Interaction;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Surfaces;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Roomora
{
    public sealed class RoomoraFloatingPanel : MonoBehaviour
    {
        public RoomoraEditorController controller;
        public bool startsVisible = true;
        public bool followCamera;
        public bool useMetaUiSetVisuals = true;
        public bool useHandGrabExamplePanel = true;
        public float wristScale = 0.0024f;
        public Vector3 leftHandOffset = new Vector3(-0.12f, 0.08f, 0.22f);
        public Vector3 fallbackCameraOffset = new Vector3(0f, -0.05f, 1.15f);

        private const string HandGrabExampleTemplateName = "RoomoraHandGrabExampleMenuTemplate";
        private const float PanelWidth = 520f;
        private const float PanelHeight = 700f;
        private const float CanvasMetersPerPixel = 0.0005f;
        private const float PanelSurfaceDepth = 0.02f;
        private const float PanelClipDepth = 0.05f;
        private const float MenuTextScale = 4.2f;
        private const float MenuTextVisualScale = 2.4f;
        private const int SliderLabelBaseFontSize = 52;
        private const float SliderWidth = 620f;
        private const float SliderHeight = 58f;
        private const float SliderHorizontalPadding = 24f;
        private const float SliderTrackHeight = 12f;
        private const float SliderHandleWidth = 32f;
        private const float SliderHandleHeight = 38f;
        private const float SliderLabelYOffset = 44f;
        private const float SliderLabelWidth = 640f;
        private const float SliderLabelHeight = 132f;
        private const HideFlags GeneratedUiHideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild;
        private sealed class PanelButton
        {
            public string Action;
            public Image Background;
            public Color NormalColor;
            public Color ActiveColor;
        }

        private readonly List<PanelButton> buttons = new List<PanelButton>();
        private RoomoraPalette palette;
        private bool isVisible;
        private Text environmentValue;
        private Text musicValue;
        private Text heightLabel;
        private Text penStatusValue;
        private Slider timeSlider;
        private Slider heightSlider;
        private Slider penWidthSlider;
        private bool updatingTimeSlider;
        private bool updatingHeightSlider;
        private bool updatingPenWidthSlider;
        private string lastEnvironmentText;
        private string lastMusicText;
        private string lastPenStatusText;
        private Font panelFont;
        private Material uiSetRoundedMaterialTemplate;
        private bool handGrabPanelPlaced;

        public void Build(RoomoraEditorController targetController, RoomoraPalette targetPalette)
        {
            controller = targetController;
            palette = targetPalette;
            UpgradeSerializedDefaults();
            panelFont = ResolveFont();
            uiSetRoundedMaterialTemplate = ResolveUiSetRoundedMaterial();
            Clear();
            RemoveLegacyRootInteractionComponents();

            if (useHandGrabExamplePanel && TryBuildFromHandGrabExampleTemplate())
            {
                SetVisible(startsVisible);
                RefreshStatus();
                return;
            }

            transform.localScale = useHandGrabExamplePanel ? Vector3.one : Vector3.one * wristScale;

            var panelInteractable = useHandGrabExamplePanel
                ? CreateObject("PanelInteractable", transform)
                : transform;
            var canvasRoot = CreateRect(useHandGrabExamplePanel ? "CanvasPanel" : "RoomoraMetaCanvasRoot", panelInteractable, Vector2.zero, new Vector2(PanelWidth, PanelHeight));
            if (useHandGrabExamplePanel)
            {
                canvasRoot.localScale = Vector3.one * CanvasMetersPerPixel;
            }

            SetHideFlagsRecursively(canvasRoot.gameObject, GeneratedUiHideFlags);
            var canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;
            canvas.overrideSorting = true;
            canvas.worldCamera = Camera.main;
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;

            var scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>();
            scaler.dynamicPixelsPerUnit = 64f;
            scaler.referencePixelsPerUnit = 100f;

            canvasRoot.gameObject.AddComponent<GraphicRaycaster>();
            canvasRoot.gameObject.AddComponent<CanvasGroup>().alpha = 1f;

            var panel = CreateRect("PanelBack", canvasRoot, Vector2.zero, new Vector2(PanelWidth, PanelHeight));
            var panelImage = panel.gameObject.AddComponent<Image>();
            ConfigureUiSetImage(panelImage, new Vector4(18f, 18f, 18f, 18f), new Color(0.06f, 0.07f, 0.08f, 0.94f), new Color(0.34f, 0.36f, 0.4f, 0.72f), 2f);
            panelImage.raycastTarget = false;

            AddText("ROOMORA", panel, new Vector2(0f, 292f), new Vector2(620f, 96f), 64, new Color(1f, 0.78f, 0.42f), FontStyle.Bold);

            var y = 205f;
            AddTimeSlider(panel, new Vector2(0f, y), new Vector2(SliderWidth, SliderHeight));
            y -= 78f;
            AddHeightSlider(panel, new Vector2(0f, y), new Vector2(SliderWidth, SliderHeight));
            y -= 78f;
            AddPenWidthSlider(panel, new Vector2(0f, y), new Vector2(SliderWidth, SliderHeight));
            y -= 78f;
            AddButton(panel, "Color", "pen.color", 0f, y);
            y -= 72f;
            AddButton(panel, "Flow", "window.time.flow", 0f, y);

            penStatusValue = AddText(string.Empty, panel, new Vector2(0f, -205f), new Vector2(620f, 64f), 34, new Color(0.92f, 0.94f, 1f), FontStyle.Bold);
            environmentValue = AddText(string.Empty, panel, new Vector2(0f, -254f), new Vector2(620f, 64f), 34, new Color(0.92f, 0.94f, 1f), FontStyle.Bold);
            musicValue = null;

            SetVisible(startsVisible);
            EnsureMetaCanvasInteraction(canvas, canvasRoot, panelInteractable);
            if (useHandGrabExamplePanel)
            {
                RoomoraHandGrabExampleAdapter.ConfigurePanelGrab(this, panelInteractable);
            }

            RefreshStatus();
            SetHideFlagsRecursively(canvasRoot.gameObject, GeneratedUiHideFlags);
        }

        private bool TryBuildFromHandGrabExampleTemplate()
        {
            var template = FindHandGrabExampleTemplate();
            if (template == null)
            {
                return false;
            }

            transform.localScale = Vector3.one;

            var menuInstance = Instantiate(template, transform, false);
            menuInstance.name = "ISDKMainMenu";
            EnableCopiedMenuAudioSources(menuInstance);
            RemoveCopiedMenuAudioTriggers(menuInstance);
            SetHideFlagsRecursively(menuInstance, GeneratedUiHideFlags);

            var canvasRoot = menuInstance.transform.Find("PanelInteractable/CanvasPanel") as RectTransform;
            if (canvasRoot == null)
            {
                DestroyUnityObject(menuInstance);
                return false;
            }

            var contentRoot = PrepareHandGrabExampleContentRoot(canvasRoot);

            var canvas = canvasRoot.GetComponent<Canvas>();
            if (canvas == null)
            {
                canvas = canvasRoot.gameObject.AddComponent<Canvas>();
            }

            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 30;
            canvas.overrideSorting = true;
            canvas.worldCamera = Camera.main;
            canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;

            var scaler = canvasRoot.GetComponent<CanvasScaler>();
            if (scaler == null)
            {
                scaler = canvasRoot.gameObject.AddComponent<CanvasScaler>();
            }

            scaler.dynamicPixelsPerUnit = 64f;
            scaler.referencePixelsPerUnit = 100f;

            if (canvasRoot.GetComponent<GraphicRaycaster>() == null)
            {
                canvasRoot.gameObject.AddComponent<GraphicRaycaster>();
            }

            var canvasGroup = canvasRoot.GetComponent<CanvasGroup>();
            if (canvasGroup == null)
            {
                canvasGroup = canvasRoot.gameObject.AddComponent<CanvasGroup>();
            }

            canvasGroup.alpha = 1f;

            RebindCopiedPointableCanvas(menuInstance.transform, canvas);
            RebindCopiedPanelInteractable(menuInstance.transform);
            ScaleTemplateText(menuInstance);

            AddText("ROOMORA", contentRoot, new Vector2(0f, 292f), new Vector2(680f, 96f), 64, new Color(1f, 0.78f, 0.42f), FontStyle.Bold);

            var y = 205f;
            AddTimeSlider(contentRoot, new Vector2(0f, y), new Vector2(SliderWidth, SliderHeight));
            y -= 78f;
            AddHeightSlider(contentRoot, new Vector2(0f, y), new Vector2(SliderWidth, SliderHeight));
            y -= 78f;
            AddPenWidthSlider(contentRoot, new Vector2(0f, y), new Vector2(SliderWidth, SliderHeight));
            y -= 78f;
            AddButton(contentRoot, "Color", "pen.color", 0f, y);
            y -= 72f;
            AddButton(contentRoot, "Flow", "window.time.flow", 0f, y);

            penStatusValue = AddText(string.Empty, contentRoot, new Vector2(0f, -205f), new Vector2(680f, 64f), 34, new Color(0.92f, 0.94f, 1f), FontStyle.Bold);
            environmentValue = AddText(string.Empty, contentRoot, new Vector2(0f, -254f), new Vector2(680f, 64f), 34, new Color(0.92f, 0.94f, 1f), FontStyle.Bold);
            musicValue = null;

            SetHideFlagsRecursively(menuInstance, GeneratedUiHideFlags);
            menuInstance.SetActive(true);
            return true;
        }

        private static void ScaleTemplateText(GameObject menuInstance)
        {
            var texts = menuInstance.GetComponentsInChildren<Text>(true);
            for (var i = 0; i < texts.Length; i++)
            {
                var label = texts[i];
                if (label == null)
                {
                    continue;
                }

                label.fontSize = Mathf.RoundToInt(Mathf.Max(label.fontSize, 20) * MenuTextScale);
                var rect = label.rectTransform;
                rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 360f), Mathf.Max(rect.sizeDelta.y, 80f));
                rect.localScale = Vector3.one * MenuTextVisualScale;
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
                label.verticalOverflow = VerticalWrapMode.Overflow;
            }

            var tmpType = System.Type.GetType("TMPro.TMP_Text, Unity.TextMeshPro");
            if (tmpType == null)
            {
                return;
            }

            var fontSizeProperty = tmpType.GetProperty("fontSize");
            var enableWordWrappingProperty = tmpType.GetProperty("enableWordWrapping");
            var components = menuInstance.GetComponentsInChildren(tmpType, true);
            for (var i = 0; i < components.Length; i++)
            {
                var component = components[i] as Component;
                if (component == null || fontSizeProperty == null)
                {
                    continue;
                }

                var current = System.Convert.ToSingle(fontSizeProperty.GetValue(component, null));
                fontSizeProperty.SetValue(component, Mathf.Max(current, 20f) * MenuTextScale, null);
                if (enableWordWrappingProperty != null)
                {
                    enableWordWrappingProperty.SetValue(component, false, null);
                }

                var rect = component.transform as RectTransform;
                if (rect != null)
                {
                    rect.sizeDelta = new Vector2(Mathf.Max(rect.sizeDelta.x, 360f), Mathf.Max(rect.sizeDelta.y, 80f));
                rect.localScale = Vector3.one * MenuTextVisualScale;
                }
            }
        }
        private static void EnableCopiedMenuAudioSources(GameObject menuInstance)
        {
            var audioSources = menuInstance.GetComponentsInChildren<AudioSource>(true);
            for (var i = 0; i < audioSources.Length; i++)
            {
                audioSources[i].enabled = true;
            }
        }

        private static void RemoveCopiedMenuAudioTriggers(GameObject menuInstance)
        {
            var audioTriggers = menuInstance.GetComponentsInChildren<AudioTrigger>(true);
            for (var i = 0; i < audioTriggers.Length; i++)
            {
                DestroyUnityObject(audioTriggers[i]);
            }
        }

        private static GameObject FindHandGrabExampleTemplate()
        {
            var transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (var i = 0; i < transforms.Length; i++)
            {
                if (transforms[i] != null && transforms[i].name == HandGrabExampleTemplateName)
                {
                    return transforms[i].gameObject;
                }
            }

            return null;
        }

        private static void ClearCanvasPanelChildren(RectTransform canvasRoot)
        {
            for (var i = canvasRoot.childCount - 1; i >= 0; i--)
            {
                DestroyUnityObject(canvasRoot.GetChild(i).gameObject);
            }
        }

        private RectTransform PrepareHandGrabExampleContentRoot(RectTransform canvasRoot)
        {
            var content = canvasRoot.Find("UIBackplate+VerticalLayoutGroup") as RectTransform;
            if (content == null)
            {
                content = CreateRect("UIBackplate+VerticalLayoutGroup", canvasRoot, Vector2.zero, new Vector2(680f, 720f));
                var image = content.gameObject.AddComponent<Image>();
                ConfigureUiSetImage(image, new Vector4(18f, 18f, 18f, 18f), new Color(0.06f, 0.07f, 0.08f, 0.94f), new Color(0.34f, 0.36f, 0.4f, 0.72f), 2f);
                image.raycastTarget = false;
            }

            for (var i = content.childCount - 1; i >= 0; i--)
            {
                DestroyUnityObject(content.GetChild(i).gameObject);
            }

            content.anchorMin = new Vector2(0.5f, 0.5f);
            content.anchorMax = new Vector2(0.5f, 0.5f);
            content.pivot = new Vector2(0.5f, 0.5f);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = new Vector2(680f, 720f);
            content.localScale = Vector3.one;

            var verticalLayout = content.GetComponent<VerticalLayoutGroup>();
            if (verticalLayout != null)
            {
                verticalLayout.enabled = false;
            }

            var sizeFitter = content.GetComponent<ContentSizeFitter>();
            if (sizeFitter != null)
            {
                sizeFitter.enabled = false;
            }

            var imageComponent = content.GetComponent<Image>();
            if (imageComponent != null)
            {
                imageComponent.raycastTarget = false;
            }

            return content;
        }

        private static void RebindCopiedPointableCanvas(Transform menuInstance, Canvas canvas)
        {
            var eventSystem = FindAnyObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var eventSystemObject = new GameObject("EventSystem");
                eventSystem = eventSystemObject.AddComponent<EventSystem>();
            }

            var standalone = eventSystem.GetComponent<StandaloneInputModule>();
            if (standalone != null)
            {
                DestroyUnityObject(standalone);
            }

            var inputSystem = eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (inputSystem != null)
            {
                DestroyUnityObject(inputSystem);
            }

            var module = eventSystem.GetComponent<PointableCanvasModule>();
            if (module == null)
            {
                module = eventSystem.gameObject.AddComponent<PointableCanvasModule>();
            }

            module.ExclusiveMode = true;

            var pointableCanvas = menuInstance.GetComponentInChildren<PointableCanvas>(true);
            if (pointableCanvas != null)
            {
                pointableCanvas.InjectCanvas(canvas);
                var wrapper = pointableCanvas.GetComponent<PointableCanvasUnityEventWrapper>();
                if (wrapper != null)
                {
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
            }
        }

        private static void RebindCopiedPanelInteractable(Transform menuInstance)
        {
            var panelInteractable = menuInstance.Find("PanelInteractable");
            if (panelInteractable == null)
            {
                return;
            }

            var grabInteractable = panelInteractable.GetComponent<GrabInteractable>();
            var wrapper = panelInteractable.GetComponent<InteractableUnityEventWrapper>();
            if (grabInteractable != null && wrapper != null)
            {
                wrapper.InjectAllInteractableUnityEventWrapper(grabInteractable);
            }
        }

        private void RemoveLegacyRootInteractionComponents()
        {
            RemoveComponentIfExists<BoxCollider>(gameObject);
            RemoveComponentIfExists<Rigidbody>(gameObject);
            RemoveComponentIfExists<Grabbable>(gameObject);
            RemoveComponentIfExists<GrabFreeTransformer>(gameObject);
            RemoveComponentIfExists<GrabInteractable>(gameObject);
            RemoveComponentIfExists<HandGrabInteractable>(gameObject);
            RemoveComponentIfExists<RayInteractable>(gameObject);
            RemoveComponentIfExists<UnionClippedPlaneSurface>(gameObject);
        }

        private static void RemoveComponentIfExists<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            if (component != null)
            {
                DestroyUnityObject(component);
            }
        }

        private void UpgradeSerializedDefaults()
        {
            startsVisible = true;
            followCamera = false;
            useMetaUiSetVisuals = true;
            useHandGrabExamplePanel = true;

            if (wristScale <= 0.00239f)
            {
                wristScale = 0.0024f;
            }

            if ((leftHandOffset - new Vector3(0.03f, 0.04f, 0.07f)).sqrMagnitude < 0.0001f)
            {
                leftHandOffset = new Vector3(-0.12f, 0.08f, 0.22f);
            }

            if ((fallbackCameraOffset - new Vector3(0f, -0.18f, 1.05f)).sqrMagnitude < 0.0001f)
            {
                fallbackCameraOffset = new Vector3(0f, -0.05f, 1.15f);
            }
        }

        public void SetActiveAction(string action)
        {
            for (var i = 0; i < buttons.Count; i++)
            {
                var color = buttons[i].Action == action ? buttons[i].ActiveColor : buttons[i].NormalColor;
                ApplyUiSetColor(buttons[i].Background, color, new Color(1f, 1f, 1f, 0.24f));
            }
        }

        public void ToggleVisible()
        {
            if (transform.childCount == 0 && controller != null)
            {
                Build(controller, palette);
                SetVisible(true);
                return;
            }

            if (isVisible && !HasVisibleChildren())
            {
                isVisible = false;
            }

            SetVisible(!isVisible);
        }

        private bool HasVisibleChildren()
        {
            for (var i = 0; i < transform.childCount; i++)
            {
                if (transform.GetChild(i).gameObject.activeSelf)
                {
                    return true;
                }
            }

            return false;
        }

        public void SetVisible(bool visible)
        {
            isVisible = visible;
            if (!gameObject.activeSelf)
            {
                gameObject.SetActive(true);
            }

            SetChildrenActive(visible);
            if (visible)
            {
                if (useHandGrabExamplePanel)
                {
                    PlaceHandGrabExamplePanel();
                    handGrabPanelPlaced = true;
                }
                else
                {
                    FollowHandOrCamera();
                }

                RefreshStatus();
            }
        }

        private void SetChildrenActive(bool active)
        {
            for (var i = 0; i < transform.childCount; i++)
            {
                transform.GetChild(i).gameObject.SetActive(active);
            }
        }

        public void RefreshStatus()
        {
            if (controller == null || controller.layout == null)
            {
                return;
            }

            var environmentText = controller.layout.windowScenery + " / " + controller.layout.weatherTheme + " / " + FormatHour(controller.layout.windowHour) + (controller.layout.windowTimeFlow ? " FLOW" : string.Empty);
            if (environmentValue != null && environmentText != lastEnvironmentText)
            {
                environmentValue.text = environmentText;
                lastEnvironmentText = environmentText;
            }

            var musicText = "Music: " + controller.layout.musicTheme;
            if (musicValue != null && musicText != lastMusicText)
            {
                musicValue.text = musicText;
                lastMusicText = musicText;
            }

            var penText = controller.GetPenStatusText();
            if (penStatusValue != null && penText != lastPenStatusText)
            {
                penStatusValue.text = penText;
                lastPenStatusText = penText;
            }

            if (timeSlider != null && !updatingTimeSlider && Mathf.Abs(timeSlider.value - Mathf.Repeat(controller.layout.windowHour, 24f)) > 0.01f)
            {
                updatingTimeSlider = true;
                timeSlider.value = Mathf.Repeat(controller.layout.windowHour, 24f);
                updatingTimeSlider = false;
            }

            var height = controller.GetHeightOffset();
            if (heightLabel != null)
            {
                heightLabel.text = controller.IsSeated() ? "Sit Height" : "Stand Height";
            }

            if (heightSlider != null && !updatingHeightSlider && Mathf.Abs(heightSlider.value - height) > 0.005f)
            {
                updatingHeightSlider = true;
                heightSlider.value = height;
                updatingHeightSlider = false;
            }

            var penWidth = controller.GetPenLineWidth();
            if (penWidthSlider != null && !updatingPenWidthSlider && Mathf.Abs(penWidthSlider.value - penWidth) > 0.001f)
            {
                updatingPenWidthSlider = true;
                penWidthSlider.value = penWidth;
                updatingPenWidthSlider = false;
            }
        }

        private void LateUpdate()
        {
            if (isVisible && (!useHandGrabExamplePanel || !handGrabPanelPlaced))
            {
                FollowHandOrCamera();
                RefreshStatus();
            }
        }

        private void Clear()
        {
            buttons.Clear();
            timeSlider = null;
            heightSlider = null;
            penWidthSlider = null;
            heightLabel = null;
            penStatusValue = null;
            updatingTimeSlider = false;
            updatingHeightSlider = false;
            updatingPenWidthSlider = false;
            lastEnvironmentText = null;
            lastMusicText = null;
            lastPenStatusText = null;
            foreach (var raycaster in GetComponents<GraphicRaycaster>())
            {
                DestroyUnityObject(raycaster);
            }

            foreach (var scaler in GetComponents<CanvasScaler>())
            {
                DestroyUnityObject(scaler);
            }

            foreach (var group in GetComponents<CanvasGroup>())
            {
                DestroyUnityObject(group);
            }

            foreach (var canvas in GetComponents<Canvas>())
            {
                DestroyUnityObject(canvas);
            }

            for (var i = transform.childCount - 1; i >= 0; i--)
            {
                var child = transform.GetChild(i).gameObject;
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }
        }

        private static void DestroyUnityObject(Object target)
        {
            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }

        private void AddButton(RectTransform parent, string label, string action, float x, float y)
        {
            var rect = CreateRect("Button_" + label, parent, new Vector2(x, y), new Vector2(218f, 52f));
            var image = rect.gameObject.AddComponent<Image>();
            ConfigureUiSetImage(image, new Vector4(10f, 10f, 10f, 10f), palette.Button.color, new Color(1f, 1f, 1f, 0.18f), 1.4f);
            image.raycastTarget = true;

            var text = AddText(label, rect, Vector2.zero, new Vector2(300f, 74f), 42, new Color(0.96f, 0.97f, 1f), FontStyle.Bold);
            text.alignment = TextAnchor.MiddleCenter;

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.transition = Selectable.Transition.None;
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.08f, 1f, 1f);
            colors.pressedColor = new Color(0.82f, 0.74f, 0.66f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.32f, 0.28f, 0.24f, 0.45f);
            colors.colorMultiplier = 1f;
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() => HandleButtonClicked(action));

            buttons.Add(new PanelButton
            {
                Action = action,
                Background = image,
                NormalColor = palette.Button.color,
                ActiveColor = palette.ButtonActive.color
            });
        }

        private void AddTimeSlider(RectTransform parent, Vector2 position, Vector2 size)
        {
            timeSlider = CreatePanelSlider(
                "TimeSlider",
                "Time",
                parent,
                position,
                size,
                new Color(1f, 0.75f, 0.32f, 0.95f),
                out _);
            timeSlider.minValue = 0f;
            timeSlider.maxValue = 24f;
            timeSlider.wholeNumbers = false;
            timeSlider.onValueChanged.AddListener(value =>
            {
                if (updatingTimeSlider || controller == null)
                {
                    return;
                }

                controller.SetWindowHour(value);
            });

            if (controller != null && controller.layout != null)
            {
                updatingTimeSlider = true;
                timeSlider.value = Mathf.Repeat(controller.layout.windowHour, 24f);
                updatingTimeSlider = false;
            }
        }

        private void AddHeightSlider(RectTransform parent, Vector2 position, Vector2 size)
        {
            heightSlider = CreatePanelSlider(
                "HeightSlider",
                "Height",
                parent,
                position,
                size,
                new Color(0.34f, 0.76f, 1f, 0.95f),
                out heightLabel);
            heightSlider.minValue = -0.5f;
            heightSlider.maxValue = 0.8f;
            heightSlider.wholeNumbers = false;
            heightSlider.onValueChanged.AddListener(value =>
            {
                if (updatingHeightSlider || controller == null)
                {
                    return;
                }

                controller.SetHeightOffset(value);
            });

            if (controller != null)
            {
                updatingHeightSlider = true;
                heightSlider.value = controller.GetHeightOffset();
                updatingHeightSlider = false;
            }
        }

        private void AddPenWidthSlider(RectTransform parent, Vector2 position, Vector2 size)
        {
            penWidthSlider = CreatePanelSlider(
                "PenWidthSlider",
                "Pen Size",
                parent,
                position,
                size,
                new Color(1f, 0.72f, 0.18f, 0.95f),
                out _);
            penWidthSlider.minValue = 0.006f;
            penWidthSlider.maxValue = 0.06f;
            penWidthSlider.wholeNumbers = false;
            penWidthSlider.onValueChanged.AddListener(value =>
            {
                if (updatingPenWidthSlider || controller == null)
                {
                    return;
                }

                controller.SetPenLineWidth(value);
            });

            if (controller != null)
            {
                updatingPenWidthSlider = true;
                penWidthSlider.value = controller.GetPenLineWidth();
                updatingPenWidthSlider = false;
            }
        }

        private Slider CreatePanelSlider(string name, string labelText, RectTransform parent, Vector2 position, Vector2 size, Color fillColor, out Text label)
        {
            var root = CreateRect(name, parent, position, size);
            var trackWidth = Mathf.Max(120f, size.x - SliderHorizontalPadding * 2f);
            var handleSlideWidth = Mathf.Max(80f, trackWidth - SliderHandleWidth);
            var sliderCenter = new Vector2(0f, -8f);

            var track = CreateRect("Track", root, sliderCenter, new Vector2(trackWidth, SliderTrackHeight));
            var trackImage = track.gameObject.AddComponent<Image>();
            ConfigureUiSetImage(trackImage, new Vector4(6f, 6f, 6f, 6f), new Color(0.18f, 0.2f, 0.24f, 0.92f), new Color(1f, 1f, 1f, 0.12f), 1f);
            trackImage.raycastTarget = true;

            var fillArea = CreateRect("Fill Area", root, sliderCenter, new Vector2(trackWidth, SliderTrackHeight));
            var fill = CreateRect("Fill", fillArea, Vector2.zero, Vector2.zero);
            var fillImage = fill.gameObject.AddComponent<Image>();
            ConfigureUiSetImage(fillImage, new Vector4(6f, 6f, 6f, 6f), fillColor, new Color(1f, 1f, 1f, 0.12f), 1f);
            fillImage.raycastTarget = false;
            StretchToParent(fill);

            var handleArea = CreateRect("Handle Slide Area", root, sliderCenter, new Vector2(handleSlideWidth, 48f));
            var handle = CreateRect("Handle", handleArea, Vector2.zero, new Vector2(SliderHandleWidth, SliderHandleHeight));
            var handleImage = handle.gameObject.AddComponent<Image>();
            ConfigureUiSetImage(handleImage, new Vector4(16f, 16f, 16f, 16f), new Color(0.98f, 0.96f, 0.9f, 1f), fillColor, 2f);
            handleImage.raycastTarget = true;
            ConfigureSliderHandle(handle);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.transition = Selectable.Transition.None;
            slider.targetGraphic = handleImage;
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.direction = Slider.Direction.LeftToRight;

            label = AddSliderLabel(labelText, parent, position + new Vector2(0f, SliderLabelYOffset));
            label.transform.SetAsLastSibling();
            return slider;
        }

        private static void StretchToParent(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
        }

        private static void ConfigureSliderHandle(RectTransform rect)
        {
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
        }
        private void ConfigureUiSetImage(Image image, Vector4 radius, Color fill, Color border, float borderWidth)
        {
            if (!useMetaUiSetVisuals || uiSetRoundedMaterialTemplate == null)
            {
                image.color = fill;
                return;
            }

            var material = new Material(uiSetRoundedMaterialTemplate)
            {
                name = image.gameObject.name + "_MetaUiSetRounded",
                hideFlags = GeneratedUiHideFlags
            };
            image.material = material;
            image.color = Color.white;

            var rounded = image.gameObject.GetComponent<RoomoraRoundedBoxUIProperties>();
            if (rounded == null)
            {
                rounded = image.gameObject.AddComponent<RoomoraRoundedBoxUIProperties>();
            }

            rounded.borderRadius = radius;
            ApplyUiSetColor(image, fill, border, borderWidth);
        }

        private static void ApplyUiSetColor(Image image, Color fill, Color border)
        {
            ApplyUiSetColor(image, fill, border, 1.4f);
        }

        private static void ApplyUiSetColor(Image image, Color fill, Color border, float borderWidth)
        {
            if (image == null)
            {
                return;
            }

            var material = image.material;
            if (material != null && material.shader != null && material.shader.name == "Interaction/RoundedPanelUI")
            {
                material.SetInt("_RenderMode", 1);
                material.SetFloat("_BorderWidth", borderWidth);
                material.SetInt("_FillMode", 0);
                material.SetColor("_FillColorA", fill);
                material.SetColor("_FillColorB", fill);
                material.SetInt("_BorderMode", 0);
                material.SetColor("_BorderColorA", border);
                material.SetColor("_BorderColorB", border);
                image.color = Color.white;
                image.SetAllDirty();
                return;
            }

            image.color = fill;
        }
        private Text AddSliderLabel(string text, RectTransform parent, Vector2 position)
        {
            var rect = CreateRect("SliderLabel_" + text, parent, position, new Vector2(SliderLabelWidth, SliderLabelHeight));
            rect.localScale = Vector3.one * MenuTextVisualScale;
            var label = rect.gameObject.AddComponent<Text>();
            label.text = text;
            label.font = panelFont;
            label.fontSize = Mathf.RoundToInt(SliderLabelBaseFontSize * MenuTextScale);
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(0.96f, 0.97f, 1f);
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }


        private Text AddText(string text, RectTransform parent, Vector2 position, Vector2 size, int fontSize, Color color, FontStyle style)
        {
            var rect = CreateRect("Text", parent, position, size);
            var label = rect.gameObject.AddComponent<Text>();
            label.text = text;
            label.font = panelFont;
            label.fontSize = Mathf.RoundToInt(fontSize * MenuTextScale);
            rect.localScale = Vector3.one * MenuTextVisualScale;
            rect.sizeDelta = new Vector2(Mathf.Max(size.x, fontSize * 14f), Mathf.Max(size.y, fontSize * 3.2f));
            label.fontStyle = style;
            label.color = color;
            label.alignment = TextAnchor.MiddleCenter;
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            label.raycastTarget = false;
            return label;
        }

        private static Transform CreateObject(string name, Transform parent)
        {
            var obj = new GameObject(name);
            if (parent != null && (parent.gameObject.hideFlags & GeneratedUiHideFlags) != 0)
            {
                obj.hideFlags = parent.gameObject.hideFlags;
            }

            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = Vector3.zero;
            obj.transform.localRotation = Quaternion.identity;
            obj.transform.localScale = Vector3.one;
            return obj.transform;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchoredPosition, Vector2 size)
        {
            var obj = new GameObject(name, typeof(RectTransform));
            if (parent != null && (parent.gameObject.hideFlags & GeneratedUiHideFlags) != 0)
            {
                obj.hideFlags = parent.gameObject.hideFlags;
            }

            obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
            return rect;
        }

        private static void SetHideFlagsRecursively(GameObject target, HideFlags flags)
        {
            target.hideFlags = flags;
            for (var i = 0; i < target.transform.childCount; i++)
            {
                SetHideFlagsRecursively(target.transform.GetChild(i).gameObject, flags);
            }
        }

        private void HandleButtonClicked(string action)
        {
            if (controller != null)
            {
                controller.HandlePanelAction(action);
            }
        }

        private void EnsureMetaCanvasInteraction(Canvas canvas, RectTransform canvasRoot, Transform panelInteractable)
        {
            var eventSystem = FindAnyObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var eventSystemObject = new GameObject("EventSystem");
                eventSystem = eventSystemObject.AddComponent<EventSystem>();
            }

            var standalone = eventSystem.GetComponent<StandaloneInputModule>();
            if (standalone != null)
            {
                DestroyUnityObject(standalone);
            }

            var inputSystem = eventSystem.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (inputSystem != null)
            {
                DestroyUnityObject(inputSystem);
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

            var interactionParent = useHandGrabExamplePanel && panelInteractable != null
                ? panelInteractable
                : canvasRoot;
            var pointableObject = interactionParent.Find("CanvasInteractables")?.gameObject;
            if (pointableObject == null)
            {
                pointableObject = new GameObject("CanvasInteractables");
                pointableObject.transform.SetParent(interactionParent, false);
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

            surfaceObject.hideFlags = pointableObject.hideFlags;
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
            var surfaceSize = useHandGrabExamplePanel
                ? new Vector3(PanelWidth * CanvasMetersPerPixel, PanelHeight * CanvasMetersPerPixel, PanelSurfaceDepth)
                : new Vector3(PanelWidth, PanelHeight, 24f);
            surfaceCollider.isTrigger = !useHandGrabExamplePanel;
            surfaceCollider.size = surfaceSize;

            var boundsClipper = surfaceObject.GetComponent<BoundsClipper>();
            if (boundsClipper == null)
            {
                boundsClipper = surfaceObject.AddComponent<BoundsClipper>();
            }

            boundsClipper.Position = Vector3.zero;
            boundsClipper.Size = useHandGrabExamplePanel
                ? new Vector3(surfaceSize.x, surfaceSize.y, PanelClipDepth)
                : new Vector3(PanelWidth, PanelHeight, 24f);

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

            SetHideFlagsRecursively(pointableObject, GeneratedUiHideFlags);
        }

        private static string FormatHour(float hour)
        {
            var totalMinutes = Mathf.RoundToInt(Mathf.Repeat(hour, 24f) * 60f);
            var hours = (totalMinutes / 60) % 24;
            var minutes = totalMinutes % 60;
            return hours.ToString("00") + ":" + minutes.ToString("00");
        }

        private void FollowHandOrCamera()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            if (!followCamera && controller != null && controller.pointerRig != null &&
                controller.pointerRig.TryGetLeftHandPose(out var handPosition, out var handRotation))
            {
                if (transform.parent != null)
                {
                    transform.SetParent(null, true);
                }

                var targetPosition = handPosition + camera.transform.right * leftHandOffset.x + camera.transform.up * leftHandOffset.y + camera.transform.forward * leftHandOffset.z;
                transform.position = targetPosition;
                FaceCamera(targetPosition);
                return;
            }

            if (transform.parent != camera.transform)
            {
                transform.SetParent(camera.transform, false);
            }

            transform.localScale = Vector3.one * wristScale;
            transform.localPosition = fallbackCameraOffset;
            transform.localRotation = Quaternion.identity;

            var canvas = GetComponentInChildren<Canvas>(true);
            if (canvas != null)
            {
                canvas.worldCamera = camera;
            }
        }

        private void PlaceHandGrabExamplePanel()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            transform.SetParent(null, true);
            transform.localScale = Vector3.one;
            var targetPosition = camera.transform.TransformPoint(fallbackCameraOffset);
            transform.position = targetPosition;
            FaceCamera(targetPosition);

            var canvas = GetComponentInChildren<Canvas>(true);
            if (canvas != null)
            {
                canvas.worldCamera = camera;
            }
        }

        private void FaceCamera(Vector3 position)
        {
            var camera = Camera.main;
            if (camera == null)
            {
                return;
            }

            var canvas = GetComponentInChildren<Canvas>(true);
            if (canvas != null)
            {
                canvas.worldCamera = camera;
            }

            var awayFromCamera = position - camera.transform.position;
            if (awayFromCamera.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(awayFromCamera.normalized, Vector3.up);
            }
        }

        private static Font ResolveFont()
        {
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null)
            {
                font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            }

            return font;
        }

        private static Material ResolveUiSetRoundedMaterial()
        {
            var material = Resources.Load<Material>("RoomoraMetaUiSetRoundedPanel");
            if (material != null)
            {
                return material;
            }

            var shader = Shader.Find("Interaction/RoundedPanelUI");
            if (shader == null)
            {
                return null;
            }

            return new Material(shader)
            {
                name = "RoomoraMetaUiSetRoundedPanel_Runtime"
            };
        }
    }

    public sealed class RoomoraRoundedBoxUIProperties : UIBehaviour, IMeshModifier
    {
        public Vector4 borderRadius;

        private Image image;

        protected override void OnEnable()
        {
            image = GetComponent<Image>();
            if (image != null)
            {
                image.SetAllDirty();
            }
        }

        protected override void OnDisable()
        {
            image = null;
        }

        public void ModifyMesh(Mesh mesh)
        {
        }

        public void ModifyMesh(VertexHelper verts)
        {
            if (image == null)
            {
                image = GetComponent<Image>();
                if (image == null)
                {
                    return;
                }
            }

            var rectTransform = (RectTransform)transform;
            var rect = rectTransform.rect;
            var vertex = new UIVertex();

            for (var i = 0; i < verts.currentVertCount; i++)
            {
                verts.PopulateUIVertex(ref vertex, i);
                var uv0 = vertex.uv0;
                uv0.z = Mathf.Abs(rect.width);
                uv0.w = Mathf.Abs(rect.height);
                vertex.uv0 = uv0;
                vertex.uv1 = borderRadius * 0.5f;
                verts.SetUIVertex(vertex, i);
            }
        }
    }
}










