using UnityEngine;
using AHD2TimeOfDay;

namespace Roomora
{
    public sealed class RoomoraAmbienceController : MonoBehaviour
    {
        public Light sun;
        public TODController todController;
        public TODGlobalParameters todGlobalParameters;
        public AudioSource ambientAudio;
        public AudioClip customMusic;
        public Material skyboxMorning;
        public Material skyboxDusk;
        public Material skyboxNight;
        public Material skyboxPreDawn;
        public Material skyboxDawn;
        public Material skyboxAfterDawn;
        public Material skyboxNoon1;
        public Material skyboxNoon2;
        public Material skyboxPreDusk;
        public Material skyboxAfterDusk;
        public Material skyboxNight2;
        public float skyboxRotationDegreesPerSecond = 0.8f;
        public float windowTimeHoursPerSecond = 0.001f;
        public string customMusicResourcePath = "Music/CustomMusic";

        private static readonly Vector3 WindowBackdropPosition = new Vector3(3.45f, 1.45f, 0.04f);
        private static readonly Quaternion WindowBackdropRotation = Quaternion.Euler(0f, 90f, 0f);
        private static readonly Vector3 WindowBackdropScale = new Vector3(3.6f, 1.8f, 0.05f);
        private static readonly int AhD2LightDirection = Shader.PropertyToID("AHD2_FakeMainlightDirection");
        private static readonly int AhD2LightColor = Shader.PropertyToID("_lightColor");
        private static readonly int RoomoraSkyRotation = Shader.PropertyToID("_RoomoraSkyRotation");
        private const float SkyTrajectoryYawOffset = 90f;

        private GameObject backdrop;
        private RoomoraPalette palette;
        private RoomLayoutData currentLayout;
        private Material runtimeSkybox;
        private float skyRotation;
        private float environmentUpdateClock;

        private void Update()
        {
            TickWindowTime();
            AnimateSkybox();
        }

        public void Apply(RoomLayoutData layout, RoomoraPalette targetPalette)
        {
            currentLayout = layout;
            palette = targetPalette;
            EnsureObjects();

            layout.windowHour = Mathf.Repeat(layout.windowHour, 24f);
            layout.timeOfDay = GetTimeTheme(layout.windowHour);

            var backdropColor = GetBackdropColor(layout.windowHour, layout.weatherTheme);
            var lightColor = GetLightColor(layout.windowHour);
            var lightIntensity = GetLightIntensity(layout.windowHour, layout.weatherTheme);
            ApplyLook(backdropColor, lightColor, lightIntensity, 0.22f, GetMusicVolume(layout.musicTheme));
            ApplySkybox(layout, backdropColor, lightColor, lightIntensity);
            ApplyAhd2Time(layout);
            DynamicGI.UpdateEnvironment();

            ambientAudio.clip = ResolveMusicClip(layout);
            ambientAudio.loop = true;
            if (!ambientAudio.isPlaying)
            {
                ambientAudio.Play();
            }
        }

        private void EnsureObjects()
        {
            if (sun == null)
            {
                var sunObject = new GameObject("RoomoraSun");
                sunObject.transform.SetParent(transform, false);
                sunObject.transform.rotation = Quaternion.Euler(48f, -32f, 0f);
                sun = sunObject.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.shadows = LightShadows.Soft;
            }

            if (ambientAudio == null)
            {
                ambientAudio = gameObject.GetComponent<AudioSource>();
                if (ambientAudio == null)
                {
                    ambientAudio = gameObject.AddComponent<AudioSource>();
                }
                ambientAudio.spatialBlend = 0f;
                ambientAudio.volume = 0.25f;
            }

            if (backdrop == null)
            {
                var existingBackdrop = transform.Find("WindowBackdrop");
                if (existingBackdrop != null)
                {
                    backdrop = existingBackdrop.gameObject;
                }
            }

            if (backdrop == null)
            {
                backdrop = new GameObject("WindowBackdrop");
                backdrop.transform.SetParent(transform, false);
            }

            backdrop.transform.localPosition = WindowBackdropPosition;
            backdrop.transform.localRotation = WindowBackdropRotation;
            backdrop.transform.localScale = WindowBackdropScale;
            DisableBackdropPlane();
        }

        private void ApplyLook(Color backdropColor, Color lightColor, float lightIntensity, float ambientIntensity, float audioVolume)
        {
            RenderSettings.ambientLight = Color.Lerp(backdropColor, Color.white, ambientIntensity);
            if (sun != null)
            {
                sun.color = lightColor;
                sun.intensity = lightIntensity;
            }

            if (ambientAudio != null)
            {
                ambientAudio.volume = audioVolume;
            }
        }

        private void ApplySkybox(RoomLayoutData layout, Color backdropColor, Color lightColor, float lightIntensity)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
            RenderSettings.ambientLight = Color.Lerp(backdropColor, Color.white, layout.timeOfDay == TimeOfDayTheme.Night ? 0.12f : 0.24f);
            RenderSettings.ambientIntensity = layout.timeOfDay == TimeOfDayTheme.Night ? 0.45f : 0.72f;
            RenderSettings.fog = layout.weatherTheme == WeatherTheme.Fog;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(backdropColor, Color.gray, 0.45f);
            RenderSettings.fogDensity = layout.weatherTheme == WeatherTheme.Fog ? 0.018f : 0f;

            var lightDirection = GetAhd2LightDirection(layout.windowHour);
            var nightFlag = layout.timeOfDay == TimeOfDayTheme.Night ? 1f : 0f;
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-lightDirection, Vector3.up);
            }

            Shader.SetGlobalVector(AhD2LightDirection, new Vector4(lightDirection.x, lightDirection.y, lightDirection.z, nightFlag));
            Shader.SetGlobalVector(AhD2LightColor, new Vector4(lightColor.r, lightColor.g, lightColor.b, lightIntensity));
        }

        private void ApplyAhd2Time(RoomLayoutData layout)
        {
            if (todController == null)
            {
                todController = FindAnyObjectByType<TODController>();
            }

            if (todGlobalParameters == null)
            {
                todGlobalParameters = todController != null ? todController.todGlobalParameters : null;
            }

            if (todGlobalParameters == null)
            {
                return;
            }

            todGlobalParameters.CurrentTime = Mathf.Repeat(layout.windowHour, 24f);
            todGlobalParameters.isTimeFlow = layout.windowTimeFlow;
            todGlobalParameters.timeFlowSpeed = GetEffectiveWindowTimeFlowSpeed();

            if (todController != null)
            {
                todController.todGlobalParameters = todGlobalParameters;
                todController.MainLight = sun;
                todController.isTimeFlow = layout.windowTimeFlow;
            }

            if (todGlobalParameters.timeOfDays != null && todGlobalParameters.timeOfDays.Length > 0)
            {
                todGlobalParameters.FixTimeOfDay();
                if (todGlobalParameters.currentTimeOfDay != null)
                {
                    todGlobalParameters.todElapsedTimeRatio = todGlobalParameters.currentTimeOfDay.duration > 0f
                        ? todGlobalParameters.todElapsedTime / todGlobalParameters.currentTimeOfDay.duration
                        : 0f;
                    todGlobalParameters.LerpProperties();
                    todGlobalParameters.CalLightParam();
                }
            }

            if (todGlobalParameters.materials != null &&
                todGlobalParameters.materials.Length > 0 &&
                todGlobalParameters.materials[0] != null)
            {
                RenderSettings.skybox = todGlobalParameters.materials[0];
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
                RenderSettings.ambientIntensity = layout.timeOfDay == TimeOfDayTheme.Night ? 0.45f : 0.72f;
                RenderSettings.skybox.SetFloat(RoomoraSkyRotation, GetSkyboxRotation());
            }

            if (todController != null && sun != null)
            {
                todController.SetGlobalParameters();
                var lightDirection = GetAhd2LightDirection(layout.windowHour);
                var nightFlag = layout.timeOfDay == TimeOfDayTheme.Night ? 1f : 0f;
                sun.transform.rotation = Quaternion.LookRotation(-lightDirection, Vector3.up);
                Shader.SetGlobalVector(AhD2LightDirection, new Vector4(lightDirection.x, lightDirection.y, lightDirection.z, nightFlag));
            }
        }

        private float GetEffectiveWindowTimeFlowSpeed()
        {
            return Mathf.Max(0.001f, windowTimeHoursPerSecond * 25f);
        }
        private void TickWindowTime()
        {
            if (currentLayout == null || !currentLayout.windowTimeFlow)
            {
                return;
            }

            currentLayout.windowHour = Mathf.Repeat(currentLayout.windowHour + Time.deltaTime * GetEffectiveWindowTimeFlowSpeed(), 24f);
            currentLayout.timeOfDay = GetTimeTheme(currentLayout.windowHour);
            var backdropColor = GetBackdropColor(currentLayout.windowHour, currentLayout.weatherTheme);
            var lightColor = GetLightColor(currentLayout.windowHour);
            var lightIntensity = GetLightIntensity(currentLayout.windowHour, currentLayout.weatherTheme);
            ApplyLook(backdropColor, lightColor, lightIntensity, 0.22f, GetMusicVolume(currentLayout.musicTheme));
            ApplySkybox(currentLayout, backdropColor, lightColor, lightIntensity);
            ApplyAhd2Time(currentLayout);
            var panel = FindAnyObjectByType<RoomoraFloatingPanel>();
            if (panel != null)
            {
                panel.RefreshStatus();
            }
            environmentUpdateClock += Time.deltaTime;
            if (environmentUpdateClock > 0.5f)
            {
                DynamicGI.UpdateEnvironment();
                environmentUpdateClock = 0f;
            }
        }

        private void AnimateSkybox()
        {
            if (RenderSettings.skybox == null || skyboxRotationDegreesPerSecond <= 0f)
            {
                return;
            }

            skyRotation = Mathf.Repeat(skyRotation + Time.deltaTime * skyboxRotationDegreesPerSecond, 360f);
            RenderSettings.skybox.SetFloat(RoomoraSkyRotation, GetSkyboxRotation());
        }

        private float GetSkyboxRotation()
        {
            return Mathf.Repeat(skyRotation + SkyTrajectoryYawOffset, 360f);
        }
        private Material SelectSkybox(TimeOfDayTheme timeOfDay)
        {
            switch (timeOfDay)
            {
                case TimeOfDayTheme.Morning:
                    return skyboxMorning != null ? skyboxMorning : skyboxDusk != null ? skyboxDusk : skyboxNight;
                case TimeOfDayTheme.Dusk:
                    return skyboxDusk != null ? skyboxDusk : skyboxNight != null ? skyboxNight : skyboxMorning;
                default:
                    return skyboxNight != null ? skyboxNight : skyboxDusk != null ? skyboxDusk : skyboxMorning;
            }
        }

        private Material ResolveAhd2Skybox(float hour)
        {
            var previous = GetSkyKey(0f, skyboxNight2 != null ? skyboxNight2 : skyboxNight);
            var next = previous;
            var keys = new[]
            {
                GetSkyKey(4f, skyboxPreDawn),
                GetSkyKey(5.5f, skyboxDawn),
                GetSkyKey(7f, skyboxAfterDawn != null ? skyboxAfterDawn : skyboxMorning),
                GetSkyKey(11f, skyboxNoon1),
                GetSkyKey(14f, skyboxNoon2),
                GetSkyKey(17f, skyboxPreDusk),
                GetSkyKey(18.2f, skyboxDusk),
                GetSkyKey(19.5f, skyboxAfterDusk),
                GetSkyKey(21f, skyboxNight),
                GetSkyKey(23f, skyboxNight2 != null ? skyboxNight2 : skyboxNight)
            };

            for (var i = 0; i < keys.Length; i++)
            {
                if (hour >= keys[i].hour)
                {
                    previous = keys[i];
                }
                else
                {
                    next = keys[i];
                    break;
                }
            }

            if (hour >= keys[keys.Length - 1].hour)
            {
                next = GetSkyKey(24f, skyboxNight2 != null ? skyboxNight2 : skyboxNight);
            }

            if (previous.material == null)
            {
                return SelectSkybox(GetTimeTheme(hour));
            }

            if (next.material == null || next.material == previous.material || Mathf.Approximately(previous.hour, next.hour))
            {
                return previous.material;
            }

            if (runtimeSkybox == null)
            {
                runtimeSkybox = new Material(previous.material) { name = "Roomora_AHD2_RuntimeSkybox" };
            }

            runtimeSkybox.Lerp(previous.material, next.material, Mathf.InverseLerp(previous.hour, next.hour, hour));
            return runtimeSkybox;
        }

        private static SkyKey GetSkyKey(float hour, Material material)
        {
            return new SkyKey { hour = hour, material = material };
        }

        private static Vector3 GetAhd2LightDirection(float hour)
        {
            var sunAngle = Mathf.Lerp(-90f, 270f, Mathf.Repeat(hour, 24f) / 24f);
            return -(Quaternion.Euler(sunAngle, 90f, 0f) * Vector3.forward).normalized;
        }

        private static TimeOfDayTheme GetTimeTheme(float hour)
        {
            hour = Mathf.Repeat(hour, 24f);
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

        private struct SkyKey
        {
            public float hour;
            public Material material;
        }

        private void DisableBackdropPlane()
        {
            if (backdrop == null)
            {
                return;
            }

            var renderer = backdrop.GetComponent<Renderer>();
            if (renderer != null)
            {
                renderer.enabled = false;
            }

            var collider = backdrop.GetComponent<Collider>();
            if (collider != null)
            {
                collider.enabled = false;
            }

            var visuals = backdrop.transform.Find("WindowViewVisuals");
            if (visuals != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(visuals.gameObject);
                }
                else
                {
                    DestroyImmediate(visuals.gameObject);
                }
            }
        }

        private static AudioClip CreateNoiseClip(AmbienceTheme theme)
        {
            const int sampleRate = 22050;
            const int seconds = 2;
            var samples = new float[sampleRate * seconds];
            var seed = 17 + (int)theme * 101;
            var random = new System.Random(seed);
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)sampleRate;
                var baseTone = Mathf.Sin(t * Mathf.PI * 2f * (theme == AmbienceTheme.RainyNight ? 110f : 55f)) * 0.025f;
                var noise = ((float)random.NextDouble() * 2f - 1f) * (theme == AmbienceTheme.RainyNight ? 0.07f : 0.025f);
                var pulse = Mathf.Sin(t * Mathf.PI * 2f * 1.25f) * 0.012f;
                samples[i] = Mathf.Clamp(baseTone + noise + pulse, -0.15f, 0.15f);
            }

            var clip = AudioClip.Create("Roomora_" + theme + "_Ambience", samples.Length, 1, sampleRate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private AudioClip ResolveMusicClip(RoomLayoutData layout)
        {
            layout.musicTheme = MusicTheme.Custom;
            if (customMusic == null && !string.IsNullOrEmpty(customMusicResourcePath))
            {
                customMusic = Resources.Load<AudioClip>(customMusicResourcePath);
            }

            return customMusic;
        }

        private void BuildWindowView(RoomLayoutData layout, Color backdropColor)
        {
            var visuals = backdrop.transform.Find("WindowViewVisuals");
            if (visuals != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(visuals.gameObject);
                }
                else
                {
                    DestroyImmediate(visuals.gameObject);
                }
            }

            var root = new GameObject("WindowViewVisuals");
            root.transform.SetParent(backdrop.transform, false);
            root.transform.localPosition = new Vector3(0f, 0f, -0.65f);
            root.transform.localScale = Vector3.one;

            var distant = Tint(backdropColor, 0.22f);
            switch (layout.windowScenery)
            {
                case WindowScenery.Mountains:
                    AddViewBlock(root.transform, "MountainLeft", new Vector3(-0.55f, -0.05f, 0f), new Vector3(0.52f, 0.38f, 0.02f), distant);
                    AddViewBlock(root.transform, "MountainRight", new Vector3(0.4f, -0.02f, 0f), new Vector3(0.72f, 0.46f, 0.02f), distant);
                    break;
                case WindowScenery.Field:
                    AddViewBlock(root.transform, "FieldBand", new Vector3(0f, -0.32f, 0f), new Vector3(1.45f, 0.25f, 0.02f), new Color(0.38f, 0.58f, 0.32f));
                    AddViewBlock(root.transform, "FlowerGlow", new Vector3(0.38f, -0.18f, -0.01f), new Vector3(0.22f, 0.05f, 0.02f), new Color(0.95f, 0.62f, 0.42f));
                    break;
                case WindowScenery.Ocean:
                    AddViewBlock(root.transform, "OceanBand", new Vector3(0f, -0.24f, 0f), new Vector3(1.5f, 0.23f, 0.02f), new Color(0.24f, 0.44f, 0.58f));
                    AddViewBlock(root.transform, "Horizon", new Vector3(0f, -0.05f, -0.01f), new Vector3(1.5f, 0.025f, 0.02f), new Color(0.86f, 0.72f, 0.52f));
                    break;
                default:
                    AddViewBlock(root.transform, "CityA", new Vector3(-0.48f, -0.2f, 0f), new Vector3(0.18f, 0.45f, 0.02f), distant);
                    AddViewBlock(root.transform, "CityB", new Vector3(-0.18f, -0.12f, 0f), new Vector3(0.18f, 0.58f, 0.02f), distant);
                    AddViewBlock(root.transform, "CityC", new Vector3(0.22f, -0.18f, 0f), new Vector3(0.28f, 0.48f, 0.02f), distant);
                    AddViewBlock(root.transform, "CityD", new Vector3(0.55f, -0.08f, 0f), new Vector3(0.16f, 0.68f, 0.02f), distant);
                    break;
            }

            if (layout.timeOfDay != TimeOfDayTheme.Night)
            {
                RoomoraPrimitive.Sphere("SunDisc", root.transform, new Vector3(0.55f, 0.35f, -0.03f), new Vector3(0.15f, 0.15f, 0.02f), palette.LampWarm);
            }
            else
            {
                RoomoraPrimitive.Sphere("MoonDisc", root.transform, new Vector3(0.48f, 0.35f, -0.03f), new Vector3(0.1f, 0.1f, 0.02f), palette.WindowGlass);
            }

            if (layout.weatherTheme == WeatherTheme.Rain)
            {
                for (var i = 0; i < 9; i++)
                {
                    AddViewBlock(root.transform, "Rain_" + i, new Vector3(-0.68f + i * 0.17f, 0.1f - (i % 3) * 0.18f, -0.05f), new Vector3(0.015f, 0.28f, 0.01f), new Color(0.55f, 0.78f, 1f, 0.7f));
                }
            }
            else if (layout.weatherTheme == WeatherTheme.Snow)
            {
                for (var i = 0; i < 7; i++)
                {
                    RoomoraPrimitive.Sphere("Snow_" + i, root.transform, new Vector3(-0.6f + i * 0.2f, 0.25f - (i % 3) * 0.22f, -0.05f), new Vector3(0.035f, 0.035f, 0.01f), palette.WindowGlass);
                }
            }
            else if (layout.weatherTheme == WeatherTheme.Fog)
            {
                AddViewBlock(root.transform, "FogBand", new Vector3(0f, 0.02f, -0.06f), new Vector3(1.55f, 0.38f, 0.01f), new Color(0.72f, 0.76f, 0.78f, 0.7f));
            }
        }

        private GameObject AddViewBlock(Transform root, string name, Vector3 position, Vector3 scale, Color color)
        {
            return RoomoraPrimitive.Cube(name, root, position, scale, CreateTransientMaterial("Roomora " + name, color));
        }

        private static Material CreateTransientMaterial(string name, Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null)
            {
                shader = Shader.Find("Standard");
            }

            var material = new Material(shader) { name = name, color = color };
            if (color.a < 0.99f)
            {
                material.SetFloat("_Surface", 1f);
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = 3000;
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            return material;
        }

        private static Color GetBackdropColor(float hour, WeatherTheme weather)
        {
            var baseColor = EvaluateHourColor(hour,
                new Color(0.02f, 0.04f, 0.1f),
                new Color(0.72f, 0.44f, 0.27f),
                new Color(0.58f, 0.72f, 0.84f),
                new Color(0.95f, 0.45f, 0.34f),
                new Color(0.08f, 0.13f, 0.22f));

            if (weather == WeatherTheme.Fog)
            {
                return Color.Lerp(baseColor, Color.gray, 0.38f);
            }

            if (weather == WeatherTheme.Snow)
            {
                return Color.Lerp(baseColor, Color.white, 0.18f);
            }

            return weather == WeatherTheme.Rain ? Color.Lerp(baseColor, Color.black, 0.16f) : baseColor;
        }

        private static Color GetLightColor(float hour)
        {
            return EvaluateHourColor(hour,
                new Color(0.32f, 0.42f, 0.75f),
                new Color(1f, 0.62f, 0.38f),
                new Color(1f, 0.88f, 0.68f),
                new Color(1f, 0.48f, 0.25f),
                new Color(0.45f, 0.58f, 0.85f));
        }

        private static float GetLightIntensity(float hour, WeatherTheme weather)
        {
            hour = Mathf.Repeat(hour, 24f);
            var daylight = Mathf.Clamp01(Mathf.InverseLerp(5.5f, 8f, hour)) * (1f - Mathf.Clamp01(Mathf.InverseLerp(17.5f, 20.5f, hour)));
            var duskGlow = Mathf.Clamp01(1f - Mathf.Abs(hour - 18.5f) / 2.2f) * 0.45f;
            var value = Mathf.Max(0.12f, daylight * 1.05f + duskGlow);
            return weather == WeatherTheme.Rain || weather == WeatherTheme.Fog ? value * 0.65f : value;
        }

        private static Color EvaluateHourColor(float hour, Color night, Color dawn, Color day, Color dusk, Color lateNight)
        {
            hour = Mathf.Repeat(hour, 24f);
            if (hour < 5.5f)
            {
                return Color.Lerp(night, dawn, Mathf.InverseLerp(4f, 5.5f, hour));
            }

            if (hour < 8f)
            {
                return Color.Lerp(dawn, day, Mathf.InverseLerp(5.5f, 8f, hour));
            }

            if (hour < 17f)
            {
                return day;
            }

            if (hour < 19.5f)
            {
                return Color.Lerp(day, dusk, Mathf.InverseLerp(17f, 19.5f, hour));
            }

            if (hour < 22f)
            {
                return Color.Lerp(dusk, lateNight, Mathf.InverseLerp(19.5f, 22f, hour));
            }

            return lateNight;
        }

        private static float GetMusicVolume(MusicTheme musicTheme)
        {
            return 0.32f;
        }

        private static Color Tint(Color color, float amount)
        {
            return Color.Lerp(color, Color.black, amount);
        }
    }
}

