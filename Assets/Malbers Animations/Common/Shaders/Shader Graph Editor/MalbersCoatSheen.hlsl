// Malbers Coat Sheen — anisotropic highlight for short animal coats (horse, dog, cat). URP Shader Graph, Custom Function node, File mode.
//
// Dual shifted Kajiya-Kay lobes along the hair flow:
//   Primary   sharp, light colored (Specular Tint x Specular map), shifted toward the hair tip
//   Secondary broad, tinted by the coat color, shifted toward the root
//
// Hair flow: Coat Flow Map (RG = tangent space flow, A = coverage) when assigned. Bake it with
//            Tools / Malbers Animations / Editor / Coat Flow Map Baker. Without a map (default black, A = 0):
//            0 = hair falls down the body (world gravity projected on the surface, works on any UV layout),
//            1 = mesh UV direction rotated by Flow Angle (0 = U / tangent, 90 = V / bitangent).
//            UV flow only works on meshes whose UV islands share one hair orientation; rotated islands show hard seams.
// The URP Lit target keeps doing the PBR shading, GI, SSAO and fog; this node adds the coat lobes to the Emission.
// HDRP and Built-in get no sheen (Emission passes through).

#ifndef MALBERS_COAT_SHEEN_INCLUDED
#define MALBERS_COAT_SHEEN_INCLUDED

struct MCoatSurface
{
    float3 N;
    float3 T1;              // Primary lobe strand direction (shifted)
    float3 T2;              // Secondary lobe strand direction (shifted)
    float3 V;
    float exponent1;
    float exponent2;
    float3 color1;
    float3 color2;
};

/// <summary>Kajiya-Kay strand highlight, faded when the half vector points back along the strand.</summary>
float MCoat_Strand(float3 T, float3 H, float exponent)
{
    float TdotH = dot(T, H);
    float sinTH = sqrt(saturate(1.0 - TdotH * TdotH));
    float dirAtten = smoothstep(-1.0, 0.0, TdotH);
    return dirAtten * pow(max(sinTH, 1e-4), exponent);
}

/// <summary>Both coat lobes for one light direction (already multiplied by N.L).</summary>
float3 MCoat_BSDF(MCoatSurface s, float3 L)
{
    float NdotL = saturate(dot(s.N, L));
    float3 H = normalize(L + s.V);
    return (s.color1 * MCoat_Strand(s.T1, H, s.exponent1) + s.color2 * MCoat_Strand(s.T2, H, s.exponent2)) * NdotL;
}

#if defined(UNIVERSAL_LIGHTING_INCLUDED) && !defined(SHADERGRAPH_PREVIEW)
/// <summary>Coat lighting for one URP light, with distance, shadow and light layer.</summary>
float3 MCoat_Light(MCoatSurface s, Light light, uint meshRenderingLayers)
{
#ifdef _LIGHT_LAYERS
    if (!IsMatchingLightLayer(light.layerMask, meshRenderingLayers)) return 0;
#endif
    return MCoat_BSDF(s, light.direction) * light.color * (light.distanceAttenuation * light.shadowAttenuation);
}
#endif

/// <summary>Builds the strand frame from the hair flow and adds the coat lobes of every light to the Emission.</summary>
void MalbersCoatSheen_float(
    float3 PositionWS, float3 NormalWS, float3 TangentWS, float3 BitangentWS, float3 ViewDirWS, float4 ScreenPos,
    float3 NormalTS, float3 Albedo, float3 SpecularColor, float Smoothness, float3 EmissionIn,
    float NormalInfluence, float FlowFromUV, float FlowAngle,
    float Shift, float Exponent, float Strength,
    float SecondaryShift, float SecondaryExponent, float SecondaryStrength, float4 FlowMap,
    out float3 Emission, out float SmoothnessOut)
{
    Emission = EmissionIn;
    SmoothnessOut = saturate(Smoothness);

#if (defined(SHADERPASS_META) && SHADERPASS == SHADERPASS_META)
    // No sheen when baking lightmaps
#elif defined(SHADERGRAPH_PREVIEW) || defined(UNIVERSAL_LIGHTING_INCLUDED)
    float3 Nv = normalize(NormalWS);
    float3 Nm = normalize(TangentWS * NormalTS.x + BitangentWS * NormalTS.y + NormalWS * NormalTS.z);
    float3 N = normalize(lerp(Nv, Nm, saturate(NormalInfluence)));

    // Hair flow on the surface: gravity or the UV direction
    float angle = radians(FlowAngle);
    float3 uvFlow = TangentWS * cos(angle) + BitangentWS * sin(angle);
    float3 Tu = uvFlow - N * dot(uvFlow, N);
    float3 Tg = float3(0, -1, 0) - N * -N.y;
    Tu = dot(Tu, Tg) < 0 ? -Tu : Tu;    // hair grows downward: removes mirrored/flipped UV islands and keeps the blend from cancelling out
    float3 T = lerp(Tg, Tu, saturate(FlowFromUV));
    float len2 = dot(T, T);
    T = len2 > 1e-4 ? T * rsqrt(len2) : normalize(Tu + N * 1e-3);  // flat top of the back: fall back to the UV flow

    // Baked flow map wins where it has coverage
    float2 flowTS = FlowMap.rg * 2.0 - 1.0;
    float3 Tm = TangentWS * flowTS.x + BitangentWS * flowTS.y;
    Tm = Tm - N * dot(Tm, N);
    float lenM = dot(Tm, Tm);
    if (lenM > 1e-6) T = normalize(lerp(T, Tm * rsqrt(lenM), saturate(FlowMap.a)));

    MCoatSurface s;
    s.N = N;
    s.T1 = normalize(T + N * Shift);
    s.T2 = normalize(T + N * SecondaryShift);
    s.V = normalize(ViewDirWS);
    s.exponent1 = max(Exponent, 1.0);
    s.exponent2 = max(SecondaryExponent, 1.0);
    s.color1 = SpecularColor * Strength;
    s.color2 = Albedo * SpecularColor * (SecondaryStrength * Strength);

#if defined(SHADERGRAPH_PREVIEW)
    Emission += MCoat_BSDF(s, normalize(float3(-0.5, 0.5, -0.5)));
#else
    uint meshRenderingLayers = GetMeshRenderingLayer();

    half4 shadowMask = half4(1, 1, 1, 1);
#if defined(SHADOWS_SHADOWMASK) && !defined(LIGHTMAP_ON)
    shadowMask = unity_ProbesOcclusion;
#endif

#if defined(_MAIN_LIGHT_SHADOWS_SCREEN) && !defined(_SURFACE_TYPE_TRANSPARENT)
    float4 shadowCoord = ComputeScreenPos(TransformWorldToHClip(PositionWS));
#else
    float4 shadowCoord = TransformWorldToShadowCoord(PositionWS);
#endif

    Emission += MCoat_Light(s, GetMainLight(shadowCoord, PositionWS, shadowMask), meshRenderingLayers);

#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;     // LIGHT_LOOP_BEGIN reads positionWS + normalizedScreenSpaceUV
    inputData.positionWS = PositionWS;
    inputData.normalizedScreenSpaceUV = ScreenPos.xy;
    uint pixelLightCount = GetAdditionalLightsCount();

#if USE_FORWARD_PLUS
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
        Emission += MCoat_Light(s, GetAdditionalLight(lightIndex, PositionWS, shadowMask), meshRenderingLayers);
    }
#endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        Emission += MCoat_Light(s, GetAdditionalLight(lightIndex, PositionWS, shadowMask), meshRenderingLayers);
    LIGHT_LOOP_END
#endif
#endif
#endif
}

#endif // MALBERS_COAT_SHEEN_INCLUDED
