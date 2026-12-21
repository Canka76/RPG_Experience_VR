// LightSouls/Ground Blend - terrain-like 2/3-layer PBR blend for mesh floors
// (Hub courtyard, wolf arena, forest floor). World-space planar UVs, height-based blending,
// noise breakup and macro variation against visible tiling.
//
// Mask map convention per layer (HDRP style): R = metallic (ignored: ground is dielectric),
// G = ambient occlusion, B = height (0 low .. 1 high), A = smoothness (1 - roughness).
//
// Blend weights (stacked, always sum to 1):
//   layer 3 covers everything by c3, layer 2 covers layer 1 by c2:
//   w3 = c3, w2 = c2 * (1 - c3), w1 = (1 - c2) * (1 - c3)
//   c2 / c3 = vertex colour R / G (_VERTEXCOLOR_BLEND) or the Layer 2/3 Coverage sliders,
//   optionally broken up by the world-space noise mask (R -> c2, G -> c3). Vertex colour B/A unused.
Shader "LightSouls/Ground Blend"
{
    Properties
    {
        [Header(Layer 1 Base)]
        [NoScaleOffset] _Layer1_BaseMap("Layer 1 Albedo", 2D) = "white" {}
        [Normal][NoScaleOffset] _Layer1_NormalMap("Layer 1 Normal", 2D) = "bump" {}
        [NoScaleOffset] _Layer1_MaskMap("Layer 1 Mask (G AO, B height, A smoothness)", 2D) = "white" {}
        _Layer1_Tiling("Layer 1 Tile Size (m, or UV units with Mesh UV)", Float) = 3.0
        _Layer1_Smoothness("Layer 1 Smoothness (x mask A)", Range(0.0, 1.0)) = 1.0
        _Layer1_NormalScale("Layer 1 Normal Scale", Float) = 1.0
        _Layer1_Color("Layer 1 Tint", Color) = (1, 1, 1, 1)

        [Header(Layer 2)]
        [NoScaleOffset] _Layer2_BaseMap("Layer 2 Albedo", 2D) = "white" {}
        [Normal][NoScaleOffset] _Layer2_NormalMap("Layer 2 Normal", 2D) = "bump" {}
        [NoScaleOffset] _Layer2_MaskMap("Layer 2 Mask (G AO, B height, A smoothness)", 2D) = "white" {}
        _Layer2_Tiling("Layer 2 Tile Size", Float) = 3.0
        _Layer2_Smoothness("Layer 2 Smoothness (x mask A)", Range(0.0, 1.0)) = 1.0
        _Layer2_NormalScale("Layer 2 Normal Scale", Float) = 1.0
        _Layer2_Color("Layer 2 Tint", Color) = (1, 1, 1, 1)
        _Layer2_Coverage("Layer 2 Coverage (without vertex colours)", Range(0.0, 1.0)) = 0.5

        [Header(Layer 3)]
        [Toggle(_THREE_LAYERS)] _ThreeLayers("Enable Layer 3", Float) = 0
        [NoScaleOffset] _Layer3_BaseMap("Layer 3 Albedo", 2D) = "white" {}
        [Normal][NoScaleOffset] _Layer3_NormalMap("Layer 3 Normal", 2D) = "bump" {}
        [NoScaleOffset] _Layer3_MaskMap("Layer 3 Mask (G AO, B height, A smoothness)", 2D) = "white" {}
        _Layer3_Tiling("Layer 3 Tile Size", Float) = 3.0
        _Layer3_Smoothness("Layer 3 Smoothness (x mask A)", Range(0.0, 1.0)) = 1.0
        _Layer3_NormalScale("Layer 3 Normal Scale", Float) = 1.0
        _Layer3_Color("Layer 3 Tint", Color) = (1, 1, 1, 1)
        _Layer3_Coverage("Layer 3 Coverage (without vertex colours)", Range(0.0, 1.0)) = 0.25

        [Header(Blending)]
        [Toggle(_USE_MESH_UV)] _UseMeshUV("Use Mesh UV0 (instead of world XZ)", Float) = 0
        [Toggle(_VERTEXCOLOR_BLEND)] _VertexColorBlend("Coverage From Vertex Colour (R layer 2, G layer 3)", Float) = 0
        _BlendSharpness("Height Blend Sharpness", Range(0.0, 1.0)) = 0.8
        [Toggle(_NOISEMASK)] _UseNoiseMask("Use Noise Mask", Float) = 0
        [NoScaleOffset] _NoiseMask("Noise Mask (R layer 2, G layer 3)", 2D) = "grey" {}
        _NoiseScale("Noise Scale (1 / metres)", Float) = 0.05
        _NoiseContrast("Noise Contrast", Range(1.0, 16.0)) = 4.0

        [Header(Anti Tiling)]
        [Toggle(_MACRO_VARIATION)] _UseMacroVariation("Macro Variation", Float) = 1
        _MacroVariation("Macro Variation Strength", Range(0.0, 1.0)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }
        LOD 300

        // Shared by every pass: one UnityPerMaterial layout (SRP Batcher), textures and the layer blend.
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceData.hlsl"
        #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"

        // Macro variation samples layer 1 at this fraction of its tiling (~7.7x larger features).
        #define GROUND_MACRO_SCALE 0.13
        // Mip bias that lands on the smallest mip = average colour of the texture.
        #define GROUND_AVERAGE_MIP_BIAS 15.0

        CBUFFER_START(UnityPerMaterial)
            float _Layer1_Tiling;
            float _Layer2_Tiling;
            float _Layer3_Tiling;
            float _NoiseScale;
            half  _Layer1_Smoothness;
            half  _Layer2_Smoothness;
            half  _Layer3_Smoothness;
            half  _Layer1_NormalScale;
            half  _Layer2_NormalScale;
            half  _Layer3_NormalScale;
            half  _Layer2_Coverage;
            half  _Layer3_Coverage;
            half  _NoiseContrast;
            half  _BlendSharpness;
            half  _MacroVariation;
            half4 _Layer1_Color;
            half4 _Layer2_Color;
            half4 _Layer3_Color;
        CBUFFER_END

        // All layer maps share one sampler (filtering/wrap of Layer 1 Albedo) to stay well inside
        // mobile sampler limits next to URP's shadow/lightmap/probe samplers.
        TEXTURE2D(_Layer1_BaseMap);   SAMPLER(sampler_Layer1_BaseMap);
        TEXTURE2D(_Layer1_NormalMap);
        TEXTURE2D(_Layer1_MaskMap);
        TEXTURE2D(_Layer2_BaseMap);
        TEXTURE2D(_Layer2_NormalMap);
        TEXTURE2D(_Layer2_MaskMap);
        TEXTURE2D(_Layer3_BaseMap);
        TEXTURE2D(_Layer3_NormalMap);
        TEXTURE2D(_Layer3_MaskMap);
        TEXTURE2D(_NoiseMask);        SAMPLER(sampler_NoiseMask);

        struct GroundLayer
        {
            half3 albedo;
            half3 normalTS;
            half  occlusion;
            half  height;
            half  smoothness;
        };

        // One fetch per map: albedo, normal, mask.
        GroundLayer SampleGroundLayer(TEXTURE2D_PARAM(baseMap, baseSampler), TEXTURE2D_PARAM(normalMap, normalSampler),
                                      TEXTURE2D_PARAM(maskMap, maskSampler), float2 uv, half normalScale, half smoothnessScale)
        {
            GroundLayer layer;
            layer.albedo = SAMPLE_TEXTURE2D(baseMap, baseSampler, uv).rgb;
            layer.normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(normalMap, normalSampler, uv), normalScale);
            half4 mask = SAMPLE_TEXTURE2D(maskMap, maskSampler, uv);
            layer.occlusion = mask.g;
            layer.height = mask.b;
            layer.smoothness = mask.a * smoothnessScale;
            return layer;
        }

        // Layer weights (x: layer 1, y: layer 2, z: layer 3), summing to 1.
        half3 GroundBlendWeights(float3 positionWS, half4 vertexColor, half3 heights)
        {
            #if defined(_VERTEXCOLOR_BLEND)
                half2 coverage = vertexColor.rg;
            #else
                half2 coverage = half2(_Layer2_Coverage, _Layer3_Coverage);
            #endif

            #if defined(_NOISEMASK)
                // Coverage threshold on world-space noise: coverage 0 -> never, 1 -> everywhere,
                // 0.5 -> where noise > 0.5. Contrast (>= 1) sets the patch edge width.
                half2 noise = SAMPLE_TEXTURE2D(_NoiseMask, sampler_NoiseMask, positionWS.xz * _NoiseScale).rg;
                coverage = saturate((noise + coverage * half(2.0) - half(1.5)) * _NoiseContrast + half(0.5));
            #endif

            #if defined(_THREE_LAYERS)
                half3 weights = half3((1.0 - coverage.x) * (1.0 - coverage.y), coverage.x * (1.0 - coverage.y), coverage.y);
            #else
                half3 weights = half3(1.0 - coverage.x, coverage.x, 0.0);
            #endif

            // Height-based blend, same algorithm as TerrainLit's HeightBasedSplatModify: the highest
            // (height * weight) layer wins, others fade within "transition" -> stones poke through mud.
            half3 weightedHeights = heights * weights;
            half maxHeight = max(weightedHeights.x, max(weightedHeights.y, weightedHeights.z));
            half transition = lerp(half(0.5), half(0.01), _BlendSharpness);
            weightedHeights = max(0.0, weightedHeights + transition - maxHeight);
            weightedHeights = (weightedHeights + 1e-6) * weights;
            return weightedHeights / max(dot(weightedHeights, half3(1.0, 1.0, 1.0)), 1e-6);
        }

        void InitializeGroundSurface(float3 positionWS, float2 meshUV, half4 vertexColor,
                                     out half3 albedo, out half3 normalTS, out half occlusion, out half smoothness)
        {
            #if defined(_USE_MESH_UV)
                float2 baseUV = meshUV;
            #else
                float2 baseUV = positionWS.xz; // world planar: 1 unit = 1 m
            #endif

            float2 uv1 = baseUV / max(_Layer1_Tiling, 0.01);
            float2 uv2 = baseUV / max(_Layer2_Tiling, 0.01);

            GroundLayer layer1 = SampleGroundLayer(TEXTURE2D_ARGS(_Layer1_BaseMap, sampler_Layer1_BaseMap),
                TEXTURE2D_ARGS(_Layer1_NormalMap, sampler_Layer1_BaseMap), TEXTURE2D_ARGS(_Layer1_MaskMap, sampler_Layer1_BaseMap),
                uv1, _Layer1_NormalScale, _Layer1_Smoothness);
            GroundLayer layer2 = SampleGroundLayer(TEXTURE2D_ARGS(_Layer2_BaseMap, sampler_Layer1_BaseMap),
                TEXTURE2D_ARGS(_Layer2_NormalMap, sampler_Layer1_BaseMap), TEXTURE2D_ARGS(_Layer2_MaskMap, sampler_Layer1_BaseMap),
                uv2, _Layer2_NormalScale, _Layer2_Smoothness);

            #if defined(_THREE_LAYERS)
                float2 uv3 = baseUV / max(_Layer3_Tiling, 0.01);
                GroundLayer layer3 = SampleGroundLayer(TEXTURE2D_ARGS(_Layer3_BaseMap, sampler_Layer1_BaseMap),
                    TEXTURE2D_ARGS(_Layer3_NormalMap, sampler_Layer1_BaseMap), TEXTURE2D_ARGS(_Layer3_MaskMap, sampler_Layer1_BaseMap),
                    uv3, _Layer3_NormalScale, _Layer3_Smoothness);
            #else
                GroundLayer layer3 = (GroundLayer)0;
            #endif

            half3 w = GroundBlendWeights(positionWS, vertexColor, half3(layer1.height, layer2.height, layer3.height));

            // Per-layer tint (white = the texture as photographed): lets one scene push its grass greener.
            albedo     = layer1.albedo * _Layer1_Color.rgb * w.x + layer2.albedo * _Layer2_Color.rgb * w.y + layer3.albedo * _Layer3_Color.rgb * w.z;
            normalTS   = normalize(layer1.normalTS * w.x + layer2.normalTS * w.y + layer3.normalTS * w.z);
            occlusion  = layer1.occlusion * w.x  + layer2.occlusion * w.y  + layer3.occlusion * w.z;
            smoothness = layer1.smoothness * w.x + layer2.smoothness * w.y + layer3.smoothness * w.z;

            #if defined(_MACRO_VARIATION)
                // Large-scale brightness variation from layer 1, normalised by the texture's average colour
                // (smallest mip), so overall brightness is kept while visible repetition breaks up.
                half macroLuminance = Luminance(SAMPLE_TEXTURE2D_BIAS(_Layer1_BaseMap, sampler_Layer1_BaseMap, uv1 * GROUND_MACRO_SCALE, 1.0).rgb);
                half averageLuminance = Luminance(SAMPLE_TEXTURE2D_BIAS(_Layer1_BaseMap, sampler_Layer1_BaseMap, uv1, GROUND_AVERAGE_MIP_BIAS).rgb);
                albedo *= lerp(half(1.0), min(macroLuminance / max(averageLuminance, half(1e-3)), half(2.0)), _MacroVariation);
            #endif
        }

        // Fills SurfaceData for the metallic workflow (ground is always dielectric).
        void InitializeGroundSurfaceData(float3 positionWS, float2 meshUV, half4 vertexColor, out SurfaceData surfaceData)
        {
            surfaceData = (SurfaceData)0;
            InitializeGroundSurface(positionWS, meshUV, vertexColor,
                surfaceData.albedo, surfaceData.normalTS, surfaceData.occlusion, surfaceData.smoothness);
            surfaceData.metallic = half(0.0);
            surfaceData.specular = half3(0.0, 0.0, 0.0);
            surfaceData.alpha = half(1.0);
        }

        // Tangent frame for world-XZ projection: u = +X, v = +Z. Tangent = +X projected onto the surface;
        // sign -1 makes URP's bitangent (sign * cross(N, T)) equal cross(T, N) = +Z on a flat floor.
        half4 GroundPlanarTangentWS(float3 normalWS)
        {
            float3 tangentWS = SafeNormalize(float3(1.0, 0.0, 0.0) - normalWS * normalWS.x);
            return half4(tangentWS, -1.0);
        }
        ENDHLSL

        // ------------------------------------------------------------------
        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex GroundForwardVertex
            #pragma fragment GroundForwardFragment

            // Material keywords
            #pragma shader_feature_local _USE_MESH_UV
            #pragma shader_feature_local _VERTEXCOLOR_BLEND
            #pragma shader_feature_local_fragment _THREE_LAYERS
            #pragma shader_feature_local_fragment _NOISEMASK
            #pragma shader_feature_local_fragment _MACRO_VARIATION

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

            struct Attributes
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

            struct Varyings
            {
            #if defined(_USE_MESH_UV)
                float2 uv                       : TEXCOORD0;
            #endif
                float3 positionWS               : TEXCOORD1;
                float3 normalWS                 : TEXCOORD2;
                half4  tangentWS                : TEXCOORD3; // xyz: tangent, w: sign
            #if defined(_VERTEXCOLOR_BLEND)
                half4  color                    : TEXCOORD4;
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

            // Mirrors InitializeInputData in LitForwardPass.hlsl (normal map always on, no DEBUG_DISPLAY).
            void InitializeInputData(Varyings input, half3 normalTS, out InputData inputData)
            {
                inputData = (InputData)0;
                inputData.positionWS = input.positionWS;

                float sgn = input.tangentWS.w;
                float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
                half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent.xyz, input.normalWS.xyz);
                inputData.tangentToWorld = tangentToWorld;
                inputData.normalWS = NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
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

            Varyings GroundForwardVertex(Attributes input)
            {
                Varyings output = (Varyings)0;

                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);

                half3 vertexLight = VertexLighting(vertexInput.positionWS, normalInput.normalWS);

                half fogFactor = 0;
                #if !defined(_FOG_FRAGMENT)
                    fogFactor = ComputeFogFactor(vertexInput.positionCS.z);
                #endif

                output.normalWS = normalInput.normalWS;
                #if defined(_USE_MESH_UV)
                    output.uv = input.texcoord;
                    real sign = input.tangentOS.w * GetOddNegativeScale();
                    output.tangentWS = half4(normalInput.tangentWS.xyz, sign);
                #else
                    output.tangentWS = GroundPlanarTangentWS(normalInput.normalWS);
                #endif
                #if defined(_VERTEXCOLOR_BLEND)
                    output.color = input.color;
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

            void GroundForwardFragment(
                Varyings input
                , out half4 outColor : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out float4 outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                #ifdef LOD_FADE_CROSSFADE
                    LODFadeCrossFade(input.positionCS);
                #endif

                #if defined(_USE_MESH_UV)
                    float2 meshUV = input.uv;
                #else
                    float2 meshUV = float2(0.0, 0.0);
                #endif
                #if defined(_VERTEXCOLOR_BLEND)
                    half4 vertexColor = input.color;
                #else
                    half4 vertexColor = half4(1.0, 1.0, 1.0, 1.0);
                #endif

                SurfaceData surfaceData;
                InitializeGroundSurfaceData(input.positionWS, meshUV, vertexColor, surfaceData);

                InputData inputData;
                InitializeInputData(input, surfaceData.normalTS, inputData);

                #if defined(_DBUFFER)
                    ApplyDecalToSurfaceData(input.positionCS, surfaceData, inputData);
                #endif

                InitializeBakedGIData(input, inputData);

                half4 color = UniversalFragmentPBR(inputData, surfaceData);
                color.rgb = MixFog(color.rgb, inputData.fogCoord);
                color.a = half(1.0);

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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex GroundShadowVertex
            #pragma fragment GroundShadowFragment

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            // Set by ShadowUtils.SetupShadowCasterConstantBuffer.
            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings GroundShadowVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);

                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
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

            half4 GroundShadowFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);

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
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex GroundDepthVertex
            #pragma fragment GroundDepthFragment

            #pragma multi_compile _ LOD_FADE_CROSSFADE

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings GroundDepthVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half GroundDepthFragment(Varyings input) : SV_TARGET
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif

                return input.positionCS.z;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // Camera normals texture (SSAO on PC). Geometric normals only: the 2-3 layer normal blend is
        // not worth repeating here, SSAO works at a much coarser scale than the normal maps.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex GroundDepthNormalsVertex
            #pragma fragment GroundDepthNormalsFragment

            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #if defined(LOD_FADE_CROSSFADE)
                #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
            #endif

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                half3  normalWS   : TEXCOORD2;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings GroundDepthNormalsVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = half3(TransformObjectToWorldNormal(input.normalOS));
                return output;
            }

            void GroundDepthNormalsFragment(
                Varyings input
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out float4 outRenderingLayers : SV_Target1
            #endif
            )
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                #if defined(LOD_FADE_CROSSFADE)
                    LODFadeCrossFade(input.positionCS);
                #endif

                outNormalWS = half4(NormalizeNormalPerPixel(input.normalWS), 0.0);

                #ifdef _WRITE_RENDERING_LAYERS
                    uint renderingLayers = GetMeshRenderingLayer();
                    outRenderingLayers = float4(EncodeMeshRenderingLayer(renderingLayers), 0, 0, 0);
                #endif
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // Lightmap baking only. Custom vertex stage because the blend needs world position.
        Pass
        {
            Name "Meta"
            Tags { "LightMode" = "Meta" }

            Cull Off

            HLSLPROGRAM
            #pragma target 3.5

            #pragma vertex GroundMetaVertex
            #pragma fragment GroundMetaFragment

            #pragma shader_feature_local _USE_MESH_UV
            #pragma shader_feature_local _VERTEXCOLOR_BLEND
            #pragma shader_feature_local_fragment _THREE_LAYERS
            #pragma shader_feature_local_fragment _NOISEMASK
            #pragma shader_feature_local_fragment _MACRO_VARIATION
            #pragma shader_feature EDITOR_VISUALIZATION

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv0        : TEXCOORD0;
                float2 uv1        : TEXCOORD1;
                float2 uv2        : TEXCOORD2;
                half4  color      : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half4  color      : TEXCOORD2;
            #ifdef EDITOR_VISUALIZATION
                float2 VizUV      : TEXCOORD3;
                float4 LightCoord : TEXCOORD4;
            #endif
            };

            Varyings GroundMetaVertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                output.positionCS = UnityMetaVertexPosition(input.positionOS.xyz, input.uv1, input.uv2);
                output.uv = input.uv0;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.color = input.color;
            #ifdef EDITOR_VISUALIZATION
                UnityEditorVizData(input.positionOS.xyz, input.uv0, input.uv1, input.uv2, output.VizUV, output.LightCoord);
            #endif
                return output;
            }

            half4 GroundMetaFragment(Varyings input) : SV_Target
            {
                SurfaceData surfaceData;
                InitializeGroundSurfaceData(input.positionWS, input.uv, input.color, surfaceData);

                // Same albedo formulation as LitMetaPass.hlsl.
                BRDFData brdfData;
                InitializeBRDFData(surfaceData.albedo, surfaceData.metallic, surfaceData.specular, surfaceData.smoothness, surfaceData.alpha, brdfData);

                MetaInput metaInput = (MetaInput)0;
                metaInput.Albedo = brdfData.diffuse + brdfData.specular * brdfData.roughness * 0.5;
                metaInput.Emission = half3(0.0, 0.0, 0.0);
            #ifdef EDITOR_VISUALIZATION
                metaInput.VizUV = input.VizUV;
                metaInput.LightCoord = input.LightCoord;
            #endif
                return UnityMetaFragment(metaInput);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
