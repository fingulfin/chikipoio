// Malbers Hair PBR — strand lighting for hair cards (URP Shader Graph, Custom Function node, File mode).
//
// Packed maps:
//   Mask1       R Alpha     G Height (depth)  B Strand ID    A Root (0 root, 1 tip)
//   Mask2       R Specular  G AO              B Translucency A unused
//   NormalFlow  R Normal X  G Normal Y        B Flow X       A Flow Y
//
// Direct lighting uses a Marschner-style fiber model (R, TT, TRT lobes + multiple-scattering diffuse).
// The URP Lit target keeps doing Lambert diffuse, GI, SSAO and fog; this node returns the strand terms as Emission.

#ifndef MALBERS_HAIR_PBR_INCLUDED
#define MALBERS_HAIR_PBR_INCLUDED

#define MHAIR_F0 0.04652            // Fresnel at normal incidence for keratin (IOR 1.55)
#define MHAIR_INV_SQRT_TWO_PI 0.39894228

struct MHairSurface
{
    float3 albedo;
    float3 N;               // shading normal (normal mapped, face corrected)
    float3 T;               // strand tangent (flow map, orthogonal to N)
    float3 V;
    float roughness;
    float shift;            // cuticle tilt (already jittered per strand)
    float specular;         // specular mask * strength
    float3 specularTint;
    float glint;            // TRT sparkle multiplier
    float transmission;     // translucency mask * strength
    float scatter;          // multiple scattering amount
    float selfShadow;       // depth based fiber occlusion
};

/// <summary>Normalized Gaussian used for the longitudinal lobes.</summary>
float MHair_Gaussian(float width, float x)
{
    return exp(-0.5 * x * x / (width * width)) * MHAIR_INV_SQRT_TWO_PI / width;
}

/// <summary>Schlick Fresnel for a dielectric fiber.</summary>
float MHair_Fresnel(float cosTheta)
{
    float m = 1.0 - saturate(cosTheta);
    float m2 = m * m;
    return MHAIR_F0 + (1.0 - MHAIR_F0) * m2 * m2 * m;
}

/// <summary>Fiber BSDF (already multiplied by the cosine term) for one light direction.</summary>
float3 MHair_BSDF(MHairSurface s, float3 L, float shadow)
{
    float VoL = dot(s.V, L);
    float sinThetaL = clamp(dot(s.T, L), -1.0, 1.0);
    float sinThetaV = clamp(dot(s.T, s.V), -1.0, 1.0);
    float cosThetaD = max(cos(0.5 * abs(asin(sinThetaV) - asin(sinThetaL))), 1e-3);

    float3 Lp = L - sinThetaL * s.T;
    float3 Vp = s.V - sinThetaV * s.T;
    float cosPhi = dot(Lp, Vp) * rsqrt(dot(Lp, Lp) * dot(Vp, Vp) + 1e-4);
    float cosHalfPhi = sqrt(saturate(0.5 + 0.5 * cosPhi));

    float r2 = max(s.roughness * s.roughness, 0.0025);
    float sinSum = sinThetaL + sinThetaV;
    float3 absorb = max(s.albedo, 1e-4);

    // R — primary highlight, reflected off the cuticle, uncolored
    float Mp = MHair_Gaussian(r2, sinSum + 2.0 * s.shift);
    float Np = 0.25 * cosHalfPhi;
    float Fp = MHair_Fresnel(sqrt(saturate(0.5 + 0.5 * VoL)));
    float3 S = s.specularTint * (Mp * Np * Fp * s.specular * 2.0);

    // TT — light passing straight through the fiber (back lighting)
    Mp = MHair_Gaussian(r2 * 0.5, sinSum - s.shift);
    float a = 1.0 / (1.19 / cosThetaD + 0.36 * cosThetaD);
    float h = cosHalfPhi * (1.0 + a * (0.6 - 0.8 * cosPhi));
    float f = MHair_Fresnel(cosThetaD * sqrt(saturate(1.0 - h * h)));
    Fp = (1.0 - f) * (1.0 - f);
    float3 Tp = pow(absorb, 0.5 * sqrt(saturate(1.0 - h * h * a * a)) / cosThetaD);
    Np = exp(-3.65 * cosPhi - 3.98);
    S += Mp * Np * Fp * Tp * s.transmission;

    // TRT — secondary highlight, refracted, internally reflected, colored by the pigment
    Mp = MHair_Gaussian(r2 * 2.0, sinSum - 4.0 * s.shift);
    f = MHair_Fresnel(cosThetaD * 0.5);
    Fp = (1.0 - f) * (1.0 - f) * f;
    Tp = pow(absorb, 0.8 / cosThetaD);
    Np = exp(17.0 * cosPhi - 16.78);
    S += Mp * Np * Fp * Tp * s.specular * 2.0 * s.glint;

    // Multiple scattering — soft colored wrap that fills the card terminator
    float kajiya = 1.0 - abs(sinThetaL);
    float3 fakeN = normalize(s.V - s.T * sinThetaV);
    float wrapNoL = saturate((dot(fakeN, L) + 1.0) * 0.25);
    float luma = max(dot(absorb, float3(0.2126, 0.7152, 0.0722)), 1e-4);
    float3 scatterTint = pow(absorb / luma, 1.0 - shadow);
    S += sqrt(absorb) * scatterTint * (INV_PI * lerp(wrapNoL, kajiya, 0.33) * s.scatter);

    return S * s.selfShadow;
}

/// <summary>Strand lighting for one URP light, with distance, shadow and light layer.</summary>
float3 MHair_Light(MHairSurface s, Light light, uint meshRenderingLayers)
{
#ifdef _LIGHT_LAYERS
    if (!IsMatchingLightLayer(light.layerMask, meshRenderingLayers)) return 0;
#endif
    float shadow = light.shadowAttenuation;
    return MHair_BSDF(s, light.direction, shadow) * light.color * (light.distanceAttenuation * shadow);
}

/// <summary>Anisotropic environment reflection: bends the reflection normal toward the strand.</summary>
float3 MHair_Environment(MHairSurface s, float3 positionWS, float2 screenUV, float occlusion)
{
    float3 grainN = cross(cross(s.T, s.V), s.T);
    float3 bentN = normalize(lerp(s.N, grainN, 0.75 * saturate(1.0 - s.roughness)));
    float3 R = reflect(-s.V, bentN);
    float NoV = saturate(dot(s.N, s.V));
    float3 env = GlossyEnvironmentReflection(R, positionWS, s.roughness, occlusion, screenUV);
    return env * s.specularTint * (MHair_Fresnel(NoV) * s.specular * 2.0);
}

/// <summary>Unpacks the hair maps, builds the surface outputs and evaluates the strand lighting.</summary>
void MalbersHair_float(
    float3 PositionWS, float3 NormalWS, float3 TangentWS, float3 BitangentWS, float3 ViewDirWS, float4 ScreenPos, bool FrontFace,
    float4 Mask1, float4 Mask2, float4 NormalFlow,
    float3 RootColor, float3 TipColor, float RootBlend, float IDVariation, float DepthShadow, float AOStrength, float NormalStrength,
    float Roughness, float HighlightShift, float ShiftJitter, float SpecularStrength, float3 SpecularTint, float Glints,
    float Transmission, float Scatter, float EnvReflection,
    out float3 BaseColor, out float3 NormalTS, out float Alpha, out float Occlusion, out float3 Emission)
{
    Alpha = Mask1.r;
    float depth = Mask1.g;
    float strandID = Mask1.b;
    float root = Mask1.a;
    float specMask = Mask2.r;
    float ao = Mask2.g;
    float translucency = Mask2.b;

    // Color: root -> tip gradient, per strand brightness variation, depth darkening between strands
    float depthShadow = lerp(1.0, depth, DepthShadow);
    float3 albedo = lerp(RootColor, TipColor, pow(saturate(root), RootBlend));
    albedo *= saturate(1.0 + (strandID - 0.5) * 2.0 * IDVariation);
    BaseColor = albedo * depthShadow;
    Occlusion = lerp(1.0, ao, AOStrength) * lerp(1.0, depthShadow, 0.5);

    // Tangent space normal from RG (Z rebuilt), mirrored on back faces for double sided cards
    float2 nXY = (NormalFlow.rg * 2.0 - 1.0) * NormalStrength;
    NormalTS = float3(nXY, sqrt(saturate(1.0 - dot(nXY, nXY))));
    if (!FrontFace) NormalTS.z = -NormalTS.z;

    Emission = 0;

#if defined(SHADERGRAPH_PREVIEW) || (defined(SHADERPASS_META) && SHADERPASS == SHADERPASS_META)
    // No strand lighting in the node preview or when baking lightmaps
#else
    float3 N = normalize(TangentWS * NormalTS.x + BitangentWS * NormalTS.y + NormalWS * NormalTS.z);
    float2 flow = NormalFlow.ba * 2.0 - 1.0;
    float3 T = TangentWS * flow.x + BitangentWS * flow.y;
    T = T - N * dot(T, N);
    T = dot(T, T) > 1e-6 ? normalize(T) : normalize(BitangentWS - N * dot(BitangentWS, N));

    MHairSurface s;
    s.albedo = BaseColor;
    s.N = N;
    s.T = T;
    s.V = normalize(ViewDirWS);
    s.roughness = saturate(Roughness);
    s.shift = HighlightShift + (strandID - 0.5) * ShiftJitter;
    s.specular = specMask * SpecularStrength;
    s.specularTint = SpecularTint;
    s.glint = lerp(1.0, strandID * strandID * strandID * strandID * 5.0, Glints);
    s.transmission = translucency * Transmission;
    s.scatter = Scatter;
    s.selfShadow = depthShadow;

    float2 screenUV = ScreenPos.xy;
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

    Emission += MHair_Light(s, GetMainLight(shadowCoord, PositionWS, shadowMask), meshRenderingLayers);

#if defined(_ADDITIONAL_LIGHTS)
    InputData inputData = (InputData)0;     // LIGHT_LOOP_BEGIN reads positionWS + normalizedScreenSpaceUV
    inputData.positionWS = PositionWS;
    inputData.normalizedScreenSpaceUV = screenUV;
    uint pixelLightCount = GetAdditionalLightsCount();

#if USE_FORWARD_PLUS
    [loop] for (uint lightIndex = 0; lightIndex < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); lightIndex++)
    {
        FORWARD_PLUS_SUBTRACTIVE_LIGHT_CHECK
        Emission += MHair_Light(s, GetAdditionalLight(lightIndex, PositionWS, shadowMask), meshRenderingLayers);
    }
#endif

    LIGHT_LOOP_BEGIN(pixelLightCount)
        Emission += MHair_Light(s, GetAdditionalLight(lightIndex, PositionWS, shadowMask), meshRenderingLayers);
    LIGHT_LOOP_END
#endif

    Emission += MHair_Environment(s, PositionWS, screenUV, Occlusion) * EnvReflection;
#endif
}

#endif // MALBERS_HAIR_PBR_INCLUDED
