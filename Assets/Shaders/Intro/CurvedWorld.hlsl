#ifndef INTRO_CURVED_WORLD_INCLUDED
#define INTRO_CURVED_WORLD_INCLUDED

// "Curved world" bend for the driving intro. The treadmill world is flat (and so is its
// collision); this drops each vertex by the square of its horizontal distance from the world
// origin -- where the truck sits -- so the road and fields roll away over a rounded horizon.
// curvature.x bends along world Z, curvature.y along world X; origin is the world XZ point that
// stays unbent (keep it where the action is).
//
// _CurveFollow is a global, zero unless a scene sets it (see CurveFollowsCamera): it slides the
// unbent point along with a travelling camera, so the land rolls under it like a small planet.
float4 _CurveFollow;

// _SectionCut is a global too, zero unless a scene sets it (see FloodWater). With x = 1, nothing
// nearer the camera than world Z = y is drawn, so the world is seen in section along that line,
// like the open side of the house. Call SectionClip from every fragment stage.
float4 _SectionCut;

void SectionClip(float3 positionWS)
{
    clip(_SectionCut.x > 0.5 ? positionWS.z - _SectionCut.y : 1.0);
}

float3 BendWorldPosition(float3 positionWS, float2 curvature, float2 origin)
{
    float2 d = positionWS.xz - origin - _CurveFollow.xy;
    positionWS.y -= curvature.x * d.y * d.y + curvature.y * d.x * d.x;
    return positionWS;
}

#endif
