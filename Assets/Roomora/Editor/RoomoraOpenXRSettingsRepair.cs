using System;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

namespace Roomora.Editor
{
    [InitializeOnLoad]
    public static class RoomoraOpenXRSettingsRepair
    {
        static RoomoraOpenXRSettingsRepair()
        {
            EditorApplication.delayCall += RepairIfNeeded;
        }

        [MenuItem("Roomora/Internal/Repair OpenXR Package Settings")]
        public static void Repair()
        {
            RegenerateOpenXRPackageSettings();
            EnableAndroidFeature("com.unity.openxr.feature.metaquest");
            EnableAndroidFeature("com.meta.openxr.feature.metaxr");
            EnableAndroidFeature("com.unity.openxr.feature.input.oculustouch");
            EnableAndroidFeature("com.meta.openxr.feature.foveation");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Roomora OpenXR package settings repaired.");
        }

        private static void RepairIfNeeded()
        {
            if (OpenXRPackageSettingsHasNoDuplicates())
            {
                return;
            }

            Repair();
        }

        private static void RegenerateOpenXRPackageSettings()
        {
            var validationType = FindType("UnityEditor.XR.OpenXR.OpenXRProjectValidation");
            var method = validationType?.GetMethod(
                "RegenerateXRPackageSettingsAsset",
                BindingFlags.Static | BindingFlags.NonPublic);

            if (method == null)
            {
                Debug.LogWarning("OpenXR regenerate method was not found; skipping package settings regeneration.");
                return;
            }

            method.Invoke(null, null);
        }

        private static bool OpenXRPackageSettingsHasNoDuplicates()
        {
            var validationType = FindType("UnityEditor.XR.OpenXR.OpenXRProjectValidation");
            var method = validationType?.GetMethod(
                "AssetHasNoDuplicates",
                BindingFlags.Static | BindingFlags.NonPublic);

            if (method == null)
            {
                return true;
            }

            return (bool)method.Invoke(null, null);
        }

        private static Type FindType(string fullName)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var i = 0; i < assemblies.Length; i++)
            {
                var type = assemblies[i].GetType(fullName, false);
                if (type != null)
                {
                    return type;
                }
            }

            return null;
        }

        private static void EnableAndroidFeature(string featureId)
        {
            var settings = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (settings == null)
            {
                Debug.LogWarning($"OpenXR Android settings were not found; could not enable {featureId}.");
                return;
            }

            OpenXRFeature feature = null;
            var features = settings.GetFeatures();
            for (var i = 0; i < features.Length; i++)
            {
                if (features[i] != null && string.Equals(GetFeatureId(features[i]), featureId, StringComparison.OrdinalIgnoreCase))
                {
                    feature = features[i];
                    break;
                }
            }

            if (feature == null)
            {
                Debug.LogWarning($"OpenXR feature was not found: {featureId}");
                return;
            }

            feature.enabled = true;
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(settings);
        }

        private static string GetFeatureId(OpenXRFeature feature)
        {
            var type = feature.GetType();
            var property = type.GetProperty("featureIdInternal", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (property != null)
            {
                return property.GetValue(feature) as string;
            }

            var field = type.GetField("featureIdInternal", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return field?.GetValue(feature) as string;
        }
    }
}
