using AHD2TimeOfDay;
using Roomora;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Roomora.Editor
{
    public static class RoomoraAhd2DemoSetup
    {
        private const string ScenePath = "Assets/Roomora/Scenes/RoomoraMain.unity";
        private const string TodRoot = "Assets/TODSystem";
        private const string ApplyFlagPath = "Temp/RoomoraApplyAhd2Demo.flag";
        // The flag keeps this setup callable without adding another scene-mutating menu item.

        [InitializeOnLoadMethod]
        private static void ApplyWhenFlagged()
        {
            if (!File.Exists(ApplyFlagPath))
            {
                return;
            }

            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(ApplyFlagPath))
                {
                    return;
                }

                File.Delete(ApplyFlagPath);
                ApplyToCurrentScene();
            };
        }

        public static void ApplyToCurrentScene()
        {
            if (!EditorSceneManager.GetActiveScene().isLoaded ||
                EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath);
            }

            var todGlobalParameters = ConfigureTodAssets();
            var sun = EnsureSun();
            var todController = EnsureTodController(todGlobalParameters, sun);
            EnsureGlobalVolume();
            EnsureReflectionProbe(todGlobalParameters);
            ConfigureRenderSettings(todGlobalParameters);
            BindRoomoraAmbience(todController, todGlobalParameters, sun);

            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Roomora AHD2 demo lighting setup applied to current scene.");
        }

        private static TODGlobalParameters ConfigureTodAssets()
        {
            var parameters = AssetDatabase.LoadAssetAtPath<TODGlobalParameters>(TodRoot + "/TODGlobalParameters.asset");
            if (parameters == null)
            {
                throw new System.InvalidOperationException("Missing " + TodRoot + "/TODGlobalParameters.asset");
            }

            var dawn = LoadTod("Dawn2AfterDawn");
            var afterDawn = LoadTod("AfterDawn2Noon1");
            var noon1 = LoadTod("Noon12Noon2");
            var noon2 = LoadTod("Noon22PreDusk");
            var preDusk = LoadTod("PreDusk2Dusk");
            var dusk = LoadTod("Dusk2AfterDusk");
            var afterDusk = LoadTod("AfterDusk2Night1");
            var night1 = LoadTod("Night12Night2");
            var night2 = LoadTod("Night22PreDawn");
            var preDawn = LoadTod("PreDawn2Dawn");

            SetTod(dawn, LoadSky("Dawn"), afterDawn);
            SetTod(afterDawn, LoadSky("AfterDawn"), noon1);
            SetTod(noon1, LoadSky("Noon1"), noon2);
            SetTod(noon2, LoadSky("Noon2"), preDusk);
            SetTod(preDusk, LoadSky("PreDusk"), dusk);
            SetTod(dusk, LoadSky("Dusk"), afterDusk);
            SetTod(afterDusk, LoadSky("AfterDusk"), night1);
            SetTod(night1, LoadSky("Night1"), night2);
            SetTod(night2, LoadSky("Night2"), preDawn);
            SetTod(preDawn, LoadSky("PreDawn"), dawn);

            parameters.materials = EnsureArray(parameters.materials, 1);
            parameters.materials[0] = AssetDatabase.LoadAssetAtPath<Material>(TodRoot + "/Material/HDRSkyBox_BaseSky.mat");
            parameters.timeOfDays = new[]
            {
                dawn, afterDawn, noon1, noon2, preDusk, dusk, afterDusk, night1, night2, preDawn
            };
            parameters.CurrentTime = 21f;
            parameters.isTimeFlow = false;
            parameters.timeFlowSpeed = 0.025f;
            parameters.timeFlowScale = 10f;

            EditorUtility.SetDirty(parameters);
            return parameters;
        }

        private static TimeOfDay LoadTod(string name)
        {
            return AssetDatabase.LoadAssetAtPath<TimeOfDay>(TodRoot + "/TOD/" + name + ".asset");
        }

        private static Material LoadSky(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Material>(
                TodRoot + "/Material/HDRSkyBox_BaseSky_TOD/" + name + "_HDRSkyBox_BaseSky.mat");
        }

        private static void SetTod(TimeOfDay tod, Material sky, TimeOfDay next)
        {
            if (tod == null)
            {
                return;
            }

            tod.materials = EnsureArray(tod.materials, 1);
            tod.materials[0] = sky;
            tod.nextTOD = next;
            EditorUtility.SetDirty(tod);
        }

        private static T[] EnsureArray<T>(T[] source, int length)
        {
            if (source != null && source.Length >= length)
            {
                return source;
            }

            var target = new T[length];
            if (source != null)
            {
                source.CopyTo(target, 0);
            }

            return target;
        }

        private static Light EnsureSun()
        {
            var sunObject = GameObject.Find("RoomoraSun");
            if (sunObject == null)
            {
                sunObject = new GameObject("RoomoraSun");
            }

            sunObject.transform.position = Vector3.zero;
            sunObject.transform.rotation = Quaternion.Euler(42f, -28f, 0f);
            var sun = sunObject.GetComponent<Light>();
            if (sun == null)
            {
                sun = sunObject.AddComponent<Light>();
            }

            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 0.65f;
            sun.color = new Color(1f, 0.76f, 0.58f);
            EditorUtility.SetDirty(sunObject);
            return sun;
        }

        private static TODController EnsureTodController(TODGlobalParameters parameters, Light sun)
        {
            var controller = Object.FindAnyObjectByType<TODController>();
            if (controller == null)
            {
                var controllerObject = new GameObject("TimeOfDaysController");
                controller = controllerObject.AddComponent<TODController>();
            }
            else
            {
                controller.gameObject.name = "TimeOfDaysController";
            }

            controller.todGlobalParameters = parameters;
            controller.MainLight = sun;
            controller.isTimeFlow = parameters.isTimeFlow;
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void EnsureGlobalVolume()
        {
            var volumeObject = GameObject.Find("Global Volume");
            if (volumeObject == null)
            {
                volumeObject = new GameObject("Global Volume");
            }

            var volume = volumeObject.GetComponent<Volume>();
            if (volume == null)
            {
                volume = volumeObject.AddComponent<Volume>();
            }

            volume.isGlobal = true;
            volume.priority = 1f;
            volume.weight = 1f;
            EditorUtility.SetDirty(volumeObject);
        }

        private static void EnsureReflectionProbe(TODGlobalParameters parameters)
        {
            var probeObject = GameObject.Find("AHD2ReflectionProbe");
            if (probeObject == null)
            {
                probeObject = new GameObject("AHD2ReflectionProbe");
            }

            probeObject.SetActive(false);
            probeObject.transform.position = new Vector3(0f, 1.4f, 0f);
            var reflectionProbe = probeObject.GetComponent<ReflectionProbe>();
            if (reflectionProbe == null)
            {
                reflectionProbe = probeObject.AddComponent<ReflectionProbe>();
            }

            reflectionProbe.mode = ReflectionProbeMode.Custom;
            reflectionProbe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            reflectionProbe.resolution = 64;
            reflectionProbe.size = new Vector3(6f, 4f, 6f);
            reflectionProbe.intensity = 0.6f;

            var reflectorProbe = probeObject.GetComponent<ReflectorProbe>();
            if (reflectorProbe == null)
            {
                reflectorProbe = probeObject.AddComponent<ReflectorProbe>();
            }

            reflectorProbe.TodGlobalParameters = parameters;
            reflectorProbe.bakeable = true;
            probeObject.SetActive(true);
            EditorUtility.SetDirty(probeObject);
        }

        private static void ConfigureRenderSettings(TODGlobalParameters parameters)
        {
            if (parameters.materials != null && parameters.materials.Length > 0)
            {
                RenderSettings.skybox = parameters.materials[0];
            }

            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = 0.45f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.12f, 0.13f, 0.18f);
            RenderSettings.fogDensity = 0.006f;
            DynamicGI.UpdateEnvironment();
        }

        private static void BindRoomoraAmbience(TODController controller, TODGlobalParameters parameters, Light sun)
        {
            var ambience = Object.FindAnyObjectByType<RoomoraAmbienceController>();
            if (ambience == null)
            {
                return;
            }

            ambience.todController = controller;
            ambience.todGlobalParameters = parameters;
            ambience.sun = sun;
            EditorUtility.SetDirty(ambience);
        }
    }
}
