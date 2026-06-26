using System.Collections.Generic;
using Oculus.Interaction;
using UnityEngine;
using UnityEngine.Events;

namespace Roomora
{
    public sealed class RoomoraVirtualPen : MonoBehaviour
    {
        public RoomoraPointerRig pointerRig;
        public Transform tip;
        public float grabDistance = 0.22f;
        public float grabThreshold = 0.55f;
        public float releaseThreshold = 0.28f;
        public float drawThreshold = 0.35f;
        public float minPointDistance = 0.015f;
        public float lineWidth = 0.02f;
        public float heldControllerMaxDistance = 0.9f;
        public AudioClip writingClip;
        public float writingVolume = 0.16f;
        public Color inkColor = new Color(1f, 0.72f, 0.18f, 1f);

        private readonly List<Vector3> strokePoints = new List<Vector3>();
        private readonly HashSet<int> selectedPointers = new HashSet<int>();
        private bool held;
        private bool heldByLeft;
        private bool drawing;
        private LineRenderer activeStroke;
        private AudioSource writingSource;
        private PointableUnityEventWrapper pointableWrapper;

        private void Awake()
        {
            EnsureReferences();
            EnsureCollider();
            ConfigureNonBlockingPhysics();
            EnsureWritingAudio();
        }

        private void OnEnable()
        {
            ConfigureNonBlockingPhysics();
            EnsureWritingAudio();
            EnsureSdkEventHooks();
        }

        private void OnDisable()
        {
            UpdateWritingAudio(false);
            UpdateDrawing(false);
            selectedPointers.Clear();
            held = false;
        }

        private void Update()
        {
            EnsureReferences();
            EnsureSdkEventHooks();
            ConfigureNonBlockingPhysics();
            EnsureWritingAudio();
            UpdateHeldController();
            UpdateDrawing(IsPenSelectedOrHeld() && TryResolveDrawingController(out heldByLeft));
        }

        public void ConfigureNonBlockingPhysics()
        {
            var rigidbody = GetComponent<Rigidbody>();
            if (rigidbody != null)
            {
                rigidbody.isKinematic = true;
                rigidbody.useGravity = false;
                rigidbody.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rigidbody.interpolation = RigidbodyInterpolation.Interpolate;
            }

            var colliders = GetComponentsInChildren<Collider>(true);
            for (var i = 0; i < colliders.Length; i++)
            {
                var current = colliders[i];
                if (current == null)
                {
                    continue;
                }

                current.isTrigger = true;
            }
        }

        public void SetInkStyle(Color color, float width)
        {
            inkColor = color;
            lineWidth = Mathf.Clamp(width, 0.004f, 0.08f);
        }

        private void ApplyStyleToStroke(LineRenderer stroke, Color color, float width)
        {
            if (stroke == null)
            {
                return;
            }

            stroke.startWidth = width;
            stroke.endWidth = width;
            stroke.startColor = color;
            stroke.endColor = color;
            stroke.sharedMaterial = CreateInkMaterial(color);
        }

        private void UpdateHeldController()
        {
            if (selectedPointers.Count > 0)
            {
                held = true;
                return;
            }

            if (held && TryGetControllerPose(heldByLeft, out var heldPosition, out _) &&
                IsControllerHoldingOrDrawing(heldByLeft) &&
                Vector3.Distance(heldPosition, GetGrabTargetPosition()) <= heldControllerMaxDistance)
            {
                return;
            }

            held = false;
            var leftScore = GetHoldScore(true);
            var rightScore = GetHoldScore(false);
            if (leftScore <= 0f && rightScore <= 0f)
            {
                return;
            }

            held = true;
            heldByLeft = leftScore >= rightScore;
        }

        private float GetHoldScore(bool left)
        {
            if (!IsControllerHoldingOrDrawing(left) || !TryGetControllerPose(left, out var position, out _))
            {
                return 0f;
            }

            var distance = Vector3.Distance(position, GetGrabTargetPosition());
            if (distance > heldControllerMaxDistance)
            {
                return 0f;
            }

            var input = Mathf.Max(GetGripValue(left), GetTriggerValue(left));
            return input + Mathf.InverseLerp(heldControllerMaxDistance, 0f, distance);
        }

        private bool IsControllerHoldingOrDrawing(bool left)
        {
            return GetGripValue(left) >= releaseThreshold || GetTriggerValue(left) >= drawThreshold;
        }

        private void UpdateDrawing(bool shouldDraw)
        {
            if (tip == null)
            {
                UpdateWritingAudio(false);
                return;
            }

            if (!shouldDraw)
            {
                UpdateWritingAudio(false);
                drawing = false;
                activeStroke = null;
                strokePoints.Clear();
                return;
            }

            UpdateWritingAudio(true);
            if (!drawing)
            {
                drawing = true;
                activeStroke = CreateStroke();
                strokePoints.Clear();
                AddStrokePoint(tip.position);
                AddStrokePoint(tip.position + GetVisibleDotOffset());
                return;
            }

            if (strokePoints.Count == 0 ||
                Vector3.Distance(strokePoints[strokePoints.Count - 1], tip.position) >= minPointDistance)
            {
                AddStrokePoint(tip.position);
            }
        }

        private void AddStrokePoint(Vector3 point)
        {
            strokePoints.Add(point);
            activeStroke.positionCount = strokePoints.Count;
            activeStroke.SetPosition(strokePoints.Count - 1, point);
        }

        private LineRenderer CreateStroke()
        {
            var stroke = new GameObject("RoomoraInkStroke");
            stroke.transform.SetParent(null, true);
            var line = stroke.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 4;
            line.numCornerVertices = 4;
            line.widthMultiplier = 1f;
            ApplyStyleToStroke(line, inkColor, lineWidth);
            return line;
        }

        private static Material CreateInkMaterial(Color color)
        {
            var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var material = new Material(shader)
            {
                name = "Roomora Virtual Pen Ink"
            };

            material.color = color;
            if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }

            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }

            return material;
        }

        private void UpdateWritingAudio(bool writing)
        {
            if (!writing)
            {
                if (writingSource != null && writingSource.isPlaying)
                {
                    writingSource.Stop();
                }

                return;
            }

            EnsureWritingAudio();
            if (!writingSource.isPlaying)
            {
                writingSource.Play();
            }
        }

        private void EnsureWritingAudio()
        {
            if (writingSource == null)
            {
                var parent = tip != null ? tip : transform;
                var existing = parent.Find("RoomoraWritingAudio");
                var audioObject = existing != null ? existing.gameObject : new GameObject("RoomoraWritingAudio");
                audioObject.transform.SetParent(parent, false);
                audioObject.transform.localPosition = Vector3.zero;
                audioObject.transform.localRotation = Quaternion.identity;
                audioObject.transform.localScale = Vector3.one;
                writingSource = audioObject.GetComponent<AudioSource>();
                if (writingSource == null)
                {
                    writingSource = audioObject.AddComponent<AudioSource>();
                }
            }

            if (writingClip == null)
            {
                writingClip = Resources.Load<AudioClip>("SFX/RoomoraPencilWrite");
            }

            if (writingClip == null)
            {
                writingClip = CreateDefaultWritingClip();
            }

            writingSource.clip = writingClip;
            writingSource.loop = true;
            writingSource.playOnAwake = false;
            writingSource.spatialBlend = 0.65f;
            writingSource.rolloffMode = AudioRolloffMode.Linear;
            writingSource.minDistance = 0.04f;
            writingSource.maxDistance = 2.4f;
            writingSource.volume = writingVolume;
            writingSource.pitch = 1.08f;
        }

        private static AudioClip CreateDefaultWritingClip()
        {
            const int frequency = 22050;
            const float duration = 0.22f;
            var samples = Mathf.CeilToInt(frequency * duration);
            var data = new float[samples];
            var seed = 0.37f;
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)frequency;
                seed = Mathf.Repeat(seed * 12.9898f + 78.233f, 1f);
                var scratch = seed * 2f - 1f;
                var rasp = Mathf.Sin(2f * Mathf.PI * 1350f * t) * 0.14f +
                    Mathf.Sin(2f * Mathf.PI * 2200f * t) * 0.08f;
                var envelope = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 11f * t);
                data[i] = (scratch * 0.11f + rasp) * envelope;
            }

            var clip = AudioClip.Create("RoomoraDefaultWritingLoop", samples, 1, frequency, false);
            clip.SetData(data, 0);
            return clip;
        }

        private Vector3 GetVisibleDotOffset()
        {
            var axis = transform.right;
            if (axis.sqrMagnitude < 0.0001f)
            {
                axis = Vector3.up;
            }

            return axis.normalized * 0.002f;
        }

        private bool IsPenSelectedOrHeld()
        {
            return selectedPointers.Count > 0 || held;
        }

        private bool TryResolveDrawingController(out bool left)
        {
            var leftTrigger = GetTriggerValue(true);
            var rightTrigger = GetTriggerValue(false);
            if (leftTrigger < drawThreshold && rightTrigger < drawThreshold)
            {
                left = heldByLeft;
                return false;
            }

            if (leftTrigger >= drawThreshold && rightTrigger < drawThreshold)
            {
                left = true;
                return true;
            }

            if (rightTrigger >= drawThreshold && leftTrigger < drawThreshold)
            {
                left = false;
                return true;
            }

            left = IsLeftControllerCloserToPen();
            return true;
        }

        private bool IsLeftControllerCloserToPen()
        {
            var target = GetGrabTargetPosition();
            var leftValid = TryGetControllerPose(true, out var leftPosition, out _);
            var rightValid = TryGetControllerPose(false, out var rightPosition, out _);
            if (leftValid && rightValid)
            {
                return Vector3.SqrMagnitude(leftPosition - target) <= Vector3.SqrMagnitude(rightPosition - target);
            }

            return leftValid || heldByLeft;
        }

        private void OnSdkSelect(PointerEvent pointerEvent)
        {
            selectedPointers.Add(pointerEvent.Identifier);
            held = true;
            heldByLeft = IsLeftControllerCloserToPen();
        }

        private void OnSdkUnselect(PointerEvent pointerEvent)
        {
            selectedPointers.Remove(pointerEvent.Identifier);
            if (selectedPointers.Count == 0)
            {
                held = false;
                UpdateDrawing(false);
            }
        }

        private bool TryGetHeldControllerPose(out Vector3 position, out Quaternion rotation)
        {
            return TryGetControllerPose(heldByLeft, out position, out rotation);
        }

        private Vector3 GetGrabTargetPosition()
        {
            return tip != null ? tip.position : transform.position;
        }

        private bool TryGetControllerPose(bool left, out Vector3 position, out Quaternion rotation)
        {
            if (pointerRig != null && pointerRig.TryGetControllerPose(left, out position, out rotation))
            {
                return true;
            }

            var controller = left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
            if (OVRInput.IsControllerConnected(controller))
            {
                var localPosition = OVRInput.GetLocalControllerPosition(controller);
                var localRotation = OVRInput.GetLocalControllerRotation(controller);
                if (pointerRig != null)
                {
                    position = pointerRig.transform.TransformPoint(localPosition);
                    rotation = pointerRig.transform.rotation * localRotation;
                }
                else
                {
                    position = localPosition;
                    rotation = localRotation;
                }

                return true;
            }

                position = default;
                rotation = default;
                return false;
            }

        private static float GetGripValue(bool left)
        {
            var controller = left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
            return OVRInput.Get(OVRInput.Button.PrimaryHandTrigger, controller)
                ? 1f
                : OVRInput.Get(OVRInput.Axis1D.PrimaryHandTrigger, controller);
        }

        private static float GetTriggerValue(bool left)
        {
            var controller = left ? OVRInput.Controller.LTouch : OVRInput.Controller.RTouch;
            return OVRInput.Get(OVRInput.Button.PrimaryIndexTrigger, controller)
                ? 1f
                : OVRInput.Get(OVRInput.Axis1D.PrimaryIndexTrigger, controller);
        }

        private void EnsureReferences()
        {
            if (pointerRig == null)
            {
                pointerRig = FindFirstObjectByType<RoomoraPointerRig>();
            }

            if (tip == null)
            {
                var tipTransform = transform.Find("PenTip");
                if (tipTransform != null)
                {
                    tip = tipTransform;
                }
            }
        }

        private void EnsureSdkEventHooks()
        {
            var wrapper = GetComponent<PointableUnityEventWrapper>();
            if (wrapper == null || wrapper == pointableWrapper)
            {
                return;
            }

            if (pointableWrapper != null)
            {
                RemoveSdkEventHooks(pointableWrapper);
            }

            pointableWrapper = wrapper;
            EnsurePointableEvents(pointableWrapper);
            pointableWrapper.WhenSelect.RemoveListener(OnSdkSelect);
            pointableWrapper.WhenSelect.AddListener(OnSdkSelect);
            pointableWrapper.WhenUnselect.RemoveListener(OnSdkUnselect);
            pointableWrapper.WhenUnselect.AddListener(OnSdkUnselect);
            pointableWrapper.WhenCancel.RemoveListener(OnSdkUnselect);
            pointableWrapper.WhenCancel.AddListener(OnSdkUnselect);
        }

        private void RemoveSdkEventHooks(PointableUnityEventWrapper wrapper)
        {
            wrapper.WhenSelect.RemoveListener(OnSdkSelect);
            wrapper.WhenUnselect.RemoveListener(OnSdkUnselect);
            wrapper.WhenCancel.RemoveListener(OnSdkUnselect);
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

        private void EnsureCollider()
        {
            var collider = GetComponent<CapsuleCollider>();
            if (collider == null)
            {
                collider = gameObject.AddComponent<CapsuleCollider>();
            }

            collider.isTrigger = true;
            collider.direction = 0;
            collider.radius = 0.045f;
            collider.height = 0.78f;
            collider.center = new Vector3(0.17f, 0f, 0f);
        }
    }
}
