using UnityEngine;

namespace Roomora
{
    public static class RoomoraFurnitureFactory
    {
        private const string ModelRoot = "KayKitFurnitureBits/Models/";

        public static GameObject Create(FurnitureInstanceData data, Transform parent, RoomoraPalette palette)
        {
            var root = new GameObject("Furniture_" + data.kind + "_" + data.id);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = data.position;
            root.transform.localRotation = Quaternion.Euler(0f, data.yaw, 0f);

            var editable = root.AddComponent<RoomoraEditable>();
            editable.id = data.id;
            editable.category = RoomoraEditableCategory.Furniture;
            editable.furnitureKind = data.kind;

            if (!TryBuildImportedModel(root.transform, data.kind, data.colorVariant))
            {
                BuildMissingAssetPlaceholder(root.transform, palette, data.kind, data.colorVariant);
            }

            AddLightIfNeeded(root, data.kind);
            AddAggregateCollider(root);
            return root;
        }

        private static bool TryBuildImportedModel(Transform root, FurnitureKind kind, int variant)
        {
            var asset = GetAsset(kind, variant);
            var prefab = Resources.Load<GameObject>(ModelRoot + asset.modelName);
            if (prefab == null)
            {
                Debug.LogWarning("Roomora could not load KayKit model: " + asset.modelName);
                return false;
            }

            var model = Object.Instantiate(prefab, root);
            model.name = asset.modelName;
            model.transform.localPosition = asset.localPosition;
            model.transform.localRotation = Quaternion.Euler(asset.localEuler);
            model.transform.localScale = Vector3.one * asset.scale;
            return true;
        }

        private static KayKitAsset GetAsset(FurnitureKind kind, int variant)
        {
            switch (kind)
            {
                case FurnitureKind.Desk:
                    return new KayKitAsset("table_medium_long", 0.72f);
                case FurnitureKind.Chair:
                    return new KayKitAsset("chair_B_wood", 0.58f);
                case FurnitureKind.Bookshelf:
                    return new KayKitAsset("shelf_B_large_decorated", 0.82f);
                case FurnitureKind.Plant:
                    return new KayKitAsset("cactus_medium_A", 0.55f);
                case FurnitureKind.Lamp:
                    return new KayKitAsset("lamp_standing", 0.66f);
                case FurnitureKind.Rug:
                    return variant % 2 == 0
                        ? new KayKitAsset("rug_oval_A", 0.8f)
                        : new KayKitAsset("rug_rectangle_stripes_A", 0.78f);
                case FurnitureKind.WallArt:
                    return variant % 2 == 0
                        ? new KayKitAsset("pictureframe_large_A", 0.78f)
                        : new KayKitAsset("pictureframe_medium", 0.82f);
                case FurnitureKind.SideTable:
                    return new KayKitAsset("table_small", 0.68f);
                case FurnitureKind.Armchair:
                    return new KayKitAsset("armchair_pillows", 0.58f);
                case FurnitureKind.Couch:
                    return new KayKitAsset("couch_pillows", 0.56f);
                case FurnitureKind.Books:
                    return new KayKitAsset("book_set", 0.48f);
                case FurnitureKind.Cabinet:
                    return new KayKitAsset("cabinet_medium_decorated", 0.7f);
                case FurnitureKind.TableLamp:
                    return new KayKitAsset("lamp_table", 0.36f);
                case FurnitureKind.Pillow:
                    return variant % 2 == 0 ? new KayKitAsset("pillow_A", 1f) : new KayKitAsset("pillow_B", 1f);
                default:
                    return new KayKitAsset("table_small", 1f);
            }
        }

        private static void AddLightIfNeeded(GameObject root, FurnitureKind kind)
        {
            if (kind != FurnitureKind.Lamp && kind != FurnitureKind.TableLamp)
            {
                return;
            }

            var lightObject = new GameObject("WarmPointLight");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = kind == FurnitureKind.TableLamp ? new Vector3(0f, 0.44f, 0f) : new Vector3(0f, 1.38f, 0f);
            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.67f, 0.36f);
            light.range = kind == FurnitureKind.TableLamp ? 1.55f : 2.1f;
            light.intensity = kind == FurnitureKind.TableLamp ? 0.95f : 1.25f;
            light.shadows = LightShadows.None;
        }

        private static void BuildMissingAssetPlaceholder(Transform root, RoomoraPalette palette, FurnitureKind kind, int variant)
        {
            RoomoraPrimitive.Cube("MissingKayKitAsset", root, new Vector3(0f, 0.35f, 0f), new Vector3(0.55f, 0.7f, 0.55f), palette.Furniture(kind, variant));
        }

        private static void AddAggregateCollider(GameObject root)
        {
            var bounds = new Bounds(root.transform.position, Vector3.one * 0.1f);
            var renderers = root.GetComponentsInChildren<Renderer>();
            for (var i = 0; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            var collider = root.AddComponent<BoxCollider>();
            collider.center = root.transform.InverseTransformPoint(bounds.center);
            var localSize = root.transform.InverseTransformVector(bounds.size);
            collider.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
        }

        private readonly struct KayKitAsset
        {
            public readonly string modelName;
            public readonly float scale;
            public readonly Vector3 localPosition;
            public readonly Vector3 localEuler;

            public KayKitAsset(string modelName, float scale)
            {
                this.modelName = modelName;
                this.scale = scale;
                localPosition = Vector3.zero;
                localEuler = Vector3.zero;
            }
        }
    }

}
