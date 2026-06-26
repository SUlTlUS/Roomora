using System;
using System.Collections.Generic;
using UnityEngine;

namespace Roomora
{
    public enum WallSide
    {
        North,
        East,
        South,
        West
    }

    public enum OpeningKind
    {
        Door,
        Window
    }

    public enum FurnitureKind
    {
        Desk,
        Chair,
        Bookshelf,
        Plant,
        Lamp,
        Rug,
        WallArt,
        SideTable,
        Armchair,
        Couch,
        Books,
        Cabinet,
        TableLamp,
        Pillow
    }

    public enum SurfaceTheme
    {
        WarmOak,
        Cream,
        Sage,
        NightBlue
    }

    public enum AmbienceTheme
    {
        RainyNight,
        CityDusk,
        MorningSun,
        FlowerField
    }

    public enum WindowScenery
    {
        City,
        Mountains,
        Field,
        Ocean
    }

    public enum WeatherTheme
    {
        Clear,
        Rain,
        Snow,
        Fog
    }

    public enum TimeOfDayTheme
    {
        Morning,
        Dusk,
        Night
    }

    public enum MusicTheme
    {
        Custom
    }

    [Serializable]
    public sealed class RoomOpeningData
    {
        public string id;
        public OpeningKind kind;
        public WallSide wall;
        public float center;
        public float width;
        public float height;
        public float sillHeight;

        public float Min => center - width * 0.5f;
        public float Max => center + width * 0.5f;
        public float Bottom => sillHeight;
        public float Top => sillHeight + height;
    }

    [Serializable]
    public sealed class FurnitureInstanceData
    {
        public string id;
        public FurnitureKind kind;
        public Vector3 position;
        public float yaw;
        public int colorVariant;
    }

    [Serializable]
    public sealed class RoomLayoutData
    {
        public float roomWidth = 5.2f;
        public float roomDepth = 4.2f;
        public float roomHeight = 2.8f;
        public SurfaceTheme wallTheme = SurfaceTheme.Cream;
        public SurfaceTheme floorTheme = SurfaceTheme.WarmOak;
        public AmbienceTheme ambienceTheme = AmbienceTheme.CityDusk;
        public WindowScenery windowScenery = WindowScenery.City;
        public WeatherTheme weatherTheme = WeatherTheme.Rain;
        public TimeOfDayTheme timeOfDay = TimeOfDayTheme.Night;
        public float windowHour = 21f;
        public bool windowTimeFlow;
        public MusicTheme musicTheme = MusicTheme.Custom;
        public List<RoomOpeningData> openings = new List<RoomOpeningData>();
        public List<FurnitureInstanceData> furniture = new List<FurnitureInstanceData>();

        public static RoomLayoutData CreateDefault()
        {
            return CreateImportedNightRoomDefault();
        }

        public static RoomLayoutData CreateImportedNightRoomDefault()
        {
            var layout = new RoomLayoutData
            {
                roomWidth = 6.2f,
                roomDepth = 5.1f,
                roomHeight = 2.7f,
                wallTheme = SurfaceTheme.Cream,
                floorTheme = SurfaceTheme.WarmOak,
                ambienceTheme = AmbienceTheme.RainyNight,
                windowScenery = WindowScenery.City,
                weatherTheme = WeatherTheme.Rain,
                timeOfDay = TimeOfDayTheme.Night,
                windowHour = 21f,
                windowTimeFlow = false,
                musicTheme = MusicTheme.Custom,
                openings = new List<RoomOpeningData>(),
                furniture = new List<FurnitureInstanceData>()
            };
            return layout;
        }
    }

    public static class RoomoraIds
    {
        public static string NewId(string prefix)
        {
            return prefix + "_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        }
    }
}
