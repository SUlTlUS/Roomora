using Oculus.Interaction;
using UnityEngine;

namespace Roomora
{
    public sealed class RoomoraMetaTeleportLocomotion : MonoBehaviour
    {
        public const float MinHeightOffset = -0.5f;
        public const float MaxHeightOffset = 0.8f;

        public RoomoraPointerRig pointerRig;
        public Camera headCamera;
        public OVRInput.Controller teleportController = OVRInput.Controller.LTouch;
        public OVRInput.Controller snapTurnController = OVRInput.Controller.RTouch;
        public bool preferMetaXrSdk = true;
        public float activationThreshold = 0.72f;
        public float releaseThreshold = 0.25f;
        public float snapTurnDegrees = 30f;
        public float snapTurnActivationThreshold = 0.56f;
        public float snapTurnResetThreshold = 0.28f;
        public float snapTurnHorizontalBias = 0.12f;
        public float maxDistance = 8f;
        public float minTeleportDistance = 2f;
        public float maxTeleportDistance = 10f;
        public bool useGestureTeleportDistance = true;
        public float gestureNearPitch = -0.65f;
        public float gestureFarPitch = 0.35f;
        public float moveSpeed = 1.35f;
        public float moveDeadZone = 0.22f;
        public float heightOffset;
        public float standingHeightOffset;
        public float seatedHeightOffset;
        public AudioClip walkingClip;
        public AudioClip[] walkingClips;
        public float walkingVolume = 0.34f;
        public float walkingStepInterval = 0.46f;
        public Vector2 roomXBounds = new Vector2(-2.35f, 2.35f);
        public Vector2 roomZBounds = new Vector2(-2.9f, 2.9f);
        public float arcVelocity = 5.5f;
        public float arcGravity = 7.5f;
        public float floorHeight = 0f;
        public LayerMask collisionMask = ~0;
        public float playerRadius = 0.28f;
        public float playerHeight = 1.65f;
        public float playerCollisionSkin = 0.03f;
        public float floorColliderIgnoreHeight = 0.12f;
        public Color validColor = new Color(0.1f, 0.8f, 1f, 0.92f);
        public Color invalidColor = new Color(1f, 0.25f, 0.18f, 0.82f);
        public bool seatedLock;

        private const int ArcSegments = 18;
        private LineRenderer arcRenderer;
        private GameObject marker;
        private bool aiming;
        private bool snapTurnWaitingForReset;
        private bool hasValidTarget;
        private Vector3 targetPoint;
        private float currentGestureDistance;
        private AudioSource walkingSource;
        private float nextWalkingStepTime;
        private int walkingClipIndex;

        public float CurrentTeleportDistance => useGestureTeleportDistance ? currentGestureDistance : maxDistance;

        private void Awake()
        {
            UpgradeSerializedDefaults();
            EnsureReferences();
            EnsureVisuals();
            EnsureWalkingAudio();
            ApplyHeightOffset();
            SetVisuals(false);
        }

        private void UpgradeSerializedDefaults()
        {
            if (Mathf.Approximately(snapTurnActivationThreshold, 0.72f))
            {
                snapTurnActivationThreshold = 0.56f;
            }

            if (snapTurnHorizontalBias <= 0.001f)
            {
                snapTurnHorizontalBias = 0.12f;
            }

            if (!Mathf.Approximately(heightOffset, 0f) &&
                Mathf.Approximately(standingHeightOffset, 0f) &&
                Mathf.Approximately(seatedHeightOffset, 0f))
            {
                standingHeightOffset = Mathf.Clamp(heightOffset, MinHeightOffset, MaxHeightOffset);
            }

            standingHeightOffset = Mathf.Clamp(standingHeightOffset, MinHeightOffset, MaxHeightOffset);
            seatedHeightOffset = Mathf.Clamp(seatedHeightOffset, MinHeightOffset, MaxHeightOffset);
            heightOffset = GetActiveHeightOffset();
        }

        private void Update()
        {
            EnsureReferences();
            if (seatedLock)
            {
                EndAim(false);
                UpdateSnapTurn();
                UpdateWalkingAudio(false);
                return;
            }

            UpdateSnapTurn();
            UpdateWalkingAudio(UpdateMove());

            if (!TryGetActivation(out var activation))
            {
                EndAim(false);
                return;
            }

            var wantsTeleport = activation >= activationThreshold;
            if (wantsTeleport)
            {
                aiming = true;
                UpdateAim();
                return;
            }

            if (aiming && activation <= releaseThreshold)
            {
                EndAim(hasValidTarget);
            }
            else if (aiming)
            {
                UpdateAim();
            }
        }

        private void UpdateSnapTurn()
        {
            if (!TryGetRightStick(out var axis))
            {
                snapTurnWaitingForReset = false;
                return;
            }

            var x = axis.x;
            var absX = Mathf.Abs(axis.x);
            var absY = Mathf.Abs(axis.y);
            if (absX <= absY + snapTurnHorizontalBias)
            {
                if (snapTurnWaitingForReset && absX <= snapTurnResetThreshold)
                {
                    snapTurnWaitingForReset = false;
                }

                return;
            }

            if (snapTurnWaitingForReset)
            {
                if (absX <= snapTurnResetThreshold)
                {
                    snapTurnWaitingForReset = false;
                }

                return;
            }

            if (x >= snapTurnActivationThreshold)
            {
                SnapTurn(snapTurnDegrees);
                snapTurnWaitingForReset = true;
            }
            else if (x <= -snapTurnActivationThreshold)
            {
                SnapTurn(-snapTurnDegrees);
                snapTurnWaitingForReset = true;
            }
        }

        private void SnapTurn(float degrees)
        {
            EnsureReferences();
            var pivot = headCamera != null ? headCamera.transform.position : transform.position;
            transform.RotateAround(pivot, Vector3.up, degrees);
            ClampRigToRoom();
        }

        private bool UpdateMove()
        {
            if (!TryGetRightStick(out var axis))
            {
                return false;
            }

            var absX = Mathf.Abs(axis.x);
            var absY = Mathf.Abs(axis.y);
            if (absY <= moveDeadZone || absX > absY + snapTurnHorizontalBias)
            {
                return false;
            }

            var basis = headCamera != null ? headCamera.transform.forward : transform.forward;
            var forward = new Vector3(basis.x, 0f, basis.z);
            if (forward.sqrMagnitude < 0.0001f)
            {
                return false;
            }

            forward.Normalize();
            var delta = forward * (axis.y * moveSpeed * Time.deltaTime);
            if (!TryMoveRig(delta))
            {
                return false;
            }

            ClampRigToRoom();
            return true;
        }

        public void SetHeightOffset(float offset)
        {
            if (seatedLock)
            {
                seatedHeightOffset = Mathf.Clamp(offset, MinHeightOffset, MaxHeightOffset);
            }
            else
            {
                standingHeightOffset = Mathf.Clamp(offset, MinHeightOffset, MaxHeightOffset);
            }

            heightOffset = GetActiveHeightOffset();
            ApplyHeightOffset();
        }

        public float GetActiveHeightOffset()
        {
            return seatedLock ? seatedHeightOffset : standingHeightOffset;
        }

        public void SetSeatedLock(bool locked)
        {
            seatedLock = locked;
            heightOffset = GetActiveHeightOffset();
            ApplyHeightOffset();
            if (seatedLock)
            {
                EndAim(false);
                UpdateWalkingAudio(false);
            }
        }

        public void MoveRigForHeadPose(Vector3 targetHeadPosition, float targetYawDegrees)
        {
            EnsureReferences();
            if (headCamera == null)
            {
                transform.position = targetHeadPosition;
                transform.rotation = Quaternion.Euler(0f, targetYawDegrees, 0f);
                ClampRigToRoom();
                return;
            }

            transform.rotation = Quaternion.Euler(0f, targetYawDegrees, 0f);
            var delta = targetHeadPosition - headCamera.transform.position;
            transform.position += delta;
            ClampRigToRoom();
        }

        private void ApplyHeightOffset()
        {
            EnsureReferences();
            var manager = GetComponent<OVRManager>() ?? GetComponentInParent<OVRManager>();
            if (manager != null)
            {
                manager.headPoseRelativeOffsetTranslation = Vector3.zero;
                ApplyOfficialTrackingSpaceHeightOffset(manager.transform);
            }

            if (pointerRig != null)
            {
                pointerRig.SetHeightOffset(heightOffset);
            }
        }

        private void ApplyOfficialTrackingSpaceHeightOffset(Transform root)
        {
            if (root == null)
            {
                return;
            }

            var transforms = root.GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < transforms.Length; i++)
            {
                var candidate = transforms[i];
                if (candidate == null || candidate.name != "TrackingSpace")
                {
                    continue;
                }

                if (pointerRig != null && candidate.IsChildOf(pointerRig.transform))
                {
                    continue;
                }

                var localPosition = candidate.localPosition;
                localPosition.y = heightOffset;
                candidate.localPosition = localPosition;
            }
        }

        private void UpdateWalkingAudio(bool walking)
        {
            EnsureWalkingAudio();
            if (walking)
            {
                PlayWalkingStepIfReady();
            }
            else
            {
                walkingSource.Stop();
                nextWalkingStepTime = 0f;
            }
        }

        private void EnsureWalkingAudio()
        {
            if (walkingSource == null)
            {
                var existing = transform.Find("RoomoraWalkingAudio");
                var audioObject = existing != null ? existing.gameObject : new GameObject("RoomoraWalkingAudio");
                audioObject.transform.SetParent(transform, false);
                walkingSource = audioObject.GetComponent<AudioSource>();
                if (walkingSource == null)
                {
                    walkingSource = audioObject.AddComponent<AudioSource>();
                }
            }

            if (walkingClip == null)
            {
                walkingClip = Resources.Load<AudioClip>("SFX/RoomoraFootsteps");
            }

            if (walkingClips == null || walkingClips.Length == 0)
            {
                walkingClips = Resources.LoadAll<AudioClip>("SFX/Footsteps");
            }

            if (walkingClip == null && (walkingClips == null || walkingClips.Length == 0))
            {
                walkingClip = CreateDefaultWalkingClip();
            }

            walkingSource.clip = walkingClip;
            walkingSource.loop = false;
            walkingSource.playOnAwake = false;
            walkingSource.spatialBlend = 0.15f;
            walkingSource.volume = walkingVolume;
        }

        private void PlayWalkingStepIfReady()
        {
            if (Time.time < nextWalkingStepTime)
            {
                return;
            }

            var clip = GetNextWalkingClip();
            if (clip == null)
            {
                return;
            }

            walkingSource.pitch = 1f + ((walkingClipIndex % 3) - 1) * 0.03f;
            walkingSource.PlayOneShot(clip, walkingVolume);
            nextWalkingStepTime = Time.time + Mathf.Max(0.18f, walkingStepInterval);
        }

        private AudioClip GetNextWalkingClip()
        {
            if (walkingClips != null && walkingClips.Length > 0)
            {
                var clip = walkingClips[walkingClipIndex % walkingClips.Length];
                walkingClipIndex = (walkingClipIndex + 1) % walkingClips.Length;
                return clip;
            }

            return walkingClip;
        }

        private static AudioClip CreateDefaultWalkingClip()
        {
            const int frequency = 22050;
            const float duration = 0.62f;
            var samples = Mathf.CeilToInt(frequency * duration);
            var data = new float[samples];
            for (var i = 0; i < samples; i++)
            {
                var t = i / (float)frequency;
                var stepA = Mathf.Exp(-Mathf.Pow((t - 0.08f) * 34f, 2f));
                var stepB = Mathf.Exp(-Mathf.Pow((t - 0.39f) * 34f, 2f));
                var lowTone = Mathf.Sin(2f * Mathf.PI * 92f * t);
                var click = Mathf.Sin(2f * Mathf.PI * 310f * t);
                data[i] = (lowTone * 0.14f + click * 0.035f) * (stepA + stepB);
            }

            var clip = AudioClip.Create("RoomoraDefaultWalkLoop", samples, 1, frequency, false);
            clip.SetData(data, 0);
            return clip;
        }

        public bool TeleportTo(Vector3 worldPoint)
        {
            EnsureReferences();
            if (headCamera == null)
            {
                return false;
            }

            var headPosition = headCamera.transform.position;
            var delta = new Vector3(worldPoint.x - headPosition.x, 0f, worldPoint.z - headPosition.z);
            if (!IsPlayerCapsuleClear(headPosition + delta))
            {
                return false;
            }

            transform.position += delta;
            ClampRigToRoom();
            return true;
        }

        public void AdjustTeleportDistance(float delta)
        {
            maxDistance = Mathf.Clamp(maxDistance + delta, minTeleportDistance, maxTeleportDistance);
            arcVelocity = Mathf.Clamp(3.5f + maxDistance * 0.28f, 4f, 7f);
        }

        public void SetTeleportDistance(float distance)
        {
            maxDistance = Mathf.Clamp(distance, minTeleportDistance, maxTeleportDistance);
            arcVelocity = Mathf.Clamp(3.5f + maxDistance * 0.28f, 4f, 7f);
        }

        private void ClampRigToRoom()
        {
            EnsureReferences();
            if (headCamera == null)
            {
                var position = transform.position;
                position.x = Mathf.Clamp(position.x, roomXBounds.x, roomXBounds.y);
                position.z = Mathf.Clamp(position.z, roomZBounds.x, roomZBounds.y);
                transform.position = position;
                return;
            }

            var head = headCamera.transform.position;
            var offset = Vector3.zero;
            if (head.x < roomXBounds.x)
            {
                offset.x = roomXBounds.x - head.x;
            }
            else if (head.x > roomXBounds.y)
            {
                offset.x = roomXBounds.y - head.x;
            }

            if (head.z < roomZBounds.x)
            {
                offset.z = roomZBounds.x - head.z;
            }
            else if (head.z > roomZBounds.y)
            {
                offset.z = roomZBounds.y - head.z;
            }

            transform.position += offset;
        }

        private void UpdateAim()
        {
            if (!TryGetControllerPose(out var origin, out var rotation))
            {
                hasValidTarget = false;
                SetVisuals(false);
                return;
            }

            var forward = rotation * Vector3.forward;
            var gestureDistance = ResolveTeleportDistance(forward);
            hasValidTarget = TryFindTeleportTarget(origin, forward, gestureDistance, out targetPoint);
            DrawArc(origin, targetPoint, hasValidTarget, gestureDistance);
            SetVisuals(true);
        }

        private void EndAim(bool commit)
        {
            if (commit && hasValidTarget)
            {
                TeleportTo(targetPoint);
            }

            aiming = false;
            hasValidTarget = false;
            SetVisuals(false);
        }

        private float ResolveTeleportDistance(Vector3 forward)
        {
            if (!useGestureTeleportDistance)
            {
                currentGestureDistance = Mathf.Clamp(maxDistance, minTeleportDistance, maxTeleportDistance);
                return currentGestureDistance;
            }

            var minPitch = Mathf.Min(gestureNearPitch, gestureFarPitch);
            var maxPitch = Mathf.Max(gestureNearPitch, gestureFarPitch);
            var t = Mathf.InverseLerp(minPitch, maxPitch, forward.normalized.y);
            currentGestureDistance = Mathf.Lerp(minTeleportDistance, maxTeleportDistance, t);
            return currentGestureDistance;
        }

        private bool TryFindTeleportTarget(Vector3 origin, Vector3 direction, float gestureDistance, out Vector3 point)
        {
            direction = direction.normalized;
            var clampedDistance = Mathf.Clamp(maxDistance, minTeleportDistance, maxTeleportDistance);
            var ray = new Ray(origin, direction);

            if (Physics.Raycast(ray, out var hit, clampedDistance, collisionMask, QueryTriggerInteraction.Ignore))
            {
                point = hit.point;
                return Vector3.Angle(hit.normal, Vector3.up) <= 45f && IsPlayerCapsuleClear(point);
            }

            var plane = new Plane(Vector3.up, new Vector3(0f, floorHeight, 0f));
            if (plane.Raycast(ray, out var enter) && enter > 0.25f && enter <= clampedDistance)
            {
                point = ray.GetPoint(enter);
                return IsPlayerCapsuleClear(point);
            }

            point = ray.GetPoint(clampedDistance);
            return false;
        }

        private bool TryMoveRig(Vector3 delta)
        {
            if (delta.sqrMagnitude <= 0.000001f)
            {
                return false;
            }

            EnsureReferences();
            var headPosition = headCamera != null ? headCamera.transform.position : transform.position;
            if (CanSweepPlayerCapsule(headPosition, delta) && IsPlayerCapsuleClear(headPosition + delta))
            {
                transform.position += delta;
                return true;
            }

            var xDelta = new Vector3(delta.x, 0f, 0f);
            var zDelta = new Vector3(0f, 0f, delta.z);
            var moved = false;
            if (xDelta.sqrMagnitude > 0.000001f &&
                CanSweepPlayerCapsule(headPosition, xDelta) &&
                IsPlayerCapsuleClear(headPosition + xDelta))
            {
                transform.position += xDelta;
                headPosition += xDelta;
                moved = true;
            }

            if (zDelta.sqrMagnitude > 0.000001f &&
                CanSweepPlayerCapsule(headPosition, zDelta) &&
                IsPlayerCapsuleClear(headPosition + zDelta))
            {
                transform.position += zDelta;
                moved = true;
            }

            return moved;
        }

        private bool CanSweepPlayerCapsule(Vector3 headPosition, Vector3 delta)
        {
            var distance = delta.magnitude;
            if (distance <= 0.0001f)
            {
                return true;
            }

            GetPlayerCapsule(headPosition, out var bottom, out var top, out var radius);
            var hits = Physics.CapsuleCastAll(
                bottom,
                top,
                radius,
                delta / distance,
                distance + playerCollisionSkin,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            for (var i = 0; i < hits.Length; i++)
            {
                var collider = hits[i].collider;
                if (IsBlockingCollider(collider))
                {
                    return false;
                }
            }

            return true;
        }

        private bool IsPlayerCapsuleClear(Vector3 headPosition)
        {
            GetPlayerCapsule(headPosition, out var bottom, out var top, out var radius);
            var colliders = Physics.OverlapCapsule(
                bottom,
                top,
                radius,
                collisionMask,
                QueryTriggerInteraction.Ignore);

            for (var i = 0; i < colliders.Length; i++)
            {
                if (IsBlockingCollider(colliders[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private void GetPlayerCapsule(Vector3 headPosition, out Vector3 bottom, out Vector3 top, out float radius)
        {
            radius = Mathf.Max(0.05f, playerRadius);
            var height = Mathf.Max(radius * 2f, playerHeight);
            var xz = new Vector3(headPosition.x, 0f, headPosition.z);
            bottom = xz + Vector3.up * (floorHeight + radius + playerCollisionSkin);
            top = xz + Vector3.up * (floorHeight + height - radius);
        }

        private bool IsBlockingCollider(Collider collider)
        {
            if (collider == null || collider.isTrigger)
            {
                return false;
            }

            var colliderTransform = collider.transform;
            if (colliderTransform == null ||
                colliderTransform.IsChildOf(transform) ||
                (pointerRig != null && colliderTransform.IsChildOf(pointerRig.transform)))
            {
                return false;
            }

            if (collider.bounds.max.y <= floorHeight + floorColliderIgnoreHeight)
            {
                return false;
            }

            return true;
        }

        private void DrawArc(Vector3 origin, Vector3 end, bool valid, float gestureDistance)
        {
            EnsureVisuals();
            arcRenderer.positionCount = 2;
            arcRenderer.material.color = valid ? validColor : invalidColor;
            arcRenderer.SetPosition(0, origin);
            arcRenderer.SetPosition(1, end);

            marker.transform.position = end + Vector3.up * 0.012f;
            marker.transform.localScale = valid ? new Vector3(0.22f, 0.012f, 0.22f) : new Vector3(0.12f, 0.012f, 0.12f);
            var renderer = marker.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial.color = valid ? validColor : invalidColor;
            }
        }

        private bool TryGetActivation(out float activation)
        {
            activation = 0f;
            if (preferMetaXrSdk && IsOvrControllerConnected(teleportController))
            {
                var axis = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, teleportController);
                activation = axis.magnitude;
                return true;
            }

            return false;
        }

        private bool TryGetControllerPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;

            if (TryGetOfficialControllerRayPose(out position, out rotation))
            {
                return true;
            }

            if (pointerRig != null)
            {
                return pointerRig.TryGetControllerPose(teleportController == OVRInput.Controller.LTouch, out position, out rotation);
            }

            return false;
        }

        private bool TryGetOfficialControllerRayPose(out Vector3 position, out Quaternion rotation)
        {
            position = default;
            rotation = default;
            var wantsLeft = teleportController == OVRInput.Controller.LTouch;
            var rayInteractors = FindObjectsByType<RayInteractor>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            RayInteractor fallback = null;
            for (var i = 0; i < rayInteractors.Length; i++)
            {
                var interactor = rayInteractors[i];
                if (interactor == null || !interactor.enabled || !interactor.gameObject.activeInHierarchy || !interactor.name.Contains("ControllerRayInteractor"))
                {
                    continue;
                }

                if (fallback == null)
                {
                    fallback = interactor;
                }
                var path = BuildTransformPath(interactor.transform);
                if ((wantsLeft && path.Contains("Left")) || (!wantsLeft && path.Contains("Right")))
                {
                    position = interactor.Origin;
                    rotation = interactor.Rotation;
                    return true;
                }
            }

            if (fallback != null)
            {
                position = fallback.Origin;
                rotation = fallback.Rotation;
                return true;
            }

            return false;
        }

        private static string BuildTransformPath(Transform target)
        {
            var path = target.name;
            var current = target.parent;
            while (current != null)
            {
                path = current.name + "/" + path;
                current = current.parent;
            }

            return path;
        }

        private bool TryGetRightStick(out Vector2 axis)
        {
            axis = default;
            if (preferMetaXrSdk && IsOvrControllerConnected(snapTurnController))
            {
                axis = OVRInput.Get(OVRInput.Axis2D.PrimaryThumbstick, snapTurnController);
                return true;
            }

            return false;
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

        private void EnsureReferences()
        {
            if (pointerRig == null)
            {
                pointerRig = GetComponent<RoomoraPointerRig>();
            }

            if (headCamera == null)
            {
                headCamera = Camera.main;
            }
        }

        private void EnsureVisuals()
        {
            if (arcRenderer == null)
            {
                var arc = new GameObject("RoomoraTeleportArc");
                arc.transform.SetParent(transform, false);
                arcRenderer = arc.AddComponent<LineRenderer>();
                arcRenderer.useWorldSpace = true;
                arcRenderer.positionCount = ArcSegments;
                arcRenderer.startWidth = 0.018f;
                arcRenderer.endWidth = 0.006f;
                arcRenderer.material = new Material(Shader.Find("Sprites/Default"));
                arcRenderer.material.color = validColor;
            }

            if (marker == null)
            {
                marker = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                marker.name = "RoomoraTeleportMarker";
                marker.transform.SetParent(transform, false);
                var collider = marker.GetComponent<Collider>();
                if (collider != null)
                {
                    Destroy(collider);
                }

                var renderer = marker.GetComponent<Renderer>();
                if (renderer != null)
                {
                    renderer.sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    renderer.sharedMaterial.color = validColor;
                }
            }
        }

        private void SetVisuals(bool visible)
        {
            if (arcRenderer != null)
            {
                arcRenderer.enabled = visible;
            }

            if (marker != null)
            {
                marker.SetActive(visible);
            }
        }
    }
}









