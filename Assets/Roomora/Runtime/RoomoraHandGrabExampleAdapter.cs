using System.Collections.Generic;
using System.Reflection;
using Oculus.Interaction;
using Oculus.Interaction.Grab;
using Oculus.Interaction.GrabAPI;
using Oculus.Interaction.HandGrab;
using Oculus.Interaction.Surfaces;
using UnityEngine;

namespace Roomora
{
    public static class RoomoraHandGrabExampleAdapter
    {
        public static void ConfigureSceneObjectGrab(GameObject target)
        {
            if (target == null)
            {
                return;
            }

            var colliders = EnsureUsableColliders(target);
            if (colliders.Count == 0)
            {
                return;
            }

            RemoveIfExists<GrabInteractable>(target);
            RemoveIfExists<HandGrabInteractable>(target);
            var rigidbody = EnsureKinematicRigidbody(target);
            var grabbable = ConfigureGrabbable(target, rigidbody);
            EnsurePointableWrapper(target, grabbable);
            ConfigureGrabInteractable(target, rigidbody, grabbable);
            SetGrabInteractableColliders(target.GetComponent<GrabInteractable>(), colliders);
            var handGrabObject = EnsureChild(target.transform, "HandGrabInteractable");
            ConfigureHandGrabInteractable(handGrabObject.gameObject, rigidbody, colliders, grabbable);
        }

        private static Transform EnsureChild(Transform parent, string name)
        {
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

        private static void EnsurePointableWrapper(GameObject target, IPointableElement pointableElement)
        {
            if (pointableElement == null)
            {
                return;
            }

            var wrapper = target.GetComponent<PointableUnityEventWrapper>();
            if (wrapper == null)
            {
                wrapper = target.AddComponent<PointableUnityEventWrapper>();
            }

            wrapper.InjectAllPointableUnityEventWrapper(pointableElement);
        }
        public static void ConfigurePanelGrab(RoomoraFloatingPanel panel, Transform panelInteractable)
        {
            if (panel == null || panelInteractable == null)
            {
                return;
            }

            var root = panel.gameObject;
            RemoveLegacyPanelRootComponents(root);

            var rootRigidbody = EnsureKinematicRigidbody(root);
            var rootGrabbable = ConfigureGrabbable(root, rootRigidbody);

            var panelObject = panelInteractable.gameObject;
            var panelRigidbody = EnsureKinematicRigidbody(panelObject);
            var colliders = EnsurePanelGrabColliders(panelInteractable);
            ConfigureGrabInteractable(panelObject, panelRigidbody, rootGrabbable);
            SetGrabInteractableColliders(panelObject.GetComponent<GrabInteractable>(), colliders);
            ConfigureHandGrabInteractable(panelObject, panelRigidbody, colliders, rootGrabbable);
            ConfigurePanelRayInteractable(panelObject, rootGrabbable);
            EnsurePanelInteractionGuard(panelObject);
        }

        private static Rigidbody EnsureKinematicRigidbody(GameObject target)
        {
            var rigidbody = target.GetComponent<Rigidbody>();
            if (rigidbody == null)
            {
                rigidbody = target.AddComponent<Rigidbody>();
            }

            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;
            rigidbody.mass = 1f;
            return rigidbody;
        }

        private static List<Collider> EnsureUsableColliders(GameObject target)
        {
            var colliders = new List<Collider>(target.GetComponentsInChildren<Collider>(true));
            if (colliders.Count == 0)
            {
                var renderers = target.GetComponentsInChildren<Renderer>(true);
                if (renderers.Length > 0)
                {
                    var bounds = renderers[0].bounds;
                    for (var i = 1; i < renderers.Length; i++)
                    {
                        bounds.Encapsulate(renderers[i].bounds);
                    }

                    var box = target.AddComponent<BoxCollider>();
                    box.center = target.transform.InverseTransformPoint(bounds.center);
                    var localSize = target.transform.InverseTransformVector(bounds.size);
                    box.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
                    colliders.Add(box);
                }
            }

            return colliders;
        }

        private static Grabbable ConfigureGrabbable(GameObject target, Rigidbody rigidbody)
        {
            var grabbable = target.GetComponent<Grabbable>();
            if (grabbable == null)
            {
                grabbable = target.AddComponent<Grabbable>();
            }

            grabbable.InjectOptionalRigidbody(rigidbody);
            grabbable.InjectOptionalTargetTransform(target.transform);
            grabbable.InjectOptionalKinematicWhileSelected(false);
            grabbable.InjectOptionalThrowWhenUnselected(false);
            grabbable.MaxGrabPoints = 2;
            return grabbable;
        }

        private static void ConfigureGrabInteractable(GameObject target, Rigidbody rigidbody, IPointableElement pointableElement)
        {
            var grabInteractable = target.GetComponent<GrabInteractable>();
            if (grabInteractable == null)
            {
                grabInteractable = target.AddComponent<GrabInteractable>();
            }

            grabInteractable.InjectAllGrabInteractable(rigidbody);
            if (pointableElement != null)
            {
                grabInteractable.InjectOptionalPointableElement(pointableElement);
            }
        }

        private static void ConfigureHandGrabInteractable(GameObject target, Rigidbody rigidbody, List<Collider> colliders, IPointableElement pointableElement)
        {
            var handGrab = target.GetComponent<HandGrabInteractable>();
            if (handGrab == null)
            {
                handGrab = target.AddComponent<HandGrabInteractable>();
            }

            handGrab.InjectAllHandGrabInteractable(
                GrabTypeFlags.All,
                rigidbody,
                GrabbingRule.DefaultPinchRule,
                GrabbingRule.DefaultPalmRule);
            SetHandGrabColliders(handGrab, colliders);
            handGrab.HandAlignment = HandAlignType.None;
            if (pointableElement != null)
            {
                handGrab.InjectOptionalPointableElement(pointableElement);
            }
        }

        private static void ConfigurePanelRayInteractable(GameObject panelObject, IPointableElement pointableElement)
        {
            var canvasPlane = panelObject.GetComponentInChildren<PlaneSurface>(true);
            if (canvasPlane == null)
            {
                return;
            }

            var clippers = CollectPanelFrameClippers(panelObject);
            var surface = panelObject.GetComponent<UnionClippedPlaneSurface>();
            if (surface == null)
            {
                surface = panelObject.AddComponent<UnionClippedPlaneSurface>();
            }

            surface.InjectAllClippedPlaneSurface(canvasPlane, clippers);

            var rayInteractable = panelObject.GetComponent<RayInteractable>();
            if (rayInteractable == null)
            {
                rayInteractable = panelObject.AddComponent<RayInteractable>();
            }

            rayInteractable.InjectAllRayInteractable(surface);
            rayInteractable.InjectOptionalSelectSurface(canvasPlane);
            if (pointableElement != null)
            {
                rayInteractable.InjectOptionalPointableElement(pointableElement);
            }
        }

        private static List<Collider> EnsurePanelGrabColliders(Transform panelInteractable)
        {
            const float canvasMetersPerPixel = 0.0005f;
            const float panelWidthPixels = 520f;
            const float panelHeightPixels = 700f;
            const float border = 0.04f;
            const float depth = 0.05f;

            var width = panelWidthPixels * canvasMetersPerPixel;
            var height = panelHeightPixels * canvasMetersPerPixel;
            var halfWidth = width * 0.5f;
            var halfHeight = height * 0.5f;
            var colliders = new List<Collider>
            {
                EnsurePanelGrabCollider(panelInteractable, "ColliderUpLeft", new Vector3(-halfWidth * 0.5f, halfHeight + border * 0.5f, 0f), new Vector3(halfWidth, border, depth)),
                EnsurePanelGrabCollider(panelInteractable, "ColliderUpRight", new Vector3(halfWidth * 0.5f, halfHeight + border * 0.5f, 0f), new Vector3(halfWidth, border, depth)),
                EnsurePanelGrabCollider(panelInteractable, "ColliderDownLeft", new Vector3(-halfWidth * 0.5f, -halfHeight - border * 0.5f, 0f), new Vector3(halfWidth, border, depth)),
                EnsurePanelGrabCollider(panelInteractable, "ColliderDownRight", new Vector3(halfWidth * 0.5f, -halfHeight - border * 0.5f, 0f), new Vector3(halfWidth, border, depth)),
                EnsurePanelGrabCollider(panelInteractable, "ColliderLeft", new Vector3(-halfWidth - border * 0.5f, 0f, 0f), new Vector3(border, height, depth)),
                EnsurePanelGrabCollider(panelInteractable, "ColliderRight", new Vector3(halfWidth + border * 0.5f, 0f, 0f), new Vector3(border, height, depth))
            };

            return colliders;
        }

        private static BoxCollider EnsurePanelGrabCollider(Transform parent, string name, Vector3 localPosition, Vector3 size)
        {
            var child = parent.Find(name);
            if (child == null)
            {
                child = new GameObject(name).transform;
                child.SetParent(parent, false);
            }

            child.localPosition = localPosition;
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;

            var collider = child.GetComponent<BoxCollider>();
            if (collider == null)
            {
                collider = child.gameObject.AddComponent<BoxCollider>();
            }

            collider.isTrigger = true;
            collider.center = Vector3.zero;
            collider.size = size;

            var clipper = child.GetComponent<BoundsClipper>();
            if (clipper == null)
            {
                clipper = child.gameObject.AddComponent<BoundsClipper>();
            }

            clipper.Position = Vector3.zero;
            clipper.Size = size;
            return collider;
        }

        private static List<IBoundsClipper> CollectPanelFrameClippers(GameObject panelObject)
        {
            var clippers = new List<IBoundsClipper>();
            var candidates = panelObject.GetComponentsInChildren<BoundsClipper>(true);
            for (var i = 0; i < candidates.Length; i++)
            {
                if (candidates[i] == null || !candidates[i].name.StartsWith("Collider", System.StringComparison.Ordinal))
                {
                    continue;
                }

                clippers.Add(candidates[i]);
            }

            return clippers;
        }

        private static void SetHandGrabColliders(HandGrabInteractable handGrab, List<Collider> colliders)
        {
            var property = typeof(HandGrabInteractable).GetProperty(
                "Colliders",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var setter = property != null ? property.GetSetMethod(true) : null;
            if (setter != null)
            {
                setter.Invoke(handGrab, new object[] { colliders.ToArray() });
            }

            var field = typeof(HandGrabInteractable).GetField(
                "<Colliders>k__BackingField",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null)
            {
                field.SetValue(handGrab, colliders.ToArray());
            }
        }

        private static void SetGrabInteractableColliders(GrabInteractable grabInteractable, List<Collider> colliders)
        {
            if (grabInteractable == null)
            {
                return;
            }

            var field = typeof(GrabInteractable).GetField(
                "_colliders",
                BindingFlags.Instance | BindingFlags.NonPublic);
            if (field != null)
            {
                field.SetValue(grabInteractable, colliders.ToArray());
            }
        }

        private static void RemoveLegacyPanelRootComponents(GameObject root)
        {
            RemoveIfExists<BoxCollider>(root);
            RemoveIfExists<GrabInteractable>(root);
            RemoveIfExists<HandGrabInteractable>(root);
            RemoveIfExists<RayInteractable>(root);
            RemoveIfExists<UnionClippedPlaneSurface>(root);
        }

        private static void RemoveIfExists<T>(GameObject target) where T : Component
        {
            var component = target.GetComponent<T>();
            if (component == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Object.Destroy(component);
            }
            else
            {
                Object.DestroyImmediate(component);
            }
        }

        private static void EnsurePanelInteractionGuard(GameObject panelObject)
        {
            var guard = panelObject.GetComponent<RoomoraPanelInteractionGuard>();
            if (guard == null)
            {
                panelObject.AddComponent<RoomoraPanelInteractionGuard>();
            }
        }
    }

    public sealed class RoomoraPanelInteractionGuard : MonoBehaviour
    {
        private static readonly BindingFlags InstanceFlags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private Collider[] frameColliders;

        private void LateUpdate()
        {
            ApplyFrameOnlyColliders();
        }

        private void ApplyFrameOnlyColliders()
        {
            var colliders = CollectFrameColliders();
            if (colliders.Length == 0)
            {
                return;
            }

            var grabInteractable = GetComponent<GrabInteractable>();
            if (grabInteractable != null)
            {
                var field = typeof(GrabInteractable).GetField("_colliders", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field != null)
                {
                    field.SetValue(grabInteractable, colliders);
                }
            }

            var handGrabInteractable = GetComponent<HandGrabInteractable>();
            if (handGrabInteractable != null)
            {
                var property = typeof(HandGrabInteractable).GetProperty("Colliders", InstanceFlags);
                var setter = property != null ? property.GetSetMethod(true) : null;
                if (setter != null)
                {
                    setter.Invoke(handGrabInteractable, new object[] { colliders });
                }

                var field = typeof(HandGrabInteractable).GetField("<Colliders>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field != null)
                {
                    field.SetValue(handGrabInteractable, colliders);
                }
            }
        }

        private Collider[] CollectFrameColliders()
        {
            if (frameColliders != null && frameColliders.Length > 0)
            {
                return frameColliders;
            }

            var found = new List<Collider>();
            var colliders = GetComponentsInChildren<Collider>(true);
            for (var i = 0; i < colliders.Length; i++)
            {
                var current = colliders[i];
                if (current == null || !current.name.StartsWith("Collider", System.StringComparison.Ordinal))
                {
                    continue;
                }

                found.Add(current);
            }

            frameColliders = found.ToArray();
            return frameColliders;
        }
    }
}

