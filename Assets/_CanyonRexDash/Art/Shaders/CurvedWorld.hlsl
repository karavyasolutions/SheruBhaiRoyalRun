// Canyon Rex Dash: "curved world" bend shared by every world shader.
// The world ahead of the rex (along +X) is pushed sideways and down by the square of the
// distance, so the straight gameplay track reads as a road that winds left/right and dips
// over the horizon. Purely visual: gameplay stays in unbent space, and the rex area is untouched.
// _CRD_Bend: x = sideways curvature (per m²), y = downward curvature, z = bend origin (world X).
#ifndef CRD_CURVED_WORLD_INCLUDED
#define CRD_CURVED_WORLD_INCLUDED

float4 _CRD_Bend;

float3 CRD_BendWorld(float3 positionWS)
{
    float d = max(0.0, positionWS.x - _CRD_Bend.z);
    float d2 = d * d;
    positionWS.z += _CRD_Bend.x * d2;
    positionWS.y -= _CRD_Bend.y * d2;
    return positionWS;
}

#endif
