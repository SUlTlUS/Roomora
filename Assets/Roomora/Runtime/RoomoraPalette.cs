using UnityEngine;

namespace Roomora
{
    public sealed class RoomoraPalette
    {
        public readonly Material WallCream;
        public readonly Material WallSage;
        public readonly Material WallNightBlue;
        public readonly Material FloorWarmOak;
        public readonly Material FloorSage;
        public readonly Material WoodDark;
        public readonly Material WoodLight;
        public readonly Material FabricRose;
        public readonly Material FabricBlue;
        public readonly Material PlantGreen;
        public readonly Material LampWarm;
        public readonly Material WindowGlass;
        public readonly Material Door;
        public readonly Material Panel;
        public readonly Material Button;
        public readonly Material ButtonActive;
        public readonly Material Selection;

        public RoomoraPalette()
        {
            WallCream = Create("Roomora Wall Cream", new Color(0.78f, 0.63f, 0.53f));
            WallSage = Create("Roomora Wall Sage", new Color(0.56f, 0.66f, 0.55f));
            WallNightBlue = Create("Roomora Wall Night", new Color(0.18f, 0.23f, 0.33f));
            FloorWarmOak = Create("Roomora Floor Oak", new Color(0.5f, 0.3f, 0.19f));
            FloorSage = Create("Roomora Floor Muted", new Color(0.43f, 0.48f, 0.38f));
            WoodDark = Create("Roomora Wood Dark", new Color(0.32f, 0.19f, 0.12f));
            WoodLight = Create("Roomora Wood Light", new Color(0.73f, 0.52f, 0.33f));
            FabricRose = Create("Roomora Fabric Rose", new Color(0.72f, 0.42f, 0.42f));
            FabricBlue = Create("Roomora Fabric Blue", new Color(0.32f, 0.44f, 0.62f));
            PlantGreen = Create("Roomora Plant Green", new Color(0.24f, 0.46f, 0.25f));
            LampWarm = Create("Roomora Lamp Warm", new Color(1f, 0.76f, 0.36f));
            WindowGlass = Create("Roomora Window Glass", new Color(1f, 0.55f, 0.36f, 0.3f), true);
            Door = Create("Roomora Door", new Color(0.46f, 0.25f, 0.15f));
            Panel = Create("Roomora Panel", new Color(0.16f, 0.14f, 0.13f));
            Button = Create("Roomora Button", new Color(0.34f, 0.28f, 0.24f));
            ButtonActive = Create("Roomora Button Active", new Color(0.73f, 0.46f, 0.25f));
            Selection = Create("Roomora Selection", new Color(1f, 0.72f, 0.28f));
        }

        public Material Wall(SurfaceTheme theme)
        {
            switch (theme)
            {
                case SurfaceTheme.Sage:
                    return WallSage;
                case SurfaceTheme.NightBlue:
                    return WallNightBlue;
                default:
                    return WallCream;
            }
        }

        public Material Floor(SurfaceTheme theme)
        {
            return theme == SurfaceTheme.Sage ? FloorSage : FloorWarmOak;
        }

        public Material Furniture(FurnitureKind kind, int variant)
        {
            switch (kind)
            {
                case FurnitureKind.Chair:
                    return variant % 2 == 0 ? FabricRose : FabricBlue;
                case FurnitureKind.Plant:
                    return PlantGreen;
                case FurnitureKind.Rug:
                    return variant % 2 == 0 ? FabricRose : FabricBlue;
                case FurnitureKind.WallArt:
                    return variant % 2 == 0 ? WallSage : FabricRose;
                case FurnitureKind.Lamp:
                    return LampWarm;
                default:
                    return variant % 2 == 0 ? WoodLight : WoodDark;
            }
        }

        private static Material Create(string name, Color color, bool transparent = false)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader) { name = name };
            material.color = color;
            if (transparent)
            {
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_AlphaClip", 0f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = 3000;
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            return material;
        }
    }
}
