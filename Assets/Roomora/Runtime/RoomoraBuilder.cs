using System.Collections.Generic;
using UnityEngine;

namespace Roomora
{
    public sealed class RoomoraBuilder : MonoBehaviour
    {
        public Transform contentRoot;
        public bool preferImportedNightRoom = true;

        public readonly Dictionary<string, Transform> FurnitureTransforms = new Dictionary<string, Transform>();
        public readonly Dictionary<string, Transform> OpeningTransforms = new Dictionary<string, Transform>();

        private const float WallThickness = 0.08f;
        private const float MinSegment = 0.05f;
        private const string ImportedNightRoomPath = "NightRoom/NightRoom_5TextureSets_book_card_room_wood_dianqi";
        private RoomoraPalette palette;

        public RoomoraPalette Palette => palette ?? (palette = new RoomoraPalette());

        public static bool HasImportedNightRoomAsset()
        {
            return Resources.Load<GameObject>(ImportedNightRoomPath) != null;
        }

        public void Build(RoomLayoutData layout)
        {
            EnsureRoot();
            ClearRoot();
            FurnitureTransforms.Clear();
            OpeningTransforms.Clear();

            var usingImportedRoom = preferImportedNightRoom && TryBuildImportedNightRoom();
            if (!usingImportedRoom)
            {
                BuildShell(layout);
                BuildOpenings(layout);
            }

            BuildFurniture(layout);
            BuildFocusTools();
        }

        private void EnsureRoot()
        {
            if (contentRoot != null)
            {
                return;
            }

            var root = new GameObject("RoomoraGeneratedRoom");
            root.transform.SetParent(transform, false);
            contentRoot = root.transform;
        }


        private void ClearRoot()
        {
            for (var i = contentRoot.childCount - 1; i >= 0; i--)
            {
                var child = contentRoot.GetChild(i).gameObject;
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

        private void BuildShell(RoomLayoutData layout)
        {
            RoomoraPrimitive.Cube("Floor", contentRoot, new Vector3(0f, -0.04f, 0f), new Vector3(layout.roomWidth, 0.08f, layout.roomDepth), Palette.Floor(layout.floorTheme));
            RoomoraPrimitive.Cube("Ceiling", contentRoot, new Vector3(0f, layout.roomHeight + 0.04f, 0f), new Vector3(layout.roomWidth, 0.08f, layout.roomDepth), Palette.Wall(layout.wallTheme));

            BuildWall(WallSide.North, layout);
            BuildWall(WallSide.East, layout);
            BuildWall(WallSide.South, layout);
            BuildWall(WallSide.West, layout);
        }

        private bool TryBuildImportedNightRoom()
        {
            var prefab = Resources.Load<GameObject>(ImportedNightRoomPath);
            if (prefab == null)
            {
                return false;
            }

            var room = Object.Instantiate(prefab, contentRoot);
            room.name = "Imported_NightRoomWhiteModel";
            room.transform.localPosition = Vector3.zero;
            room.transform.localRotation = Quaternion.identity;
            room.transform.localScale = Vector3.one;
            AlignImportedRoomToOrigin(room);
            ApplyImportedTextureSetMaterials(room);
            AddImportedRoomBounds(room);
            AddImportedRoomLights(room.transform);
            AddImportedRoomShadowLeakBlockers(room);
            return true;
        }

        private void AlignImportedRoomToOrigin(GameObject room)
        {
            var renderers = room.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return;
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            room.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        }

        private void ApplyImportedRoomMaterials(GameObject room)
        {
            var renderers = room.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return;
            }

            var roomBounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                roomBounds.Encapsulate(renderers[i].bounds);
            }

            var materialsByRole = new ImportedNightRoomMaterials();
            for (var i = 0; i < renderers.Length; i++)
            {
                var material = ChooseImportedRoomMaterial(renderers[i], roomBounds, materialsByRole);
                var materials = renderers[i].sharedMaterials;
                for (var j = 0; j < materials.Length; j++)
                {
                    materials[j] = material;
                }

                renderers[i].sharedMaterials = materials;
            }
        }

        private void ApplyImportedTextureSetMaterials(GameObject room)
        {
            var materialMap = new Dictionary<string, Material>
            {
                { "book", Resources.Load<Material>("NightRoom/Materials/book") },
                { "card", Resources.Load<Material>("NightRoom/Materials/card") },
                { "room", Resources.Load<Material>("NightRoom/Materials/room") },
                { "wood", Resources.Load<Material>("NightRoom/Materials/wood") },
                { "dianqi", Resources.Load<Material>("NightRoom/Materials/dianqi") },
            };

            var renderers = room.GetComponentsInChildren<Renderer>();
            for (var i = 0; i < renderers.Length; i++)
            {
                var sharedMaterials = renderers[i].sharedMaterials;
                for (var j = 0; j < sharedMaterials.Length; j++)
                {
                    var sourceMaterial = sharedMaterials[j];
                    if (sourceMaterial == null)
                    {
                        continue;
                    }

                    var materialName = sourceMaterial.name.Replace(" (Instance)", string.Empty);
                    if (materialMap.TryGetValue(materialName, out var replacement) && replacement != null)
                    {
                        sharedMaterials[j] = replacement;
                    }
                }

                renderers[i].sharedMaterials = sharedMaterials;
            }
        }

        private static Material ChooseImportedRoomMaterial(Renderer renderer, Bounds roomBounds, ImportedNightRoomMaterials materials)
        {
            var bounds = renderer.bounds;
            var size = bounds.size;
            var center = bounds.center;
            var maxHorizontal = Mathf.Max(size.x, size.z);
            var minHorizontal = Mathf.Min(size.x, size.z);
            var isThin = size.y < 0.08f;
            var isBoard = isThin && maxHorizontal > 0.65f;
            var isSmallBlock = size.x < 0.38f && size.y < 0.55f && size.z < 0.38f;
            var isVerticalSmall = isSmallBlock && size.y > Mathf.Max(size.x, size.z) * 1.25f;

            if (center.y < roomBounds.min.y + 0.22f && maxHorizontal > 0.4f)
            {
                return materials.Floor;
            }

            if (center.y > roomBounds.max.y - 0.28f && maxHorizontal > 0.7f)
            {
                return materials.Ceiling;
            }

            if (size.y > 1.15f && maxHorizontal > 1.2f)
            {
                return center.z < roomBounds.center.z ? materials.AccentWall : materials.Wall;
            }

            if (center.y > 1.05f && isBoard)
            {
                return materials.ShelfDark;
            }

            if (center.y > 1.0f && (isVerticalSmall || isSmallBlock))
            {
                return PickBookMaterial(renderer.name, materials);
            }

            if (center.y > 0.55f && center.y < 1.55f && minHorizontal < 0.18f && maxHorizontal > 0.35f)
            {
                return materials.MetalDark;
            }

            if (center.y > 0.25f && center.y < 0.95f && size.y < 0.35f && size.x > 1.0f && size.z > 0.45f)
            {
                return materials.Bedding;
            }

            if (center.y > 0.15f && center.y < 0.9f && maxHorizontal > 0.55f)
            {
                return materials.WoodMedium;
            }

            if (center.y < 1.05f && isSmallBlock)
            {
                return PickBookMaterial(renderer.name, materials);
            }

            return materials.WarmPlastic;
        }

        private static Material PickBookMaterial(string name, ImportedNightRoomMaterials materials)
        {
            var hash = 17;
            for (var i = 0; i < name.Length; i++)
            {
                hash = hash * 31 + name[i];
            }

            switch (Mathf.Abs(hash) % 5)
            {
                case 0:
                    return materials.BookBlue;
                case 1:
                    return materials.BookOchre;
                case 2:
                    return materials.BookRose;
                case 3:
                    return materials.BookCream;
                default:
                    return materials.BookSage;
            }
        }
        private void AddImportedRoomBounds(GameObject room)
        {
            var renderers = room.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return;
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            var collider = room.AddComponent<BoxCollider>();
            collider.center = room.transform.InverseTransformPoint(bounds.center);
            var localSize = room.transform.InverseTransformVector(bounds.size);
            collider.size = new Vector3(Mathf.Abs(localSize.x), Mathf.Abs(localSize.y), Mathf.Abs(localSize.z));
        }


        private void AddImportedRoomLights(Transform room)
        {
            var windowGlow = new GameObject("NightRoomWindowGlow");
            windowGlow.transform.SetParent(room, false);
            windowGlow.transform.localPosition = new Vector3(0.15f, 1.55f, 2.2f);
            var windowLight = windowGlow.AddComponent<Light>();
            windowLight.type = LightType.Point;
            windowLight.color = new Color(1f, 0.45f, 0.25f);
            windowLight.intensity = 0.025f;
            windowLight.range = 2.4f;
            windowLight.shadows = LightShadows.Hard;
            windowLight.shadowStrength = 0.45f;
            windowLight.shadowBias = 0.01f;
            windowLight.shadowNormalBias = 0.12f;

            var deskGlow = new GameObject("NightRoomDeskGlow");
            deskGlow.transform.SetParent(room, false);
            deskGlow.transform.localPosition = new Vector3(-0.6f, 1.3f, 0.85f);
            var deskLight = deskGlow.AddComponent<Light>();
            deskLight.type = LightType.Point;
            deskLight.color = new Color(1f, 0.68f, 0.4f);
            deskLight.intensity = 0.018f;
            deskLight.range = 1.35f;
            deskLight.shadows = LightShadows.Hard;
            deskLight.shadowStrength = 0.35f;
            deskLight.shadowBias = 0.01f;
            deskLight.shadowNormalBias = 0.12f;
        }

        private void AddImportedNightExterior(Transform room)
        {
            var exteriorMaterial = Palette.WallNightBlue;
            RoomoraPrimitive.Cube("NightExteriorNorth", room, new Vector3(0f, 1.35f, 2.8f), new Vector3(8f, 3.2f, 0.08f), exteriorMaterial);
            RoomoraPrimitive.Cube("NightExteriorSouth", room, new Vector3(0f, 1.35f, -2.8f), new Vector3(8f, 3.2f, 0.08f), exteriorMaterial);
            RoomoraPrimitive.Cube("NightExteriorEast", room, new Vector3(3.35f, 1.35f, 0f), new Vector3(0.08f, 3.2f, 6.4f), exteriorMaterial);
            RoomoraPrimitive.Cube("NightExteriorWest", room, new Vector3(-3.35f, 1.35f, 0f), new Vector3(0.08f, 3.2f, 6.4f), exteriorMaterial);
        }

        private void AddImportedRoomShadowLeakBlockers(GameObject room)
        {
            var renderers = room.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
            {
                return;
            }

            var bounds = renderers[0].bounds;
            for (var i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }

            var root = new GameObject("RoomoraShadowLeakBlockers");
            root.transform.SetParent(room.transform, true);

            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
            {
                name = "RoomoraShadowOnlyBlockerMaterial",
                color = Color.black
            };

            var minX = bounds.min.x;
            var maxX = bounds.max.x;
            var minZ = bounds.min.z;
            var maxZ = bounds.max.z;
            var centerX = (minX + maxX) * 0.5f;
            var centerZ = (minZ + maxZ) * 0.5f;
            var yMid = (bounds.min.y + bounds.max.y) * 0.5f;
            var height = bounds.size.y + 0.6f;
            const float thickness = 0.45f;
            const float overlap = 0.35f;

            AddShadowOnlyBlocker(root.transform, "Blocker_NorthWall", new Vector3(centerX, yMid, maxZ + thickness * 0.5f), new Vector3(bounds.size.x + overlap, height, thickness), material);
            AddShadowOnlyBlocker(root.transform, "Blocker_SouthWall", new Vector3(centerX, yMid, minZ - thickness * 0.5f), new Vector3(bounds.size.x + overlap, height, thickness), material);
            AddShadowOnlyBlocker(root.transform, "Blocker_EastWall", new Vector3(maxX + thickness * 0.5f, yMid, centerZ), new Vector3(thickness, height, bounds.size.z + overlap), material);
            AddShadowOnlyBlocker(root.transform, "Blocker_WestWall", new Vector3(minX - thickness * 0.5f, yMid, centerZ), new Vector3(thickness, height, bounds.size.z + overlap), material);
            AddShadowOnlyBlocker(root.transform, "Blocker_Ceiling", new Vector3(centerX, bounds.max.y + thickness * 0.5f, centerZ), new Vector3(bounds.size.x + overlap, thickness, bounds.size.z + overlap), material);
            AddShadowOnlyBlocker(root.transform, "Blocker_NE_Corner", new Vector3(maxX + thickness * 0.5f, yMid, maxZ + thickness * 0.5f), new Vector3(thickness, height, thickness), material);
            AddShadowOnlyBlocker(root.transform, "Blocker_NW_Corner", new Vector3(minX - thickness * 0.5f, yMid, maxZ + thickness * 0.5f), new Vector3(thickness, height, thickness), material);
            AddShadowOnlyBlocker(root.transform, "Blocker_SE_Corner", new Vector3(maxX + thickness * 0.5f, yMid, minZ - thickness * 0.5f), new Vector3(thickness, height, thickness), material);
            AddShadowOnlyBlocker(root.transform, "Blocker_SW_Corner", new Vector3(minX - thickness * 0.5f, yMid, minZ - thickness * 0.5f), new Vector3(thickness, height, thickness), material);
        }

        private static void AddShadowOnlyBlocker(Transform parent, string name, Vector3 position, Vector3 scale, Material material)
        {
            var blocker = GameObject.CreatePrimitive(PrimitiveType.Cube);
            blocker.name = name;
            blocker.transform.SetParent(parent, true);
            blocker.transform.position = position;
            blocker.transform.rotation = Quaternion.identity;
            blocker.transform.localScale = scale;

            var collider = blocker.GetComponent<Collider>();
            if (collider != null)
            {
                if (Application.isPlaying)
                {
                    Object.Destroy(collider);
                }
                else
                {
                    Object.DestroyImmediate(collider);
                }
            }

            var renderer = blocker.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                renderer.receiveShadows = false;
            }
        }

        private void BuildWall(WallSide side, RoomLayoutData layout)
        {
            var openings = new List<RoomOpeningData>();
            for (var i = 0; i < layout.openings.Count; i++)
            {
                if (layout.openings[i].wall == side)
                {
                    openings.Add(layout.openings[i]);
                }
            }

            openings.Sort((a, b) => a.center.CompareTo(b.center));
            var length = RoomoraValidation.GetWallLength(side, layout);
            var cursor = -length * 0.5f;
            for (var i = 0; i < openings.Count; i++)
            {
                var opening = openings[i];
                var left = Mathf.Max(-length * 0.5f, opening.Min);
                var right = Mathf.Min(length * 0.5f, opening.Max);
                AddWallSegment(side, cursor, left, layout.roomHeight * 0.5f, layout.roomHeight, layout);

                if (opening.sillHeight > MinSegment)
                {
                    AddWallSegment(side, left, right, opening.sillHeight * 0.5f, opening.sillHeight, layout);
                }

                var topHeight = layout.roomHeight - opening.Top;
                if (topHeight > MinSegment)
                {
                    AddWallSegment(side, left, right, opening.Top + topHeight * 0.5f, topHeight, layout);
                }

                cursor = right;
            }

            AddWallSegment(side, cursor, length * 0.5f, layout.roomHeight * 0.5f, layout.roomHeight, layout);
        }

        private void AddWallSegment(WallSide side, float from, float to, float yCenter, float height, RoomLayoutData layout)
        {
            var width = to - from;
            if (width <= MinSegment || height <= MinSegment)
            {
                return;
            }

            var center = (from + to) * 0.5f;
            Vector3 position;
            Vector3 scale;
            if (side == WallSide.North || side == WallSide.South)
            {
                var z = side == WallSide.North ? layout.roomDepth * 0.5f : -layout.roomDepth * 0.5f;
                position = new Vector3(center, yCenter, z);
                scale = new Vector3(width, height, WallThickness);
            }
            else
            {
                var x = side == WallSide.East ? layout.roomWidth * 0.5f : -layout.roomWidth * 0.5f;
                position = new Vector3(x, yCenter, center);
                scale = new Vector3(WallThickness, height, width);
            }

            var segment = RoomoraPrimitive.Cube("Wall_" + side, contentRoot, position, scale, Palette.Wall(layout.wallTheme));
            var wall = segment.AddComponent<RoomoraWallSurface>();
            wall.wall = side;
        }

        private void BuildOpenings(RoomLayoutData layout)
        {
            for (var i = 0; i < layout.openings.Count; i++)
            {
                var opening = layout.openings[i];
                var root = new GameObject("Opening_" + opening.kind + "_" + opening.id);
                root.transform.SetParent(contentRoot, false);
                ApplyOpeningTransform(root.transform, opening, layout);

                var editable = root.AddComponent<RoomoraEditable>();
                editable.id = opening.id;
                editable.category = RoomoraEditableCategory.Opening;
                editable.openingKind = opening.kind;

                BuildOpeningModel(root.transform, opening);
                OpeningTransforms[opening.id] = root.transform;
            }
        }

        private void ApplyOpeningTransform(Transform target, RoomOpeningData opening, RoomLayoutData layout)
        {
            var halfDepth = layout.roomDepth * 0.5f;
            var halfWidth = layout.roomWidth * 0.5f;
            switch (opening.wall)
            {
                case WallSide.North:
                    target.localPosition = new Vector3(opening.center, opening.sillHeight, halfDepth - WallThickness * 0.6f);
                    target.localRotation = Quaternion.Euler(0f, 180f, 0f);
                    break;
                case WallSide.South:
                    target.localPosition = new Vector3(opening.center, opening.sillHeight, -halfDepth + WallThickness * 0.6f);
                    target.localRotation = Quaternion.identity;
                    break;
                case WallSide.East:
                    target.localPosition = new Vector3(halfWidth - WallThickness * 0.6f, opening.sillHeight, opening.center);
                    target.localRotation = Quaternion.Euler(0f, -90f, 0f);
                    break;
                case WallSide.West:
                    target.localPosition = new Vector3(-halfWidth + WallThickness * 0.6f, opening.sillHeight, opening.center);
                    target.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    break;
            }
        }

        private void BuildOpeningModel(Transform root, RoomOpeningData opening)
        {
            var frame = Palette.WoodDark;
            var halfWidth = opening.width * 0.5f;
            var halfHeight = opening.height * 0.5f;
            var z = -0.02f;
            RoomoraPrimitive.Cube("FrameLeft", root, new Vector3(-halfWidth, halfHeight, z), new Vector3(0.08f, opening.height + 0.12f, 0.08f), frame);
            RoomoraPrimitive.Cube("FrameRight", root, new Vector3(halfWidth, halfHeight, z), new Vector3(0.08f, opening.height + 0.12f, 0.08f), frame);
            RoomoraPrimitive.Cube("FrameTop", root, new Vector3(0f, opening.height, z), new Vector3(opening.width + 0.12f, 0.08f, 0.08f), frame);

            if (opening.kind == OpeningKind.Window)
            {
                RoomoraPrimitive.Cube("FrameBottom", root, new Vector3(0f, 0f, z), new Vector3(opening.width + 0.12f, 0.08f, 0.08f), frame);
                RoomoraPrimitive.Cube("Glass", root, new Vector3(0f, halfHeight, z - 0.02f), new Vector3(opening.width * 0.88f, opening.height * 0.82f, 0.035f), Palette.WindowGlass);
                RoomoraPrimitive.Cube("MullionV", root, new Vector3(0f, halfHeight, z - 0.045f), new Vector3(0.04f, opening.height * 0.82f, 0.04f), frame);
                RoomoraPrimitive.Cube("MullionH", root, new Vector3(0f, halfHeight, z - 0.05f), new Vector3(opening.width * 0.82f, 0.04f, 0.04f), frame);
            }
            else
            {
                RoomoraPrimitive.Cube("DoorPanel", root, new Vector3(0f, halfHeight, z - 0.04f), new Vector3(opening.width * 0.85f, opening.height * 0.94f, 0.05f), Palette.Door);
                RoomoraPrimitive.Sphere("DoorKnob", root, new Vector3(opening.width * 0.28f, opening.height * 0.48f, z - 0.1f), new Vector3(0.06f, 0.06f, 0.06f), Palette.LampWarm);
            }

            var collider = root.gameObject.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, halfHeight, -0.02f);
            collider.size = new Vector3(opening.width + 0.2f, opening.height + 0.2f, 0.16f);
        }

        private void BuildFurniture(RoomLayoutData layout)
        {
            for (var i = 0; i < layout.furniture.Count; i++)
            {
                var item = layout.furniture[i];
                if (item.kind != FurnitureKind.Chair)
                {
                    continue;
                }

                var go = RoomoraFurnitureFactory.Create(item, contentRoot, Palette);
                FurnitureTransforms[item.id] = go.transform;
            }
        }

        private void BuildFocusTools()
        {
            var toolsRoot = new GameObject("RoomoraFocusTools");
            toolsRoot.transform.SetParent(contentRoot, false);

            var penRoot = new GameObject("VirtualPen");
            penRoot.transform.SetParent(toolsRoot.transform, false);
            penRoot.transform.localPosition = new Vector3(0.24f, 1.17f, -1.86f);
            penRoot.transform.localRotation = Quaternion.Euler(0f, 0f, -18f);
            RoomoraPrimitive.Cylinder("PenBody", penRoot.transform, Vector3.zero, new Vector3(0.018f, 0.32f, 0.018f), Palette.FabricBlue)
                .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var penTip = RoomoraPrimitive.Cylinder("PenTip", penRoot.transform, new Vector3(0.6f, 0f, 0f), new Vector3(0.012f, 0.055f, 0.012f), Palette.LampWarm);
            penTip.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            var virtualPen = penRoot.AddComponent<RoomoraVirtualPen>();
            virtualPen.tip = penTip.transform;
            RoomoraHandGrabExampleAdapter.ConfigureSceneObjectGrab(penRoot);
            virtualPen.ConfigureNonBlockingPhysics();
        }
    }
    internal sealed class ImportedNightRoomMaterials
    {
        public readonly Material Wall = Create("NightRoom Wall Warm Plaster", new Color(0.62f, 0.47f, 0.39f), 0.18f);
        public readonly Material AccentWall = Create("NightRoom Accent Wall", new Color(0.14f, 0.18f, 0.28f), 0.2f);
        public readonly Material Ceiling = Create("NightRoom Ceiling Warm", new Color(0.5f, 0.38f, 0.32f), 0.16f);
        public readonly Material Floor = Create("NightRoom Wood Floor", new Color(0.43f, 0.25f, 0.17f), 0.12f);
        public readonly Material WoodMedium = Create("NightRoom Furniture Walnut", new Color(0.36f, 0.22f, 0.16f), 0.14f);
        public readonly Material ShelfDark = Create("NightRoom Shelf Dark Wood", new Color(0.08f, 0.08f, 0.09f), 0.18f);
        public readonly Material Bedding = Create("NightRoom Bedding Muted Rose", new Color(0.56f, 0.36f, 0.34f), 0.28f);
        public readonly Material MetalDark = Create("NightRoom Metal Charcoal", new Color(0.06f, 0.06f, 0.07f), 0.35f);
        public readonly Material WarmPlastic = Create("NightRoom Warm Detail", new Color(0.58f, 0.48f, 0.42f), 0.18f);
        public readonly Material BookBlue = Create("NightRoom Book Blue", new Color(0.18f, 0.29f, 0.46f), 0.24f);
        public readonly Material BookOchre = Create("NightRoom Book Ochre", new Color(0.78f, 0.52f, 0.2f), 0.24f);
        public readonly Material BookRose = Create("NightRoom Book Rose", new Color(0.58f, 0.25f, 0.28f), 0.24f);
        public readonly Material BookCream = Create("NightRoom Book Cream", new Color(0.82f, 0.72f, 0.55f), 0.24f);
        public readonly Material BookSage = Create("NightRoom Book Sage", new Color(0.34f, 0.46f, 0.34f), 0.24f);

        private static Material Create(string name, Color color, float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader) { name = name, color = color };
            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", smoothness);
            }

            if (material.HasProperty("_Metallic"))
            {
                material.SetFloat("_Metallic", 0f);
            }

            return material;
        }
    }
}


