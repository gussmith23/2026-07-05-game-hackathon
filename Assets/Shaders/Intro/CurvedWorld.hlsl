#ifndef INTRO_CURVED_WORLD_INCLUDED
#define INTRO_CURVED_WORLD_INCLUDED

// "Curved world" bend for the driving intro. The treadmill world is flat (and so is its
// collision); this drops each vertex by the square of its horizontal distance from the world
// origin -- where the truck sits -- so the road and fields roll away over a rounded horizon.
// curvature.x bends along world Z, curvature.y along world X; origin is the world XZ point that
// stays unbent (keep it where the action is).
float3 BendWorldPosition(float3 positionWS, float2 curvature, float2 origin)
{
    float2 d = positionWS.xz - origin;
    positionWS.y -= curvature.x * d.y * d.y + curvature.y * d.x * d.x;
    return positionWS;
}

#endif
