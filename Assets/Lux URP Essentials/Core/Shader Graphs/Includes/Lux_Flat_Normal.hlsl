void FlatNormal_float(

//  Base inputs
    float3 positionWS,
    float3 tangentWS,
    float3 bitangentWS,


    bool enableNormalMap,
    half3 normalTS,

    out half3 normalWS
)
{

//  Create custom per vertex normal // SafeNormalize does not work here on Android?!
    half3 tnormal = half3( normalize( cross(ddy(positionWS), ddx(positionWS)) ) );
    #if !defined(SHADERGRAPH_PREVIEW)
    //  The sign of ddy depends on the screen Y direction: on UNITY_UV_STARTS_AT_TOP platforms (D3D, Vulkan, Metal) the projection
    //  is flipped when rendering into a render texture but not when rendering into the back buffer.
    //  A visible surface always faces the camera, so we turn the normal towards it. GetWorldSpaceViewDir handles ortho as well.
    tnormal = dot(tnormal, GetWorldSpaceViewDir(positionWS)) < 0 ? -tnormal : tnormal;
    #endif

    if(enableNormalMap)
    {
    //  Adjust tangentWS as we have tweaked normalWS
        tangentWS = Orthonormalize(tangentWS, tnormal);
        tnormal = TransformTangentToWorld(normalTS, half3x3(tangentWS, bitangentWS, tnormal));
        tnormal = normalize(tnormal);
    }

    normalWS = tnormal;

}