// LightSouls/Skybox HDRI Fog - equirectangular (lat-long) HDRI skybox that melts into the scene fog
// at the horizon and replaces the empty lower hemisphere of "puresky" HDRIs with a ground colour.
// Mapping, rotation and HDR decoding match the built-in Skybox/Panoramic shader, so an HDRI looks
// the same after switching. Fog colour is unity_FogColor (Lighting window), so it always matches.
Shader "LightSouls/Skybox HDRI Fog"
{
    Properties
    {
        [NoScaleOffset] _Tex("Spherical (HDR)", 2D) = "grey" {}
        _Tint("Tint", Color) = (1, 1, 1, 1)
        _Exposure("Exposure", Range(0.0, 8.0)) = 1.0
        _Rotation("Rotation", Range(0, 360)) = 0

        [Header(Horizon Fog)]
        _HorizonFogHeight("Horizon Fog Height (sin elevation)", Range(-0.2, 0.5)) = 0.12
        _HorizonFogFalloff("Horizon Fog Falloff", Range(0.01, 1.0)) = 0.25
        _FogBlendStrength("Fog Blend Strength", Range(0.0, 1.0)) = 1.0

        [Header(Below Horizon)]
        _GroundColor("Ground Color", Color) = (0.17, 0.16, 0.14, 1)
        _GroundFadeRange("Ground Fade Range (sin elevation)", Range(0.01, 0.5)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Background"
            "RenderType" = "Background"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex SkyboxVertex
            #pragma fragment SkyboxFragment

            // Only used to know whether scene fog is enabled (no per-pixel fog factor is computed).
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/EntityLighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Tex_HDR;    // HDR decode instructions, filled by Unity for the _Tex slot
                half4  _Tint;
                half4  _GroundColor;
                half   _Exposure;
                float  _Rotation;
                half   _HorizonFogHeight;
                half   _HorizonFogFalloff;
                half   _FogBlendStrength;
                half   _GroundFadeRange;
            CBUFFER_END

            TEXTURE2D(_Tex);
            SAMPLER(sampler_Tex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS  : SV_POSITION;
                float3 directionWS : TEXCOORD0; // unnormalized view direction, already rotated
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Same rotation as Skybox/Panoramic's RotateAroundYInDegrees.
            float3 RotateAroundYInDegrees(float3 direction, float angleDegrees)
            {
                float angle = angleDegrees * PI / 180.0;
                float sinA, cosA;
                sincos(angle, sinA, cosA);
                float2x2 m = float2x2(cosA, -sinA, sinA, cosA);
                return float3(mul(m, direction.xz), direction.y).xzy;
            }

            Varyings SkyboxVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                // The skybox mesh is centred on the camera: its object-space position is the view direction.
                // Panoramic rotates the mesh by +_Rotation; rotating the lookup by -_Rotation is the same
                // image, so _Rotation values carry over 1:1.
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.directionWS = RotateAroundYInDegrees(input.positionOS.xyz, -_Rotation);
                return output;
            }

            half4 SkyboxFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 direction = normalize(input.directionWS);

                // Lat-long UV, identical to Skybox/Panoramic's ToRadialCoords.
                float longitude = atan2(direction.z, direction.x);
                float latitude = acos(clamp(direction.y, -1.0, 1.0));
                float2 uv = float2(0.5, 1.0) - float2(longitude * (0.5 * INV_PI), latitude * INV_PI);

                // Seam fix: u wraps 1 -> 0 behind the camera and its derivative explodes there, which
                // would pick the smallest mip along a 1-pixel line. A second u with the wrap on the
                // opposite side has continuous derivatives at the seam; use whichever is smaller.
                float2 dUVdx = ddx(uv);
                float2 dUVdy = ddy(uv);
                float uShifted = frac(uv.x + 0.5);
                float dShiftedDx = ddx(uShifted);
                float dShiftedDy = ddy(uShifted);
                if (abs(dShiftedDx) + abs(dShiftedDy) < abs(dUVdx.x) + abs(dUVdy.x))
                {
                    dUVdx.x = dShiftedDx;
                    dUVdy.x = dShiftedDy;
                }

                half4 encoded = SAMPLE_TEXTURE2D_GRAD(_Tex, sampler_Tex, uv, dUVdx, dUVdy);
                half3 sky = DecodeHDREnvironment(encoded, _Tex_HDR) * _Tint.rgb * _Exposure;

                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                    half fogStrength = _FogBlendStrength;
                #else
                    half fogStrength = half(0.0);
                #endif
                half3 fogColor = unity_FogColor.rgb;

                // Below the horizon puresky HDRIs are black/empty: fade to ground, which itself leans to
                // the fog colour so distant fogged geometry and the "ground" meet without a seam.
                half belowHorizon = smoothstep(half(0.0), half(1.0), saturate(-direction.y / _GroundFadeRange));
                half3 groundColor = lerp(_GroundColor.rgb, fogColor, fogStrength);
                sky = lerp(sky, groundColor, belowHorizon);

                // Horizon fog: full fog colour below _HorizonFogHeight, clear sky above height + falloff.
                half horizonFog = half(1.0) - smoothstep(_HorizonFogHeight, _HorizonFogHeight + _HorizonFogFalloff, half(direction.y));
                sky = lerp(sky, fogColor, horizonFog * fogStrength);

                return half4(sky, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
