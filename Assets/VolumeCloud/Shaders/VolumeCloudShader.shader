Shader "VolumeCloud/CloudRayMarching"
{
    Properties
    {
        _CloudNoiseTex ("Cloud Noise Texture", 3D) = "white" {}
        _RayMarchSteps ("Ray March Steps", Int) = 32
        _DensityThreshold ("Density Threshold", Range(0, 1)) = 0.3
        _CloudEdgeSoftness ("Cloud Edge Softness", Range(0.001, 1)) = 0.1
        _DensityMultiplier ("Density Multiplier", Float) = 1.0
        _DetailStrength ("Detail Strength", Range(0, 1)) = 0.5
        _Absorption ("Absorption", Float) = 1.0
        _CloudColor ("Cloud Color", Color) = (1, 1, 1, 0.75)
        _LightDir ("Light Direction", Vector) = (0, -1, 0, 0)
        _LightColor ("Light Color", Color) = (1, 1, 1, 1)
        _LightIntensity ("Light Intensity", Float) = 1.0
        _LightAbsorption ("Light Absorption", Float) = 0.5
        _NoiseScale ("Noise Scale", Vector) = (1, 1, 1, 0)
        _NoiseOffset ("Noise Offset", Vector) = (0, 0, 0, 0)
        _NoiseSpeed ("Noise Speed", Float) = 0.02
        _AmbientColor ("Ambient Color", Color) = (0.5, 0.6, 0.7, 1)
        _AmbientStrength ("Ambient Strength", Range(0, 2)) = 0.4
        _PowderStrength ("Powder Strength", Range(0, 2)) = 0.4
        _ForwardScattering ("Forward Scattering", Range(-0.99, 0.99)) = 0.3
        _BackScattering ("Back Scattering", Range(-0.99, 0.99)) = -0.3
        _HeightGradientStrength ("Height Gradient Strength", Range(0, 2)) = 1.0
        _CloudBottomFade ("Bottom Fade", Range(0.001, 1)) = 0.2
        _CloudTopFade ("Top Fade", Range(0.001, 1)) = 0.3
        _Debug ("Debug", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "VolumeCloudPass"

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Front

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 4.5

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE3D(_CloudNoiseTex);
            SAMPLER(sampler_CloudNoiseTex);

            int _RayMarchSteps;
            float _DensityThreshold;
            float _CloudEdgeSoftness;
            float _DensityMultiplier;
            float _DetailStrength;
            float _Absorption;
            float4 _CloudColor;
            float3 _LightDir;
            float4 _LightColor;
            float _LightIntensity;
            float _LightAbsorption;
            float3 _NoiseScale;
            float3 _NoiseOffset;
            float _NoiseSpeed;
            float4 _AmbientColor;
            float _AmbientStrength;
            float _PowderStrength;
            float _ForwardScattering;
            float _BackScattering;
            float _HeightGradientStrength;
            float _CloudBottomFade;
            float _CloudTopFade;
            float _Debug;

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 positionOS : TEXCOORD1;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionOS = input.positionOS.xyz;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            bool RayBoxIntersection(float3 rayOrigin, float3 rayDir, float3 boxMin, float3 boxMax, out float tNear, out float tFar)
            {
                float3 invDir = rcp(rayDir + 1e-6);
                float3 t0 = (boxMin - rayOrigin) * invDir;
                float3 t1 = (boxMax - rayOrigin) * invDir;
                float3 tMin = min(t0, t1);
                float3 tMax = max(t0, t1);
                tNear = max(max(tMin.x, tMin.y), tMin.z);
                tFar = min(min(tMax.x, tMax.y), tMax.z);
                return tFar > max(tNear, 0.0);
            }

            float SampleCloudDensity(float3 uvw)
            {
                float3 samplingUVW = uvw * _NoiseScale + _NoiseOffset + _Time.y * _NoiseSpeed;
                float4 noise = SAMPLE_TEXTURE3D_LOD(_CloudNoiseTex, sampler_CloudNoiseTex, samplingUVW, 0);
                float density = noise.r - noise.g * _DetailStrength;

                float bottomFade = saturate(uvw.y / max(_CloudBottomFade, 0.001));
                float topFade = saturate((1.0 - uvw.y) / max(_CloudTopFade, 0.001));
                float heightGradient = lerp(1.0, bottomFade * topFade, _HeightGradientStrength);
                density *= heightGradient;

                float softDensity = saturate((density - _DensityThreshold) / max(_CloudEdgeSoftness, 0.001));
                return max(0.0, softDensity * _DensityMultiplier);
            }

            float PhaseApprox(float viewDotLight)
            {
                float forward = pow(saturate(viewDotLight * 0.5 + 0.5), 2.0) * max(0.0, _ForwardScattering);
                float back = pow(saturate(-viewDotLight * 0.5 + 0.5), 2.0) * max(0.0, -_BackScattering);
                return 1.0 + forward + back;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 rayOriginOS = TransformWorldToObject(_WorldSpaceCameraPos);
                float3 rayDirOS = normalize(input.positionOS - rayOriginOS);

                float tNear;
                float tFar;
                if (!RayBoxIntersection(rayOriginOS, rayDirOS, float3(-0.5, -0.5, -0.5), float3(0.5, 0.5, 0.5), tNear, tFar))
                {
                    discard;
                }

                tNear = max(tNear, 0.0);
                float rayLength = max(tFar - tNear, 0.0);
                int steps = clamp(_RayMarchSteps, 1, 96);
                float stepSize = rayLength / steps;
                float3 lightDirOS = normalize(mul((float3x3)GetWorldToObjectMatrix(), -_LightDir));
                float3 viewDirOS = -rayDirOS;

                float transmittance = 1.0;
                float3 result = 0.0;

                [loop]
                for (int i = 0; i < 96; i++)
                {
                    if (i >= steps)
                    {
                        break;
                    }

                    float t = tNear + (i + 0.5) * stepSize;
                    float3 positionOS = rayOriginOS + rayDirOS * t;
                    float3 uvw = positionOS + 0.5;

                    float density = SampleCloudDensity(uvw);
                    if (density > 0.001)
                    {
                        float lightDensity = SampleCloudDensity(saturate(uvw + lightDirOS * 0.08));
                        float lightTransmission = exp(-lightDensity * _LightAbsorption);
                        float powder = 1.0 - exp(-density * max(0.001, _PowderStrength));
                        float phase = PhaseApprox(dot(viewDirOS, lightDirOS));
                        float3 lighting = _AmbientColor.rgb * _AmbientStrength;
                        lighting += _LightColor.rgb * _LightIntensity * lightTransmission * (1.0 + powder) * phase;

                        float alpha = 1.0 - exp(-density * _Absorption * stepSize);
                        result += transmittance * alpha * lighting * _CloudColor.rgb;
                        transmittance *= 1.0 - alpha;

                        if (transmittance < 0.02)
                        {
                            break;
                        }
                    }
                }

                float alphaOut = saturate((1.0 - transmittance) * _CloudColor.a);
                return half4(result, alphaOut);
            }
            ENDHLSL
        }
    }
}
