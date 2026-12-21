#ifndef LIGHTSOULS_WIND_INCLUDED
#define LIGHTSOULS_WIND_INCLUDED

// Shared vertex wind for LightSouls vegetation shaders (URP 17).
// Units: metres, world Y up. Driven by LightSouls.World.WindController.

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

// Global (per-frame) wind state. Deliberately NOT part of UnityPerMaterial, so it does not
// affect SRP Batcher compatibility. Both are zero when no WindController is active, which
// makes LS_ApplyWind return the input position unchanged.
float4 _LS_WindDirection; // xyz: normalized world-space direction the wind blows towards, w: unused
float4 _LS_WindParams;    // x: strength (0..2), y: gust strength, z: gust frequency (Hz), w: turbulence

// Tip displacement in metres for strength 1 at bendWeight 1 (an ~8 m pine leans ~0.35 m).
#define LS_WIND_BEND_METERS     0.35
// Peak flutter offset in metres for strength 1 / turbulence 0 at flutterWeight 1.
#define LS_WIND_FLUTTER_METERS  0.025
// Wind fades out between FADE_START and FADE_START + FADE_RANGE metres from the camera.
#define LS_WIND_FADE_START      30.0
#define LS_WIND_FADE_RANGE      20.0

// Returns positionWS displaced by wind.
// pivotWS:      object origin in world space (per-object phase + distance fade + length preservation).
// bendWeight:   0 at the trunk base .. 1 at the tip. Bend grows with bendWeight^2.
// flutterWeight: 0 = rigid .. 1 = full high-frequency leaf/needle flutter.
float3 LS_ApplyWind(float3 positionWS, float3 pivotWS, float bendWeight, float flutterWeight,
                    float materialWindScale, float materialFlutterScale)
{
    float  strength   = _LS_WindParams.x * materialWindScale;
    float  gustAmount = _LS_WindParams.y * materialWindScale;
    float  gustFreq   = _LS_WindParams.z;
    float  turbulence = _LS_WindParams.w;
    // Normalized on the CPU; (0,0,0) without a controller. Never normalized here (avoids NaN).
    float3 windDir    = _LS_WindDirection.xyz;

    float time = _TimeParameters.x;

    // Per-object phase from the pivot so neighbouring trees do not sway in lockstep.
    float phase = dot(pivotWS.xz, float2(0.173, 0.291));

    // Main sway: two incommensurate low-frequency sines, in [-1, 1].
    float sway = sin(time * 0.83 + phase) * 0.6 + sin(time * 1.37 + phase * 1.7) * 0.4;

    // Gusts: product of two slow positive sines -> smooth irregular pulses in [0, 1].
    float gustT = time * gustFreq * TWO_PI + phase * 0.5;
    float gust  = (sin(gustT) * 0.5 + 0.5) * (sin(gustT * 0.61 + 1.3) * 0.5 + 0.5);

    // Steady lean downwind (0.2..1.0 of strength) plus gusts; never pushed upwind.
    float bendMeters = (strength * (0.6 + 0.4 * sway) + gustAmount * gust) * LS_WIND_BEND_METERS;
    float3 bend = windDir * (bendMeters * bendWeight * bendWeight);

    // Length preservation: rescale the bent pivot->vertex vector to its original length, so
    // branches arc (and drop slightly) instead of stretching sideways.
    float3 offset = positionWS - pivotWS;
    float3 bent   = offset + bend;
    bent *= sqrt(dot(offset, offset) / max(dot(bent, bent), 1e-6));

    // Flutter: small high-frequency per-vertex jitter, mostly vertical with a little downwind.
    float flutterPhase = dot(positionWS, float3(1.9, 1.3, 2.3));
    float flutter      = sin(time * 9.1 + flutterPhase) * sin(time * 5.3 + flutterPhase * 0.7);
    float flutterAmp   = (strength * 0.5 + turbulence) * materialFlutterScale * flutterWeight * LS_WIND_FLUTTER_METERS;
    float3 flutterOffset = (float3(0.0, 1.0, 0.0) + windDir * 0.5) * (flutter * flutterAmp);

    // Distance fade on the pivot (not per vertex) so a whole tree fades uniformly.
    // Far trees are static: no sub-pixel shimmering of distant needles in the headset.
    float distanceToCamera = distance(GetCameraPositionWS(), pivotWS);
    float fade = saturate(1.0 - (distanceToCamera - LS_WIND_FADE_START) / LS_WIND_FADE_RANGE);

    return positionWS + ((bent - offset) + flutterOffset) * fade;
}

// VertexPositionInputs for a position that was displaced in world space
// (same maths as GetVertexPositionInputs in ShaderVariablesFunctions.hlsl).
VertexPositionInputs LS_GetVertexPositionInputsWS(float3 positionWS)
{
    VertexPositionInputs inputs;
    inputs.positionWS = positionWS;
    inputs.positionVS = TransformWorldToView(positionWS);
    inputs.positionCS = TransformWorldToHClip(positionWS);

    float4 ndc = inputs.positionCS * 0.5f;
    inputs.positionNDC.xy = float2(ndc.x, ndc.y * _ProjectionParams.x) + ndc.w;
    inputs.positionNDC.zw = inputs.positionCS.zw;
    return inputs;
}

#endif // LIGHTSOULS_WIND_INCLUDED
