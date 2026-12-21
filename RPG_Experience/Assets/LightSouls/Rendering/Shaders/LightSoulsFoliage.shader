// LightSouls/Foliage - PBR foliage with wind, back-light translucency and alpha-to-coverage.
// Pine branches / needles, ferns, and bark (bark: Alpha Clip off, Cull Back, Flutter 0, Translucency 0,
// so trunk and branches sway coherently with the same wind function).
Shader "LightSouls/Foliage"
{
    Properties
    {
        [MainTexture] _BaseMap("Albedo (RGB) Alpha (A)", 2D) = "white" {}
        [MainColor] _BaseColor("Color", Color) = (1, 1, 1, 1)

        [Toggle(_ALPHATEST_ON)] _AlphaClip("Alpha Clipping", Float) = 1
        _Cutoff("Alpha Cutoff", Range(0.0, 1.0)) = 0.45
        [ToggleUI] _AlphaToMask("Alpha To Coverage (MSAA)", Float) = 1

        [Toggle(_NORMALMAP)] _UseNormalMap("Use Normal Map", Float) = 0
        [Normal][NoScaleOffset] _BumpMap("Normal Map", 2D) = "bump" {}
        _BumpScale("Normal Scale", Float) = 1.0

        [Toggle(_MASKMAP)] _UseMaskMap("Use Mask Map", Float) = 0
        [NoScaleOffset] _MaskMap("Mask (R occlusion, A smoothness)", 2D) = "white" {}
        _Smoothness("Smoothness", Range(0.0, 1.0)) = 0.25
        _OcclusionStrength("Occlusion Strength", Range(0.0, 1.0)) = 1.0

        [Header(Translucency)]
        _TranslucencyColor("Translucency Color", Color) = (0.55, 0.65, 0.25, 1)
        _TranslucencyStrength("Translucency Strength", Range(0.0, 2.0)) = 0.6
        _TranslucencyPower("Translucency Power", Range(1.0, 16.0)) = 4.0

        [Header(Wind)]
        _WindScale("Wind Scale", Range(0.0, 3.0)) = 1.0
        _FlutterScale("Flutter Scale", Range(0.0, 3.0)) = 1.0
        _WindHeight("Wind Height (object-space m for full bend)", Float) = 8.0
        [Toggle(_WIND_VERTEXCOLOR)] _UseVertexColorWind("Wind Weights From Vertex Color (R bend, G flutter)", Float) = 0

        [Header(Rendering)]
        [Enum(UnityEngine.Rendering.CullMode)] _Cull("Cull", Float) = 2
        [ToggleUI] _DoubleSidedNormals("Flip Normals On Back Faces", Float) = 0
        [ToggleOff] _SpecularHighlights("Specular Highlights", Float) = 1.0
        [ToggleOff] _EnvironmentReflections("Environment Reflections", Float) = 1.0
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "TransparentCutout"
            "Queue" = "AlphaTest"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        // Shared by every pass: one UnityPerMaterial layout (SRP Batcher), textures, wind and surface setup.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
        #include "Include/LightSoulsWind.hlsl"

        // Foliage is never glossy: hard cap so wet-looking plastic highlights cannot occur.
        #define FOLIAGE_MAX_SMOOTHNESS half(0.6)

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4  _BaseColor;
            half4  _TranslucencyColor;
            half   _Cutoff;
            half   _BumpScale;
            half   _Smoothness;
            half   _OcclusionStrength;
            half   _TranslucencyStrength;
            half   _TranslucencyPower;
            half   _DoubleSidedNormals;
            float  _WindScale;
            float  _FlutterScale;
            float  _WindHeight;
        CBUFFER_END

        // _BaseMap / _BumpMap and their samplers come from SurfaceInput.hlsl.
        // The mask map reuses sampler_BaseMap to keep the sampler count low on mobile.
        TEXTURE2D(_MaskMap);

        // Vertex input shared by all deforming passes (unused channels are stripped by the compiler).
        struct FoliageAttributes
        {
            float4 positionOS        : POSITION;
            float3 normalOS          : NORMAL;
            float4 tangentOS         : TANGENT;
            float2 texcoord          : TEXCOORD0;
            float2 staticLightmapUV  : TEXCOORD1;
            float2 dynamicLightmapUV : TEXCOORD2;
            half4  color             : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        // World position after wind. Every pass uses this so shadows/depth/normals match ForwardLit.
        float3 FoliageDisplacedPositionWS(FoliageAttributes input)
        {
            float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
            float3 pivotWS = GetObjectToWorldMatrix()._m03_m13_m23;

            #if defined(_WIND_VERTEXCOLOR)
                float bendWeight = input.color.r;
                float flutterWeight = input.color.g;
            #else
                float bendWeight = saturate(input.positionOS.y / max(_WindHeight, 0.01));
                float flutterWeight = bendWeight;
            #endif

            return LS_ApplyWind(positionWS, pivotWS, bendWeight, flutterWeight, _WindScale, _FlutterScale);
        }

        // +1 for front faces, -1 for back faces when _DoubleSidedNormals is enabled, else +1.
        half FoliageFaceSign(FRONT_FACE_TYPE isFrontFace)
        {
            return lerp(half(1.0), IS_FRONT_VFACE(isFrontFace, half(1.0), half(-1.0)), _DoubleSidedNormals);
        }

        // Alpha test only (shadow / depth passes). Uses URP's Alpha() so alpha-to-coverage sharpening
        // and the plain clip fallback behave exactly like Lit.
        void FoliageAlphaClip(float2 uv)
        {
            Alpha(SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap)).a, _BaseColor, _Cutoff);
        }

        void InitializeFoliageSurfaceData(float2 uv, out SurfaceData surfaceData)
        {
            surfaceData = (SurfaceData)0;

            half4 albedoAlpha = SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap));
            surfaceData.alpha = Alpha(albedoAlpha.a, _BaseColor, _Cutoff);
            surfaceData.albedo = albedoAlpha.rgb * _BaseColor.rgb;

            #if defined(_MASKMAP)
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_BaseMap, uv);
                half occlusion = LerpWhiteTo(mask.r, _OcclusionStrength);
                half smoothness = mask.a * _Smoothness;
            #else
                half occlusion = half(1.0);
                half smoothness = _Smoothness;
            #endif

            // Cheap specular occlusion: cap smoothness and roughen occluded inner needles.
            surfaceData.smoothness = min(smoothness, FOLIAGE_MAX_SMOOTHNESS) * occlusion;
            surfaceData.occlusion = occlusion;
            surfaceData.metallic = half(0.0);
            surfaceData.specular = half3(0.0, 0.0, 0.0);
            surfaceData.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
        }
        ENDHLSL

        // ------------------------------------------------------------------
        // Forward pass: PBR + translucency + GI + fog.
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_Cull]
            ZWrite On
            AlphaToMask [_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex FoliageForwardVertex
            #pragma fragment FoliageForwardFragment

            // Material keywords
            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local_vertex _WIND_VERTEXCOLOR
            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _MASKMAP
            #pragma shader_feature_local_fragment _SPECULARHIGHLIGHTS_OFF
            #pragma shader_feature_local_fragment _ENVIRONMENTREFLECTIONS_OFF

            // Universal Pipeline keywords (same set as URP 17 Lit ForwardLit)
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ EVALUATE_SH_MIXED EVALUATE_SH_VERTEX
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _DBUFFER_MRT1 _DBUFFER_MRT2 _DBUFFER_MRT3
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _FORWARD_PLUS
            #include_with_pragmas "Packages/com.unity.render-pipelines.core/ShaderLibrary/FoveatedRenderingKeywords.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            // Unity defined keywords
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile _ DIRLIGHTMAP_COMBINED
            #pragma multi_compile _ LIGHTMAP_ON
            #pragma multi_compile _ DYNAMICLIGHTMAP_ON
            #pragma multi_compile _ USE_LEGACY_LIGHTMAPS
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_fog
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"

            // GPU Instancing
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Varyings
            {
                float2 uv                       : TEXCOORD0;
                float3 positionWS               : TEXCOORD1;
                float3 normalWS                 : TEXCOORD2;
            #if defined(_NORMALMAP)
                half4  tangentWS                : TEXCOORD3; // xyz: tangent, w: sign
            #endif
            #ifdef _ADDITIONAL_LIGHTS_VERTEX
                half4  fogFactorAndVertexLight  : TEXCOORD5; // x: fogFactor, yzw: vertex light
            #else
                half   fogFactor                : TEXCOORD5;
            #endif
            #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                float4 shadowCoord              : TEXCOORD6;
            #endif
                DECLARE_LIGHTMAP_OR_SH(staticLightmapUV, vertexSH, 8);
            #ifdef DYNAMICLIGHTMAP_ON
                float2 dynamicLightmapUV        : TEXCOORD9;
            #endif
            #ifdef USE_APV_PROBE_OCCLUSION
                float4 probeOcclusion           : TEXCOORD10;
            #endif
                float4 positionCS               : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            // Mirrors InitializeInputData in LitForwardPass.hlsl (without DEBUG_DISPLAY).
            void InitializeInputData(Varyings input, half3 normalTS, out InputData inputData)
            {
                inputData = (InputData)0;
                inputData.positionWS = input.positionWS;

                #if defined(_NORMALMAP)
                    float sgn = input.tangentWS.w;
                    float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
                    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz);
                    inputData.tangentToWorld = tangentToWorld;
                    inputData.normalWS = TransformTangentToWorld(normalTS, tangentToWorld);
                #else
                    inputData.normalWS = input.normalWS;
                #endif

                inputData.normalWS = NormalizeNormalPerPixel(inputData.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    inputData.shadowCoord = input.shadowCoord;
                #elif defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif

                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactorAndVertexLight.x);
                    inputData.vertexLighting = input.fogFactorAndVertexLight.yzw;
                #else
                    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                #endif

                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
            }

            // Copy of InitializeBakedGIData in LitForwardPass.hlsl (lightmaps, APV, SH, shadowmask).
            void InitializeBakedGIData(Varyings input, inout InputData inputData)
            {
                #if defined(DYNAMICLIGHTMAP_ON)
                    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.dynamicLightmapUV, input.vertexSH, inputData.normalWS);
                    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                #elif !defined(LIGHTMAP_ON) && (defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2))
                    inputData.bakedGI = SAMPLE_GI(input.vertexSH,
                        GetAbsolutePositionWS(inputData.positionWS),
                        inputData.normalWS,
                        inputData.viewDirectionWS,
                        input.positionCS.xy,
                        input.probeOcclusion,
                        inputData.shadowMask);
                #else
                    inputData.bakedGI = SAMPLE_GI(input.staticLightmapUV, input.vertexSH, inputData.normalWS);
                    inputData.shadowMask = SAMPLE_SHADOWMASK(input.staticLightmapUV);
                #endif
            }

            // Back-light transmission of one light: strongest when looking through the leaf towards the light.
            half3 FoliageLightTranslucency(Light light, half3 viewDirWS)
            {
                half backLit = PositivePow(saturate(dot(viewDirWS, -light.direction)), _TranslucencyPower);
                half shadow = lerp(half(1.0), light.shadowAttenuation, half(0.7));
                return light.color * (backLit * half(light.distanceAttenuation) * shadow);
            }

            // Sum of translucency over the main light and (per-pixel path only) additional lights.
            // Loop structure copied from UniversalFragmentPBR so Forward+ and light layers behave identically.
            half3 FoliageTranslucency(InputData inputData, half3 albedo)
            {
                half4 shadowMask = CalculateShadowMask(inputData);
                uint meshRenderingLayers = GetMeshRenderingLayer();
                half3 transmitted = half3(0.0, 0.0, 0.0);

                Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, shadowMask);
                #ifdef _LIGHT_LAYERS
                if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
                #endif
                {
                    transmitted += FoliageLightTranslucency(mainLight, inputData.viewDirectionWS);
                }

                #if defined(_ADDITIONAL_LIGHTS)
                    uint pixelLightCount = GetAdditionalLightsCount();

                    #if USE_FORWARD_PLUS
                    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
                    {
                        FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
                        Light light = GetAdditionalLight(lightIndex, inputData.positionWS, shadowMask);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                        #endif
                        {
                            transmitted += FoliageLightTranslucency(light, inputData.viewDirectionWS);
                        }
                    }
                    #endif

                    // LIGHT_LOOP_BEGIN references a local named "inputData" under Forward+.
                    LIGHT_LOOP_BEGIN(pixelLightCount)
                        Light light = GetAdditionalLight(lightIndex, inputData.positionWS, shadowMask);
                        #ifdef _LIGHT_LAYERS
                        if (IsMatchingLightLayer(light.layerMask, meshRenderingLayers))
                        #endif
                        {
                            transmitted += FoliageLightTranslucency(light, inputData.viewDirectionWS);
                        }
                    LIGHT_LOOP_END
                #endif

                return transmitted * albedo * _TranslucencyColor.rgb * _TranslucencyStrength;
            }

            Varyings FoliageForwardVertex(FoliageAttributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = LS_GetVertexPositionInputsWS(FoliageDisplacedPositionWS(input));
                // Normals are not re-derived after wind: displacement is small relative to the mesh.
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);

                half fogFactor = 0;
                #if !defined(_FOG_FRAGMENT)
                    fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                #endif

                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.normalWS = normalInput.normalWS;
                #if defined(_NORMALMAP)
                    real sign = input.tangentOS.w * GetOddNegativeScale();
                    output.tangentWS = half4(normalInput.tangentWS.xyz, sign);
                #endif

                OUTPUT_LIGHTMAP_UV(input.staticLightmapUV, unity_LightmapST, output.staticLightmapUV);
                #ifdef DYNAMICLIGHTMAP_ON
                    output.dynamicLightmapUV = input.dynamicLightmapUV.xy * unity_DynamicLightmapST.xy + unity_DynamicLightmapST.zw;
                #endif
                OUTPUT_SH4(vertexInput.positionWS, output.normalWS.xyz, GetWorldSpaceNormalizeViewDir(vertexInput.positionWS), output.vertexSH, output.probeOcclusion);

                #ifdef _ADDITIONAL_LIGHTS_VERTEX
                    output.fogFactorAndVertexLight = half4(fogFactor, vertexLight);
                #else
                    output.fogFactor = fogFactor;
                #endif

                output.positionWS = vertexInput.positionWS;
                #if defined(REQUIRES_VERTEX_SHADOW_COORD_INTERPOLATOR)
                    output.shadowCoord = GetShadowCoord(vertexInput);
                #endif
                output.positionCS = vertexInput.positionCS;
                return output;
            }

            void FoliageForwardFragment(
                Varyings input
                , FRONT_FACE_TYPE isFrontFace : FRONT_FACE_SEMANTIC
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out float4 outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                SurfaceData surfaceData;
                InitializeFoliageSurfaceData(input.uv, surfaceData);

                #ifdef LOD_FADE_CROSSFADE
                    LODFadeCrossFade(input.positionCS);
                #endif

                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);

                // Double-sided cards: back faces use the negated (normal-mapped) normal, so they are lit
                // from the side the camera actually sees.
                inputData.normalWS *= FoliageFaceSign(isFrontFace);

                #if defined(_DBUFFER)
                    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
                #endif

                InitializeBakedGIData(input, inputData);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb += FoliageTranslucency(inputData, surfaceData.albedo);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = OutputAlpha(color.a, false);

                outColor = color;

                #ifdef _WRITE_RENDERING_LAYERS
                    uint renderingLayers = GetMeshRenderingLayer();
                    outRenderingLayers = float4(EncodeMeshRenderingLayer(renderingLayers), 0, 0, 0);
                #endif
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex FoliageShadowVertex
            #pragma fragment FoliageShadowFragment

            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_vertex _WIND_VERTEXCOLOR

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            // Directional vs punctual normal-bias formula (see ShadowCasterPass.hlsl).
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            // Set by ShadowUtils.SetupShadowCasterConstantBuffer.
            float3 _LightDirection;
            float3 _LightPosition;

            struct Varyings
            {
            #if defined(_ALPHATEST_ON)
                float2 uv         : TEXCOORD0;
            #endif
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings FoliageShadowVertex(FoliageAttributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                #if defined(_ALPHATEST_ON)
                    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                #endif

                float3 positionWS = FoliageDisplacedPositionWS(input);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);

                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDirectionWS = _LightDirection;
                #endif

                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                output.positionCS = ApplyShadowClamping(positionCS);
                return output;
            }

            half4 FoliageShadowFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);

                #if defined(_ALPHATEST_ON)
                    FoliageAlphaClip(input.uv);
                #endif

                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif

                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex FoliageDepthVertex
            #pragma fragment FoliageDepthFragment

            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_vertex _WIND_VERTEXCOLOR

            #pragma multi_compile _ LOD_FADE_CROSSFADE

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Varyings
            {
            #if defined(_ALPHATEST_ON)
                float2 uv         : TEXCOORD0;
            #endif
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings FoliageDepthVertex(FoliageAttributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                #if defined(_ALPHATEST_ON)
                    output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                #endif
                output.positionCS = TransformWorldToHClip(FoliageDisplacedPositionWS(input));
                return output;
            }

            half FoliageDepthFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                #if defined(_ALPHATEST_ON)
                    FoliageAlphaClip(input.uv);
                #endif

                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif

                return input.positionCS.z;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // Camera normals texture (SSAO on PC).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex FoliageDepthNormalsVertex
            #pragma fragment FoliageDepthNormalsFragment

            #pragma shader_feature_local _NORMALMAP
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma shader_feature_local_vertex _WIND_VERTEXCOLOR

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD1;
                half3  normalWS   : TEXCOORD2;
            #if defined(_NORMALMAP)
                half4  tangentWS  : TEXCOORD4; // xyz: tangent, w: sign
            #endif
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings FoliageDepthNormalsVertex(FoliageAttributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.uv = TRANSFORM_TEX(input.texcoord, _BaseMap);
                output.positionCS = TransformWorldToHClip(FoliageDisplacedPositionWS(input));

                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = half3(normalInput.normalWS);
                #if defined(_NORMALMAP)
                    float sign = input.tangentOS.w * float(GetOddNegativeScale());
                    output.tangentWS = half4(normalInput.tangentWS.xyz, sign);
                #endif
                return output;
            }

            void FoliageDepthNormalsFragment(
                Varyings input
                , FRONT_FACE_TYPE isFrontFace : FRONT_FACE_SEMANTIC
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out float4 outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                #if defined(_ALPHATEST_ON)
                    FoliageAlphaClip(input.uv);
                #endif

                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif

                #if defined(_NORMALMAP)
                    float sgn = input.tangentWS.w;
                    float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
                    float3 normalTS = SampleNormal(input.uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
                    float3 normalWS = TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz));
                #else
                    float3 normalWS = input.normalWS;
                #endif

                // Same back-face flip as ForwardLit so SSAO sees consistent normals.
                outNormalWS = half4(NormalizeNormalPerPixel(normalWS) * FoliageFaceSign(isFrontFace), 0.0);

                #ifdef _WRITE_RENDERING_LAYERS
                    uint renderingLayers = GetMeshRenderingLayer();
                    outRenderingLayers = float4(EncodeMeshRenderingLayer(renderingLayers), 0, 0, 0);
                #endif
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // Lightmap baking only (albedo for bounce light). Wind is irrelevant for baking.
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }

            Cull Off

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex UniversalVertexMeta
            #pragma fragment FoliageFragmentMeta

            #pragma shader_feature_local_fragment _ALPHATEST_ON
            #pragma shader_feature_local_fragment _MASKMAP
            #pragma shader_feature EDITOR_VISUALIZATION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/UniversalMetaPass.hlsl"

            half4 FoliageFragmentMeta(Varyings input) : SV_Target
            {
                SurfaceData surfaceData;
                InitializeFoliageSurfaceData(input.uv, surfaceData);

                // Same albedo formulation as LitMetaPass.hlsl.
                BRDFData brdfData;
                InitializeBRDFData(surfaceData.albedo, surfaceData.metallic, surfaceData.specular, surfaceData.smoothness, surfaceData.alpha, brdfData);

                MetaInput metaInput;
                metaInput.Albedo = brdfData.diffuse + brdfData.specular * brdfData.roughness * 0.5;
                metaInput.Emission = half3(0.0, 0.0, 0.0);
                return UniversalFragmentMeta(input, metaInput);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
