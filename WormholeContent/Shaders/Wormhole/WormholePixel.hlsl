// The wormhole in the game: hands what WormholeField.hlsli needs to it, and adds the bending of the stars round the rim,
// for which it uses the same refraction as the game's safe-zone shields.
//
// The vertex shader, the parameter block and the per-object data (size and colour) are the game's safe-zone ones. Here they mean:
//   RefractiveIndex              what this surface is: 0 a mouth, 1 its two upright cards (seen near edge on), 2 the tunnel round a ship,
//                                4 a bolt of lightning (FieldMesh.Bolt: x along it, plus 2 on the second card, y across; colour: life, seed)
//                                3 the shroud: the space behind a mouth, which hides a ship passing through from outside
//                                5 a streamer off a corner of the ship in the tunnel (FieldMesh.Bolt, first card; colour: strength, seed)
//   HighlightFalloffPower        which way it flows: 1 in (an entrance, and a station gate), -1 out (an exit; -2: out of the dark passage); 0 (unused now) a gate open from both sides, 3 the tunnel of the dark passage
//   CollisionHighlightDistance   a mouth and its cards: steps of the march through the clouds, quality against cost
//                                the tunnel (which marches as many steps whatever it says): how much of the web it is one strand of,
//                                0..5, from effects.json (TunnelBranches, TunnelWeb; Rules/TunnelRoute.cs Web): side branches in its walls
//                                and a hard turn into one now and then (Classic), the funnels in its walls (Citizen); 0 none (BRANCHES);
//                                16 more for the Citizen style (CITIZEN in WormholeField.hlsli)
//   EmissivityStrength           brightness
//   AnimationSpeed               how bright the tunnel is, and the light that runs along ships in it
//   TexCoordFar                  mouth: the point in units of the radius, across the axis.
//                                tunnel: the place on one of the six walls of its box (FieldMesh.Tunnel)
//                                cards: x = across the axis (plus 32 on the second card, the plane y = 0), y = along it
//   UVScale.xy, HighlightStrength the tint of the rim (red, green, blue)
//   EdgeSmoothness,              a mouth and its cards: where rock begins on the side its tunnel runs to, and on the other: in radii and 1
//     TransitionCloseDistance      more, and 16 for every eighth to where it has closed; 0: there is none (Rules/RockFace.cs Told)
//     (TransitionFarDistance)    the tunnel: all three, how the sky beyond its exit stands to it, the x, y and z of a turn whose w is never
//                                below 0 (Rules/FarSky.cs, one ride's material: Game/Effects/FarSkyMaterial.cs); past 1 (2e6): not known
//   TransitionFarDistance        a mouth and its cards: two strengths from effects.json, each 0..2 in hundredths, as TearBend * 1024 + Dust,
//                                and 262144 more where the tunnel behind it is drawn in the Citizen style
//                                (how hard space bends round the tear as it opens, and how much dark dust an entrance draws in;
//                                FieldMaterial.Strengths); 1e6 and more: neither
//   per-object colour            not a colour: its packed bits carry the mouth's stage (bits 0-11: 0..2.6 in 3072 steps, or
//                                from 3072 up exactly 1, held open, and what is above 3072 how deep the ship passing through
//                                reaches, in eighths of a radius, 0 = not told), how much of its mask is drawn while that fades
//                                in or out (12-13: a quarter for each), its seed (14-19), the bolt's direction (20-25) and life
//                                (26-31, 0 = none); see Rules/MouthBits.cs and MouthView.cs Pack
//                                tunnel: how far along the trip (bits 0-17, 1/32 radii) and where the end it shows is (18-31)
//   per-object size             a mouth's last 14 bits: whether a ship's ripple runs over it, and where it started (while one
//                                does, bits 20-31 of the colour are its age instead of a bolt), who passes, whether a station's
//                                shield is in front of it, and whether it is masked; see Rules/Wake.cs
//                                a tunnel's last 12 bits: what its box stands on (0-1), how many stretches may hold
//                                something (2-7) and which route (8-11), whether the viewer is inside a ship (12) and whether the
//                                ship flies the tunnel itself (13); with no stretches, 8 says that it is masked, 9 that it begins
//                                in its opening's colours and 10 that only what is seen out of its open end is masked: everything
//                                solid on its own side is out of the picture; see Rules/TunnelRoute.cs, Rules/Flight.cs and
//                                Rules/TunnelFlight.cs
//
// An opening and the tunnel are drawn twice (Game/Effects/FieldMaterial.cs). First into the scene itself (PASS_UNLIT), with a
// depth, before anything see-through: there only where they cover all there is, and no ship is in front. That is the mask. Then as a
// see-through surface, over that: its edges, its glow, and ships in it. Without the mask the rocks and ships on the far side show
// through as pale patches, though they are covered: a haze of the game's lies over whatever is solid, thicker the further off that
// is, and over open sky there is none. (A station's shield, drawn as a copy of the scene behind it, would have them as well.) The
// mask gets that haze too, deep in the tunnel brown and thick. So a mask is drawn only where it has something to keep out: an
// opening's only while something solid stands behind it (Game/Client/Backdrop.cs), fading in and out a quarter at a time, and
// while a ship passes just behind that ship; the tunnel's out in the world only for what is seen out of its open end, once
// everything on its own side is out of the picture (Game/Client/FarSide.cs), and then as close as it can stand; none in the lanes.
//
// Mouths and tunnels are built with one normal (the axis, towards the one who looks in) and one tangent for the whole mesh,
// so those two give the axes of the wormhole.

// Template_features.hlsli must be the first included file in hlsl.
#include <Geometry/Template_Features.hlsli>

#include <Geometry/Materials/SafeZoneInputs.hlsli>

#include <Common/Packing.hlsli>
#include <Common/Frame.hlsli>
#include <Geometry/Template.hlsli>
#include <Geometry/Template_Pixel.hlsli>
#include <Geometry/Materials/RefractiveSurfaceEffectCommon.hlsli>
#ifdef WRITE_MOTION_VECTOR
#include <Common/Math/Transformations.hlsli>
#endif

float CloudNoise(float3 p)
{
    return GetTexture3D(Cloud_.NoiseTextureAId).SampleLevel(WrapNoAnisoSampler, p, 0.0f).r;
}

// The game's own skybox in any direction, not only what is on screen: how the tunnel wraps all of it round its wall. The
// tunnel's axes, seen from the camera, are set before it is asked.
static float3 AxisAcross = float3(1.0f, 0.0f, 0.0f), AxisUpward = float3(0.0f, 1.0f, 0.0f), AxisAhead = float3(0.0f, 0.0f, 1.0f);
static float SkyGain = 1.0f;
static float StormNow = 0.0f;
// The tunnel was made under a sky this much dimmer, its brightest parts held back. At its full strength the game's grey sky
// drowns the tunnel's own blue; so the two are weighed against each other as they were made, and TunnelGain lifts them together.
float3 AsInTheDemo(float3 sky)
{
    sky *= 0.16f;
    return sky / (1.0f + 0.9f * max(sky.r, max(sky.g, sky.b)));
}
float3 SkyAlong(float3 dir, float lod)
{
    float3 world = ViewToWorld(AxisAcross * dir.x + AxisUpward * dir.y + AxisAhead * dir.z);
    float3 sky = GetTextureCube(Environment_.SkyBoxIndex).SampleLevel(LinearSampler, ApplySkyboxOrientation(-normalize(world)), lod).rgb * Environment_.SkyboxBrightness;
    // In the dark passage the whole sky burns red: its light and shade, none of its colours.
    if (StormNow > 0.5f)
        return dot(AsInTheDemo(sky), float3(0.30f, 0.50f, 0.40f)) * float3(1.90f, 0.070f, 0.030f) * SkyGain;
    return AsInTheDemo(sky * Environment_.BackGroundColor.Values.rgb) * SkyGain;
}

// ---- The sky beyond the exit ----
// In the lane the exit's hole shows the sky the ship will see once it is out: the game's own skybox, as bright as the game draws it,
// only turned the way the view will be turned then (Rules/FarSky.cs). After the move it is the sky round the view itself, laid over
// what really stands there and fading away (FarCover).

// Turns v by the turn (q, w), as Vector3D.Transform does with a quaternion.
float3 Turned(float3 v, float3 q, float w)
{
    float3 t = 2.0f * cross(q, v);
    return v + w * t + cross(q, t);
}

// Where in the game's skybox a line of sight finds that sky: its way in the tunnel's own directions (x across, y up, z back towards
// the eye, as the mesh has them), turned by the x, y and z of a turn whose w is never below 0, and back out into the world's.
float3 FarSkyWay(float3 sight, float3 across, float3 upward, float3 normal, float3 turn)
{
    float3 local = Turned(float3(dot(sight, across), dot(sight, upward), dot(sight, normal)), turn, sqrt(saturate(1.0f - dot(turn, turn))));
    return ApplySkyboxOrientation(-normalize(ViewToWorld(across * local.x + upward * local.y + normal * local.z)));
}

// The game's own sky there, as bright as it draws it behind everything (PostProcess/SkyboxMotionVectorsPixel.hlsl; SampleSkyboxColor,
// which the shroud uses, is the same). dx and dy say how finely, as the game samples it.
float3 FarSkyLight(float3 way, float3 dx, float3 dy)
{
    if (Environment_.HideSkybox != 0) return float3(0.0f, 0.0f, 0.0f);
    return SkyboxColor(way, dx, dy) * Environment_.SkyboxBrightness;
}

// How much of the exit's hole that sky covers. In the lane all of it, where it is known. Once the ship is out (landed) it lies over
// what really stands there and fades away (cleared: 0 to 1 over ExitFade), so that stations, rocks and ships seem to fade in out of
// it; and it is gone before the eye reaches the opening (toExit, in radii; clearAt: how far behind it the ship was put back).
float FarCover(bool landed, bool known, float cleared, float toExit, float clearAt)
{
    if (!landed) return known ? 1.0f : 0.0f;
    return (1.0f - smoothstep(0.0f, 1.0f, cleared)) * smoothstep(0.04f * clearAt, 0.4f * clearAt, toExit);
}

// ---- What reaches the screen ----
// The wormhole was made under the preview's tone curve. The game has its own, after its eye has opened as wide as it likes: so
// ours is sent on as the light that comes out of the game's as it was made. Post_.Contrast, which the game itself doesn't
// read, says how wide the eye is open (Game/Effects/ScreenTone.cs).
static float Eye = 0.0f;                     // 0: nobody has said
static float Strength = 1.0f;                // what the colour is multiplied by at the end
#define WHITEST 0.94f
float3 Hable(float3 x) { return (x * (0.15f * x + 0.05f) + 0.004f) / (x * (0.15f * x + 0.50f) + 0.06f) - 0.02f / 0.30f; }
float3 HableBack(float3 y)
{
    float3 k = y + 0.02f / 0.30f, a = 0.15f * (1.0f - k), b = 0.50f * (0.10f - k), c = 0.20f * (0.02f - 0.30f * k);
    return max(0.0f, (-b + sqrt(max(0.0f, b * b - 4.0f * a * c))) / (2.0f * a));
}
float3 AsMade(float3 light)
{
    if (Eye <= 0.0f) return light;
    float3 x = max(light * Strength, 0.0f);
    float3 seen = min(saturate(x * (2.51f * x + 0.03f) / (x * (2.43f * x + 0.59f) + 0.14f)), WHITEST);
    float3 white = Hable(Post_.WhitePoint.xxx), y = HableBack(min(seen * white, 0.92f));
    if (Post_.EnableSmoothHable)
        for (int i = 0; i < 3; i++)
            y = HableBack(min(seen * Hable(y + Post_.WhitePoint), 0.92f));
    y = max(0.0f, y - dot(y, float3(0.2126f, 0.7152f, 0.0722f)) * Post_.BrightDesaturation / (1.0f + Post_.BrightDesaturation));
    return y / (Eye * Strength);
}

#define STORM StormNow
static float EmberNow = 0.0f, BehindNow = 0.0f;
#define EMBER EmberNow
#define FROM_BEHIND BehindNow
static float TunnelGain = 1.0f;
#define TUNNEL_GAIN TunnelGain
static float DustNow = 0.0f;                 // effects.json Dust, for a mouth and its cards (DustVolume)
#define DUST DustNow
static float TearBendNow = 0.0f;             // effects.json TearBend, for a mouth (TearShift)
static float BranchesNow = 0.0f;             // effects.json TunnelBranches and TunnelWeb, for the tunnel on the ride
#define BRANCHES BranchesNow
static float StyleNow = 0.0f;                // the tunnel's style (TunnelStyle): 0 Classic, 1 Citizen
#define CITIZEN StyleNow
// How the tunnel's line of sight changes to the next pixel across and down: taken below before anything branches, where the pixels side by side
// are all still doing the same thing (Citizen's walls draw their fine lines and sample the sky by it).
static float3 RayDX = float3(0.0f, 0.0f, 0.0f), RayDY = float3(0.0f, 0.0f, 0.0f);
#define HOST_RAY_DERIVS 1
// ---- Wormhole/WormholeField.hlsli, pasted in by tools/inline_shader.js ----
// What a wormhole looks like. Pure maths on one noise function, so the same file runs in the game (WormholePixel.hlsl) and in
// the preview page (tools\preview), which defines float3 as vec3 and so on.
//
// Space: the opening is a circle of radius 1 in the plane z = 0, and z grows down the tunnel, the way ships travel.
// The host provides  float CloudNoise(float3 p)  : the planets' cloud noise, wrapping every 1, about 0.70 on average, and
//                    float3 SkyAlong(float3 dir, float lod)  : the sky that way (in the tunnel's own axes), blurred by lod.

#define TAU 6.2831853
#define TUNNEL_FLOW 6.0   // how fast the tunnel's walls go past on the ride, in radii a second
#define PATH_LONGEST 8191.96875   // how far along can be told, in radii (Rules/TunnelRoute.cs LongestPath)

struct WormholeLook
{
    float3 rimTint;      // the torn edge and the veils behind it
    float3 deepTint;     // the clouds far down
    float3 lightTint;    // the light at the far end
    float time;
    float burst;         // extra flare from outside, 0 normally
    float stage;         // its life: 0..1 opening, 1 open, 1..2 closing, then the ripple it leaves (Rules/MouthCycle.cs)
    float seed;          // 0..63, each mouth's own: how it tears open (Rules/MouthCycle.cs KnotRadius)
    float arcDir;        // the bolt now: which of 64 ways round it leaves (Rules/ArcStorm.cs)
    float arcLife;       // and how far through its life it is, 0..1; 0 = no bolt
    float ride;          // 0 = seen through the opening, 1 = travelling inside
    float way;           // 1 an entrance (clouds sucked in), -1 an exit (clouds pouring out), 0 a station gate
    float2 wakeAt;       // where a ship broke the surface, in radii from the middle
    float wakeAge;       // and how many seconds ago; below 0 = none (Rules/Wake.cs, 7 s)
    float wakeAge2;      // a second ship's, sent since from the same spot and running on with it; below 0 = none
    float eyeOut;        // how far outside the opening's plane the eye is, in radii: close to, the opening shows the tunnel itself
    float tunnelZ;       // where the opening is along the tunnel the ride will show, so the one runs into the other
    float path;          // how far along the trip the ship is, in radii, for what the tunnel has in store; below 0 = nothing
    float cells;         // how many stretches of it may hold something (Rules/TunnelRoute.cs)
    float routeSeed;     // which route
    float bend;          // how much the tunnel winds on the ride: 1 far from its mouths, 0 (straight) near one
    float clearAt;       // how far before the exit ships are back in the world, in radii (Rules/Doorway.cs Deep); 0 = always
    float cleared;       // how far the exit has cleared since the ship was put back into the world, 0..1 (over ExitFade); below 0 = it isn't yet
    float farSky;        // 1: the host draws the sky beyond the exit in its hole, as it will be once the ship is out (Rules/FarSky.cs),
                         //    so the light there clears as the exit comes near; 0: it isn't known, and the light clears once the ship is out
    float flies;         // 1: the server flies the ship through the tunnel itself (Rules/TunnelFlight.cs), so the view isn't turned
    float dither;        // 0..1, different for neighbouring pixels
    float2 sees;         // along the line of sight, from where it meets this surface, in radii: where the eye is (below 0) and the first solid thing
};

float2 Turn(float2 v, float a)
{
    float s = sin(a); float c = cos(a);
    return float2(v.x * c - v.y * s, v.x * s + v.y * c);
}

float Hash(float2 p)
{
    float3 q = frac(float3(p.x, p.y, p.x) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

// 0..1 from a mouth's seed, a point and a slot: integer maths, bit for bit as MouthCycle.KnotHash.
float KnotHash(int seed, int knot, int slot)
{
    uint h = uint(seed * 97 + knot * 7 + slot) * 747796405u + 2891336453u;
    uint word = ((h >> ((h >> 28u) + 4u)) ^ h) * 277803737u;
    return float((word >> 22u) ^ word) / 4294967296.0;
}

// 0..1, spread evenly: the texture itself bunches up around 0.7.
float Cloud(float3 p) { return saturate(0.5 + (CloudNoise(p) - 0.70) * 3.2); }

// Thin bright threads where the noise crosses its middle.
float Threads(float3 p, float sharpness) { return pow(saturate(1.0 - abs(Cloud(p) * 2.0 - 1.0)), sharpness); }

// The tunnel isn't straight: it bends away into the distance, and the bend travels past you while you ride.
float2 Axis(float z, WormholeLook look)
{
    float k = 0.15;
    if (look.flies > 0.5 && look.path >= 0.0)
    {
        // The ship flies the bends itself: they run right up to it, timed by how far along it is, as the server has them
        // (Rules/TunnelFlight.cs Axis), and settle down before that can no longer be told.
        float a = look.path / TUNNEL_FLOW * k * TUNNEL_FLOW;
        float lasting = 1.0 - smoothstep(PATH_LONGEST - 10.0 * TUNNEL_FLOW, PATH_LONGEST, look.path);
        return 0.80 * look.bend * lasting * (float2(sin(z * k + a), cos(z * k * 0.8 + a * 0.7)) - float2(sin(a), cos(a * 0.7)));
    }
    float t = look.time * k * TUNNEL_FLOW * look.ride;   // the bends come past with the walls
    // Seen through the opening it winds a little on the way and comes back to the middle at the far end, so looking
    // straight in, its end is straight ahead.
    float2 still = float2(0.050, -0.030) * z * z / (1.0 + 0.18 * z) * (1.0 - smoothstep(4.0, 15.0, abs(z)));
    float2 moving = 0.80 * look.bend * (float2(sin(z * k + t), cos(z * k * 0.8 + t * 0.7)) - float2(sin(t), cos(t * 0.7))) * smoothstep(0.0, 11.0, abs(z));
    return lerp(still, moving, look.ride);
}

// The far side's stars, as seen down the tunnel: swirling slowly with it, and wobbling as space there is bent.
float3 TunnelStars(float3 ray, WormholeLook look)
{
    // Directions, turned slowly with the tunnel and wobbled where space is bent; stars sit on a sphere of directions, so
    // they stay round points from any angle (never streaks).
    float3 d = normalize(ray);
    d.xy = Turn(d.xy, look.time * 0.035);
    d += float3(CloudNoise(float3(d.xy * 1.5, look.time * 0.12)) - 0.70, CloudNoise(float3(d.yx * 1.5 + 7.1, look.time * 0.12)) - 0.70, 0.0) * 0.12;
    d = normalize(d);
    float3 stars = float3(0.0, 0.0, 0.0);
    for (int k = 0; k < 2; k++)
    {
        float scale = k == 0 ? 22.0 : 48.0;
        float3 g = d * scale;
        float3 cell = floor(g);
        float h = Hash(cell.xy + cell.z * 7.13 + float(k) * 17.0);
        if (h > 0.90)
        {
            float3 at = float3(Hash(cell.xy + 1.7 + cell.z), Hash(cell.yz + 9.2), Hash(cell.zx + 4.4)) * 0.6 + 0.2;
            float3 off = frac(g) - at;
            off -= d * dot(off, d);                                              // across the view only: a round point
            float twinkle = 0.7 + 0.3 * sin(look.time * (2.0 + 5.0 * h) + h * 40.0);
            float bright = pow((h - 0.90) / 0.10, 2.5) * (k == 0 ? 3.2 : 1.8) * twinkle;
            stars += lerp(float3(0.78, 0.86, 1.0), float3(0.95, 0.95, 1.0), Hash(cell.xy + 3.3)) * exp(-dot(off, off) * (k == 0 ? 160.0 : 220.0)) * bright;
        }
    }
    return stars;
}

// The dark passage: 1 in its tunnel, where the clouds close in, the sky is all but gone and lightning never rests; 0 elsewhere.
#ifndef STORM
#define STORM 0.0
#endif
// 1 for the way out of the dark passage: ember red and orange from every side.
#ifndef EMBER
#define EMBER 0.0
#endif
// 1 where the eye looks into the back of a mouth, and the dark passage behind it.
#ifndef FROM_BEHIND
#define FROM_BEHIND 0.0
#endif
// How bright the host wants the tunnel, seen through an opening as from inside it.
#ifndef TUNNEL_GAIN
#define TUNNEL_GAIN 1.0
#endif

// How much dark dust an entrance draws in, 0..2 (DustVolume); the host sets it, the preview has none.
#ifndef DUST
#define DUST 0.0
#endif
// How much of the web the tunnel is one strand of, 0..2 (effects.json TunnelBranches and TunnelWeb): side branches leaving its
// walls, a hard turn into a branch now and then, and rings, arches and threads in the warped space beyond the walls. The host
// sets it for the tunnel on the ride; 0 (anywhere else, and in the preview) draws the tunnel exactly as it was without them.
#ifndef BRANCHES
#define BRANCHES 0.0
#endif

// The tunnel's style (effects.json / the server's TunnelStyle): 0 Classic, the glowing cloud tube; 1 Citizen, a dark cavern of its
// own design (CitizenTo).
#ifndef CITIZEN
#define CITIZEN 0.0
#endif
// The colours of the dark passage: black, with dull red where there is any light.
void StormTints(inout WormholeLook look)
{
    look.rimTint = float3(0.30, 0.022, 0.012);
    look.deepTint = float3(0.014, 0.0015, 0.0025);
    look.lightTint = float3(0.15, 0.022, 0.016);
}

// Now and then, deep in the clouds, lightning flickers: unseen, only lighting the gas from within for a moment, at random.
// Faint, and never the same place twice. Done after the march, cheaply, by where the eye's ray passes nearest the flash.
float3 Undercurrent(float3 origin, float3 ray, WormholeLook look)
{
    float3 light = float3(0.0, 0.0, 0.0);
    for (int k = 0; k < 2; k++)
    {
        float span = (1.9 + 0.8 * float(k)) * (1.0 - 0.55 * STORM);
        float t = look.time / span + float(k) * 0.37 + look.seed * 0.013;
        float n = floor(t);
        if (Hash(float2(n, 3.3 + float(k))) > 0.42 + 0.55 * STORM) continue;     // most moments, nothing
        float age = (frac(t) - Hash(float2(n, 1.1 + float(k))) * 0.6) * span;    // seconds since it struck
        if (age < 0.0 || age > 0.45) continue;
        float strobe = exp(-age * 9.0) + 0.7 * exp(-abs(age - 0.16) * 40.0) + 0.4 * exp(-abs(age - 0.29) * 50.0);
        float angle = Hash(float2(n, 4.4 + float(k))) * TAU;
        float depth = 3.0 + 9.0 * Hash(float2(n, 2.2 + float(k)));
        float3 at = float3(origin.xy * 0.0, origin.z) + float3(float2(cos(angle), sin(angle)) * 0.85, depth * (ray.z >= 0.0 ? 1.0 : -1.0));
        at.xy += Axis(at.z, look);
        // Nearest the ray comes to it, and how far along.
        float along = max(dot(at - origin, ray), 0.0);
        float3 off = origin + ray * along - at;
        float gap = dot(off, off);
        float gas = Cloud(float3(at.xy * 0.4, at.z * 0.05 + look.time * 0.02));
        light += (1.0 + 2.6 * STORM) * lerp(look.rimTint, float3(0.70, 0.62, 1.0), 0.5 + 0.4 * STORM) * strobe * (exp(-gap / 0.5) * 0.35 + exp(-gap / 0.03) * 0.6) * (0.4 + gas) / (1.0 + along * 0.15);
    }
    return light;
}

// Looks into the tunnel through the opening. Returns light; everything is opaque in the end.
float3 Interior(float3 origin, float3 ray, WormholeLook look, int steps)
{
    float3 light = float3(0.0, 0.0, 0.0);
    float clear = 1.0;
    float reach = 22.0;
    // The clouds are sucked in; at an exit they pour out towards you instead, turning the other way.
    float outward = look.way < -0.5 ? -1.0 : 1.0;
    float flow = look.time * 0.17 * outward;
    float last = 0.0;

    for (int i = 0; i < steps; i++)
    {
        // Short steps near the eye, long ones far off.
        float k = (float(i) + look.dither) / float(steps);
        float s = reach * (k * k * 0.82 + k * 0.18);
        float stride = s - last; last = s;
        float3 p = origin + ray * s;
        float deep = abs(p.z);
        float2 q = p.xy - Axis(p.z, look);
        // A rounded funnel: wide at the mouth, narrowing smoothly as it goes in, like a throat. Everything below is
        // measured in the funnel's own width.
        float funnel = 0.36 + 0.64 * exp(-deep * 0.42);
        q /= funnel;
        float r = length(q);
        if (r > 1.75 && deep > 0.02) { break; }

        // Clouds: long along the tunnel, wound round it (tighter the deeper and narrower it gets), thick at the wall and
        // thin in the middle.
        float2 w = Turn(q, p.z * 0.42 + (1.0 - funnel) * 1.6 + look.time * 0.13 * outward);
        float3 at = float3(w * 0.21, p.z * 0.052 - flow * 0.30);
        float body = Cloud(at);
        float fine = Cloud(at * float3(3.1, 3.1, 2.3) + float3(0.37, 0.11, flow * -0.22));
        float wall = smoothstep(0.30, 1.05, r);
        float mass = saturate(body * 1.45 + fine * 0.70 - 1.18 + wall * 0.22) * (0.08 + 0.92 * wall);

        // Veils curling in from the edge, brightest just behind it.
        float near1 = exp(-deep * 1.9);
        float veil = Threads(float3(w * 0.40, p.z * 0.10 - flow * 0.42), 6.0) * body * smoothstep(0.50, 1.0, r);

        // The light at the far end, and the haze it lights up on the way.
        float beam = exp(-r * r * 34.0) * smoothstep(10.0, 19.0, deep);
        float haze = exp(-r * r * 4.0) * smoothstep(5.0, 16.0, deep) * saturate(fine * 2.2 - 0.75);

        // A lit stream of gas that runs from the far light out to the wall, sweeping aside as it comes.
        float2 lane = q - Turn(float2(0.62, -0.46), -0.10 * p.z) * exp(-deep * 0.16) * 1.15;
        float stream = exp(-dot(lane, lane) * 13.0) * smoothstep(3.0, 10.0, deep) * exp(-deep * 0.05) * saturate(body * 0.9 + fine * 1.5 - 0.85);

        float3 blue = lerp(look.rimTint, float3(0.75, 0.90, 1.0), fine * fine * 0.5);
        float3 cloudTint = lerp(look.deepTint, blue, saturate(near1 * 1.1 + fine * 0.20));
        float lit = 0.020 + 0.26 * near1 * fine * fine + 0.26 * fine * fine * fine;

        float3 glow = cloudTint * mass * lit * 1.15
                    + blue * veil * (1.5 * near1 + 0.05) * (1.0 + 2.0 * look.burst)
                    + look.lightTint * (beam * 0.50 + haze * 0.26)
                    + lerp(look.lightTint, float3(0.72, 0.50, 1.0), saturate(1.1 - deep * 0.14)) * stream * 0.85
                    + lerp(look.deepTint, look.lightTint, 0.35) * haze * body * 0.35;
        light += clear * glow * stride;
        clear *= exp(-(mass * 1.35 + wall * 0.25) * stride);
        if (clear < 0.02) break;
    }

    light += clear * look.deepTint * 0.015;
    // Stars of wherever it leads, far down the tunnel: seen through the thin middle, faintly through the gas too.
    light += TunnelStars(ray, look) * (clear + 0.22);
    light += Undercurrent(origin, ray, look);
    return light;
}

// ---- The opening's life. Same maths as Rules/MouthCycle.cs (KnotRadius, Flare); keep them in step. ----
#define WARP_UNTIL 0.38
#define AFTER_UNTIL 2.4   // 2 + 4 s of settling after a 10 s closing (MouthCycle.AfterglowSeconds)
#define SHOCK_SPAN 0.32   // the shock wave's life, in stage (3.2 s after a 10 s closing)

// Space is drawn thin across the opening, like the surface of still water, and slow ripples run over it. One endless swell
// spreads from the middle; a ship breaking the surface sends another from where it went through. The surface is the bottom
// of a bowl: at the ring it turns up over the torus, and the same waves climb it and fade as they go round.
// xy: the spot; further: how much longer the way to it is over the surface than straight out (0 on the flat).
// Returns which way and how steeply the surface leans; height: crests and troughs, about -1..1.
// One ship's ripple over it, added to height and lean: age in seconds (below 0 = none), from where it broke the surface.
void ShipWake(float2 xy, float further, float2 at, float age, inout float height, inout float2 lean)
{
    if (age < 0.0) return;
    float2 from = xy - at;
    float d = length(from);
    float x = d + further - 0.46 * age;
    float ring = smoothstep(0.10, -0.06, x) * exp(min(x, 0.0) / 0.62) * smoothstep(0.0, 0.16, d)
               * smoothstep(0.0, 0.35, age) * exp(-age * 0.33) * smoothstep(7.0, 5.0, age) * 2.1;
    height += sin(x * 19.0) * ring;
    lean += from / max(d, 1e-4) * cos(x * 19.0) * ring;
}

float2 Ripple(float2 xy, float further, WormholeLook look, out float height)
{
    float s = look.stage, t = abs(look.time);
    float stir = s <= 1.0 ? smoothstep(WARP_UNTIL, 0.62, s) : 1.0 - 0.5 * smoothstep(1.4, 2.0, s);
    float r = length(xy);
    float2 dir = xy / max(r, 1e-4);
    // The swell: one wave every 3.4 s, half a radius long, its crests a little narrower than its troughs, as water's are.
    float a = (r + further) * 12.5 - t * 1.85;
    float strong = smoothstep(0.0, 0.20, r) * lerp(1.0, 0.72, saturate(r));
    height = (0.84 * sin(a) - 0.16 * cos(2.0 * a)) * strong;
    float2 lean = dir * (0.84 * cos(a) + 0.32 * sin(2.0 * a)) * strong;
    // Each ship's: a front running out, rings following it in, until it has all died away. Two run through each other as on water.
    ShipWake(xy, further, look.wakeAt, look.wakeAge, height, lean);
    ShipWake(xy, further, look.wakeAt, look.wakeAge2, height, lean);
    height *= stir;
    return lean * stir;
}

// ---- The ride: the tunnel from inside ----
// Soft clouds round the outside of a tube, and through them the real sky, all of it, bent by the tunnel: wrapped round its
// wall, swirled and rippled the way space is round the mouths, and streaming past as if the ship were racing through it.
#define TUNNEL_REACH 46.0
#define TUNNEL_WALL 1.39         // the outside of the tube
#define CLOUDS_FROM 1.06         // the clouds fill it from here outwards; inside that it is clear
#define SKY_RATE 0.46            // how fast the sky goes by: radians a second, straight out to the side
#define SKY_PERIOD 5.0

// The tunnel narrows to its mouths, so its walls meet the rim and leave no gap round it; a little way in it is drawn tight
// once more, the wormhole's throat, before it opens out.
// Past its end (TunnelTo) it closes in on the torn edge, which stands a little inside the wall.
#define LIP 0.40
float Neck(float toEnd)
{
    float in1 = max(toEnd, 0.0), tight = (in1 - 7.0) / 3.0;
    return lerp(0.68, 1.0, smoothstep(0.0, 3.5, in1)) * (1.0 - 0.06 * exp(-tight * tight)) * (1.0 - 0.20 * smoothstep(0.0, LIP, -toEnd));
}

// Where a line of sight through the opening comes into the tunnel. The ring stands a little outside the tunnel's own wall there
// (0.945: TUNNEL_WALL * Neck(0)), and a line that came in between the two would start behind the wall and see nothing but its
// flat glow, with a hard line where the real view begins: a hair's breadth from in front, broad on the near side when seen
// from aside. So the outermost part of the opening is drawn in, ever more towards the ring, and the tunnel reaches all the
// way to it. The middle, where one flies through, stays exactly where it is.
#define THROAT_KNEE 0.70
#define THROAT_EDGE 0.93
float2 IntoThroat(float2 xy)
{
    float r = length(xy), room = THROAT_EDGE - THROAT_KNEE;
    if (r <= THROAT_KNEE) return xy;
    return xy * ((THROAT_KNEE + room * (1.0 - exp(-(r - THROAT_KNEE) / room))) / r);
}

// The opening's ripples run on down the throat: rings of light round its walls, close together by the mouth and wider apart
// the deeper, standing to the mouth, so you rush past them going in and out. toEnd: how far in from the mouth.
float ThroatRing(float toEnd, WormholeLook look, out float lean)
{
    float in1 = max(toEnd, 0.0);
    float a = log(1.0 + in1 * 0.45) * 14.0 - abs(look.time) * 1.85;
    float fade = smoothstep(0.15, 1.3, in1) * exp(-in1 / 15.0);
    lean = cos(a) * fade;
    float crest = 0.5 + 0.5 * sin(a);
    return crest * crest * crest * crest * crest * fade;
}

// What lies along the way, the same for everyone aboard (Rules/TunnelRoute.cs): the trip is cut into stretches, and in the
// middle of one there may be a bridge of bent space from wall to wall, two of them crossing, or a fork, where a second
// tunnel peels away. The ship can't steer, so the tunnel does it: it drifts to take you over, under, or into a branch.
#define STRETCH 30.0
#define NOTHING 0
#define BRIDGE 1
#define CROSSED 2
#define FORK 3

int WhatLies(int i, int seed)
{
    if (i <= 0) return NOTHING;
    if (i == 1) return BRIDGE;
    if (i == 3) return CROSSED;
    float h = KnotHash(seed, i, 200);
    if (i % 6 == 2) return FORK;
    return h < 0.45 ? BRIDGE : h < 0.80 ? CROSSED : NOTHING;
}

#define LOOK_AHEAD 9.0   // how far ahead the "pilot" looks, in radii: a second and a half

// The web (BRANCHES). Side branches leave the walls where stretches meet, up to two at each; no more than SIDES are near enough
// to be seen at once. A fork well before the exit becomes a hard turn: the way swings TURN_SWING radii aside into the branch
// and the old way runs on straight, peeling off behind.
#define SIDES 4
#define SIDE_LEN 44.0            // how far a side branch is followed as it curves away, in radii
#define TURN_SWING 9.0
#define TURN_CLEAR 4             // stretches a hard turn keeps from the last that may hold anything: it is over long before the exit shows
#define CIT_WIDE 1.5             // Citizen: how much wider than the lane's own tunnel its cavern is drawn
#define DRAIN_SLOT 8.0           // Citizen: its big drains stand in slots this long along the way (in the cavern's measure), at most one in each
#define DRAINS 8                 // how many slots of them are noted at once: from just behind the eye to past what it can see

struct Route
{
    float forkZ;         // how far ahead the fork is (far off when there is none)
    float2 forkWay;      // the way our branch turns, the other going against it
    float2 drift;        // where the ship is in the tunnel, off its middle
    float2 driftSoon;    // and where it will be a moment (LOOK_AHEAD) further on
    float turn;          // how far the way swings into the branch at that fork, in radii; 0: an ordinary fork
    int sides;           // how many side branches are near
    float4 sideA[SIDES]; // each one: where it leaves (z, from the eye), which way round, how wide (in the tunnel's radii), how fast it curves away
    float4 sideB[SIDES]; // and how it winds round as it goes, where along it it forks again (0: never), which way that fork goes
    int drainFrom;       // Citizen: the first slot of big drains noted (DrainIn)
    float4 drainA[DRAINS];  // each: where its middle is along the way (in the cavern's measure), which way round, its throat's radius, where its lip begins
    float4 drainB[DRAINS];  // and how deep its throat is followed, how big it is, and whether there is one (1) or not (0)
};

// The bridge in stretch i: the way it runs across the tunnel (xy) and the side of it the ship passes on (z, 0 = no bridge).
// crossed: a second one crosses it a little further on.
float3 BridgeIn(int i, WormholeLook look, out bool crossed)
{
    crossed = false;
    if (look.path < 0.0 || float(i) >= look.cells) return float3(1.0, 0.0, 0.0);
    int seed = int(look.routeSeed + 0.5), what = WhatLies(i, seed);
    if (what != BRIDGE && what != CROSSED) return float3(1.0, 0.0, 0.0);
    crossed = what == CROSSED;
    float tilt = (KnotHash(seed, i, 203) - 0.5) * 0.7;
    return float3(cos(tilt), sin(tilt), KnotHash(seed, i, 201) < 0.5 ? -1.0 : 1.0);
}

// Citizen's big drain in slot j (a: where its middle is along the whole way, in the cavern's measure; which way round; its throat's
// radius; where its lip begins, along the wall from its middle. b: how deep its throat is followed, past the wall; how big it is, 0..1;
// 1). False: none. Whether there is one depends on nothing but the trip, so none ever comes or goes in view.
bool DrainIn(int j, int seed, WormholeLook look, out float4 a, out float4 b)
{
    a = float4(0.0, 0.0, 0.0, 0.0); b = float4(0.0, 0.0, 0.0, 0.0);
    if (KnotHash(seed, j, 400) > min(0.12 + 0.10 * BRANCHES, 0.75)) return false;
    float along1 = (float(j) + 0.35 + 0.30 * KnotHash(seed, j, 401)) * DRAIN_SLOT;
    // None by the entrance, nor in the last stretches.
    if (along1 * CIT_WIDE < 30.0 || along1 * CIT_WIDE > look.cells * STRETCH - 45.0) return false;
    // Some wide, some the mouths of tunnels: a throat as wide as the lip is round (its fillet), and the bigger the deeper it is followed.
    float size1 = KnotHash(seed, j, 404), round2 = KnotHash(seed, j, 405);
    bool huge = KnotHash(seed, j, 402) < 0.45;
    float throat = huge ? 0.45 + 0.30 * size1 : 0.28 + 0.17 * size1;   // (at most some 40% of a view from close by)
    float fillet = throat * (huge ? 0.6 + 0.4 * round2 : 0.8 + 0.5 * round2);
    a = float4(along1, KnotHash(seed, j, 403) * TAU, throat, throat + fillet);
    b = float4(huge ? 6.5 : 4.0, huge ? 1.0 : 0.4, 1.0, 0.0);
    return true;
}

Route PlanRoute(WormholeLook look)
{
    Route route;
    route.forkZ = 1e5; route.forkWay = float2(0.0, 1.0); route.drift = float2(0.0, 0.0); route.driftSoon = float2(0.0, 0.0);
    route.turn = 0.0; route.sides = 0; route.drainFrom = 0;
    for (int n = 0; n < SIDES; n++) { route.sideA[n] = float4(0.0, 0.0, 0.0, 0.0); route.sideB[n] = float4(0.0, 0.0, 0.0, 0.0); }
    for (int m = 0; m < DRAINS; m++) { route.drainA[m] = float4(0.0, 0.0, 0.0, 0.0); route.drainB[m] = float4(0.0, 0.0, 0.0, 0.0); }
    if (look.path < 0.0) return route;
    // Forks stand six stretches apart: the nearest one is all there is to see.
    int seed = int(look.routeSeed + 0.5), fork = 2 + 6 * int(floor((look.path / STRETCH - 2.5) / 6.0 + 0.5));
    if (fork > 0 && float(fork) < look.cells)
    {
        float side = KnotHash(seed, fork, 201) < 0.5 ? -1.0 : 1.0;
        float angle = 3.14159 + side * (0.25 + 0.75 * KnotHash(seed, fork, 202));   // ours dips away to one side, the other lifts off over you
        route.forkZ = (float(fork) + 0.5) * STRETCH - look.path;
        route.forkWay = float2(sin(angle), cos(angle));
        // With the web, a fork well before the exit is a hard turn, to the left or the right, a little up or down: the ship banks
        // into it. (Only where the tunnel turns the view: a ship that flies the tunnel itself flies the bends the server has.)
        if (BRANCHES > 0.0 && look.flies < 0.5 && float(fork + TURN_CLEAR) <= look.cells)
        {
            route.turn = TURN_SWING * saturate(BRANCHES);
            angle = side * (1.5708 + (KnotHash(seed, fork, 204) - 0.5) * 1.1);
            route.forkWay = float2(sin(angle), cos(angle));
        }
    }
    // The side branches: where stretches meet, from just behind the eye to past what it can see, the nearest first. None in the first
    // two stretches, nor next to a hard turn, nor in the last stretch before the exit.
    if (BRANCHES > 0.0)
    {
        int seed1 = seed + 16;
        float likely = 0.36 * min(BRANCHES, 2.0);
        int from = int(floor((look.path - 10.0) / STRETCH)) + 1;
        for (int i = from; i <= from + 2; i++)
        {
            if (i < 2 || float(i) > look.cells - 2.0 || (route.turn > 0.0 && (i == fork || i == fork + 1))) continue;
            for (int k = 0; k < 2; k++)
            {
                int knot = 2 * i + k;   // (each its own five slots of the hash)
                if (route.sides >= SIDES || KnotHash(seed1, knot, 210) > likely) continue;
                float wide = KnotHash(seed1, knot, 211);
                float z = float(i) * STRETCH + float(k) * 11.0 + (KnotHash(seed1, knot, 212) - 0.5) * 6.0 - look.path;
                float h = KnotHash(seed1, knot, 213);
                route.sideA[route.sides] = float4(z, KnotHash(seed1, knot, 214) * TAU, 0.30 + 0.42 * wide * wide, 0.05 + 0.09 * h);
                route.sideB[route.sides] = float4((h - 0.5) * 0.07, h < 0.55 ? 7.0 + 9.0 * wide : 0.0, h < 0.275 ? -1.0 : 1.0, 0.0);
                route.sides++;
            }
        }
    }
    int here = int(floor(look.path / STRETCH));
    for (int k = -1; k <= 1; k++)
    {
        bool crossed;
        float3 bar = BridgeIn(here + k, look, crossed);
        float z = (float(here + k) + 0.5) * STRETCH - look.path;
        float2 aside = float2(-bar.y, bar.x) * bar.z * 0.44;
        route.drift += aside * exp(-z * z / 72.0);
        route.driftSoon += aside * exp(-(z - LOOK_AHEAD) * (z - LOOK_AHEAD) / 72.0);
    }
    if (CITIZEN > 0.5 && BRANCHES > 0.0)
    {
        route.drainFrom = int(floor((look.path - 12.0) / CIT_WIDE / DRAIN_SLOT));
        for (int m = 0; m < DRAINS; m++)
        {
            float4 a, b;
            if (!DrainIn(route.drainFrom + m, seed + 48, look, a, b)) continue;
            route.drainA[m] = a; route.drainB[m] = b;
        }
    }
    return route;
}

// How far the two branches have parted, 0..1, at x past the fork.
float Parted(float x) { return smoothstep(-16.0, 12.0, x); }

// How far into a hard turn the way has swung, 0..1, at x past the fork: sharply in over a couple of seconds, then straightening out
// slowly, so what is felt is the turn in, not the way back. (Never steeper than some 35 degrees: the walk to the wall stays true.)
float Swung(float x) { return 0.62 * smoothstep(-9.0, 5.0, x) + 0.38 * smoothstep(-2.0, 34.0, x); }

// Where the middle of the tunnel the ship is in runs; and of the one that leaves it.
// (KEEP IN STEP: the Citizen style repeats this route's fork maths without the Route struct - CbFork, CbSwing, CbOurWay, CbApart, CbWay
// below - and the C# route code mirrors it too. A change to OurWay, OtherWay, Swung, Parted or the forks must be made in all of them.)
float2 OurWay(float z, Route route, WormholeLook look)
{
    float2 at = Axis(z, look);
    if (route.forkZ < 9e4 && look.flies < 0.5)
    {
        if (route.turn > 0.0) at += route.forkWay * route.turn * (Swung(z - route.forkZ) - Swung(-route.forkZ));
        else at += route.forkWay * 1.5 * (Parted(z - route.forkZ) - Parted(-route.forkZ));
    }
    return at;
}
float2 OtherWay(float z, Route route, WormholeLook look)
{
    float x = z - route.forkZ;
    if (look.flies > 0.5) return Axis(z, look) - route.forkWay * (3.8 * Parted(x) + 0.10 * max(x, 0.0));   // ours runs on as it was
    // At a hard turn the old way runs on straight, drifting a little away, and is left behind.
    if (route.turn > 0.0) return Axis(z, look) - route.forkWay * (route.turn * Swung(-route.forkZ) + 1.2 * Parted(x) + 0.06 * max(x, 0.0));
    return Axis(z, look) - route.forkWay * (2.3 * Parted(x) + 0.10 * max(x, 0.0) + 1.5 * Parted(-route.forkZ));
}

// Flies the ship, as it looks from aboard. The ship itself never turns: the tunnel is turned round it instead. It looks to
// where the way leads a moment ahead (the bend, the branch, over or under a bridge), brings its nose round to it, leans into
// the turn and levels out of it, with the small corrections of a hand on the stick. Near a mouth it flies dead straight.
void Steer(inout float3 origin, inout float3 ray, Route route, WormholeLook look)
{
    if (look.flies > 0.5) return;   // the ship itself turns, leans and goes aside, and the view with it
    float2 way = OurWay(LOOK_AHEAD, route, look) * 0.95 + (route.driftSoon - route.drift) * 2.4;
    float t = look.time;
    float2 nose = way / LOOK_AHEAD + look.bend * 0.010 * float2(sin(t * 0.83) + 0.6 * sin(t * 1.37 + 1.0), sin(t * 0.71 + 2.0) + 0.5 * sin(t * 1.53));
    float lean = look.bend * 0.022 * (sin(t * 0.59 + 0.7) + 0.5 * sin(t * 1.13)) + nose.x * 2.3 + (route.driftSoon.x - route.drift.x) * 0.25;
    float most = 0.42;                                                           // never past some 24 degrees
    if (route.turn > 0.0) most += 0.36 * smoothstep(0.10, 0.40, length(nose));  // banked hard into a hard turn: some 45
    lean = most * lean / sqrt(most * most + lean * lean);
    // Lean, then nose round: what is straight ahead on screen is where the ship is headed.
    ray.xy = Turn(ray.xy, -lean);
    origin.xy = Turn(origin.xy, -lean);
    float yaw = nose.x, pitch = nose.y;
    ray.xz = float2(ray.x * cos(yaw) + ray.z * sin(yaw), ray.z * cos(yaw) - ray.x * sin(yaw));
    ray.yz = float2(ray.y * cos(pitch) + ray.z * sin(pitch), ray.z * cos(pitch) - ray.y * sin(pitch));
    // (An eye behind the ship swings out only a little as it turns, so it stays inside the tunnel.)
    origin.xy += route.drift + nose * origin.z * 0.35;
}

// How far out a point is, in the tunnel's own width there: from the middle of whichever branch is nearer. q: which way out;
// seam: 1 on the ridge where the two branches meet. q0: the point off the middle of our own way.
float TubeR(float3 p, WormholeLook look, Route route, float backZ, float frontZ, out float2 q, out float seam, out float2 q0)
{
    q = p.xy - OurWay(p.z, route, look);
    q0 = q;
    seam = 0.0;
    float r = length(q);
    if (p.z - route.forkZ > -15.0)
    {
        float2 other = p.xy - OtherWay(p.z, route, look);
        float rOther = length(other), apart = r - rOther;
        seam = exp(-apart * apart / 0.40) * smoothstep(-6.0, 3.0, p.z - route.forkZ);
        q = lerp(q, other, smoothstep(-1.1, 1.1, apart));       // from one to the other without a crease
        // The two melt together where they meet, so what is left between them is a rounded web, never a blade. (The more the
        // further apart they are: while they are still one tunnel it keeps its width.)
        float soft = 1.7 * smoothstep(0.4, 3.0, 3.8 * Parted(p.z - route.forkZ));
        float meet = max(soft - abs(apart), 0.0) / max(soft, 1e-3);
        r = min(r, rOther) - meet * meet * soft * 0.25;
    }
    float neck = Neck(min(p.z - backZ, frontZ - p.z));
    q /= neck;
    return r / neck;
}

// The larger of two, rounded where they meet (k: how far round).
float SmoothMax(float a, float b, float k)
{
    float h = max(k - abs(a - b), 0.0) / k;
    return max(a, b) + h * h * k * 0.25;
}

// How much room a side branch (Route.sideA, sideB) leaves round a point, in radii, above 0 inside it; q0: the point off the middle of
// our way. It leaves from inside the wall, a tube as wide as A.z of the tunnel's own, winding round (B.x) as it curves away
// outwards (A.w), ever steeper, into the warped space beyond; and may fork again B.y along, the second curling off to one side
// (B.z). qOut: which way out of whichever of the two is nearer, in its own width.
float SideOpen(float3 p, float2 q0, float4 A, float4 B, out float2 qOut)
{
    qOut = q0;
    float x = p.z - A.x;
    if (x < -2.0 * A.z || x > SIDE_LEN) return -9.0;
    float along = max(x, 0.0);
    float out1 = TUNNEL_WALL - 0.55 * A.z * TUNNEL_WALL + A.w * along * along / (1.0 + 0.22 * along);
    float wide = A.z * TUNNEL_WALL, forked = B.y > 0.0 ? 0.11 * max(x - B.y, 0.0) * max(x - B.y, 0.0) / (1.0 + 0.18 * max(x - B.y, 0.0)) : 0.0;
    if (abs(length(q0) - out1) > wide + forked + 0.6) return -9.0;   // (nowhere near: the ring it winds round is further than that)
    float round1 = A.y + B.x * along;
    float2 dir = float2(cos(round1), sin(round1));
    float2 d = q0 - dir * out1;
    float open = wide - length(float2(length(d), min(x, 0.0)));   // (a rounded end where it begins)
    qOut = d / A.z;
    if (B.y > 0.0 && x > B.y - 2.0)
    {
        float y = max(x - B.y, 0.0);
        float2 aside = normalize(float2(-dir.y, dir.x) * B.z + dir * 0.6);
        float2 d2 = d - aside * forked;
        float open2 = 0.68 * wide - length(d2);
        float w = smoothstep(-0.10, 0.10, open2 - open);
        qOut = lerp(qOut, d2 / (0.68 * A.z), w);
        open = SmoothMax(open, open2, 0.12 * wide);
    }
    return open;
}

// TubeR with the side branches (BRANCHES): how far out a point is, in the width of whatever it is in, and how much room is left
// round it, in radii. side: how much it is in a side branch rather than in the tunnel, and deep how far into that, past the wall,
// 0..1, for its light. seam also says where a branch's mouth meets the wall: its lip. Without the web it is TubeR exactly.
float TubeWeb(float3 p, WormholeLook look, Route route, float backZ, float frontZ, out float2 q, out float seam, out float open, out float side, out float deep)
{
    float2 q0;
    float R = TubeR(p, look, route, backZ, frontZ, q, seam, q0);
    open = TUNNEL_WALL - R;
    side = 0.0; deep = 0.0;
    if (BRANCHES <= 0.0 || route.sides == 0 || R < 0.55) return R;   // (the middle is the tunnel's own)
    float width = 1.0, own = open;
    for (int k = 0; k < SIDES; k++)
    {
        if (k >= route.sides) break;
        float2 qb;
        float ob = SideOpen(p, q0, route.sideA[k], route.sideB[k], qb);
        if (ob < -0.5) continue;
        float w = smoothstep(-0.12, 0.12, ob - open), lipWidth = 0.09 * route.sideA[k].z;
        seam = max(seam, exp(-(ob - own) * (ob - own) / (lipWidth * lipWidth)) * smoothstep(0.45, 0.0, own));
        open = SmoothMax(open, ob, 0.30 * route.sideA[k].z);   // its edge rounded into the wall
        q = lerp(q, qb, w);
        width = lerp(width, route.sideA[k].z, w);
        side = max(side, w);
        deep = max(deep, w * smoothstep(TUNNEL_WALL, TUNNEL_WALL + 1.0, R) * smoothstep(3.0, 24.0, p.z - route.sideA[k].x));
    }
    return TUNNEL_WALL - open / width;
}

// How far a point is from the bridge in its stretch (never more than it really is). Struts drawn out of the walls: broad and
// webbed where they leave them, thin in the middle, leaning a little along the tunnel.
float Bridges(float3 p, WormholeLook look, Route route)
{
    float along1 = p.z + look.path;
    int i = int(floor(along1 / STRETCH));
    bool crossed;
    float3 bar = BridgeIn(i, look, crossed);
    if (bar.z == 0.0) return 4.0;
    float dz = along1 - (float(i) + 0.5) * STRETCH;
    bool second = crossed && dz > 2.1;
    if (second) dz -= 4.2;
    if (abs(dz) > 3.4) return abs(dz) - 2.2;
    float2 q = p.xy - OurWay(p.z, route, look);
    float2 across = second ? Turn(bar.xy, 0.52) : bar.xy;
    float along = dot(q, across), up = dot(q, float2(-across.y, across.x));
    float out1 = min(abs(along) / TUNNEL_WALL, 1.15);
    up += bar.z * (0.32 - 0.20 * out1 * out1);                              // it bows away from the ship
    dz += (second ? -0.40 : 0.45) * along;
    float thick = 0.115 + 0.46 * out1 * out1 * out1 * out1;
    return (length(float2(up, dz * 0.62)) - thick) * 0.80;
}

// The sky seen through the wall at a spot: u which way round, z how far along (both measured as if the tunnel were straight,
// so the sky bends with it), flow the same z carried along with the clouds.
// A sky has no distance, so it can't go past of itself. Instead it is drawn outwards from the way ahead, over the sides and
// in behind, evenly, the way things pass when you move; as one picture has been pulled far enough a fresh one has faded in
// under it, so it never ends. Squeezing it evenly in every direction keeps stars stars, not smears.
float3 WarpedSky(float2 u, float z, float flow, float t, float lean, WormholeLook look)
{
    // Space itself is uneven here: long smooth swells wind down the tunnel with rings of it between them, and the sky sways,
    // stretches and bunches as they pass. Smooth, so a star is carried about whole and never torn.
    float around = atan2(u.y, u.x);
    float s1 = sin(flow * 0.31 + around + look.time * 0.11), c2 = cos(flow * 0.47 - 2.0 * around + 1.3);
    float s3 = sin(flow * 0.73 + 3.0 * around + 0.6 - look.time * 0.17), ring = sin(flow * 1.15 + 1.2 * s1 + 0.8 * c2);
    float ahead = log(max(length(float2(1.0, z / TUNNEL_WALL)) - z / TUNNEL_WALL, 1e-4));  // ln tan(half the angle off the way ahead)
    ahead += 0.17 * s1 + 0.12 * c2 + 0.055 * s3 + 0.060 * ring + 0.10 * lean;
    float round1 = around + 0.20 * c2 + 0.14 * s1 - 0.060 * s3;

    float3 sky = float3(0.0, 0.0, 0.0);
    for (int k = 0; k < 2; k++)
    {
        float phase = look.time / SKY_PERIOD + 0.5 * float(k);
        float turn = floor(phase), part = phase - turn;
        float pulled = (part - 0.5) * SKY_PERIOD * SKY_RATE;
        float a = ahead - pulled;
        float spin = round1 + 0.34 * a + turn * 2.4 + float(k) * 1.1;             // wound into a slow spiral
        float seen = sin(2.0 * atan(exp(clamp(ahead, -9.0, 9.0))));
        // A little drawn out along the way it moves, as the eye would see it.
        float3 sum = float3(0.0, 0.0, 0.0);
        for (int i = 0; i < 5; i++)
        {
            float off = 2.0 * atan(exp(clamp(a + (float(i) - 2.0) * 0.0019, -9.0, 9.0)));
            float s = sin(off);
            float lod = clamp(1.75 + log2(max(s, 1e-3) / max(seen, 1e-3)), 0.0, 8.0);
            sum += SkyAlong(float3(cos(spin) * s, sin(spin) * s, cos(off)), lod) * (i == 2 ? 0.36 : 0.16);
        }
        sky += sum * (1.0 - abs(part * 2.0 - 1.0));
    }
    // Racing through it: what is ahead is brighter and bluer, what falls behind redder and dimmer.
    float to = clamp(-ahead * 0.5, -1.0, 1.0);
    return sky * lerp(float3(1.0, 1.0, 1.0), to > 0.0 ? float3(0.95, 1.12, 1.40) : float3(1.10, 0.86, 0.74), abs(to)) * (1.0 + 0.35 * to);
}

// A few stars caught in the outermost layer, drawn out by the speed: thin and faint, along lanes that wind with the clouds.
float3 WallStars(float2 u, float flow, float t)
{
    const float lanes = 110.0;
    float a = (atan2(u.y, u.x) / TAU + 0.5) * lanes;
    float lane = floor(a);
    float along = flow * 0.12 + Hash(float2(lane, 1.3)) * 31.0;
    float2 cell = float2(lane, floor(along));
    float pick = Hash(cell);
    if (pick < 0.80) return float3(0.0, 0.0, 0.0);
    float f = frac(along) - 0.06;
    float size = (pick - 0.80) / 0.20;
    float len = lerp(0.06, 0.40, size * Hash(cell + 5.1));
    float tail = smoothstep(0.0, 0.012, f) * pow(saturate(1.0 - f / len), 2.2);
    // Across: never thinner than a pixel; what would be is dimmed instead, so far streaks don't shimmer.
    float off = (frac(a) - 0.5 - (Hash(cell + 2.9) - 0.5) * 0.6) * TAU * TUNNEL_WALL / lanes;
    float wide = 0.0020 + 0.0016 * size, seen = max(wide, t * 0.0011);
    return lerp(float3(0.55, 0.75, 1.0), float3(0.95, 0.97, 1.0), Hash(cell + 8.3)) * tail * exp(-off * off / (seen * seen)) * wide / seen * (0.25 + 1.5 * size * size);
}

// ===== Citizen: a tunnel of its own design (TunnelStyle) =====
// A massive space to fly through, after the operator's reference picture: a chain of great chambers joined by necks, their walls
// a warped sponge of round windows into further voids, lit from within; mega bridges, pills, rolled lips, the sky as the stuff of
// the walls, wind clouds, and thin far lightning (striking the ship only in the dark passage). Built on the offline bench (Dec 2026).
// room > 0 is open space, in real radii (1 = the mouth's radius; a ship is some 0.8 across). Everything hangs on the trip
// coordinate w = p.z + look.path and on the way (OurWay), so every passenger sees the same world and nothing pops.
// The sponge behind each chamber's wall is a foam of two Schwarz P lattices (round voids joined by narrow necks), turned against
// each other: cut by the chamber's wall its voids are round windows into bowls, each narrowing to a throat into the next void.
// Besides CloudNoise and SkyAlong it asks its host for  float3 FarSkyLight(float3 way, float3 dx, float3 dy)  (the game's skybox, sampled as
// finely as dx, dy say) and for ddx/ddy; a host that defines HOST_RAY_DERIVS hands it the ray's own (RayDX, RayDY), taken before anything
// branches.
#define CB_L       30.0    // one chamber per STRETCH: necks at w = i * CB_L
#define CB_CORR    2.4     // the clear way round our path (and the other one at a fork), carved last
#define CB_REACH   100.0   // how far a line of sight is followed
#define CB_STEPS   160
#define CB_OFADE   90.0    // the branch not taken at a fork: how far past the fork its chain of chambers starts to close (fixed on the trip)
#define CB_OEND    130.0   // and where it has closed
#define CB_PERIOD  8.5     // the gyroid sponge (CB_LAT 0)
#define CB_FINE    3.8     // the fine lattice near the wall: bubbles and pinholes
#ifndef CB_SHELL
#define CB_SHELL   5.5     // how deep the sponge reaches behind a chamber's wall: closed beyond, so never endless lace
#endif
#ifndef CB_LAT
#define CB_LAT 1           // 0: the gyroid sponge; 1: the P foam
#endif
#ifndef CB_PA
#define CB_PA 6.2          // the big voids' lattice (voids some 4.5 u across)
#endif
#ifndef CB_PB
#define CB_PB 4.4          // the second lattice, turned (voids some 3 u across)
#endif
#ifndef CB_PISO
#define CB_PISO 0.45       // the foam's level at the wall (its necks open below 1)
#endif
#ifndef CB_BISO
#define CB_BISO 0.25       // the second lattice's level above the first's (smaller voids)
#endif
#ifndef CB_PK
#define CB_PK 0.45         // how softly the two lattices' voids merge (pills where they overlap)
#endif
#ifndef CB_PRISE
#define CB_PRISE 0.25       // the foam's level rises with depth at this share of the sponge's rate (bowls close behind)
#endif
#ifndef CB_NECKCLOSE
#define CB_NECKCLOSE 0.35  // how much the lattice closes on the end wall right round a neck
#endif
#ifndef CB_ISO0
#define CB_ISO0 0.28       // the gyroid's level at the wall (the foam's level drifts with it, doubled)
#endif
#ifndef CB_K
#define CB_K 1.1           // how far round the chamber wall rolls into a window (lip radius)
#endif
#ifndef CB_FISO
#define CB_FISO 1.6        // the fine lattice's level above the big one's: a few bubbles, not lace
#endif
#ifndef CB_PG
#define CB_PG 12.0         // the giants' lattice: one great egg or pill in so many of its cells
#endif
#ifndef CB_GIANT
#define CB_GIANT 0.55      // the share of its cells holding one (+0.03 a density step)
#endif
#ifndef CB_SKIN
#define CB_SKIN 0.4       // how far the sponge closes just behind the chamber's wall (a continuous skin, real windows)
#endif
#ifndef CB_GHOST
#define CB_GHOST 0.42      // the share of chambers with a further cavern beside them (+0.04 a density step)
#endif
#ifndef CB_RING
#define CB_RING 0.6       // how much the end wall closes round each neck (its rolled lip ring)
#endif
#ifndef CB_RINGW
#define CB_RINGW 1.2       // and how wide that ring is beyond the neck's radius
#endif
#ifndef CB_STEPK
#define CB_STEPK 0.7       // the march's step, as a share of the room (the warps and noise bend the field a little)
#endif
#ifndef CB_OL
#define CB_OL 0.6          // the chance of a second exit (O_L) beside a neck (+0.06 a density step)
#endif
#ifndef CB_SKIND
#define CB_SKIND 1.6       // how deep that skin reaches
#endif
#ifndef CB_MEGA
#define CB_MEGA 0.12       // the share of chambers with a mega bridge (+0.07 a density step)
#endif
#ifndef CB_WANDER
#define CB_WANDER 0.14     // how much the sponge's openness wanders over the walls (broad bands, giants)
#endif
#ifndef CB_OMEGA
#define CB_OMEGA 1.8        // how much further than the safe share of the room a step may go while the room falls slowly (over-relaxation)
#endif
#ifndef CB_RELAX
#define CB_RELAX 0.01      // how much coarser a hit a ray takes per step it has taken (grazing rays)
#endif
#ifndef CB_SHA
#define CB_SHA 0.06       // the share of the big voids' necks holding a lamp (+0.03 a density step)
#endif
#ifndef CB_SHB
#define CB_SHB 0.40       // and of the smaller voids' (+0.06 a density step)
#endif
#ifndef CB_FILL
#define CB_FILL 0.9        // a lamp's soft fill of its bowl
#endif
#ifndef CB_SILK
#define CB_SILK 0.6        // how much brighter the silk's fibres are than the membrane they lie in
#endif
#ifndef CB_NECKL
#define CB_NECKL 0.2      // how much of the necks' light pours onto the walls round them
#endif
#ifndef CB_FALL
#define CB_FALL 0.9        // how fast a lamp's hot light falls off (per unit)
#endif
#ifndef CB_LOFF
#define CB_LOFF 0.10       // how far into one of its two voids a lamp stands from their neck (in cells)
#endif
#ifndef CB_SPILL
#define CB_SPILL 0.5      // how much of the heart's light spills out of its neck onto the end wall round it
#endif
#ifndef CB_OLZ
#define CB_OLZ 10.0        // how far along the way the second exit's egg reaches (it must open into both chambers)
#endif
#ifndef CB_SKINE
#define CB_SKINE 0.10      // the skin: how brightly the sky glows in the walls, as if they were made of space (x the membrane's colour)
#endif
#ifndef CB_SKINL
#define CB_SKINL 0.20      // and how much brighter where light falls on it (x the light there)
#endif
#ifndef CB_SKIN0
#define CB_SKIN0 0.90      // the skin's black: the share of the sky's mean below which it shows nothing
#endif
#ifndef CB_SKINC
#define CB_SKINC 2.2       // and its contrast above that
#endif
#ifndef CB_STARR
#define CB_STARR 0.10      // the skin's stars: how far their sky turns a unit along the wall (the sky laid larger, its stars small points)
#endif
#ifndef CB_STAR0
#define CB_STAR0 1.0       // the stars' share: only what stands this far above the sky round them (its stars)
#endif
#ifndef CB_STARK
#define CB_STARK 0.18      // and how brightly they shine in the wall (few and small: a faint point each)
#endif
#ifndef CB_SKINM
#define CB_SKINM 0.80      // and how much it shades the light the walls take (its clouds and voids in the lit membrane)
#endif
#ifndef CB_SKINF
#define CB_SKINF 0.30      // the size of the currents it is carried by (per unit: some 8 units across, drawn out along the chamber)
#endif
#ifndef CB_SKINN
#define CB_SKINN 0.3       // how much the skin turns with the wall (its normal) besides being carried by the currents
#endif
#ifndef CB_SKINW
#define CB_SKINW 0.5       // how strongly the skin's clouds are drawn along the silk's fibres (round the windows, along the stems)
#endif
#ifndef CB_SKINV
#define CB_SKINV 0.9       // and how fast they run along the chamber (units a second, on Citizen's clock)
#endif
#ifndef CB_GLOSS
#define CB_GLOSS 0.10      // the sky reflected in the walls, glassy at a slant (x Fresnel)
#endif
#ifndef CB_LIVE
#define CB_LIVE 1.0        // how much the structure moves of itself (0: still, as before; CbLive and its kin)
#endif
#ifndef CB_OLCLOSE
#define CB_OLCLOSE 1.4     // how firmly the sponge closes round the second exit (its walls a clean membrane)
#endif
#ifndef CB_FLOOR
#define CB_FLOOR 0.015     // the membrane's floor (never black)
#endif
#ifndef CB_AMB
#define CB_AMB 0.024       // and the ambient light it takes from the glowing space round it
#endif
#ifndef CB_DEBUG
#define CB_DEBUG 0         // 1: numbers for the probe (t, steps, incidence); 2: false-colour depth; 3: clay (shapes); 4: hearts
#endif
#ifndef CB_KW
#define CB_KW 90.0         // a well's lamp: its light on the walls round it (x the light colour, / distance squared)
#endif
#ifndef CB_WINDX
#define CB_WINDX 1.3         // (debug: how strong the wind clouds are)
#endif
#ifndef CB_KCORE
#define CB_KCORE 40.0      // and its core seen directly
#endif

// 0..1 from integer cells: bit-exact on every GPU, so all aboard see the same world.
float CbHash(int a, int b, int c, int slot)
{
    uint h = uint(a) * 73856093u ^ uint(b) * 19349663u ^ uint(c) * 83492791u ^ uint(slot) * 2654435761u;
    h = (h ^ (h >> 16u)) * 2246822519u;
    h = (h ^ (h >> 13u)) * 3266489917u;
    h = h ^ (h >> 16u);
    return float(h >> 8u) / 16777216.0;
}

// Smooth value noise (0..1) from the same integer hash, its lattice points at the integers (so on a P lattice's voids, one value
// per void): no texel grain, so fine detail never sparkles when seen small.
float CbVNoiseS(float3 p, int slot)
{
    float3 i = floor(p), f = p - i;
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    int x = int(i.x), y = int(i.y), z = int(i.z);
    float a = lerp(lerp(CbHash(x, y, z, slot), CbHash(x + 1, y, z, slot), f.x), lerp(CbHash(x, y + 1, z, slot), CbHash(x + 1, y + 1, z, slot), f.x), f.y);
    float b = lerp(lerp(CbHash(x, y, z + 1, slot), CbHash(x + 1, y, z + 1, slot), f.x), lerp(CbHash(x, y + 1, z + 1, slot), CbHash(x + 1, y + 1, z + 1, slot), f.x), f.y);
    return lerp(a, b, f.z);
}
float CbVNoise(float3 p) { return CbVNoiseS(p, 7); }
// Three such noises at once (0..1 each), from one hash per lattice point (its bits in three tens): for the currents in the skin.
float3 CbHash3(int a, int b, int c, int slot)
{
    uint h = uint(a) * 73856093u ^ uint(b) * 19349663u ^ uint(c) * 83492791u ^ uint(slot) * 2654435761u;
    h = (h ^ (h >> 16u)) * 2246822519u;
    h = (h ^ (h >> 13u)) * 3266489917u;
    h = h ^ (h >> 16u);
    return float3(float(h & 1023u), float((h >> 10u) & 1023u), float((h >> 20u) & 1023u)) / 1023.0;
}
float3 CbVNoise3(float3 p, int slot)
{
    float3 i = floor(p), f = p - i;
    f = f * f * f * (f * (f * 6.0 - 15.0) + 10.0);
    int x = int(i.x), y = int(i.y), z = int(i.z);
    float3 a = lerp(lerp(CbHash3(x, y, z, slot), CbHash3(x + 1, y, z, slot), f.x), lerp(CbHash3(x, y + 1, z, slot), CbHash3(x + 1, y + 1, z, slot), f.x), f.y);
    float3 b = lerp(lerp(CbHash3(x, y, z + 1, slot), CbHash3(x + 1, y, z + 1, slot), f.x), lerp(CbHash3(x, y + 1, z + 1, slot), CbHash3(x + 1, y + 1, z + 1, slot), f.x), f.y);
    return lerp(a, b, f.z);
}

// ---- The skin: the sky as the stuff of the megastructure ----
// The way out of the wall its sky is read along: a flow of slow currents through the structure (a field of smooth noise drawn out along
// the chamber and drifting along it, bent by a finer one that swirls, both on Citizen's clock), turned a little with the wall (its normal;
// and bend: a turn across the silk's fibres, so the clouds stream along them, wrapping each window and running along the stems): the sky
// folded small into swirls. qm: where the point is in the structure (CbLive). Returns 1 / the length before it was made a direction (where
// that is short, the way turns fast: a wider footprint).
float CbSkinWay(float3 qm, float3 n, float3 bend, float tc, out float3 vs)
{
    float3 s = float3(qm.xy * CB_SKINF, (qm.z - tc * CB_SKINV) * CB_SKINF * 0.4);
    float3 w1 = CbVNoise3(s, 41) - 0.5;
    float a = tc * 0.21;
    float3 wf = CbVNoise3(s * 2.3 + w1 * 1.6 + float3(0.9 * cos(a), 0.9 * sin(a), -tc * 0.05), 42) - 0.5;
    float3 v = n * CB_SKINN + w1 * 2.0 + wf * 0.7 + bend;
    float l2 = max(dot(v, v), 0.04), w = 1.0 / sqrt(l2);
    vs = v * w;
    return w;
}
// A sky of its own, for a world that hides the game's: nebulae and a few stars, in the skin's measure (1: as bright as the sky on the
// whole). fp: how far the way turns across a pixel (the stars widen and dim with it, keeping their light, as a mip would).
float CbOwnStars(float3 v, float fp)
{
    float3 g = v * 70.0, cell = floor(g), o = g - cell - 0.5;
    o -= v * dot(o, v);
    float h = CbHash(int(cell.x), int(cell.y), int(cell.z), 77);
    float s2 = 0.009, f2 = fp * fp * 1225.0;
    return h > 0.986 ? 22.0 * (0.4 + 0.6 * (h - 0.986) / 0.014) * exp(-0.5 * dot(o, o) / (s2 + f2)) * s2 / (s2 + f2) : 0.0;
}
float CbSpaceOwn(float3 v, float fp)
{
    float n1 = Cloud(v * 0.9 + float3(0.31, 0.12, 0.74)), n2 = Cloud(v * 2.4 + float3(0.63, 0.27, 0.41));
    return 0.30 + 2.4 * n1 * n1 * (0.5 + n2) + CbOwnStars(v, fp);
}
// The sky's light along v, relative to the sky's own mean (inv: 1 / that mean). dx, dy: how far v turns across a pixel, so the game reads
// its skybox as finely as that (no star sparkles or crawls).
float CbSkyRel(float3 v, float3 dx, float3 dy, float inv) { return dot(FarSkyLight(v, dx, dy), float3(0.25, 0.45, 0.30)) * inv; }
// What stands out of the sky round v (its stars, not the broad glow round them); the skin's own stars where the world hides its sky.
float CbStarRel(float3 v, float3 dx, float3 dy, float inv)
{
    float r;
    if (inv > 0.0) r = CbSkyRel(v, dx, dy, inv) - 1.1 * CbSkyRel(v, float3(0.05, 0.05, 0.05), float3(0.05, -0.05, 0.0), inv);
    else r = CbOwnStars(v, max(length(dx), length(dy)));
    return r;
}
// The skin's stars: the sky laid on the walls as on three sheets across the structure's three axes (each wall reads the sheets it faces,
// weighed by how squarely), each sheet's sky turning CB_STARR radians a unit along it, the same every way, so its stars stay round; carried
// along the chamber by the current (and turning slowly on the end walls). Only what stands out of the sky round it (stars, not the broad
// glow the clouds have already), in the skin's measure. fw: the wall's length a pixel's ray spans there (per radian of the ray).
float CbSkinStars(float3 qm, float3 n, float tc, float3 rdx, float3 rdy, float fw, float inv, float dither)
{
    float k = CB_STARR, z = (qm.z - tc * CB_SKINV) * k;
    float3 wn = n * n;
    wn *= wn;
    wn /= wn.x + wn.y + wn.z;
    float3 dx = rdx * (fw * k), dy = rdy * (fw * k);
    float a = qm.x * k, b = qm.y * k, st = 0.0;
    for (int pl = 0; pl < 3 - int(dither * 0.5); pl++)   // (one sheet at a time, a loop kept a loop: few registers)
    {
        float wp = pl == 0 ? wn.x : (pl == 1 ? wn.y : wn.z);
        if (wp <= 0.02) continue;
        float2 tw = Turn(float2(a, b), tc * 0.05);
        float3 v = pl == 0 ? float3(sin(b), cos(b) * cos(z), cos(b) * sin(z))
                 : (pl == 1 ? float3(cos(a) * sin(z + 2.1), sin(a), cos(a) * cos(z + 2.1)) : normalize(float3(0.6 + tw.x, -0.5 + tw.y, 0.62)));
        st += wp * CbStarRel(v, dx, dy, inv);
    }
    return st;
}

float CbNeckR(int j, int seed) { return 2.6 + 0.6 * CbHash(j, seed, 1, 11); }
float CbRise(int j, int seed) { return 0.15 + 0.09 * CbHash(j, seed, 1, 12); }   // each end wall's share of a chamber's length
// How an end wall leans, as a gradient across the way: 10-25 degrees, a different way at each neck (so necks never line up).
float2 CbTilt(int j, int seed)
{
    float a = TAU * CbHash(j, seed, 1, 13), s = tan(0.17 + 0.27 * CbHash(j, seed, 1, 14));
    return float2(cos(a), sin(a)) * s;
}
// The trip coordinate, tilted across the way so end walls lean (the necks themselves stay on the path).
float CbTilted(float3 q, int seed)
{
    float u0 = q.z / CB_L, f0 = frac(u0);
    int i0 = int(floor(u0));
    return q.z + dot(q.xy, lerp(CbTilt(i0, seed), CbTilt(i0 + 1, seed), smoothstep(0.0, 1.0, f0)));
}
// A chamber's profile at (tilted) trip position w: its wall's radius before the wobble, dR/dw, how far its middle stands off the
// way (never at the necks) and how far from a neck it is (bulge: 0 at the necks, 1 mid-chamber).
float CbProfile(float w, int seed, out float slope, out float2 centre, out float bulge)
{
    float u = w / CB_L, f = frac(u);
    int i = int(floor(u));
    float rc = 6.5 + 1.5 * CbHash(i, seed, 2, 21);
    float rnA = CbNeckR(i, seed), rnB = CbNeckR(i + 1, seed);
    float ra = CbRise(i, seed), rb = CbRise(i + 1, seed);
    float xa = saturate(f / ra), xb = saturate((1.0 - f) / rb);
    float R = rc - (rc - rnA) * (0.5 + 0.5 * cos(3.14159 * xa)) - (rc - rnB) * (0.5 + 0.5 * cos(3.14159 * xb));
    slope = ((rc - rnA) * (f < ra ? 1.5708 / ra * sin(3.14159 * xa) : 0.0)
           - (rc - rnB) * (f > 1.0 - rb ? 1.5708 / rb * sin(3.14159 * xb) : 0.0)) / CB_L;
    bulge = sin(3.14159 * f); bulge *= bulge;
    float a0 = TAU * CbHash(i, seed, 2, 22);
    centre = float2(cos(a0), sin(a0)) * (1.0 + 2.0 * CbHash(i, seed, 2, 24)) * bulge;
    return R;
}
// Forks stand at stretches 2 + 6n (PlanRoute). Whether a slot is next to one is fixed by the trip alone, so nothing by a fork ever comes or
// goes as the route turns from one fork to the next. A neck is by one when both slots it joins are (the two in the fork's own stretch).
int CbForkOf(int s) { return 2 + 6 * int(floor((float(s) - 2.0) / 6.0 + 0.5)); }
bool CbForkNear(int s, WormholeLook look)
{
    int f = CbForkOf(s);
    return look.path >= 0.0 && f > 0 && float(f) < look.cells && abs(s - f) <= 1;
}
bool CbNeckNearFork(int j, WormholeLook look) { return CbForkNear(j - 1, look) && CbForkNear(j, look); }
// The route knows only the nearest fork and turns to the next halfway between them, so the way (and the branch not taken) beyond the next fork
// or behind the last would change in a frame. So the chain is drawn with one more fork than the route has: the one behind while the route's
// own is still near, the one ahead after that (whichever is not drawn is out of sight). A fork as Route has it: (forkZ, forkWay, turn), set
// up as PlanRoute sets up its own, and its terms of the ways as OurWay and OtherWay have them (keep all three in step).
float4 CbFork(int f, WormholeLook look)
{
    if (look.path < 0.0 || f <= 0 || float(f) >= look.cells) return float4(1e5, 0.0, 1.0, 0.0);
    int seed = int(look.routeSeed + 0.5);
    float side = KnotHash(seed, f, 201) < 0.5 ? -1.0 : 1.0;
    float angle = 3.14159 + side * (0.25 + 0.75 * KnotHash(seed, f, 202)), turn = 0.0;
    if (BRANCHES > 0.0 && look.flies < 0.5 && float(f + TURN_CLEAR) <= look.cells)
    {
        turn = TURN_SWING * saturate(BRANCHES);
        angle = side * (1.5708 + (KnotHash(seed, f, 204) - 0.5) * 1.1);
    }
    return float4((float(f) + 0.5) * STRETCH - look.path, sin(angle), cos(angle), turn);
}
float4 CbOtherFork(WormholeLook look)
{
    int f = 2 + 6 * int(floor((look.path / STRETCH - 2.5) / 6.0 + 0.5));   // (the route's own, as PlanRoute picks it)
    return CbFork((float(f) + 0.5) * STRETCH - look.path > -60.0 ? f - 6 : f + 6, look);
}
// How far a fork has swung our way aside at z (OurWay's own term), and where the other way's middle is off ours at x past it (fixed on the trip).
float2 CbSwing(float z, float4 F, WormholeLook look)
{
    if (F.x > 9e4 || look.flies > 0.5) return float2(0.0, 0.0);
    return F.yz * (F.w > 0.0 ? F.w * (Swung(z - F.x) - Swung(-F.x)) : 1.5 * (Parted(z - F.x) - Parted(-F.x)));
}
// OurWay with the route's own fork as a float4 (forkZ, forkWay, turn), the same sums in the same order (keep in step with OurWay): so the
// per-step room asks no Route of its own.
float2 CbOurWay(float z, float4 F, WormholeLook look)
{
    float2 at = Axis(z, look);
    if (F.x < 9e4 && look.flies < 0.5)
    {
        if (F.w > 0.0) at += F.yz * F.w * (Swung(z - F.x) - Swung(-F.x));
        else at += F.yz * 1.5 * (Parted(z - F.x) - Parted(-F.x));
    }
    return at;
}
float2 CbApart(float x, float4 F) { return -F.yz * (F.w > 0.0 ? F.w * Swung(x) + 1.2 * Parted(x) + 0.06 * max(x, 0.0) : 3.8 * Parted(x) + 0.10 * max(x, 0.0)); }
// The way the chain is drawn round: the route's, with the other fork's swing (none of it near the eye).
float2 CbWay(float z, float4 F0, float4 fo, WormholeLook look) { return CbOurWay(z, F0, look) + CbSwing(z, fo, look); }
// Citizen's clock: the trip's own (how far along, at the walls' speed), the same for everyone aboard and never starting over in a trip (the
// engine's time is each player's own and wraps every hour); the engine's where no trip is told. (+40 s: as the bench's clock, where the look was
// judged.)
float CbClock(WormholeLook look) { return look.path >= 0.0 ? look.path / TUNNEL_FLOW + 40.0 : look.time; }
// How much of a light at z (from the eye) is left near the tunnel's ends: none past an end, nor in the last chamber before it, where the chain
// gives way to Classic's tube (so nothing burns in an opening). Taken in as an end comes into view, so no light changes in a frame then.
float CbEndFade(float z, float backZ, float frontZ)
{
    return lerp(1.0, smoothstep(12.0, 26.0, frontZ - z), 1.0 - smoothstep(90.0, 102.0, frontZ))
         * lerp(1.0, smoothstep(12.0, 26.0, z - backZ), smoothstep(-102.0, -90.0, backZ));
}
// The second exit (O_L) beside neck j, if it has one: its middle (off the way) and radius.
bool CbOL(int j, int seed, out float2 off, out float r2)
{
    float rn = CbNeckR(j, seed);
    r2 = rn * (0.70 + 0.10 * CbHash(j, seed, 3, 42));
    float a2 = -1.5708 + 2.4 * (CbHash(j, seed, 3, 43) - 0.5);
    off = float2(cos(a2), sin(a2)) * (rn + r2 + 1.15 + 0.15 * CbHash(j, seed, 3, 44));
    return CbHash(j, seed, 3, 41) < CB_OL + 0.06 * BRANCHES;
}
// The chamber chain round a way. q: off the way (xy) and along the trip (z); grow: its size (0..1, for a chain that fades in, so its
// room stays a true distance as it grows). Returns the room (> 0 inside), distance-like.
float CbMacro(float3 q, int seed, float time, float grow, bool exits, WormholeLook look, out float lobeW, out float w)
{
    lobeW = 0.0;
    w = CbTilted(q, seed);
    float slope, bulge;
    float2 centre;
    float R = CbProfile(w, seed, slope, centre, bulge);
    int i = int(floor(w / CB_L));
    float a1 = TAU * CbHash(i, seed, 2, 23), sq = 1.0 + 0.30 * (CbHash(i, seed, 2, 25) - 0.5) * bulge;
    float2 xy = q.xy - centre * grow, ax = float2(cos(a1), sin(a1));
    float2 l = float2(dot(xy, ax) / sq, dot(xy, float2(-ax.y, ax.x)) * sq);
    // (the wobble round the wall, sin(2a + p1) and sin(3a - p2) for a the angle of l, worked out from l's direction itself: no atan2)
    // (and it lives: the two lobes turn slowly round the chamber one way and the three the other, and a swell runs along it, so its walls
    // heave in slow waves as if it breathed (periods of 13-25 s, some 0.3-0.5 u); none of that at the necks, which only pulse a little)
    float rl = length(l), p1 = 0.21 * w + time * (0.01 - 0.25 * CB_LIVE), p2 = 0.37 * w + time * 0.35 * CB_LIVE;
    float2 cs = rl > 0.0 ? l / rl : float2(1.0, 0.0);
    float c2 = cs.x * cs.x - cs.y * cs.y, s2 = 2.0 * cs.x * cs.y, c3 = cs.x * (c2 - 2.0 * cs.y * cs.y), s3 = cs.y * (2.0 * cs.x * cs.x + c2);
    R *= 1.0 + (0.06 * (s2 * cos(p1) + c2 * sin(p1)) + 0.035 * (s3 * cos(p2) - c3 * sin(p2)) + CB_LIVE * 0.04 * sin(0.21 * w - time * 0.47)) * smoothstep(0.0, 0.25, bulge);
    R += CB_LIVE * 0.07 * sin(time * 0.6 + floor(w / CB_L + 0.5) * 2.3) * (1.0 - smoothstep(0.0, 0.3, bulge));
    float room = (R * grow - rl) / sqrt(1.0 + slope * slope * grow * grow);
    // A second exit beside the neck in so many end walls (O_L): an egg through the (tilted) end wall, 0.7-0.8 of the neck's size, below
    // or beside it, a rounded beam of membrane about 1 u thick between the two; long enough to open into both chambers' domes, its
    // round ends lost in their open space (two necks in one end wall, never a pipe).
    // (Whether a neck has one is the neck's own, none by a fork, so the egg is always whole; and it is let go before the next neck is the
    // nearer, at mid-chamber, where its far field still lies deep in the wall.)
    int jn = int(floor(w / CB_L + 0.5));
    float2 off;
    float r2;
    if (exits && !CbNeckNearFork(jn, look) && CbOL(jn, seed, off, r2))
    {
        float3 v = float3(q.xy - off, w - float(jn) * CB_L);
        float3 er = float3(r2 + 0.2, r2 + 0.2, CB_OLZ);
        float k0 = length(v / er), k1 = length(v / (er * er));
        float egg = -0.88 * k0 * (k0 - 1.0) / max(k1, 1e-4);
        float fadeOL = 1.0 - smoothstep(11.0, 14.5, abs(v.z));
        lobeW = smoothstep(-2.5, 0.0, egg - room) * fadeOL;
        room = lerp(room, SmoothMax(room, egg, 0.35), fadeOL);
    }
    return room;
}

// A further cavern beside the chamber in about half the slots: a great egg 15-19 u off the way, so the wall between becomes sponge right
// through and the side windows look on into a space beyond. It ends 6.5 u short of its slot's ends, so only its own slot's is ever
// asked for (no seam). None near a fork. c: its middle (in q's frame); returns its room (> 0 inside).
float CbGhost(float3 q, int seed, bool forkNear, out float3 c)
{
    int i = int(floor(q.z / CB_L));
    c = float3(0.0, 0.0, -1e4);
    if (forkNear || CbHash(i, seed, 9, 91) > CB_GHOST + 0.04 * BRANCHES) return -1e3;
    float a = TAU * CbHash(i, seed, 9, 92), D = 15.0 + 4.0 * CbHash(i, seed, 9, 93);
    float2 dir = float2(cos(a), sin(a));
    c = float3(dir * D, (float(i) + 0.5 + 0.06 * (CbHash(i, seed, 9, 94) - 0.5)) * CB_L);
    float3 v = q - c;
    float3 l = float3(dot(v.xy, dir), dot(v.xy, float2(-dir.y, dir.x)), v.z);
    float3 r = float3(5.0 + 1.5 * CbHash(i, seed, 9, 95), 5.5 + 1.5 * CbHash(i, seed, 9, 96), 7.5);
    float k0 = length(l / r), k1 = length(l / (r * r));
    return -k0 * (k0 - 1.0) / max(k1, 1e-4);
}

// ---- The living space: the structure is never still ----
// Everything here moves on Citizen's clock (the trip's: all aboard see the same, nothing ever jumps), slowly (periods of 4-20 s), and
// never into the clear way. The sponge turns a little about the way and drifts to and fro along it, in slow waves running along the
// chamber (at the walls some half a unit, a third of that by the necks), so its windows slide over the chambers' walls; turning about the
// way, it never comes nearer to it (periods of 15-25 s). q as the sponge stands at time tc.
float3 CbLive(float3 q, float tc)
{
    float th = CB_LIVE * (0.05 * sin(tc * 0.28 + q.z * 0.045) + 0.03 * sin(tc * 0.43 - q.z * 0.07 + 1.3));
    float c = cos(th), s = sin(th);
    return float3(c * q.x - s * q.y, s * q.x + c * q.y, q.z + CB_LIVE * 0.4 * sin(tc * 0.36 + q.z * 0.05 + 0.7));
}
// The walls' own wobble, as a living thing's: soft swells of a tenth of a unit or so, in blobs some 6 units across that come and go
// over 4-7 s (its slope stays under 0.16, so the march's steps stay safe). Faded to nothing by the clear way where it is used.
float CbWobble(float3 q, float tc)
{
    return 0.055 * sin(dot(q, float3(0.90, 0.50, 0.30)) + tc * 1.10) * sin(dot(q, float3(-0.40, 0.80, 0.45)) - tc * 0.90)
         + 0.030 * sin(dot(q, float3(0.55, -0.60, 0.70)) + tc * 1.50 + 2.0);
}

// The sponge's domain, bent slowly (a*k ~ 0.3) and breathing with time; then a second, shorter bend of its own (a*k ~ 0.2), so the
// lattices' order is lost: openings, stems and bowls all lean and wander, as if a terrain generator had carved them. And it breathes:
// each part of it rocks to and fro by a few tenths of a unit (more far from the way), in waves of 16-24 s running through it (a*k under
// 0.06), so its openings drift and its stems lean as one watches.
float3 CbWarp(float3 q, float time)
{
    float3 w = q + sin(0.28 * float3(1.0, 0.81, 0.93) * q.yzx + 0.7 * sin(0.20 * float3(0.73, 0.67, 0.59) * q.zxy) + float3(1.3, 4.1, 2.2) + time * 0.01);
    w += 0.30 * sin(0.66 * float3(0.87, 1.0, 0.79) * w.zxy + 0.8 * sin(0.47 * float3(1.0, 0.83, 0.71) * w.yzx + 1.7) + float3(0.4, 2.9, 5.1) - time * 0.013);
    return w + CB_LIVE * (0.14 + 0.10 * smoothstep(5.0, 14.0, length(q.xy))) * sin(0.21 * float3(0.9, 1.1, 0.8) * w.zxy + time * float3(0.31, 0.40, 0.26) + float3(0.5, 2.1, 4.0));
}
// A solid gyroid, > 0 in its open labyrinth; distance-like (analytic gradient, clamped so saddles never give huge steps; isoGrad:
// how fast the level itself changes, so a level that rises with depth keeps the distance honest).
float CbGyroidG(float3 w, float period, float iso, float isoGrad)
{
    float K = TAU / period;
    float3 s = sin(K * w), c = cos(K * w);
    float f = dot(s, c.yzx) - iso;
    float3 g = c * c.yzx - s * s.zxy;
    return f / (K * max(length(g), 0.9) + isoGrad);
}
float CbGyroid(float3 w, float period, float iso) { return CbGyroidG(w, period, iso, 0.0); }
// A Schwarz P lattice, > 0 in its open side: round voids at the nodes (w = n * period) joined by narrow necks along the axes
// (iso 0.5-1.2; the necks pinch shut at 1). Distance-like as above.
float CbSchwarzG(float3 w, float period, float iso, float isoGrad)
{
    float K = TAU / period;
    float3 c = cos(K * w);
    float f = c.x + c.y + c.z - iso;
    return f / (K * max(length(sin(K * w)), 0.9) + isoGrad);
}
// The second lattice's frame: turned (an exact rotation) and shifted, so its voids never line up with the first's.
float3 CbFrameB(float3 w) { return float3(0.36 * w.x + 0.48 * w.y - 0.80 * w.z, -0.80 * w.x + 0.60 * w.y, 0.48 * w.x + 0.64 * w.y + 0.60 * w.z) + float3(1.7, 4.3, 2.9); }
// The giants' frame: another exact rotation (by 7ths), and its way back.
float3 CbFrameG(float3 w) { return float3(-3.0 * w.x - 2.0 * w.y + 6.0 * w.z, 6.0 * w.x - 3.0 * w.y + 2.0 * w.z, 2.0 * w.x + 6.0 * w.y + 3.0 * w.z) / 7.0 + float3(3.1, 0.7, 5.3); }
float3 CbFrameGBack(float3 v) { return float3(-3.0 * v.x + 6.0 * v.y + 2.0 * v.z, -2.0 * v.x - 3.0 * v.y + 6.0 * v.z, 6.0 * v.x + 2.0 * v.y + 3.0 * v.z) / 7.0; }
// How solid the sponge is at the wall: drifting along the way, more open the denser the web, breathing a little.
float CbIso(float w, float time) { return CB_ISO0 + 0.15 * sin(w * 0.047 + 1.3) - 0.06 * (BRANCHES - 2.5) + 0.03 * sin(time * 0.31 + w * 0.11); }
// And behind it: the level rises with depth, so each window is a trumpet, wide at the wall, narrowing to a throat and ending blind;
// where the rise is slow, a pocket opens on further. The mouths' size wanders over the wall too (giants and small ones, and broad
// bands where the wall closes). Returns the level; grad: a bound on how fast it changes.
float CbIsoAt(float3 q, float depth, float iso, out float grad)
{
    float wander = CB_WANDER * sin(0.19 * q.x + 0.23 * q.z + 1.1) * sin(0.21 * q.y - 0.17 * q.z + 0.4);
    float rise = 0.30 * (0.30 + 0.70 * smoothstep(-0.6, 0.6, sin(0.071 * q.z + 0.6 * sin(0.09 * q.x + 0.05 * q.y) + 2.0)));
    grad = rise + 0.09 + 0.06 * depth;
    return iso + wander + rise * depth;
}

float SmoothMin3(float a, float b, float k) { return -SmoothMax(-a, -b, k); }

// Giants and pills: on a coarse lattice turned against the others (cells CB_PG u), one cell in so many holds a great void: an egg, or a
// pill (two voids merged, the gap between them opened: a capsule from one centre to the other). Each stays a unit inside its cell, so
// only the cell a point is in need be asked (no seam). kind: 0 none, 1 egg, 2 pill; cg: its middle and lit (w: 1 lit) in the
// lattice's own frame (for its lamp); ax: its long axis (that frame).
float CbGiant(float3 wq, int seed, out float kind, out float4 cg, out float3 ax)
{
    float3 u = CbFrameG(wq) / CB_PG;
    float3 N = floor(u + 0.5), l = (u - N) * CB_PG;
    int x = int(N.x), y = int(N.y), z = int(N.z);
    float h0 = CbHash(x, y, z, 31 + seed);
    kind = 0.0; cg = float4(N * CB_PG, 0.0); ax = float3(0.0, 0.0, 1.0);
    float share = CB_GIANT + 0.03 * BRANCHES;
    if (h0 > share) return -9.0;
    float h1 = CbHash(x, y, z, 32 + seed), h2 = CbHash(x, y, z, 33 + seed), h3 = CbHash(x, y, z, 34 + seed), h4 = CbHash(x, y, z, 35 + seed);
    float3 jit = (float3(h1, h2, h3) - 0.5) * 0.6;
    ax = normalize(float3(CbHash(x, y, z, 36 + seed), CbHash(x, y, z, 37 + seed), CbHash(x, y, z, 38 + seed)) - 0.5 + 1e-3);
    bool pill = h0 < share * 0.5;
    float r = pill ? 1.6 + 0.5 * h4 : 2.2 + 0.7 * h4;
    float half1 = pill ? 1.0 + 0.8 * h1 : 0.45 * r * h2;
    float3 v = l - jit;
    float s = clamp(dot(v, ax), -half1, half1);
    kind = pill ? 2.0 : 1.0;
    cg = float4(N * CB_PG + jit, CbHash(x, y, z, 39 + seed) < (pill ? 0.30 : 0.22) + 0.02 * BRANCHES ? 1.0 : 0.0);
    return r - length(v - ax * s);
}

// The room round a point (> 0 open). info: x the chambers' own room (macro), y the sponge's (lat), z the lip (the blend of the two),
// w the field the fibres follow. All in real radii. fo: the fork before or after the route's own (CbOtherFork).
float CbRoom(float3 p, float4 F0, float4 fo, WormholeLook look, float backZ, float frontZ, out float4 info)
{
    int seed = int(look.routeSeed + 0.5) * 131 + 7;
    float tc = CbClock(look);
    float2 way = CbWay(p.z, F0, fo, look);
    // Towards the tunnel's ends the whole chain narrows, windows, necks, bridges and its clear way with them (its cross-section drawn in, never
    // below Classic's tube: so no neck is ever narrower than the way carved through it), so it is still itself as it meets Classic's throat;
    // only the last stretch gives way to the plain tube.
    float toEnd = min(p.z - backZ, frontZ - p.z), wallC = TUNNEL_WALL * Neck(toEnd);
    float kS = lerp(0.58, 1.0, smoothstep(14.0, 55.0, toEnd));
    float corr = lerp(wallC, max(CB_CORR * kS, wallC), smoothstep(5.0, 18.0, toEnd));
    float3 q = float3((p.xy - way) / kS, p.z + look.path);
    float rr = length(q.xy), rOther = 1e4, cutO = -1e4;
    bool forkNear = CbForkNear(int(floor(q.z / CB_L)), look);
    float lobeW, wt;
    float macro = CbMacro(q, seed, tc, 1.0, true, look, lobeW, wt);
    float3 gc;
    macro = SmoothMax(macro, CbGhost(q, seed, forkNear, gc), 1.5);
    // At a fork the other way has its own chain of chambers, melting into ours: one great chamber, then two necks. It grows in where the two
    // ways still run as one (its radius drawn up from nothing, so no seam and the distance stays true) and closes again well past the fork,
    // all of it fixed on the trip, for the fork before or after the route's own as well: nothing changes as the route turns to the next.
    float4 fs = F0;
    float xo = p.z - fs.x;
    if (!(xo > -15.0 && xo < CB_OEND)) { fs = fo; xo = p.z - fo.x; }
    if (xo > -15.0 && xo < CB_OEND)
    {
        float2 qo = (p.xy - way - CbApart(xo, fs)) / kS;   // (off the other way: ours, and what lies between)
        float keep = 1.0 - smoothstep(CB_OFADE, CB_OEND, xo);
        float grow = smoothstep(-15.0, -3.0, xo) * keep;
        float lw2, wo2, lo = 0.85 * max(length(qo) - 3.0 * grow, 0.0), rg = 8.76 * grow;
        // (only asked where it can change the room: its own is never more than this so far from its way)
        if ((lo <= rg ? rg - lo : (rg - lo) / 2.2) > macro - 1.0 + 12.0 * (1.0 - keep))
            macro = SmoothMax(macro, CbMacro(float3(qo, q.z), seed + 50, tc, grow, false, look, lw2, wo2) - 12.0 * (1.0 - keep), 1.0);
        // (its clear way closes with it)
        rOther = length(qo) + (CB_CORR + 2.0) * (1.0 - keep);
        cutO = (corr * keep - (1.0 - keep)) / kS - length(qo);
    }
    float room = macro, lat = 9.0, lip = 0.0;
    float3 qm = CbLive(q, tc);   // (the sponge as it stands now: it turns and drifts, CbLive)
#ifdef CB_NOSPONGE
    if (macro < -1e9)
#else
    if (macro < 3.0)
#endif
    {
        float3 wq = CbWarp(qm, tc);
        float iso = CbIso(qm.z, tc);
        float ig;
        float depth = max(-macro, 0.0);
        // The end wall right round each neck closes into a clean rolled ring 2-3 u wide (the heart's lip), the sponge resuming beyond;
        // and the sponge closes near the clear way, so the carve never slices its thin sheets into blades.
        int jn0 = int(floor(wt / CB_L + 0.5));
        float rn0 = CbNeckR(jn0, seed);
        float nearNeck = 1.0 - smoothstep(1.0, 4.5, abs(wt - float(jn0) * CB_L));
        float neckClose = CB_RING * nearNeck * smoothstep(rn0 - 1.2, rn0 + 1.0, rr) * (1.0 - smoothstep(rn0 + CB_RINGW, rn0 + CB_RINGW + 2.5, rr));
        float nearCorr = 1.0 - smoothstep(CB_CORR + 0.2, CB_CORR + 2.0, min(rr, rOther));
#ifdef CB_NOCORRC
        nearCorr = 0.0;
#endif
        float isoW = CbIsoAt(qm, 0.0, iso, ig);
        float riseR = (ig - 0.09) * CB_PRISE;
        // (its openings open and close: the level breathes in a slow wave running through the sponge, some 17 s round, so here a window
        // widens while there one narrows, and stems thin and thicken)
        isoW += CB_LIVE * 0.08 * sin(dot(qm, float3(0.13, 0.11, 0.07)) - tc * 0.37);
        // (a bound on how fast the level changes here: the rise, its breathing, and the ring and the clear way's closing where they act)
        ig = 2.0 * (riseR + 0.07) + 0.17 + 0.04 * CB_LIVE + 1.4 * sqrt(nearNeck) + 0.6 * nearCorr + 1.5 * CB_OLCLOSE * sqrt(lobeW);
        float isoF = CB_PISO + 2.0 * (isoW - CB_ISO0 + riseR * depth + neckClose + 0.35 * nearCorr + CB_OLCLOSE * lobeW);
        float a = CbSchwarzG(wq, CB_PA, isoF, ig);
        float b = CbSchwarzG(CbFrameB(wq), CB_PB, isoF + CB_BISO, ig);
        // Where an A and a B void overlap they merge (one long opening), except in patches where the pair stays split by a thin septum
        // (one may burn while the other is dark: the reference's yin-yang pairs). The septum is the sheet where the two fields are equal.
        float sm = CbVNoise(qm * 0.085 + 5.3);
        float sept = (abs(a - b) - lerp(-0.7, 0.10 + 0.22 * sm + CB_LIVE * 0.06 * sin(tc * 0.45 + sm * 9.0), smoothstep(0.3, 0.7, sm))) * 0.5;   // (septa thinning and thickening)
#ifdef CB_NOSEPT
        sept = 9.0;
#endif
        float ab = SmoothMin3(SmoothMax(a, b, CB_PK), sept, 0.10);
        // Giants and pills (closing with depth as the foam does).
        float gk;
        float4 gcell;
        float3 gax;
        float g = CbGiant(wq, seed, gk, gcell, gax) - 0.55 * (isoF - CB_PISO);
#ifdef CB_NOGIANT
        g = -9.0;
#endif
        float big = SmoothMax(ab, g, 0.7);
        // Terrain: the voids' outlines eroded by a smooth noise (its size scaled to theirs), so no opening is a clean circle.
#ifndef CB_NONOISE
        big += 0.40 * (CbVNoise(wq * 0.36 + 1.9) - 0.5) + 0.10 * (CbVNoise(wq * 0.93 + 4.4) - 0.5);
#endif
        // The skin: within 2 u behind the chamber's wall only voids that open decisively cut through, so the bowl stays a continuous
        // sheet and its windows are real openings, not dimples.
        big -= CB_SKIN * (1.0 - smoothstep(0.3, CB_SKIND, depth));
        // Bubbles and pinholes only in dishes beside the big windows.
        float fine = min(CbGyroid(wq + 3.7, CB_FINE, iso + CB_FISO) - 0.9 * smoothstep(0.0, 1.5, abs(big)), 1.5 + macro);
#ifdef CB_NOFINE
        fine = -9.0;
#endif
        lat = SmoothMin3(SmoothMax(big, fine, 0.4), CB_SHELL + macro, 1.2);
        // The roll where the wall turns into a window: wide and round for the giants, tighter for small ones.
        float wG = smoothstep(-0.3, 0.3, g - ab) * smoothstep(-1.2, -0.3, g), wAB = smoothstep(-0.3, 0.3, a - b);
        float kLip = lerp(lerp(CB_K * 0.78, CB_K * 1.05, wAB), CB_K * 1.45, wG);
        room = SmoothMax(macro, lat * 0.8, kLip);
        lip = max(kLip - abs(macro - lat * 0.8), 0.0) / kLip;
    }
    // The field the membrane's fibres follow: the sponge's own (its contours wrap each window and run along the stems) and a slow flow
    // along the chamber, turning as it goes (so on the plain wall they run on like a stream and bend round each window). (The sponge's
    // field taken to its value outside the sponge before the sponge stops being asked, so the fibres never jump there.)
    float latS = lerp(lat, 9.0, smoothstep(2.5, 3.0, macro));
    float fib = latS + 0.32 * dot(qm.xy, float2(cos(0.045 * q.z + 0.8), sin(0.045 * q.z + 0.8)));   // (riding on the sponge as it turns)
    // The clear way of the branch not taken (before the bridges and struts: a strut may cross it, never cut off into a stump).
    room = SmoothMax(room, cutO, 0.6 / kS);
    // A mega bridge in so many chambers: a great beam of membrane 1.2-2.6 u thick across the chamber, beside or above the way (never
    // within the clear way: its middle passes the clear way's edge at least a unit off), swelling and thinning along its length, some
    // arching along the wall; its roots flaring into the walls and running on through the sponge beyond (through its wells); breathing
    // slowly. None where a fork is near, nor any that would reach into the clear way of the branch not taken after one (both fixed on the
    // trip, so none ever comes or goes).
    {
        int jm = int(floor(q.z / CB_L));
        float hm = CbHash(jm, seed, 6, 83);
        if (hm < CB_MEGA + 0.07 * BRANCHES && !forkNear)
        {
            float h1 = CbHash(jm, seed, 6, 182), h2 = CbHash(jm, seed, 6, 183), h3 = CbHash(jm, seed, 6, 184), h4 = CbHash(jm, seed, 6, 185);
            // (on the side the chamber bulges out to, so it stands well off both the clear way and the wall: a beam across the space)
            float a0 = TAU * CbHash(jm, seed, 2, 22);   // (the way the chamber's middle stands off at mid-slot: CbProfile's)
            float2 nrm = Turn(float2(cos(a0), sin(a0)), (h1 - 0.5) * 1.4);
            float tz = (h2 - 0.5) * 0.5 + (h4 < 0.4 ? (h4 < 0.2 ? 0.45 : -0.45) : 0.0);
            float rb0 = 0.6 + 0.7 * h3, rb = rb0 * (1.0 + 0.07 * sin(tc * 0.31 + float(jm) * 2.1));
            float off = CB_CORR + rb * 1.3 + 0.7 + 0.9 * h4;
            float2 dir = float2(-nrm.y, nrm.x);
            float3 ax = normalize(float3(dir, tz));
            float3 c0 = float3(nrm * off, (float(jm) + 0.35 + 0.3 * h3) * CB_L);
            float3 v = q - c0;
            float sm = dot(v, ax);
            // (it lives: a slow bend runs along it, swaying its middle to and fro along the way while its roots hold in the walls (never
            // nearer the clear way: along the way, not across it), and swells run along it, as along a gut)
            v.z -= CB_LIVE * 0.4 * sin(sm * 0.33 - tc * 0.45 + 6.0 * h2) * (1.0 - smoothstep(3.0, 9.0, abs(sm)));
            sm = dot(v, ax);
            float girth = 1.0 + 0.22 * sin(sm * 0.45 + 6.0 * h4) + 0.5 * smoothstep(4.5, 9.5, abs(sm)) + CB_LIVE * 0.06 * sin(sm * 0.7 - tc * 0.7 + 3.0 * h1);
            float mega = (length(v - ax * clamp(sm, -11.0, 11.0)) - rb * girth) * 0.8;   // (rounded ends: it never leaves its slot)
            // (how near it comes to the clear way of the branch not taken after the fork before, if that runs here: at its fullest, at
            // full size, along its length; asked only where the bridge could change anything: beyond room + 1.2 neither the smooth union
            // nor the fibres' blend takes anything of it)
            bool clearO = mega < room + 1.2;
            float zf = (float(2 + 6 * int(floor((float(jm) - 2.0) / 6.0))) + 0.5) * CB_L - look.path;   // (that fork: the route's own or the other)
            float4 fm = abs(zf - F0.x) < 1.0 ? F0 : fo;
            float3 cm = float3(nrm * (CB_CORR + rb0 * 1.3 + 0.7 + 0.9 * h4), c0.z - look.path);
            for (int s5 = -2; s5 <= 2 && clearO; s5++)
            {
                float3 pm = cm + ax * (5.5 * float(s5));
                float xm = pm.z - fm.x;
                if (xm <= -15.0 || xm >= CB_OEND) continue;
                float2 oq = CbApart(xm, fm);
                float girthMax = 1.22 + 0.5 * smoothstep(4.5, 9.5, abs(5.5 * float(s5)));
                if (length(pm.xy - oq) - rb0 * 1.07 * girthMax < CB_CORR * (1.0 - smoothstep(CB_OFADE, CB_OEND, xm)) + 0.3) clearO = false;
            }
            if (clearO)
            {
                // (on the bridge the fibres run along its length: the field they follow there is taken across the beam)
                float wB = saturate((room - mega) / 1.2 + 0.5);
                fib = lerp(fib, 0.55 * dot(v, normalize(cross(ax, float3(0.0, 0.0, 1.0)) + float3(0.0, 0.0, 1e-4))), wB);
                room = SmoothMin3(room, mega, 1.2);
            }
        }
    }
    // Struts where the route has a bridge (the ship swerves round it, so there is one at every density and by a fork too): off-axis beams
    // across the chamber, on the side away from the drift, thin in the middle and flaring into the wall, breathing and swaying slowly; never
    // within our clear way.
    {
        int i = int(floor(q.z / CB_L));
        bool crossed;
        float3 bar = BridgeIn(i, look, crossed);
#ifdef CB_NOSTRUT
        bar.z = 0.0;
#endif
        if (bar.z != 0.0)
        {
            for (int b = 0; b < 2; b++)
            {
                if (b == 1 && !crossed) break;
                float2 across = b == 0 ? bar.xy : Turn(bar.xy, 0.52);
                float2 aside = float2(-across.y, across.x) * bar.z;
                float h1 = CbHash(i, seed, 4 + b, 51), h2 = CbHash(i, seed, 4 + b, 52);
                float rb = (0.35 + 0.25 * h1) * (1.0 + 0.15 * sin(tc * (0.9 + 0.3 * h2) + float(i) * 1.7));
                float3 a = normalize(float3(across, 0.25 * (h2 - 0.5)));
                float3 p0 = float3(-aside * (CB_CORR + rb + 0.9 + 0.8 * h2), (float(i) + 0.5) * CB_L + 4.0 * float(b));
                float3 v = q - p0;
                float al = dot(v, a);
                float sway = 0.25 * sin(tc * 0.37 + al * 0.4 + float(i)) + CB_LIVE * 0.12 * sin(tc * 0.83 - al * 0.5 + 6.0 * h2);
                // (and flexes along the way, its middle most, as a living thing's limb)
                float flex = CB_LIVE * 0.3 * sin(tc * 0.61 + al * 0.35 + float(i) * 1.3 + float(b) * 2.0) * (1.0 - smoothstep(3.0, 8.0, abs(al)));
                float rad = rb * (1.0 + 2.2 * pow(saturate(abs(al) / 7.0), 4.0));
                float beam = (length(v - a * al + float3(aside * sway, flex)) - rad) * 0.8;
                room = SmoothMin3(room, beam, 0.6);
            }
        }
    }
    // Back in real radii; into Classic's throat at the very ends, and our clear way carved last (softly, so no blade is left).
    room *= kS;
    float rq = rr * kS;
    // (the walls wobble a little, as a living thing's do (CbWobble), never by the clear way)
    room += CB_LIVE * CbWobble(q, tc) * smoothstep(CB_CORR + 0.4, CB_CORR + 2.4, rq);
    room = lerp(wallC - rq, room, smoothstep(5.0, 18.0, toEnd));
    room = SmoothMax(room, corr - rq, 0.6);
    info = float4(macro * kS, latS * kS, lip, fib);
    return room;
}

// Which way out of the wall (4 taps; for the debug views only: the march takes its own).
float3 CbNormal(float3 p, float4 F0, float4 fo, WormholeLook look, float backZ, float frontZ)
{
    float3 n = float3(0.0, 0.0, 0.0);
    float4 i1;
    for (int k = 0; k < 4; k++)
    {
        float3 o = k == 0 ? float3(0.012, -0.012, -0.012) : k == 1 ? float3(-0.012, -0.012, 0.012) : k == 2 ? float3(-0.012, 0.012, -0.012) : float3(0.012, 0.012, 0.012);
        n += o * CbRoom(p + o, F0, fo, look, backZ, frontZ, i1);
    }
    return normalize(n);
}

// The heart: the chambers ahead stand in their own light, a lamp near the middle of each (close to the way, so it is seen through the
// neck), lit while the eye is far enough off and dimming as it nears, so the light is always a chamber ahead (none ever pops). Its
// light gets out only through the necks between.
float CbHeartAt(int j, int seed, float path, float we, out float3 hq)
{
    float wh = (float(j) + 0.5) * CB_L;
    float a0 = TAU * CbHash(j, seed, 2, 22);   // (where the chamber's middle stands off at mid-slot, as CbProfile has it)
    hq = float3(float2(cos(a0), sin(a0)) * (1.0 + 2.0 * CbHash(j, seed, 2, 24)) * 0.25, wh);
    float ahead = wh - we;
    return smoothstep(16.0, 32.0, ahead) * (1.0 - smoothstep(62.0, 84.0, ahead)) + 0.45 * smoothstep(16.0, 32.0, -ahead) * (1.0 - smoothstep(40.0, 58.0, -ahead));
}
// How much of a light at lq reaches qp: only through the necks between them (soft on their radius), never through a wall. Soft across
// each neck's plane too, so nothing shows where the plane runs.
float CbThroughNeck(float3 qp, float3 lq, int seed, WormholeLook look)
{
    float vis = 1.0, dir = lq.z > qp.z ? 1.0 : -1.0;
    int j0 = int(floor(qp.z / CB_L + 0.5)) - (dir > 0.0 ? 0 : 2);
    for (int k = 0; k < 4; k++)
    {
        int j = j0 + (dir > 0.0 ? k : 2 - k + 0);
        float wn = float(j) * CB_L;
        float side = (qp.z - wn) * dir;                 // > 0: the point is already on the light's side of this neck
        if (side > 1.5 || (wn - lq.z) * dir > 0.0) continue;
        float s = saturate((wn - qp.z) / (lq.z - qp.z));
        float r = length(lerp(qp.xy, lq.xy, s));
        float rn = CbNeckR(j, seed);
        float through = 1.0 - smoothstep(rn - 0.6, rn + 1.2, r);
        float2 ol;
        float r2;
        if (through < 1.0 && !CbNeckNearFork(j, look) && CbOL(j, seed, ol, r2)) through = max(through, 1.0 - smoothstep(r2 - 0.6, r2 + 0.9, length(lerp(qp.xy, lq.xy, s) - ol)));   // (and through the second exit)
        vis *= lerp(through, 1.0, smoothstep(-1.5, 1.5, side));
    }
    return vis;
}

// A well's lamp: the void a lattice holds round a point (its nearest node) has six necks, throats into the next voids; one in so many
// holds a lamp. A lamp lights its own void and the void beyond its throat (both hold it), so a lit throat glows from the space
// beyond, and its light fades out toward the void's other faces, where the point would change voids: no seam ever shows.
// u: the point in the lattice's own measure; nb: which neck (axis * 2 + side). v: from the point to the lamp (the lattice's frame;
// the warp is all but an isometry); win: the fade.
float CbVoidLamp(float3 u, int nb, float period, int slot, float share, out float3 v, out float win, out float3 ev)
{
    float3 N = floor(u + 0.5), l = u - N;
    int axis = nb / 2;
    float sd = nb - axis * 2 == 0 ? 1.0 : -1.0;
    float3 e = axis == 0 ? float3(1.0, 0.0, 0.0) : axis == 1 ? float3(0.0, 1.0, 0.0) : float3(0.0, 0.0, 1.0);
    float3 c = N + e * (0.5 * sd);
    float3 id = floor(c);
    // (the lamp stands a little into one of the two voids its neck joins, chosen by the neck itself, so both see it in the same place:
    // that void's window shows a white core in its throat, the other glows through the neck)
    float hs = CbHash(int(id.x), int(id.y), int(id.z) * 3 + axis, slot + 7);
    float3 cl = c + e * (hs < 0.5 ? -CB_LOFF : CB_LOFF);
    v = (cl - u) * period;
    ev = e * sd;
    float3 lo = abs(l) * (1.0 - e);
    win = smoothstep(-0.5, -0.28, dot(l, e) * sd) * smoothstep(0.5, 0.30, max(lo.x, max(lo.y, lo.z)));
    float h = CbHash(int(id.x), int(id.y), int(id.z) * 3 + axis, slot);
    return h < share ? 0.6 + 0.8 * h / share : 0.0;
}
float3 CbFrameBBack(float3 v) { return float3(0.36 * v.x - 0.80 * v.y + 0.48 * v.z, 0.48 * v.x + 0.60 * v.y + 0.64 * v.z, -0.80 * v.x + 0.60 * v.z); }

// Light scattered toward the eye by a thin haze lit by a point light at c, along the ray up to T (closed form, so walls hide it).
float CbScatter(float3 o, float3 rd, float T, float3 c)
{
    float3 v = c - o;
    float b = dot(v, rd);
    float h = sqrt(max(dot(v, v) - b * b, 1e-4));
    return (atan((T - b) / h) + atan(b / h)) / h;
}

// The colour spec's tone curve (Hable, white 11.2) carried over to the host's (its ACES fit, which AsMade undoes), so the spec's
// numbers hold as given.
float3 CbHable(float3 x) { return (x * (0.15 * x + 0.05) + 0.004) / (x * (0.15 * x + 0.50) + 0.06) - 0.02 / 0.30; }
float3 CbToHost(float3 x)
{
    float3 y = min(max(CbHable(max(x, float3(0.0, 0.0, 0.0))), float3(0.0, 0.0, 0.0)) / 0.72513, float3(0.935, 0.935, 0.935));
    float3 a = 2.51 - 2.43 * y, b = 0.03 - 0.59 * y, c = -0.14 * y;
    return (-b + sqrt(b * b - 4.0 * a * c)) / (2.0 * a);
}

// Fine lines a few pixels apart at any distance: the contours of a field (x), spaced by the pixel footprint (two octaves blended),
// broken into fibres of uneven length and brightness by a noise value (fr, 0..1).
float CbLines(float x, float spacing, float fr, float wob)
{
    float L = log2(max(spacing, 1e-4) / 0.01), o = floor(L), f = L - o;
    float s1 = 0.01 * exp2(o);
    // (each octave's lines wander by a share of their own spacing, so they bend, merge and part the same at any distance; both the same way,
    // so as one octave hands over to the next nothing jumps)
    float a = abs(frac(x / s1 + 0.37 * fr + 1.7 * wob) - 0.5) * 2.0, b = abs(frac(x / (2.0 * s1) + 0.37 * fr + 1.7 * wob) - 0.5) * 2.0;
    float w = 0.62 + 0.20 * fr;                                     // (some fibres thicker)
    return lerp(smoothstep(w, 0.97, a), smoothstep(w, 0.97, b), f) * smoothstep(0.05, 0.45, fr);
}

// ---- Thin lightning, now and then, far off in the walls' pockets and across the chambers ahead; in the dark passage some strike at the
// ship. Time is cut into slots (on Citizen's clock, the trip's, so everyone aboard sees the same bolts); in each, a bolt may fire (hash of the
// slot), anchored to where the ship was when it fired, so it never jumps. In the blue none ever crosses the clear way round the flight line;
// none burns at or past an end. Returns how bright it is now (0: none); a, b: its ends; strike: 1 if it runs to the ship.
float CbBoltAt(int k, WormholeLook look, float4 F0, int seed, float tc, float we, float backZ, float frontZ, out float3 a, out float3 b, out float strike)
{
    a = float3(0.0, 0.0, 0.0); b = float3(0.0, 0.0, 1.0); strike = 0.0;
    float span = lerp(1.15, 0.80, STORM) + 0.27 * float(k);
    float u = tc / span + 0.37 * float(k);
    int n = int(floor(u));
    if (CbHash(n, k, seed, 61) > lerp(0.26, 0.62, STORM) + 0.04 * BRANCHES) return 0.0;
    float age = (frac(u) - 0.55 * CbHash(n, k, seed, 62)) * span;              // seconds since it struck
    float life = 0.16 + 0.16 * CbHash(n, k, seed, 63);
    if (age < 0.0 || age > life) return 0.0;
    // (a triple strobe, as lightning flickers)
    float flick = exp(-age * 9.0) + 0.7 * exp(-abs(age - 0.09) * 40.0) + 0.45 * exp(-abs(age - 0.17) * 50.0);
    float bright = min(flick, 1.2) * (age < 0.015 ? age / 0.015 : 1.0);
    float w0 = look.path - age * TUNNEL_FLOW;                                    // (where the ship was as it fired)
    float h1 = CbHash(n, k, seed, 65), h2 = CbHash(n, k, seed, 66), h3 = CbHash(n, k, seed, 67), h4 = CbHash(n, k, seed, 68);
    if (STORM > 0.5 && k == 0 && h4 < 0.30)
    {
        // At the ship (about one strike every 3-5 s): from the wall of this chamber, a few ship lengths ahead, to the hull just ahead
        // of the eye.
        float zs = 1.4 + 1.2 * h3;
        float th = TAU * h1, sl, bu;
        float2 c;
        float wa = we + zs + 5.0 + 6.0 * h2;
        float R = CbProfile(wa, seed, sl, c, bu);
        float za = wa - look.path;
        a = float3(c + float2(cos(th), sin(th)) * (R - 0.2) + CbOurWay(za, F0, look), za);
        b = float3(CbOurWay(zs, F0, look) + float2(cos(th), sin(th)) * 0.35, zs);
        strike = 1.0;
        return bright * 1.2;
    }
    // Far off, 14-30 u ahead of where the ship was: arcing over the wall of the chamber there and down into its wells, or (now and
    // then) across its far space (in the blue, kept off the flight line); never near the ship.
    float wb = w0 + 14.0 + 16.0 * h2;
    float sl, bu;
    float2 c, c2;
    float R = CbProfile(wb, seed, sl, c, bu), th = TAU * h1;
    float zb = wb - look.path, zb2 = zb, th2 = th, f1 = 0.90, f2 = 0.97;
    bool blue = STORM < 0.5;
    if (h4 < 0.78) { th2 = th + (h3 - 0.5) * 1.6; zb2 = zb + (h3 - 0.5) * 9.0 + 2.0; f1 = 0.90; f2 = 0.97 + 0.22 * h4; }
    else { th2 = th + 2.3 + 1.4 * h2; zb2 = zb + 6.0 + 8.0 * h3; f1 = 0.92; f2 = 0.92; }   // (across the chamber's far space; in the blue, moved off the flight line below)
    float R2 = CbProfile(zb2 + look.path, seed, sl, c2, bu);
    float2 ea = c + float2(cos(th), sin(th)) * (R * f1), eb = c2 + float2(cos(th2), sin(th2)) * (R2 * f2);   // (off the way)
    if (blue)
    {
        // (the bolt moved out from the flight line until its straight way keeps off the clear way; any stroke that still wanders into
        // it is faded there by CbBoltGlow. Never pushed out through the chamber's wall: each end stays within 0.95 of its chamber's
        // radius, so the bolt is seen in the open, not buried in the rock)
        float2 dab = eb - ea;
        float2 m = ea + dab * saturate(-dot(ea, dab) / max(dot(dab, dab), 1e-6));
        float lm = length(m), push = max(CB_CORR + 1.5 - lm, 0.0);
        float2 out1 = lm > 1e-3 ? m / lm : float2(1.0, 0.0);
        float2 pa = ea + out1 * push - c, pb = eb + out1 * push - c2;
        ea = c + pa * min(1.0, 0.95 * R / max(length(pa), 1e-3));
        eb = c2 + pb * min(1.0, 0.95 * R2 / max(length(pb), 1e-3));
    }
    a = float3(ea + CbOurWay(zb, F0, look), zb);
    b = float3(eb + CbOurWay(zb2, F0, look), zb2);
    if (min(zb, zb2) < backZ + 2.0 || max(zb, zb2) > frontZ - 2.0) return 0.0;
    return bright;
}
// The bolt's light along the eye's ray: a jagged channel of 24 strokes, crooked at three scales (most mid-way), and two forks of 5 rooted
// on random strokes of it, a pixel or two wide at any distance with a soft halo; hidden by whatever wall stands before it. A strike
// (which runs toward the eye, foreshortened) wanders less, so it never folds into a scribble.
float CbBoltGlow(float3 o, float3 rd, float T, float3 a, float3 b, int id, float pixA, float strike, float2 wa, float2 wb)
{
    float3 e0 = b - a;
    float L = length(e0);
    {
        // (nothing of it can show where the line of sight ends before all of it, or passes so far off that even its halo is gone: every
        // stroke, the forks too, lies within 0.36 L of the straight way from a to b)
        float reachB = 0.4 * L + 0.05;
        float sa = dot(a - o, rd), sb = dot(b - o, rd);
        if (min(sa, sb) - reachB >= T + 0.3) return 0.0;
        float3 w0 = o - a;
        float B = dot(rd, e0), D = dot(rd, w0), E = dot(e0, w0);
        float3 q0 = a + e0 * saturate((E - B * D) / max(dot(e0, e0) - B * B, 1e-6)) - o;
        float off0 = length(q0 - rd * dot(q0, rd));                  // (how near the straight way comes to the line of sight)
        if (off0 - reachB > 110.0 * max(pixA * (max(sa, sb) + reachB) * 0.8, 0.002)) return 0.0;
    }
    float3 side1 = normalize(cross(e0, float3(0.31, 0.77, 0.55))), side2 = normalize(cross(e0, side1));
    float amp = lerp(1.0, 0.45, strike);
    int f1 = 4 + int(6.0 * CbHash(id, 1, 3, 76)), f2 = 12 + int(7.0 * CbHash(id, 2, 3, 76));
    float glow = 0.0;
    float3 prev = a, br1 = a, br2 = a, d1 = e0, d2 = e0;
    for (int i = 1; i <= 34; i++)
    {
        bool branch = i > 24;
        bool first = i <= 29;
        int vi = branch ? (first ? i - 24 : i - 29) : i;
        float3 pnt;
        if (!branch)
        {
            float uu = float(vi) / 24.0, env = sin(3.14159 * uu);
            float3 jit = side1 * ((CbHash(id, vi, 3, 71) - 0.5) * 0.035 + (CbHash(id, vi / 3, 3, 73) - 0.5) * 0.07 + (CbHash(id, vi / 7, 3, 77) - 0.5) * 0.12)
                       + side2 * ((CbHash(id, vi, 3, 72) - 0.5) * 0.035 + (CbHash(id, vi / 3, 3, 74) - 0.5) * 0.07 + (CbHash(id, vi / 7, 3, 78) - 0.5) * 0.12);
            pnt = vi == 24 ? b : lerp(a, b, uu) + jit * L * env * amp;
        }
        else
        {
            float3 root = first ? br1 : br2;
            if (vi == 1) prev = root;
            float3 dirB = normalize(normalize(first ? d1 : d2) * 0.8 + (first ? side1 : -side2) * (0.45 + 0.5 * CbHash(id, first ? 1 : 2, 3, 75)));
            float j1 = CbHash(id, vi + (first ? 40 : 60), 3, 71) - 0.5, j2 = CbHash(id, vi + (first ? 40 : 60), 3, 72) - 0.5;
            pnt = root + dirB * L * 0.035 * float(vi) + (side1 * j1 + side2 * j2) * L * 0.025;
        }
        // nearest approach of the eye's ray to the stroke prev..pnt
        float3 e = pnt - prev, w0 = o - prev;
        float B = dot(rd, e), C = max(dot(e, e), 1e-6), D = dot(rd, w0), E = dot(e, w0);
        float uS = saturate((E - B * D) / max(C - B * B, 1e-6));
        float3 q1 = prev + e * uS;
        float sR = max(dot(q1 - o, rd), 0.0);
        float dist = length(o + rd * sR - q1);
        float wpx = max(pixA * sR * 0.8, 0.002);
        float vis = smoothstep(0.0, 0.5, T - sR + 0.3);
        // (in the blue nothing of it within the clear way round the flight line: the way taken straight between its ends, wa and wb)
        if (STORM < 0.5) vis *= smoothstep(CB_CORR + 0.3, CB_CORR + 1.3, length(q1.xy - lerp(wa, wb, saturate(dot(q1 - a, e0) / max(dot(e0, e0), 1e-6)))));
        float taper = branch ? 0.55 * (1.0 - 0.15 * float(vi)) : 1.0;
        glow += vis * (exp(-dist * dist / (wpx * wpx * 1.4)) + (0.06 - 0.035 * strike) * exp(-dist / (wpx * 7.0))) * taper;
        if (i == f1) { br1 = pnt; d1 = e; }
        if (i == f2) { br2 = pnt; d2 = e; }
        prev = pnt;
    }
    return glow;
}

// The silky streaks down a lit well: a noise drawn out toward its lamp (v: from the point to it), in the lamp's own frame (e: its throat's
// axis, taken the same way round from both voids it joins, so the streaks run on from one into the next), so they hold still on the wall.
float CbStreak(float3 v, float3 e)
{
    e *= dot(e, float3(0.31, 0.52, 0.79)) < 0.0 ? -1.0 : 1.0;
    float3 sa1 = normalize(cross(e, float3(0.57, 0.62, 0.53))), sa2 = cross(e, sa1);
    float3 vl = -v;
    float rl = length(vl - e * dot(vl, e));
    return Cloud(float3(dot(vl, sa1) / max(rl, 0.3) * 1.6, dot(vl, sa2) / max(rl, 0.3) * 1.6, rl * 0.25) + float3(0.13, 0.71, 0.37));
}

float3 CitizenTo(float3 origin, float3 ray, Route route, WormholeLook look, float backZ, float frontZ, float lip, out float clear, out float seen)
{
    clear = 0.0; seen = 0.0;
    float4 F0 = float4(route.forkZ, route.forkWay, route.turn);   // (the route's own fork: see CbOurWay)
#ifdef HOST_RAY_DERIVS
    float3 rdx = RayDX, rdy = RayDY;   // (the host's, taken before anything branches: Steer only turns the ray, the same for every pixel)
#else
    float3 rdx = ddx(ray), rdy = ddy(ray);
#endif
    float pixA = clamp(length(rdx) + length(rdy), 0.0005, 0.01) * 0.7;              // the angle a pixel spans
    // How far off the middle of the view this pixel looks (cos), from the pinhole's own derivatives: for the frame's dark corners.
    float da = dot(rdx, rdx), db = dot(rdy, rdy), dc = max(length(cross(rdx, rdy)), 1e-12);
    float sab = max((da + db) / dc, 2.0);
    float offAxis = acos(clamp(0.5 * (sab - sqrt(sab * sab - 4.0)), 0.0, 1.0));
    float vignette = 1.0 - 0.80 * smoothstep(0.40, 0.92, offAxis);
    float endZ = ray.z < 0.0 ? backZ : frontZ;
    float tEnd = abs(endZ) < 900.0 && abs(ray.z) > 1e-4 ? (endZ - origin.z) / ray.z + lip / abs(ray.z) : 1e6;
    if (tEnd <= 0.0) tEnd = 1e6;
    float4 fo = CbOtherFork(look);
    float tc = CbClock(look);
    // The sky's own mean, read from its smallest mips (the six faces' own means): the skin is the sky's light against it, so a bright sky
    // and a dim one read alike in the walls. None where the world hides its sky: then the skin is a sky of its own (CbSpaceOwn). (One face
    // at a time, in a loop kept a loop as the march's is, so it holds few registers.)
    float skyInv = 0.0;
    {
        float mean = 0.0;
        for (int f = 0; f < 6 - int(look.dither * 0.5); f++)
        {
            float sg = (f & 1) == 0 ? 1.0 : -1.0;
            float3 d = f < 2 ? float3(sg, 0.0, 0.0) : (f < 4 ? float3(0.0, sg, 0.0) : float3(0.0, 0.0, sg));
            mean += dot(FarSkyLight(d, float3(4.0, 4.0, 4.0), float3(4.0, -4.0, 4.0)), float3(0.25, 0.45, 0.30));
        }
        mean /= 6.0;
        skyInv = mean > 1e-5 ? 1.0 / mean : 0.0;
    }
    // One loop: the march, then (once it meets the wall) seven taps there: 4 for the normal (and, their mean, what the point is), 3 for
    // the occlusion along the normal (and before them, on a sheet of the sponge that may be all but open, one on along the ray). So the
    // room is inlined once (and [loop] in the game keeps it so).
    float t = 0.05;
    bool hit = false;
    float4 info = float4(0.0, 0.0, 0.0, 0.0);
    int steps = 0, tap = -1;
    float3 pHit = origin, nAcc = float3(0.0, 0.0, 0.0), gAcc = float3(0.0, 0.0, 0.0), lAcc = float3(0.0, 0.0, 0.0);
    float aoAcc = 0.0;
    float dLast = 0.0, sLast = 0.0;   // (the over-relaxed march: the room at the last step, and how far that step went; 0: none to go by)
    int total = CB_STEPS + 11 - int(look.dither * 0.5);
    for (int i = 0; i < total; i++)
    {
        float hAo = 0.35 * float((tap - 4) * (tap - 4));
        float3 o = tap == 0 ? float3(0.012, -0.012, -0.012) : tap == 1 ? float3(-0.012, -0.012, 0.012) : tap == 2 ? float3(-0.012, 0.012, -0.012)
                 : tap == 3 ? float3(0.012, 0.012, 0.012) : (tap == 4 ? ray * (0.025 + 0.002 * t) : normalize(nAcc + float3(0.0, 0.0, 1e-6)) * hAo);
        float3 pos = tap < 0 ? origin + ray * t : pHit + o;
        float4 i1;
        float d = CbRoom(pos, F0, fo, look, backZ, frontZ, i1);
        float eps = (0.002 + 0.0012 * t) * (1.0 + CB_RELAX * float(steps));   // (a grazing ray, many steps on, takes a coarser hit)
        if (tap == -1)
        {
            // (over-relaxed: where the room falls slowly along the ray, as it does down a chamber, a step goes up to CB_OMEGA times the safe
            // share of the room, as far as the safe spheres round the points before and after it still overlap, so nothing between is passed
            // by; where they do not, back to the safe step from the last point)
            if (sLast > 0.0 && sLast > CB_STEPK * (dLast + d)) { t -= sLast - CB_STEPK * dLast; sLast = 0.0; steps++; }
            else if (d < eps) { hit = true; tap = -4; info = i1; dLast = d; }
            else
            {
                // (how fast the room fell over the last step: 1 head-on; the step that keeps the spheres overlapping at that rate)
                float fall = saturate((dLast - d) / max(sLast, 1e-6));
                float om = sLast > 0.0 ? clamp(1.9 / (1.0 + CB_STEPK * fall), 1.0, CB_OMEGA) : 1.0;
                sLast = d * CB_STEPK * (t + d * CB_STEPK * om > min(CB_REACH, tEnd) ? 1.0 : om);   // (out to the reach or an end: a safe step)
                dLast = d;
                t += sLast;
                steps++;
                if (t > CB_REACH || t > tEnd) break;
                if (steps >= CB_STEPS - 4) { hit = true; tap = -4; info = i1; }   // (out of steps: deep in a throat, drawn as its wall)
            }
        }
        else if (tap < -1)
        {
            // (three steps onto the surface itself: fine lines on it must not jitter with the march. But a hit on the sponge's own sheets
            // (not a lip's rolled edge, whose grazing gives the lip its bright line) must be a surface: where the room there only dips close
            // to nothing and rises again behind, the ray has passed close by a septum or a skin that is all but open (melting away, or a
            // window opening or closing as the structure moves), and it goes on through, as through the opening it is, so no torn,
            // half-shaded film is drawn there. Seen as the room rising again under these steps (the ray then goes on by the room it has: a
            // safe step); or, where the room is still a fair share of the margin after them, by one tap a little way on along the ray. Each
            // such sheet costs the ray 8 of its steps, and none is gone through after its 56th, so a ray goes through a few at most.)
            bool sheet = info.y > -0.09 && steps < 56;
            if (tap > -4 && d > dLast && dLast > 0.0 && sheet) { hit = false; tap = -1; t += d; sLast = 0.0; steps += 8; }
            else
            {
                t += d;
                dLast = d;
                tap++;
                if (tap == -1) { pHit = origin + ray * t; tap = sheet && d > 0.35 * eps ? 4 : 0; }
            }
        }
        else if (tap == 4)
        {
            if (d > dLast) { hit = false; tap = -1; t += 0.025 + 0.002 * t; sLast = 0.0; dLast = d; steps += 8; }
            else tap = 0;
        }
        else
        {
            if (tap < 4) { nAcc += o * d; gAcc += o * (i1.x - 0.8 * i1.y); lAcc += o * i1.w; info = (tap == 0 ? float4(0.0, 0.0, 0.0, 0.0) : info) + i1 * 0.25; }
            else aoAcc += (hAo - d) / hAo;
            tap = tap == 3 ? 5 : tap + 1;   // (no tap of its own for what the point is: the mean of the four round it)
            if (tap >= 8) break;
        }
    }
#if CB_DEBUG > 0
    float3 pd = origin + ray * t;
    float3 nd = normalize(nAcc + float3(0.0, 0.0, 1e-6));   // (the march's own taps: the room is inlined once)
    float inc = saturate(dot(nd, -ray));
#if CB_DEBUG == 1
    return float3(min(t, CB_REACH) * 1e-5, float(steps) * 1e-5, hit ? (1.0 + inc) * 5e-4 : 0.0);
#elif CB_DEBUG == 3
    // Clay: a fixed light and the facing, tinted orange with depth behind the chamber's wall (down a window).
    float4 i3 = info;
    float dd3 = max(-i3.x, 0.0);
    float3 base = lerp(float3(0.62, 0.62, 0.66), float3(1.0, 0.55, 0.2), smoothstep(0.3, 3.0, dd3));
    float lam = 0.35 + 0.65 * saturate(dot(nd, normalize(float3(0.4, 0.7, -0.6))));
    return hit ? base * (0.12 + 0.88 * inc) * lam * 0.9 : float3(0.0, 0.0, 0.0);
#elif CB_DEBUG == 4
    // The hearts alone: red where one is hidden by a wall before it, white where seen.
    float3 hc = float3(0.0, 0.0, 0.0);
    int seed4 = int(look.routeSeed + 0.5) * 131 + 7;
    float we4 = origin.z + look.path;
    int jcam4 = int(floor(we4 / CB_L));
    for (int j = -1; j <= 2; j++)
    {
        float3 hq;
        float ih = CbHeartAt(jcam4 + j, seed4, look.path, we4, hq);
        float zh = hq.z - look.path;
        float3 hw = float3(hq.xy + CbWay(zh, F0, fo, look), zh);
        float3 vo = hw - origin;
        float b = dot(vo, ray), h = sqrt(max(dot(vo, vo) - b * b, 1e-4));
        float before = saturate((atan((t - b) / h) + atan(b / h)) / 3.14159);
        float th = h / max(b, 1.0);
        float glow = pow(1.0 + th * th / 0.0009, -0.8);
        hc += float3(1.0, 0.1, 0.1) * glow * ih * (1.0 - before) + float3(1.0, 1.0, 1.0) * glow * ih * before;
    }
    return hc * 0.3 + float3(0.0, 0.0, 0.02) * float(hit) * inc;
#else
    float3 hue = t < 5.0 ? float3(1.0, 0.1, 0.1) : t < 8.0 ? float3(1.0, 0.5, 0.1) : t < 12.0 ? float3(0.9, 0.9, 0.1) : t < 16.0 ? float3(0.2, 0.9, 0.2) : t < 25.0 ? float3(0.1, 0.8, 0.9) : t < 45.0 ? float3(0.2, 0.3, 1.0) : float3(0.6, 0.2, 0.9);
    return hit ? hue * (0.15 + 0.85 * inc) * 0.5 : float3(0.0, 0.0, 0.0);
#endif
#else
    t = min(t, CB_REACH);
    bool wall = hit && t < tEnd;
    int seed = int(look.routeSeed + 0.5) * 131 + 7;
    // The palette (the colour spec), every colour a lerp on STORM: blue as it comes, blood red in the dark passage.
    float3 LC = lerp(float3(0.107, 0.451, 1.0), float3(1.0, 0.075, 0.04), STORM);     // the one light colour (x k)
    float3 UV = lerp(float3(0.035, 0.30, 1.0), float3(1.0, 0.04, 0.06), STORM);       // shadow near a light, inside dark windows
    float3 AZ = lerp(float3(0.024, 0.395, 1.0), float3(1.0, 0.07, 0.03), STORM);      // far chambers seen through the necks
    float3 SH = lerp(float3(0.37, 0.65, 1.0), float3(1.0, 0.45, 0.35), STORM);        // the silver sheen on lit lips
    float3 MR0 = lerp(float3(0.055, 0.37, 1.0), float3(1.25, 0.065, 0.045), STORM);   // the membrane, on the whole (red lifted to the blue's lightness)
    float we = origin.z + look.path;
    int jn = int(floor(we / CB_L)) + 1;                                                // the next neck ahead
    float3 wayDir = normalize(float3(CbWay(40.0, F0, fo, look) - CbWay(0.0, F0, fo, look), 40.0));
    float3 col = MR0 * 0.022;
    float coreSum = 0.0;                                                               // (the wells' lamps seen directly)
    float3 p = pHit;
    float ao = saturate(1.0 - aoAcc * 0.30);
    if (wall)
    {
        float3 n = normalize(nAcc + float3(0.0, 0.0, 1e-6));
        float3 q = float3(p.xy - CbWay(p.z, F0, fo, look), p.z + look.path);
        float3 qm = CbLive(q, tc);                          // where it is in the structure, which never stands still (CbLive)
        float dd = max(-info.x, 0.0);                       // how deep behind the chamber's wall (down a window)
        float facing = saturate(dot(n, -ray));
        float far1 = smoothstep(18.0, 60.0, t);
        // The blue shifts its tone over the walls: a greyer teal-navy here, ultramarine there (anchored to the trip: it never swims).
        float hs = smoothstep(0.3, 0.7, CbVNoise(q * 0.035 + 9.1));
        float3 MR = lerp(lerp(float3(0.06, 0.38, 0.92), float3(0.075, 0.30, 1.0), hs), float3(1.25, 0.065, 0.045), STORM);
        float sl1, bu1;
        float2 c1;
        CbProfile(CbTilted(q, seed), seed, sl1, c1, bu1);
        float2 rq = q.xy - c1;
        float3 Lw = normalize(float3(rq / max(length(rq), 1e-3), -sl1 * 3.0));     // into the wall: where a well's light comes from
        // The way's light: from the necks of this chamber (light pours through them), hardly reaching down the windows.
        float En = 0.0;
        float3 ln = float3(0.0, 0.0, 1.0);
        int jc = int(floor(q.z / CB_L + 0.5));
        for (int j = -2; j <= 2; j++)
        {
            float zj = float(jc + j) * CB_L - look.path;
            float3 v = float3(CbWay(zj, F0, fo, look), zj) - p;
            float d2 = dot(v, v), rn = CbNeckR(jc + j, seed);
            float wgt = 1.0 - smoothstep(28.0, 44.0, abs(q.z - float(jc + j) * CB_L));   // (gone before it leaves the set: no seam)
            float e = wgt * rn * rn / (d2 + 0.5 * rn * rn) * saturate((dot(n, v / sqrt(d2)) + 0.5) / 1.5);
            if (e > En) ln = v / sqrt(d2);
            En += e;
        }
        En *= exp(-0.45 * dd);
        // The heart's light on this wall: the lit chambers ahead (and dimmer behind), only through the necks; falling off steeply.
        // (Two chambers either side of the eye's are asked, so none drops out as a neck is passed. None by the tunnel's ends.)
        float Eh = 0.0, Espill = 0.0;
        float3 lh = float3(0.0, 0.0, 1.0);
        int jcam = int(floor(we / CB_L)), hearts = 3 - int(look.dither * 0.5);
        float wTq = CbTilted(q, seed);
        for (int j = -2; j <= hearts; j++)
        {
            float3 hq;
            float ih = CbHeartAt(jcam + j, seed, look.path, we, hq);
            ih *= CbEndFade(hq.z - look.path, backZ, frontZ);
            if (ih <= 0.0) continue;
            float3 v = hq - q;
            float d2 = dot(v, v);
            float e = ih * 14.0 * 9.0 / (d2 + 9.0) * saturate((dot(n, v / sqrt(d2)) + 0.4) / 1.4) * CbThroughNeck(q, hq, seed, look);
            if (e > Eh) lh = v / sqrt(d2);
            Eh += e;
            // (and what spills out of its neck onto the end wall round it, on the eye's side: the azure halo round the heart)
            float wn = hq.z > we ? float(jcam + j) * CB_L : float(jcam + j + 1) * CB_L;
            float rnh = CbNeckR(int(wn / CB_L + 0.5), seed);
            float side = (hq.z > we ? 1.0 : -1.0) * (wn - wTq);
            Espill += ih * (exp(-max(length(q.xy) - rnh, 0.0) / 1.6) + 0.12 * exp(-max(length(q.xy) - rnh, 0.0) / 4.0)) * smoothstep(-0.5, 1.0, side) * (1.0 - smoothstep(4.0, 9.0, side));
        }
        Eh *= exp(-0.35 * dd);
        // The further cavern's own dim lamp, on its own walls only (seen through the side windows: a lit space beyond).
        float3 gc2;
        float gField = CbGhost(q, seed, CbForkNear(int(floor(q.z / CB_L)), look), gc2);
        float Eg = 0.0;
        if (gc2.z > -1e3)
        {
            float3 v = gc2 - q;
            float d2 = dot(v, v);
            Eg = 3.2 * 16.0 / (d2 + 16.0) * saturate(dot(n, v / sqrt(d2)) * 0.8 + 0.2) * smoothstep(-1.5, -0.2, gField - info.x) * CbEndFade(gc2.z - look.path, backZ, frontZ);
        }
        // The wells' lamps: the three necks nearest the point in each lattice (the small voids' lattice burns more often, so small
        // windows are mostly lit and big ones mostly dark). Each lights its own bowl: a crescent hugging the throat, white by it, on
        // the side that leans to the way ahead (about half the way round), falling off fast up the bowl to the lip; the lamp itself is
        // seen as a small white core where the line of sight passes it.
        float3 wq = CbWarp(qm, tc);
        float3 uA = wq / CB_PA, uB = CbFrameB(wq) / CB_PB;
        float shareA = CB_SHA + 0.03 * BRANCHES, shareB = CB_SHB + 0.06 * BRANCHES;
        // (which lattice's void the wall belongs to: a lamp lights only its own lattice's walls, so little leaks through rock)
        float3 cA = cos(TAU / CB_PA * wq), cB = cos(TAU / CB_PB * CbFrameB(wq));
        float wA = smoothstep(-0.5, 0.5, (cA.x + cA.y + cA.z) - (cB.x + cB.y + cB.z - CB_BISO));
        float Ew = 0.0, EwNear = 0.0, eMax = 0.0, e2nd = 0.0;
        float3 lwSum = float3(0.0, 0.0, 0.0), vMax = Lw, eAx = float3(0.0, 0.0, 1.0), v2nd = Lw, eAx2 = float3(0.0, 0.0, 1.0);
        for (int k = 0; k < 13; k++)
        {
            float3 v, e;
            float win, pw;
            if (k < 12)
            {
                pw = k < 6 ? CbVoidLamp(uA, k, CB_PA, 90 + seed, shareA, v, win, e) : CbVoidLamp(uB, k - 6, CB_PB, 91 + seed, shareB, v, win, e);
                if (k >= 6) { v = CbFrameBBack(v); e = CbFrameBBack(e); }
            }
            else
            {
                // a giant's or a pill's lamp (rarely lit): deep at its far end
                float gk;
                float4 gcell;
                float3 gax;
                float gf = CbGiant(wq, seed, gk, gcell, gax);
                float3 uG = CbFrameG(wq);
                float3 axw = CbFrameGBack(gax);
                float sgn = dot(axw, Lw) > 0.0 ? 1.0 : -1.0;
                v = CbFrameGBack(gcell.xyz - uG) + axw * sgn * (gk > 1.5 ? 2.6 : 1.8);
                e = axw * sgn;
                win = smoothstep(-2.0, 0.0, gf);
                pw = gk > 0.5 && gcell.w > 0.5 ? 1.6 : 0.0;
            }
            if (pw <= 0.0 || win <= 0.0) continue;
            float lampDepth = dd + dot(v, Lw);                    // (how far behind the chamber's wall the lamp is)
            pw *= smoothstep(0.4, 1.4, lampDepth) * (1.0 - smoothstep(CB_SHELL - 1.5, CB_SHELL - 0.3, lampDepth));
            if (pw <= 0.0) continue;
            float d2 = dot(v, v), dl = sqrt(d2);
            // (the crescent: lit on the side of the throat's axis that leans to the way ahead)
            float3 rp = v - e * dot(v, e);
            float3 lean = wayDir - e * dot(wayDir, e);
            float cres = smoothstep(-0.25, 0.55, dot(-rp, lean) / sqrt(max(dot(rp, rp) * dot(lean, lean), 1e-6)));
            float lat1 = k < 6 ? wA : (k < 12 ? 1.0 - wA : 1.0);
            float e1 = pw * win * lat1 * (CB_KW * 1.6 / (d2 + 0.05) * exp(-CB_FALL * dl) * (0.15 + 0.85 * cres) + CB_FILL / (d2 + 2.0) * (0.4 + 0.6 * cres));
            float wr = saturate(dot(n, v / dl) * 0.9 + 0.1);
            lwSum += v / dl * (e1 * wr);
            if (e1 * wr > eMax) { e2nd = eMax; v2nd = vMax; eAx2 = eAx; eMax = e1 * wr; vMax = v; eAx = e; }
            else if (e1 * wr > e2nd) { e2nd = e1 * wr; v2nd = v; eAx2 = e; }
            Ew += e1 * wr;
            EwNear += e1;
            // The lamp itself, where the line of sight passes it: a small white core (never under 1.5 pixels), its fringe round it.
            float3 vo = p + v - origin;
            float b = dot(vo, ray), hh = sqrt(max(dot(vo, vo) - b * b, 1e-6));
            float rc = max(0.15, 1.6 * pixA * b);
            float cr = rc * rc / (hh * hh + rc * rc);
            coreSum += pw * sqrt(win) * cr * sqrt(cr) * (rc * rc / 0.0225) * smoothstep(-0.35, 0.15, t - b) * step(0.0, b) * (0.35 + 0.65 * cres);   // (hidden whole by any wall before it)
        }
        float3 lw = normalize(lwSum + Lw * 1e-6);   // (where the wells' light comes from, weighed by what each lamp gives: no seam where two give alike)
        // (inside a lit well the light runs down its walls into the throat in silky streaks: a noise drawn out toward the lamp)
        // (the two strongest lamps' streaks, CbStreak, blended as the second comes up to the first: where two give alike no seam is left)
        float streak = lerp(CbStreak(vMax, eAx), CbStreak(v2nd, eAx2), 0.5 * smoothstep(0.5, 1.0, e2nd / max(eMax, 1e-6)));
        streak = lerp(0.5, streak, smoothstep(0.10, 0.04, pixA * t));               // (calm where a pixel would hold many)
        // (a lamp's light stays in its window: on the plain wall outside only what pours over the lip)
        float inWin = 0.12 + 0.88 * smoothstep(0.05, 0.9, dd);
        Ew *= inWin;
        EwNear *= inWin;
        // The membrane: navy (its tone shifting over the walls), mottled in slow swells, silk wrapping the windows (all of it riding on
        // the structure as it moves).
        float swell = Cloud(qm * float3(0.11, 0.11, 0.05) + float3(0.3, 0.7, tc * 0.004));
        // (the fibres follow the sponge's field: its contours wrap each window and run along the stems; on the plain wall, where that
        // field is flat and would close into rings, a slow flow along the chamber takes over, so they run on like a stream)
        float2 fd = float2(cos(0.045 * q.z + 0.8), sin(0.045 * q.z + 0.8));
        float3 gLat = lAcc / 0.000576;
        float gLt0 = length(gLat - n * dot(gLat, n));
        float wf = 0.6 * (1.0 - smoothstep(0.08, 0.35, gLt0));
        float3 gF = gLat + wf * float3(fd, 0.0);
        float gLt = max(length(gF - n * dot(gF, n)), 0.05);
        float fibX = info.w + wf * dot(qm.xy, fd);
        float dens = CbVNoise(qm * 0.31 + 2.7);                                      // (the fibres thicker in some places than others)
        float spacing = (3.5 + 5.0 * dens) * pixA * t / max(facing, 0.3) * gLt;
        float dash = CbVNoise(float3(info.y * 3.0, swell * 2.0, 0.0) + qm * 0.6);      // (fibres of uneven length, fading in and out)
        float wob = CbVNoise(qm * 0.9 + float3(5.3, 1.1, tc * 0.02)) - 0.5;
        float lines = CbLines(fibX + 0.15 * swell, spacing, dash, wob) * smoothstep(0.08, 0.3, gLt)
                    * (0.55 + 0.45 * exp(-abs(info.y) * 0.8)) * (1.0 - 0.75 * smoothstep(0.4, 2.0, dd)) * (1.0 - 0.6 * far1) * smoothstep(0.08, 0.35, facing);   // (calm down a window, softer far off, gone edge-on)
        float3 rr = reflect(ray, n);
        // The skin: the sky itself as the stuff of the megastructure. The game's skybox (or a sky of its own where the world hides it), read
        // along a way out of the wall carried and bent by the currents running through the structure (CbSkinWay), so its stars and clouds
        // stream and swirl through every wall; as bright as it is against the sky's own mean, so every world's sky reads alike. Read as
        // finely as the pixel's footprint there allows (the wall's length a pixel spans, times how fast the way turns along it: the
        // currents', and the wall's own turning, fastest on lips and down bowls), so no star sparkles or crawls.
        float skinL = 1.0, starL = 0.0, reflL = 1.0;
        for (int once = 0; once < 1 - int(look.dither * 0.5); once++)   // (a loop kept a loop, run once: its reads are not hoisted, so it holds few registers)
        {
            float3 vs;
            float3 across = gF - n * dot(gF, n);
            across = cross(n, across / max(length(across), 1e-4));   // (along the wall, across the fibres)
            float3 bend = across * (CB_SKINW * sin(fibX * 0.9) + 0.5 * CB_SKINW * sin(fibX * 2.3 + 1.3));
            float wl = CbSkinWay(qm, n, bend, tc, vs);
            float curv = 0.25 + 0.9 * info.z + 0.5 * smoothstep(0.2, 1.5, dd);
            float foot = t / max(facing, 0.12);
            float kD = foot * (3.5 * CB_SKINF + 1.3 * CB_SKINN * curv + 1.4 * CB_SKINW * gLt) * wl;
            starL = CbSkinStars(qm, n, tc, rdx, rdy, foot * (1.0 + 0.5 * curv), skyInv, look.dither) * smoothstep(0.60, 0.72, dens);   // (in patches, here and there)
            // (and its gloss: the sky reflected, softly as a semi-gloss would, its turn with the wall twice the wall's)
            float rg = 0.09 + pixA * t / max(facing, 0.12) * 2.0 * curv;
            if (skyInv > 0.0)
            {
                skinL = CbSkyRel(vs, rdx * kD, rdy * kD, skyInv);
                reflL = CbSkyRel(rr, float3(rg, rg, rg), float3(rg, -rg, 0.0), skyInv);
            }
            else
            {
                skinL = CbSpaceOwn(vs, length(rdx + rdy) * kD);
                reflL = CbSpaceOwn(rr, rg);
            }
        }
        // (filtered: the sky's darks to black, its clouds and stars up, the brightest held, never burning)
        float skinD = max(skinL - CB_SKIN0, 0.0) * CB_SKINC;
        float skinB = skinD / (1.0 + 0.22 * skinD), reflB = reflL / (1.0 + 0.12 * reflL);
        float starB = max(starL - CB_STAR0, 0.0);
        starB = starB / (1.0 + 0.35 * starB);
        float mottle = (0.75 + 0.5 * swell) * (1.0 - CB_SKINM + CB_SKINM * min(skinB, 2.5));
        float fres = 0.04 + 0.96 * pow(1.0 - facing, 5.0);
        float dw = q.z - we;
        float deep = smoothstep(14.0, 40.0, dw) + 0.4 * smoothstep(14.0, 40.0, -dw);
        float fill = (0.55 + 0.45 * saturate(-n.z + 0.4)) * (1.0 + 0.4 * deep);
        float Elit = En + 0.25 * Eh + 0.05 * min(Ew, 4.0) + 0.5 * Eg;                // (what lights the plain wall)
        float3 membrane = MR * (CB_FLOOR + ao * mottle * (CB_AMB * fill + 0.080 * Elit)) * (1.0 + CB_SILK * lines)   // (silk: brighter where light falls)
                        + MR * lines * ao * (0.010 + 0.15 * min(Elit, 1.5))           // (and faintly where it does not)
                        + lerp(LC, AZ, 0.6) * Eh * ao * (0.45 + 0.9 * lines)
                        + lerp(LC, AZ, 0.4) * Eg * ao * (0.10 + 0.5 * lines);
        // (the light pouring out of the necks onto the walls round them, the end wall round the heart most: azure, silky)
        membrane += lerp(LC, AZ, 0.5) * (En * CB_NECKL + Espill * CB_SPILL) * ao * (0.6 + 0.8 * lines) * (1.0 - 0.6 * smoothstep(0.3, 1.5, dd));
        // Shadow near a strong light turns ultramarine: facets near it that face away from it.
        float nearL = saturate(0.5 * Eh + 0.6 * EwNear + 0.3 * En);
        membrane = lerp(membrane, UV * dot(membrane, float3(0.2, 0.3, 0.5)) * 1.4, saturate(nearL * (1.0 - saturate(2.0 * dot(n, lh))) * 0.8 + saturate((EwNear - Ew) * 0.4)));
        // Down a window: dark ultramarine with faint rings (never a black pit).
        float3 down = UV * (0.055 + 0.03 * (0.5 + 0.5 * sin(dd * 4.0 + swell * 3.0))) * (0.6 + 0.4 * ao) + MR * lines * 0.03 * ao;
        col = lerp(membrane, down, smoothstep(0.15, 1.3, dd));
        // (the skin's own glow: the sky's light in the stuff of the walls, filtered to the membrane's deep black-blue, its brightest stars
        // and cores paler; it goes on down the windows, dimmer, and is shaded in the folds)
        // (faint where no light falls; where it does, the sky in the wall lights up with it: its clouds glow round the wells and lit lips)
        float3 skinC = lerp(MR, lerp(LC, SH, 0.5), smoothstep(2.6, 4.2, skinB));
        float skinLit = min(Elit + 0.35 * EwNear + Espill + 0.3 * Eh, 3.0);
        col += skinC * skinB * (CB_SKINE + CB_SKINL * skinLit) * (0.35 + 0.65 * ao) * (1.0 - 0.55 * smoothstep(0.3, 2.0, dd));
        // (and its stars: small points where the wall is near, in patches here and there, as bright as they stand above the sky round them but
        // never more than faint, tinted by the light (blue-white; the passage's own red in STORM))
        col += lerp(LC, float3(0.85, 0.92, 1.0), lerp(0.35, 0.0, STORM)) * starB * CB_STARK * (0.5 + 0.5 * ao) * (1.0 - 0.6 * smoothstep(0.3, 2.0, dd));
        // A lamp's light, and thin branching veins of it where it burns (lightning frozen in the throat): the network where a smooth
        // noise crosses its middle, a pixel or two wide at any distance, brightest by the throat, only near a hot core.
        float cosI = max(abs(dot(n, ray)), 0.25), foot = pixA * t;
        float vein = 0.0;
        {
            float3 vw = qm + 1.4 * float3(Cloud(qm * 0.11 + 0.31), Cloud(qm * 0.11 + 0.57), Cloud(qm * 0.11 + 0.83));   // (bent, so it branches)
            float vPatch = smoothstep(0.50, 0.78, Cloud(vw * 0.17 + 9.1));             // (only here and there: a few veins, not a marble)
            for (int fk = 0; fk < 2; fk++)
            {
                float fq = fk == 0 ? 0.20 : 0.48;
                float cv = Cloud(vw * fq + float(fk) * 3.7 + float3(0.0, 0.0, tc * 0.01));
                float wv = max(9.0 * fq * foot / cosI * 0.8, 0.012);                   // (the noise's change over about a pixel)
                vein += exp(-(cv - 0.5) * (cv - 0.5) / (wv * wv)) * smoothstep(0.30, 0.10, wv) * min(0.03 / wv, 1.0) * (fk == 0 ? 1.0 : 0.35 * vPatch);
            }
            vein *= vPatch;
        }
        col += LC * Ew * (0.40 + 1.20 * streak) * (0.75 + 0.5 * lines) * (0.6 + 0.4 * ao) * (1.0 + 3.0 * vein * smoothstep(0.3, 2.0, Ew));
        // (the veins run on out over the wall round a lit window, and over the walls the heart's light falls on: a braided net)
        col += LC * vein * ao * (0.45 * smoothstep(0.15, 1.5, EwNear) * (1.0 - smoothstep(0.3, 1.2, dd)) + 0.05 * min(Eh, 3.0) + 0.5 * min(Espill, 1.5));
        // Lips: a thin line where the wall rolls into a window, only on the side facing a light (fading round to nothing), a dark line
        // just inside it; a grazing highlight on the roll; the semi-gloss sheen of the lights on the curved membrane.
        float3 gl = gAcc / 0.000576;                                                 // (the lip field's gradient)
        float glt = length(gl - n * dot(gl, n));                                     // (along the wall)
        float pxs = (info.x - 0.8 * info.y) / max(glt, 1e-3) / (pixA * t);          // pixels from the crease (below 0: the window's side)
        float px = abs(pxs);
        float realLip = smoothstep(0.35, 0.9, glt) * smoothstep(0.15, 0.4, info.z);
        float crease = (1.0 - smoothstep(0.25, 0.9, px)) * realLip;
        float litSide = 1.0 * En * saturate(dot(n, ln) * 2.0 + 0.2) + 1.0 * Eh * saturate(dot(n, lh) * 2.0 + 0.2)
                      + 1.5 * min(Ew, 6.0) * saturate(dot(n, lw) * 2.0 + 0.3) + 0.5 * Eg;
        float rimLine = pow(1.0 - facing, 7.0) * smoothstep(0.1, 0.8, info.z);
        col += LC * (rimLine * (litSide + 2.0 * Espill) * 1.6 + crease * 2.2 * litSide) * (1.0 - 0.6 * far1);
        col *= 1.0 - 0.45 * exp(-(pxs + 1.8) * (pxs + 1.8)) * realLip * (1.0 - far1);
        // (stacked terraces: two or three faint steps of the lip's light just outside it, on its lit side)
        float terr = exp(-(px - 3.5) * (px - 3.5) * 0.8) + 0.6 * exp(-(px - 6.5) * (px - 6.5) * 0.6) + 0.35 * exp(-(px - 9.5) * (px - 9.5) * 0.5);
        col += LC * terr * step(0.0, pxs) * realLip * litSide * 0.22 * (1.0 - far1);
        // (silver-lavender sheen on lit lips seen at a slant)
        col += SH * pow(1.0 - facing, 4.0) * ao * (0.30 * En * saturate(dot(n, ln) + 0.4) + 0.25 * min(Eh, 3.0) * saturate(dot(n, lh) + 0.3) + 0.06);
        // Gloss, as the standard tunnel's glassy edge has it: the walls are a semi-gloss. The sky reflected in them, softly, strongest at a
        // slant (Fresnel: glassy at grazing); the sheen of the lights on the curved membrane (the light ahead, the necks', the heart's, the
        // wells'); and on the rolled lips a glassy sheen with a highlight that catches the light from one side and slowly slides round.
        col += lerp(MR, SH, 0.55) * reflB * fres * CB_GLOSS * (0.4 + 0.6 * ao);
        float sheenA = pow(saturate(dot(rr, wayDir)), 14.0);
        float sheen = pow(saturate(dot(rr, ln)), 16.0), sheenH = pow(saturate(dot(rr, lh)), 20.0), sheenW = pow(saturate(dot(rr, lw)), 14.0);
        col += SH * (sheenA * (0.03 + 0.10 * min(Eh, 3.0) + 0.10 * En) + sheen * En * 0.35 + sheenH * min(Eh, 3.0) * 0.5 + sheenW * min(Ew, 4.0) * 0.3)
                  * ao * (0.8 + 0.6 * lines) * (0.7 + 0.3 * min(skinB, 2.0));
        {
            float ang = tc * 0.23;
            float3 slide = normalize(float3(0.6 * cos(ang), 0.6 * sin(ang), 0.8));
            float catchL = pow(saturate(dot(rr, float3(-0.43, 0.66, 0.62))), 7.0) + 0.6 * pow(saturate(dot(rr, slide)), 14.0);
            float glassy = smoothstep(0.12, 0.6, info.z) * (1.0 - 0.6 * far1);
            col += lerp(LC, SH, 0.6) * glassy * (0.015 + 0.20 * catchL) * (0.35 + 0.65 * fres) * (0.4 + 0.6 * ao);
        }
#ifdef CB_SHOW
        return CbToHost(float3(1.0, 1.0, 1.0) * (CB_SHOW));
#endif
#ifdef CB_SHOW3
        float gkS;
        float4 gcS;
        float3 gaS;
        float gfS = CbGiant(CbWarp(qm, tc), seed, gkS, gcS, gaS);
        return CbToHost(CB_SHOW3);
#endif
        // (a bolt's flash on the walls near it: with the bolts, below)
    }
    // Haze: red fades first, blacks lift with depth; lit by the necks ahead and behind (walls hide what lies beyond them).
    float3 ext = exp(-t * float3(0.020, 0.015, 0.010));
    col = col * ext + MR0 * 0.03 * (1.0 - ext.z);
    for (int j = -2; j <= 2; j++)
    {
        float zj = float(jn + j) * CB_L - look.path;
        float3 c = float3(CbWay(zj, F0, fo, look), zj);
        float near1 = smoothstep(5.0, 18.0, length(c - origin)) * smoothstep(-58.0, -35.0, zj) * (1.0 - smoothstep(55.0, 85.0, zj)) * CbEndFade(zj, backZ, frontZ);
        col += LC * 0.016 * near1 * CbScatter(origin, ray, t, c);
    }
    // The further cavern beside this chamber (if any): its dim lamp, in its own gas, only along the part of the line of sight inside it
    // (a window lets it be seen).
    float3 gq;
    float3 qe = float3(origin.xy - CbWay(origin.z, F0, fo, look), we);
    CbGhost(qe, seed, CbForkNear(int(floor(we / CB_L)), look), gq);
    float3 gw = float3(gq.xy + CbWay(gq.z - look.path, F0, fo, look), gq.z - look.path);   // (in the eye's space)
    if (gq.z > -1e3)
    {
        float3 vg = gw - origin;
        float bg = dot(vg, ray), hg2 = max(dot(vg, vg) - bg * bg, 0.0);
        float tin = bg - sqrt(max(42.0 - hg2, 0.0));
        if (hg2 < 42.0 && t > tin) col += AZ * 0.05 * CbScatter(origin + ray * max(tin, 0.0), ray, t - max(tin, 0.0), gw) * CbEndFade(gw.z, backZ, frontZ);
    }
    {
        int jcam = int(floor(we / CB_L)), hearts = 3 - int(look.dither * 0.5);
        for (int j = -2; j <= hearts; j++)
        {
            float3 hq;
            float ih = CbHeartAt(jcam + j, seed, look.path, we, hq);
            float zh = hq.z - look.path;
            ih *= CbEndFade(zh, backZ, frontZ);
            if (ih <= 0.0) continue;
            float3 hw = float3(hq.xy + CbWay(zh, F0, fo, look), zh);
            float3 vo = hw - origin;
            float b = dot(vo, ray), h = sqrt(max(dot(vo, vo) - b * b, 1e-4));
            float before = saturate((atan((t - b) / h) + atan(b / h)) / 3.14159);     // (how much of it lies before the wall)
            float th = h / max(b, 1.0);                                   // (its size on screen holds: the angle off it)
            // a white-hot core some 0.04 of the frame's height, clipped; the azure fringe round it falling off as r^-1.6
            float glow = 26.0 * pow(1.0 + th * th / 0.0012, -0.8) + 0.03 * 3.14159 / h + 70.0 * smoothstep(0.050, 0.026, th);
            col += lerp(LC, AZ, 0.25 * smoothstep(0.03, 0.15, th)) * ih * glow * before;
            // (and the light it fills its chamber with: a glowing gas round it, which the walls before it hide)
            col += LC * ih * 0.4 * CbScatter(origin, ray, t, hw);
        }
    }
    col += LC * CB_KCORE * coreSum;
    // The bolts now (their ends and brightness): each lights the walls round it, and the gas, for a moment.
    float3 BL = lerp(float3(0.55, 0.85, 1.0), float3(1.0, 0.55, 0.40), STORM);       // a bolt's core, near white
    for (int kb = 0; kb < 2; kb++)
    {
        float3 A0, B0;
        float sk;
        float bb = CbBoltAt(kb, look, F0, seed, tc, we, backZ, frontZ, A0, B0, sk);
        if (bb <= 0.0) continue;
        // Its flash on the walls near it (a strike lights the wall it leaps from, close round it; a far bolt the walls round its middle),
        // seen through the haze as the wall is.
        if (wall)
        {
            float3 m0 = lerp(0.5 * (A0 + B0), A0, sk) - p;
            float k0 = lerp(4.0, 1.5, sk);
            col += LC * 1.6 * (bb * k0 / (dot(m0, m0) + k0)) * (0.4 + 0.6 * ao) * ext;
        }
        int idb = kb == 0 ? 7 + int(floor(tc / lerp(1.15, 0.80, STORM))) : 13 + int(floor(tc / (lerp(1.15, 0.80, STORM) + 0.27) + 0.37));
#ifndef CB_NOBGLOW
        col += BL * 14.0 * bb * CbBoltGlow(origin, ray, t, A0, B0, idb, pixA, sk, CbOurWay(A0.z, F0, look), CbOurWay(B0.z, F0, look));
#endif
        // (the gas it lights, far off: round its middle, in the blue round its end in the wall, off the flight line)
        col += LC * 0.04 * bb * (1.0 - 0.85 * sk) * CbScatter(origin, ray, t, STORM < 0.5 ? A0 : 0.5 * (A0 + B0));
        // Where it strikes the hull: a small white-hot spot, and the gas lit round it (not a flash over the whole passage).
        float3 vb = B0 - origin;
        float bp = dot(vb, ray), hb2 = max(dot(vb, vb) - bp * bp, 0.0);
        float hbs = sqrt(hb2 + 0.04);
        col += sk * bb * (BL * (6.0 * exp(-hb2 / 0.003) + 0.25 * exp(-hb2 / 0.05)) * step(0.0, bp) + LC * 0.012 * (atan((t - bp) / hbs) + atan(bp / hbs)) / hbs * exp(-0.8 * hb2));
    }
    // Wind clouds through the clear way: thin wisps drawn out along the flight (swirled a little so they never line up on the vanishing
    // point), streaming past faster than the walls, added as faint light (never a veil over what is behind them).
    {
        float wisp = 0.0;
        for (int k = 0; k < 4; k++)
        {
            float sk = 0.8 + 2.1 * (float(k) + 0.5) + 0.4 * (look.dither - 0.5);
            if (sk > t) break;
            float3 pk = origin + ray * sk;
            float2 qk = pk.xy - CbOurWay(pk.z, F0, look);
            float rk = length(qk);
            float wk = pk.z + look.path + tc * 9.0;
            float2 sw = Turn(qk, wk * 0.05);
            wisp += smoothstep(0.62, 0.90, Cloud(float3(sw * 0.38, wk * 0.028))) * smoothstep(3.8, 1.6, rk) * smoothstep(0.3, 1.0, rk);
        }
        col += (LC * 0.060 + SH * 0.020) * wisp * 0.6 * CB_WINDX;
    }
    // (what gets through to an end the line of sight reaches: the haze's own light is in col already)
    if (!wall && tEnd < 1e5 && t >= tEnd) { clear = ext.z; seen = clear; }
    return CbToHost(col * vignette);
#endif
}

// The whole tunnel from a point inside it. backZ, frontZ: where its ends are, planes across the axis (far off when there are
// none). clear: how much of what is beyond an end gets through (0 where the ray meets the wall).
// lip: how far on past an end the wall is followed, for a line of sight that misses the torn edge there. seen: how much of the
// end's own ring is seen along it: what gets through the clouds, and nothing of it where the wall is in the way, round a bend.
float3 ClassicTo(float3 origin, float3 ray, Route route, WormholeLook look, float backZ, float frontZ, float lip, out float clear, out float seen)
{
    float endZ = ray.z < 0.0 ? backZ : frontZ;
    float tEnd = abs(endZ) < 900.0 && abs(ray.z) > 1e-4 ? (endZ - origin.z) / ray.z + lip / abs(ray.z) : 1e6;
    if (tEnd <= 0.0) tEnd = 1e6;

    // Walk out along the ray, cheaply (no noise), as far each time as there is clear room, to where it meets the wall or a
    // bridge; noting where it enters the clouds.
    float tIn = -1.0, tOut = -1.0, t0 = 0.0, seam = 0.0, tWas = 0.0, rWas = 0.0, side = 0.0, deep = 0.0;
    bool bridge = false;
    float2 q0;
    for (int i = 0; i < 84; i++)
    {
        float3 p = origin + ray * t0;
        float toWall;
        float R = TubeWeb(p, look, route, backZ, frontZ, q0, seam, toWall, side, deep);
        float toBar = Bridges(p, look, route);
        if (tIn < 0.0 && R >= CLOUDS_FROM) tIn = i == 0 ? 0.0 : lerp(tWas, t0, saturate((CLOUDS_FROM - rWas) / max(R - rWas, 1e-4)));
        tWas = t0; rWas = R;
        float room = min(toWall * 0.80, toBar);
        if (room < 0.0012 + 0.0007 * t0) { tOut = t0; bridge = toBar < toWall; break; }
        t0 += room;
        if (t0 > TUNNEL_REACH || t0 > tEnd) { tOut = min(t0, TUNNEL_REACH); break; }
    }
    if (tOut < 0.0) tOut = t0;                                     // all but there: near enough
    if (tOut >= TUNNEL_REACH) seam = 0.0;
    if (tIn < 0.0) tIn = tOut;

    float3 light = float3(0.0, 0.0, 0.0);
    clear = 1.0;
    float3 white = lerp(float3(0.80, 0.92, 1.0), float3(0.42, 0.050, 0.020), STORM);   // embers, in the dark
    // Far down, everything melts into the light from round the next bend, so no bend ever shows an edge.
    float3 haze = look.rimTint * 0.085 + look.lightTint * 0.022 + lerp(float3(0.006, 0.012, 0.020), float3(0.006, 0.0005, 0.0005), STORM);
    float last = min(tOut, tEnd);
    const int STEPS = 16;
    float stride = (last - tIn) / float(STEPS);
    float unused;
    // How far into the branch not taken this line of sight ends: in there everything stands in its light, clouds too.
    float shine = 0.0;
    {
        float3 p = origin + ray * tOut;
        float ours = length(p.xy - OurWay(p.z, route, look)), theirs = length(p.xy - OtherWay(p.z, route, look));
        shine = smoothstep(-8.0, 12.0, p.z - route.forkZ) * smoothstep(-1.5, 1.3, ours - theirs);
        // And deep in a side branch the same: its far end is somewhere else, and its light comes back down it.
        if (BRANCHES > 0.0) shine = max(shine, 0.6 * deep);
        haze = lerp(haze, lerp(look.rimTint, white, 0.55) * 0.85, shine);
    }
    for (int m = 0; m < STEPS && stride > 0.0; m++)
    {
        float t = tIn + (float(m) + look.dither) * stride;
        float3 p = origin + ray * t;
        float toEnd = min(p.z - backZ, frontZ - p.z);
        float2 q;
        float ridge, room1, side1, deep1;
        float r = TubeWeb(p, look, route, backZ, frontZ, q, ridge, room1, side1, deep1);
        float flow = p.z + look.time * TUNNEL_FLOW;
        // Soft clouds: big billows, only a little longer along the tunnel than across, with wisps that drift over them.
        float2 w = Turn(q, flow * 0.075 + look.time * 0.04);
        float3 at = float3(w * 0.21, flow * 0.050);
        float body = Cloud(at);
        float fine = Cloud(at * float3(3.1, 3.1, 2.6) + float3(0.37, 0.11, look.time * 0.021));
        float depth = smoothstep(CLOUDS_FROM, CLOUDS_FROM + 0.22, r);
        float mass = saturate(body * 1.45 + fine * 0.95 - 1.38 + 0.12 * depth + 0.50 * STORM) * depth;
        if (mass > 0.002)
        {
            // Lit from within the tunnel: thin edges glow, thick hearts stay dusky, the hollows violet.
            float thin = exp(-mass * 2.2);
            float lit = thin * fine;
            float3 tint = lerp(look.deepTint * 0.16 + look.rimTint * 0.07, look.rimTint * 0.62 + look.deepTint * 0.18, saturate(0.10 + 1.05 * lit))
                        + lerp(look.rimTint, white, 0.55) * lit * lit * 0.75;
            float3 glow = lerp(tint * (0.62 + 0.5 * shine), haze, max(1.0 - exp(-t * t * 0.0042), 0.75 * shine * smoothstep(4.0, 18.0, t))) + look.rimTint * (exp(-max(toEnd, 0.0) * 1.2) * 0.8 + ThroatRing(toEnd, look, unused) * 0.20);
            // Seen along the tunnel the same cloud is far deeper than seen across it: evened out, so the way ahead stays open.
            float hides = 1.0 - exp(-mass * 6.5 * stride / (1.0 + 0.30 * t));
            light += clear * glow * hides;
            clear *= 1.0 - hides;
        }
    }

    seen = clear;
    // The wall, where the ray meets it: the sky beyond, warped, under the faintest skin of drawn-out gas.
    if (tEnd > tOut)
    {
        float3 p = origin + ray * tOut;
        if (tEnd < 1e5) seen *= exp(-3.0 * max((tEnd - tOut) * abs(ray.z) - lip, 0.0));   // (its glow lies on the wall close by it)
        float toEnd = min(p.z - backZ, frontZ - p.z);
        // Which way out: from the middle of our own tunnel, on over the web and into the other, and only well inside that from
        // its own middle, so nothing on the web between them comes to a point.
        float2 u = p.xy - OurWay(p.z, route, look);
        if (p.z - route.forkZ > 8.0)
        {
            float2 other = p.xy - OtherWay(p.z, route, look);
            u = lerp(u, other, smoothstep(8.0, 22.0, p.z - route.forkZ) * smoothstep(-0.5, 0.5, length(u) - length(other)));
        }
        if (BRANCHES > 0.0) u = lerp(u, q0, side);   // (in a side branch: from its own middle)
        u /= max(length(u), 1e-4);
        float flow = p.z + look.time * TUNNEL_FLOW * 0.8;
        float2 w = Turn(u, flow * 0.085);
        float hair = Threads(float3(w * 1.15, flow * 0.030), 4.0);
        float veil = Cloud(float3(w * 0.40, flow * 0.028 + 0.3));
        float far1 = 0.72 * (1.0 - exp(-tOut * tOut * 0.0042));   // never all of it: the sky still turns at the very end
        float lean;
        float ring = ThroatRing(toEnd, look, lean) * (0.10 + 1.3 * Cloud(float3(w * 0.45 + 0.2, toEnd * 0.06)));
        float3 sky = WarpedSky(u, p.z, flow, tOut, lean, look) * 2.9;
        float3 wall = sky
                    + lerp(look.rimTint, white, 0.22) * ring * 0.34
                    + look.rimTint * (0.004 + 0.030 * veil * veil + 0.050 * hair * veil)
                    + WallStars(w, flow, tOut) * exp(-tOut * 0.06) * 0.55
                    + look.rimTint * exp(-max(toEnd, 0.0) * 1.1) * 0.35;
        // The branch not taken shines from further in, and the web between the two catches its light.
        wall = wall * (1.0 + 0.5 * shine) + lerp(look.rimTint, white, 0.35) * shine * (0.10 + 0.22 * veil);
        far1 = max(far1, 0.55 * shine * smoothstep(4.0, 26.0, p.z - route.forkZ));
        wall += lerp(look.rimTint, white, 0.35) * seam * (0.10 + 0.34 * veil);
        if (BRANCHES > 0.0)
        {
            // Deep in a side branch its own light fills it; its mouth burns round its lip where it meets the wall.
            far1 = max(far1, 0.45 * deep);
            wall += lerp(look.rimTint, white, 0.5) * seam * side * (0.25 + 0.5 * veil);
        }
        if (bridge)
        {
            // A bridge is the same bent space as the wall it grows from: the sky runs on over it, turned by its curve, dusky
            // in the middle, its edges burning where you see along them, threads of gas streaming round it.
            float2 e = float2(0.012, -0.012);
            float3 n = normalize(e.xyy * Bridges(p + e.xyy, look, route) + e.yyx * Bridges(p + e.yyx, look, route)
                               + e.yxy * Bridges(p + e.yxy, look, route) + e.xxx * Bridges(p + e.xxx, look, route));
            float edge = pow(1.0 - saturate(dot(n, -ray)), 2.6);
            float join = smoothstep(0.75, 1.30, length(q0));                // it becomes the wall
            float2 bentU = normalize(u + n.xy * 0.55 * (1.0 - join));
            float3 sky = WarpedSky(bentU, p.z + n.z * 1.1 * (1.0 - join), flow, tOut, 0.0, look) * 2.9;
            float threads = Threads(float3(p.xy * 0.55 + n.xy * 0.12, flow * 0.045), 4.0);
            float uneven = 0.35 + 1.1 * Cloud(float3(p.xy * 0.40, flow * 0.06));
            float3 strut = sky * 0.55 + look.deepTint * 0.035
                         + lerp(look.rimTint, white, 0.42) * edge * uneven * 0.85
                         + look.rimTint * threads * 0.16;
            wall = lerp(strut, wall, join);
        }
        light += clear * lerp(wall * (1.0 - 0.86 * STORM), haze, far1);
        clear = 0.0;
    }
    light += Undercurrent(origin, ray, look);
    return light;
}
// The tunnel in its style. Citizen gives way to Classic's clouds, throat and light over the last lengths before an opening, so going
// in and coming out flow on from the openings, which are the same in both.
float3 TunnelTo(float3 origin, float3 ray, Route route, WormholeLook look, float backZ, float frontZ, float lip, out float clear, out float seen)
{
    if (CITIZEN < 0.5)
        return ClassicTo(origin, ray, route, look, backZ, frontZ, lip, clear, seen);
    float classic = smoothstep(26.0, 6.0, min(origin.z - backZ, frontZ - origin.z));
    float clearC = 0.0, seenC = 0.0, clearK = 0.0, seenK = 0.0;
    float3 citizen = classic < 0.999 ? CitizenTo(origin, ray, route, look, backZ, frontZ, lip, clearC, seenC) : float3(0.0, 0.0, 0.0);
    float3 cloud = classic > 0.001 ? ClassicTo(origin, ray, route, look, backZ, frontZ, lip, clearK, seenK) : float3(0.0, 0.0, 0.0);
    if (STORM < 0.5) cloud.g = min(cloud.g, max(cloud.b, cloud.r) * 0.65);   // (Citizen's blues all the way: no green or teal as it hands over)
    clear = lerp(clearC, clearK, classic);
    seen = lerp(seenC, seenK, classic);
    return lerp(citizen, cloud, classic);
}

float3 Tunnel(float3 origin, float3 ray, Route route, WormholeLook look, float backZ, float frontZ, out float clear)
{
    float seen;
    return TunnelTo(origin, ray, route, look, backZ, frontZ, 0.0, clear, seen);
}

float3 Ride(float3 origin, float3 ray, WormholeLook look)
{
    float clear;
    Route route = PlanRoute(look);
    Steer(origin, ray, route, look);
    return Tunnel(origin, ray, route, look, -1e4, 1e4, clear);
}

// The tunnel on the way through, with its mouths as ends: the entrance behind (backZ < 0) from the moment the eye crosses it
// until it has dwindled away, the exit ahead (frontZ > 0) as it nears. Positions as the ride's, along the axis (z the way of
// travel). Through a mouth is open space: there it is transparent (alpha < 1), and the sky of wherever that mouth opens
// shows; round the hole, the rim as seen from inside, white-hot, with its glow. Near a mouth the tunnel runs straight, so
// the hole is in view; it winds as they fall away.
// lean: how the ripples on the opening's surface bend the way out; the sky is to be looked up along ray + lean.
float2 dir2(float a) { return float2(cos(a), sin(a)); }

float4 Passage(float3 origin, float3 ray, WormholeLook look, float backZ, float frontZ, out float2 lean)
{
    lean = float2(0.0, 0.0);
    look.bend = smoothstep(16.0, 90.0, min(-backZ, frontZ));
    float clear, seen;
    Route route = PlanRoute(look);
    Steer(origin, ray, route, look);
    float hole = 0.0;
    float endZ = ray.z < 0.0 ? backZ : frontZ;
    // Where the line of sight meets the end, and the torn edge there, never quite round. The wall ends a little outside of it, in
    // a true circle: a line that goes between the two follows the wall on as it closes in, so the tunnel reaches the edge all round.
    float t = abs(endZ) < 900.0 && abs(ray.z) > 1e-4 ? (endZ - origin.z) / ray.z : -1.0;
    float2 xy = float2(0.0, 0.0);
    float r = 0.0, around = 0.0, R = 0.9;
    if (t > 0.0)
    {
        xy = origin.xy + ray.xy * t - OurWay(endZ, route, look);
        r = length(xy);
        around = atan2(xy.y, xy.x);
        R = 0.9 + 0.05 * (Cloud(float3(cos(around) * 0.6, sin(around) * 0.6, look.time * 0.15)) - 0.5);
    }
    float3 light = TunnelTo(origin, ray, route, look, backZ, frontZ, t > 0.0 && r > R ? LIP : 0.0, clear, seen);
    {
        if (t > 0.0)
        {
            float soft = 0.006 + 0.0018 * t;
            hole = smoothstep(R + soft, R - soft, r);
            // The exit holds no light of its own: from the moment it comes into view its hole is open, and the host draws in it the sky
            // beyond (look.farSky: turned as the view will be once the ship is out, WormholePixel.hlsl FarSkyWay), with the surface's swell
            // and the ship's ripple over it as over the entrance seen from outside. Once the ship is put back into the world that sky lies
            // over what really stands beyond and fades away (FarCover), so stations, rocks and ships fade in out of it. (Until 0.8.16 a
            // white light filled it from afar and cleared only in the last seconds before the ship was out: you saw white, not the far side.)
            // Where that sky isn't known the hole shows what is really behind it: the lane's own sky until the ship is out, never white.
            float flick = 0.55 + 0.9 * Cloud(float3(cos(around) * 2.2, sin(around) * 2.2, look.time * 1.7));
            float line1 = exp(-(r - R) * (r - R) / (soft * soft * 2.0));
            float3 white = lerp(float3(0.85, 0.93, 1.0), float3(1.0, 0.55, 0.30), STORM);   // the rim's own light: ember in the dark passage
            // Its glow lies on the wall round it as well, dying away: cut off where the wall begins, it drew a second, perfect circle.
            light += seen * (white * line1 * flick * 3.2
                            + look.rimTint * exp(-abs(r - R) * 5.0 / (1.0 + 0.04 * t)) * (0.55 + 0.3 * flick) * (1.0 - 0.55 * hole) * smoothstep(0.0, 0.9, t))
                   + clear * (lerp(look.rimTint, white, 0.4) * smoothstep(0.60, 1.0, r / R) * 0.16 * hole * smoothstep(0.0, 0.9, t));   // (nothing of it at the eye: no veil to drop)
            // The surface seen from inside: the same slow swell, and the ring a ship's nose sends over it. (Right at the
            // eye it must let go, or the whole view would rock.)
            float height, off = smoothstep(0.0, 0.9, t);
            lean = Ripple(xy / 0.9, 0.0, look, height) * hole * off * 0.10;
            float crest = saturate(height);
            light += clear * hole * off * lerp(look.rimTint, white, 0.30) * crest * crest * 0.075;
        }
    }
    return float4(light, 1.0 - clear * hole);
}

// How far out the shock wave's front is, in radii: bursting out fast, slowing as it spreads.
float ShockFront(float k) { return 0.25 + 6.3 * (1.0 - pow(1.0 - k, 2.2)); }

// The shock wave travels in a plane of its own, tilted at random for each wormhole (its seed), so it reads as a vast sheet
// seen in perspective from far off. Given where the eye's ray crosses the mouth's plane, and the ray: how far out on the
// wave's plane that ray lands, and which way round (dir). Edge-on rays land nowhere (a large radius).
float ShockR(float2 xy, float3 ray, WormholeLook look, out float2 dir)
{
    float a = look.seed * 2.39996 + 0.7;
    float tilt = 0.18 + 0.22 * frac(look.seed * 0.618034);          // 10 to 22 degrees off the mouth's plane
    float3 n = normalize(float3(cos(a) * tilt, sin(a) * tilt, 1.0));
    float3 p0 = float3(xy, 0.0);
    float facing = dot(ray, n);
    dir = float2(1.0, 0.0);
    if (abs(facing) < 0.04) return 1e3;
    float3 q = p0 - ray * (dot(p0, n) / facing);
    float3 e1 = normalize(cross(n, float3(0.0, 1.0, 0.0)));
    float3 e2 = cross(n, e1);
    float2 onPlane = float2(dot(q, e1), dot(q, e2));
    float rs = length(onPlane);
    dir = onPlane / max(rs, 1e-4);
    return rs;
}

// The wave's plane: its normal and two directions in it, from the wormhole's seed (the same tilt as ShockR).
void ShockPlane(WormholeLook look, out float3 n, out float3 e1, out float3 e2)
{
    float a = look.seed * 2.39996 + 0.7;
    float tilt = 0.18 + 0.22 * frac(look.seed * 0.618034);
    n = normalize(float3(cos(a) * tilt, sin(a) * tilt, 1.0));
    e1 = normalize(cross(n, float3(0.0, 1.0, 0.0)));
    e2 = cross(n, e1);
}

// The shock wave as a volume, not a picture: a shell of cloudy gas around a surface that really moves out of its plane.
// Ripples run through it as height, points across it swing back and forth as it spreads, and its gas (the same 3D cloud
// noise as everything else) billows and thickens as it grows. Marched through a slab round the wave's plane, so it has
// depth and parallax, and seen edge on it is a rippling cloud bank. k: 0..1 through its life.
float3 ShockVolume3(float3 p0, float3 ray, float k, WormholeLook look, float side)
{
    float3 n; float3 e1; float3 e2;
    ShockPlane(look, n, e1, e2);
    float facing = dot(ray, n);
    float front = ShockFront(k);
    float fade = pow(1.0 - k, 1.5);
    float amp = 0.06 + 0.42 * k;                         // how far the surface swings out of its plane
    float shell = 0.05 + 0.20 * k;                       // how thick the gas around it is
    float half1 = amp + 2.5 * shell;
    // Where along the ray the slab starts and ends (grazing rays: a long stretch, capped).
    float tMid = abs(facing) > 1e-3 ? -dot(p0, n) / facing : 0.0;
    float span = min(half1 / max(abs(facing), 0.05), 6.0);
    // Cooling as it travels: white-hot at first, then the wormhole's blue, then a deep violet as it dies away.
    float3 hot = lerp(float3(1.0, 0.97, 0.92), look.rimTint * 1.4, smoothstep(0.0, 0.45, k));
    hot = lerp(hot, float3(0.42, 0.28, 0.85), smoothstep(0.45, 1.0, k));
    float3 light = float3(0.0, 0.0, 0.0);
    float trans = 1.0;
    const int STEPS = 14;
    float stride = 2.0 * span / float(STEPS);
    for (int i = 0; i < STEPS; i++)
    {
        float t = tMid - span + (float(i) + look.dither) * stride;
        float3 p = p0 + ray * t;
        float2 u = float2(dot(p, e1), dot(p, e2));
        float rs = length(u);
        float2 dir = u / max(rs, 1e-4);
        float behind = front - rs;
        if (behind < -4.0 * shell - 0.3) continue;
        // The surface: a swell that rolls round it, ripples travelling outwards behind the front, and slow sways.
        float sway = (Cloud(float3(dir * 0.14 + 0.2, k * 0.5 + look.time * 0.03)) - 0.5) * 2.0;
        float ripple = behind > 0.0 ? sin(behind * 11.0 / (1.0 + 1.3 * k) - look.time * 2.2) * exp(-behind / (0.6 + 1.4 * k)) : 0.0;
        float roll = sin(atan2(dir.y, dir.x) * 3.0 + look.time * 0.9 + rs * 1.2) * 0.35;
        float height = amp * (0.55 * sway + 0.6 * ripple + roll * smoothstep(0.0, 0.6, k));
        float off = dot(p, n) - height;
        float onSheet = exp(-off * off / (shell * shell));
        // Brightest at the front, a glowing wake of crests behind, nothing ahead of it.
        float frontBand = exp(-behind * behind / ((0.06 + 0.2 * k) * (0.06 + 0.2 * k)));
        float wake = behind > 0.0 ? exp(-behind / (0.7 + 1.6 * k)) * (0.35 + 0.65 * (0.5 + 0.5 * ripple)) : 0.0;
        // Cloudy gas: big soft billows with finer wisps, drifting outwards with the wave.
        float3 q = float3(u * 0.12, dot(p, n) * 0.25 - k * 0.6);
        float gas = Cloud(q + float3(dir * k * 0.15, look.time * 0.02));
        float wisp = Cloud(q * 3.1 + float3(0.4, 0.7, look.time * 0.05));
        float cloudy = saturate(gas * 1.35 - 0.3) * (0.55 + 0.75 * wisp);
        float density = onSheet * (frontBand * 2.2 + wake * 0.55) * cloudy * fade;
        float3 tint = lerp(lerp(look.rimTint * 0.8, hot * 0.6, k), hot, saturate(frontBand * 1.3));
        light += trans * tint * density * stride * 4.0;
        // Debris swept up in the front: sparse grains catching the flash, flickering, burning out as they fall behind.
        float2 g = u * 9.0;
        float2 cell = floor(g);
        float h = Hash(cell + look.seed * 3.7);
        if (h > 0.93 && behind > -0.05 && behind < 1.2 + 1.5 * k)
        {
            float2 spot = cell + float2(Hash(cell + 1.3), Hash(cell + 7.9)) * 0.8 + 0.1 - g;
            float grain = exp(-dot(spot, spot) * 60.0) * exp(-off * off / (shell * shell * 2.0));
            float flicker = 0.6 + 0.4 * sin(look.time * (9.0 + 13.0 * h) + h * 50.0);
            light += trans * lerp(float3(1.0, 0.85, 0.65), hot, k) * grain * flicker * exp(-max(behind, 0.0) * 1.6) * fade * 3.0 * stride;
        }
        trans *= exp(-density * stride * 2.2);
    }
    return light;
}
#define KNOTS 32

float SmoothK(float t) { return t * t * (3.0 - 2.0 * t); }

// Advances in jerks: stalls, then lurches on.
float Lurch(float u, float steps)
{
    float x = u * steps;
    float whole = floor(x);
    return whole >= steps ? 1.0 : (whole + SmoothK(saturate((x - whole - 0.35) / 0.65))) / steps;
}

// The radius one of the points holding the edge has reached by itself; moving = 1 while it is tearing or giving way.
float KnotAlone(int knot, float s, int seed, out float moving)
{
    moving = 0.0;
    if (s <= WARP_UNTIL || s >= 2.0) return 0.0;
    float steps = 4.0 + floor(KnotHash(seed, knot, 3) * 4.0);
    if (s < 1.0)
    {
        float k = (s - WARP_UNTIL) / (1.0 - WARP_UNTIL);
        float start = knot == seed % KNOTS ? 0.0 : 0.03 + 0.5 * KnotHash(seed, knot, 1);
        float len = min(0.22 + 0.3 * KnotHash(seed, knot, 2), 0.97 - start);
        float u = saturate((k - start) / len);
        moving = step(0.001, u) * step(u, 0.999);
        float p = Lurch(u, steps);
        float over = 0.10 * KnotHash(seed, knot, 4) * sin(p * 3.14159265);
        return max(0.07 * SmoothK(min(1.0, k / 0.12)), p * (1.0 + over));
    }
    float c = s - 1.0;
    float from = 0.15 + 0.45 * KnotHash(seed, knot, 5);
    float span = min(0.30 + 0.3 * KnotHash(seed, knot, 6), 0.97 - from);
    float v = saturate((c - from) / span);
    moving = step(0.001, v) * step(v, 0.999);
    return (1.0 - Lurch(v, steps)) * (1.0 - SmoothK(saturate((c - 0.90) / 0.07)));
}

// Its own radius, or more where its neighbours drag it open (MouthCycle.KnotRadius).
float KnotRadius(int knot, float s, int seed, out float moving)
{
    float m;
    float most = KnotAlone(knot, s, seed, m);
    float own = most;
    float nearMoving = 0.0;
    for (int step = 1; step <= 3; step++)
    {
        float pull = step == 1 ? 0.9 : step == 2 ? 0.78 : 0.66;
        float ma; float mb;
        float a = KnotAlone((knot + step) % KNOTS, s, seed, ma);
        float b = KnotAlone((knot + KNOTS - step) % KNOTS, s, seed, mb);
        most = max(most, pull * max(a, b));
        nearMoving = max(nearMoving, max(ma, mb) * pull);
    }
    moving = most > own ? max(m, 0.7 * nearMoving) : m;
    return most;
}

// -1..1, a point's own electric flicker: random values blended at about 17 a second, plus a faster shiver on top.
// 1 while it tears; easing down over the last stretch of opening, so it smooths out as it settles into the ring. Closing
// is left fully restless.
float Settling(float s) { return s < 1.0 ? 1.0 - 0.9 * smoothstep(0.62, 0.98, s) : 1.0; }

float Flutter(int knot, int seed, float time)
{
    float t = time * 17.0 + KnotHash(seed, knot, 7) * 50.0;
    float i = floor(t);
    float slow = lerp(Hash(float2(i, float(knot + seed * 40))), Hash(float2(i + 1.0, float(knot + seed * 40))), SmoothK(t - i));
    float u = time * 41.0 + float(knot) * 3.7;
    float j = floor(u);
    float quick = lerp(Hash(float2(j, float(knot) + 0.5)), Hash(float2(j + 1.0, float(knot) + 0.5)), u - j);
    return (slow * 2.0 - 1.0) * 0.75 + (quick * 2.0 - 1.0) * 0.25;
}

// The edge's radius this way round, blended smoothly between the points either side; moving likewise.
float EdgeRadius(float2 dir, WormholeLook look, out float moving)
{
    int seed = int(look.seed + 0.5);
    float turns = atan2(dir.y, dir.x) / TAU + KnotHash(seed, 99, 0);
    float f = frac(turns) * float(KNOTS);
    int i0 = int(floor(f));
    int i1 = (i0 + 1) % KNOTS;
    float w = SmoothK(f - floor(f));
    float m0; float m1;
    float r0 = KnotRadius(i0, look.stage, seed, m0);
    float r1 = KnotRadius(i1, look.stage, seed, m1);
    // While a point moves it flutters, flickering back and forth like the arcs, instead of stepping. Opening: either way
    // (no ship goes in yet). Closing: outwards only, so the rim never cuts inside what the server lets through.
    float f0 = Flutter(i0, seed, look.time);
    float f1 = Flutter(i1, seed, look.time);
    if (look.stage > 1.0) { f0 = abs(f0); f1 = abs(f1); }
    float calm = Settling(look.stage);
    r0 = max(0.0, r0 + m0 * 0.085 * f0 * calm);
    r1 = max(0.0, r1 + m1 * 0.085 * f1 * calm);
    moving = lerp(m0, m1, w);
    return lerp(r0, r1, w);
}

float Bump(float x, float at, float width, float height) { return height * max(0.0, 1.0 - abs(x - at) / width); }

// How hard it flares: building in the warp, a burst as space rips, a pulse as the ring completes, a blaze as it pinches.
float Flare(float s)
{
    float f = s < WARP_UNTIL ? 0.3 * s / WARP_UNTIL : 0.0;
    f += Bump(s, WARP_UNTIL + 0.01, 0.05, 1.0) + Bump(s, 1.0, 0.06, 0.35) + Bump(s, 1.975, 0.03, 1.2);
    return min(1.2, f);
}

// -1..1, straight between random points: kinked, like lightning, not smooth.
float Kinked(float x, float id)
{
    float i = floor(x);
    return lerp(Hash(float2(i, id)), Hash(float2(i + 1.0, id)), x - i) * 2.0 - 1.0;
}

// Where the tear really is at this angle: never quite round, and it flickers.
float Edge(float2 dir, WormholeLook look)
{
    float slow = CloudNoise(float3(dir * 0.16 + 0.5, look.time * 0.018)) - 0.70;
    float quick = CloudNoise(float3(dir * 0.62 + 0.5, look.time * 0.085)) - 0.70;
    return 1.0 + slow * 0.30 + quick * 0.075 * (1.0 + 3.0 * look.burst);
}

// Restless whenever it isn't simply holding open (the stage arrives packed, so 1 is only nearly 1); more where tearing.
float Unsettled(float moving, WormholeLook look) { return max(moving, abs(look.stage - 1.0) < 0.002 ? 0.0 : 0.35) * Settling(look.stage); }

// How far out the drawn edge stands from the points' radius here: never inwards, so the glowing rim is never inside the
// opening the server lets ships through (MouthCycle.Inscribed). Ragged and creased while it tears, trembling fast.
float Wobble(float2 dir, float unsettled, WormholeLook look)
{
    float ragged = (CloudNoise(float3(dir * 2.4 + 0.3, look.time * 0.7)) - 0.70) * 0.16
                 + (CloudNoise(float3(dir * 6.0 + 0.7, look.time * 1.9)) - 0.70) * 0.10
                 + (CloudNoise(float3(dir * 15.0 + 0.1, look.time * 3.1)) - 0.70) * 0.045;
    float tremor = (CloudNoise(float3(dir * 3.5 + 0.2, look.time * 4.5)) - 0.70) * 0.09
                 + sin(look.time * 47.0 + atan2(dir.y, dir.x) * 9.0) * 0.008;
    return 1.0 + abs(Edge(dir, look) - 1.0) + abs(ragged + tremor) * unsettled;
}

// It begins as dark energy: 1 from the first tremor until it has torn, gone as it heats to orange. Same curve as
// MouthCycle.Dark.
float Dark(float s) { return s < 1.0 ? 1.0 - smoothstep(0.43, 0.72, s) : 0.0; }

// White heat, where there is any: while it is dark the hottest there is is a deep red.
float3 Heat(float3 white, WormholeLook look) { return lerp(white, look.rimTint * 1.1 + float3(0.02, 0.0, 0.0), 0.97 * Dark(look.stage)); }

// One lightning bolt leaving the edge (Rules/ArcStorm.cs decides when and which way): a leader that races out, strikes,
// dims, strikes again and dies; one fork. Thin, white-hot, with a faint glow.
float3 Bolt(float2 xy, WormholeLook look)
{
    if (look.arcLife <= 0.0) return float3(0.0, 0.0, 0.0);
    float L = look.arcLife;
    float id = look.arcDir + look.seed * 64.0;
    float angle = (look.arcDir + 0.5) / 64.0 * TAU;
    float2 out1 = float2(cos(angle), sin(angle));
    float rootMoving;
    float root = max(EdgeRadius(out1, look, rootMoving) * Wobble(out1, Unsettled(rootMoving, look), look), 0.035);
    float t = dot(xy, out1) - root * 0.97;
    float side = dot(xy, float2(-out1.y, out1.x));
    float reach = 0.30 + 0.55 * Hash(float2(id, 7.1));
    float led = reach * saturate(L / 0.07);
    float strobe = 1.5 * exp(-L * 7.0) + Bump(L, 0.38, 0.07, 1.0) + Bump(L, 0.63, 0.05, 0.6) + 0.12 * (1.0 - L);
    float3 hot = Heat(float3(0.86, 0.93, 1.0), look);
    float3 light = look.rimTint * exp(-dot(xy - out1 * root, xy - out1 * root) / 0.0025) * 1.5 * strobe;
    if (t < -0.01 || t > led) return light;
    float k = saturate(t / reach);
    float lateral = Kinked(t * 34.0, id) * 0.016 + Kinked(t * 10.0, id + 3.0) * 0.055 * k + Kinked(t * 3.2, id + 5.0) * 0.11 * k;
    float off = abs(side - lateral);
    float width = 0.0028 * (1.0 - 0.6 * k);
    float fade = pow(1.0 - k, 0.7);
    light += (hot * 7.0 * exp(-off * off / (width * width)) + look.rimTint * exp(-off / 0.03) * 0.35) * fade * strobe;
    // The fork.
    float at = reach * (0.22 + 0.35 * Hash(float2(id, 2.3)));
    if (t > at)
    {
        float ka = at / reach;
        float baseLat = Kinked(at * 34.0, id) * 0.016 + Kinked(at * 10.0, id + 3.0) * 0.055 * ka + Kinked(at * 3.2, id + 5.0) * 0.11 * ka;
        float sway = (Hash(float2(id, 4.7)) > 0.5 ? 1.0 : -1.0) * (0.45 + 0.6 * Hash(float2(id, 5.9)));
        float u = t - at;
        float lat2 = baseLat + u * sway + Kinked(u * 30.0, id + 9.0) * 0.014 + Kinked(u * 9.0, id + 11.0) * 0.03;
        float off2 = abs(side - lat2);
        float k2 = saturate(u / (reach * 0.45));
        light += (hot * 4.0 * exp(-off2 * off2 / (width * width * 0.5)) + look.rimTint * exp(-off2 / 0.025) * 0.2) * (1.0 - k2) * (1.0 - k2) * strobe;
    }
    return light;
}

// The bang as it pinches shut, in space itself: after the blast a train of huge slow waves rolls out, far past it, the first
// the tallest, each bending the sky it runs under, until space lies still. rs: how far out on the wave's plane. 0 otherwise.
float BangWave(float rs, WormholeLook look)
{
    if (look.stage <= 2.0) return 0.0;
    float q = saturate((look.stage - 2.0) / (AFTER_UNTIL - 2.0));
    float x = rs - 13.0 * (1.0 - pow(1.0 - q, 1.8));
    float train = smoothstep(0.5, -0.7, x) * exp(min(x, 0.0) / 8.0);
    return -sin(x * 2.5) * train * smoothstep(0.0, 0.05, q) * pow(1.0 - q, 0.9);
}

// The light its crests catch.
float3 BangGlow(float2 xy, float3 ray, WormholeLook look)
{
    if (look.stage <= 2.0) return float3(0.0, 0.0, 0.0);
    float2 dir;
    float rs = ShockR(xy, ray, look, dir);
    float wave = BangWave(rs, look), crest = saturate(wave);
    // Not a band of light: a sheen on the steep side of each wave, broken up like light on a swell at sea.
    float slope = saturate((BangWave(rs + 0.12, look) - wave) * -2.2);
    float broken = Cloud(float3(dir * (0.9 + 0.12 * rs), rs * 0.10 - look.time * 0.03));
    broken *= 0.35 + 1.1 * Cloud(float3(dir * 0.30 + 0.4, look.time * 0.03));
    return lerp(look.rimTint, float3(0.70, 0.84, 1.0), 0.22) * (slope * slope * 0.95 + crest * crest * crest * 0.18) * broken;
}

// How far space looks pushed outwards here, in radii: a pull and rolling ripples while it forms, a slow breathing while
// open, and a shock ring racing out after it has shut. The host bends what is behind by it.
float Warp(float r, float rs, WormholeLook look)
{
    float s = look.stage;
    float build = s < WARP_UNTIL ? s / WARP_UNTIL : s <= 1.0 ? lerp(1.0, 0.55, saturate((s - WARP_UNTIL) / (1.0 - WARP_UNTIL))) : s < 2.0 ? 0.55 + 0.4 * (s - 1.0) : 0.0;
    float ripples = sin(r * 22.0 - look.time * 7.0) * exp(-r * 2.0) * 0.030 + exp(-r * r * 5.0) * 0.07;
    // While it stands open, a bubble of bent space round it: a lens just outside the rim that breathes and slowly ripples.
    float standing = smoothstep(0.55, 1.0, s) * (s < 2.0 ? 1.0 - smoothstep(1.7, 2.0, s) : 0.0);
    ripples += standing * (0.045 * exp(-(r - 1.25) * (r - 1.25) / 0.16) * (0.85 + 0.15 * sin(look.time * 0.9))
                         + 0.012 * sin(r * 9.0 - look.time * 1.6) * exp(-abs(r - 1.3) * 2.2)) / max(build, 0.3);
    float shock = 0.0;
    if (s >= 2.0)
    {
        // Where it was, space keeps wobbling and slowly settles; the shock races away in half a second.
        float settle = saturate((s - 2.0) / (AFTER_UNTIL - 2.0));
        build = 0.9 * (1.0 - settle) * (1.0 - settle);
        // The shock wave: a thick band of bent space racing out to seven radii, bending everything it passes.
        float k = saturate((s - 2.0) / SHOCK_SPAN);
        float front = ShockFront(k);
        float width = 0.18 + 0.55 * k;
        float behind = front - rs;
        shock = 0.26 * pow(1.0 - k, 1.4) * (exp(-behind * behind / (width * width)) * sign(behind + 0.05)
              + 0.4 * exp(-(behind - width * 1.6) * (behind - width * 1.6) / (width * width)));
    }
    return ripples * build + shock + 0.17 * BangWave(rs, look);
}

// How hard space bends round the tear while it forms, 0..1: rising as space gathers, strongest as it rips and the ring races
// open, and gone by the time it stands open, where Warp's gentle breathing round the rim is all there is.
float TearEnvelope(float s) { return s < 1.0 ? smoothstep(0.10, WARP_UNTIL + 0.02, s) * (1.0 - smoothstep(0.55, 0.97, s)) : 0.0; }

// Space round the forming tear bends light as a great mass does. Light passing close by is bent in towards it, so what is
// behind is seen pushed outwards and stretched round it into arcs; what lies straight behind it is smeared into a ring, and
// inside that ring it shows again, turned over. The spin drags it round as well, more the closer in. xy: a point of the
// mouth's plane; spin: which way the cloud turns (1 or -1); bend: 0..2 (effects.json TearBend).
// Returns how far to move that point to find what is seen there, in radii: none far out, so it never ends at the mesh's edge.
float2 TearShift(float2 xy, float spin, WormholeLook look, float bend)
{
    float k = TearEnvelope(look.stage) * bend;
    if (k <= 0.0) return float2(0.0, 0.0);
    float r = length(xy);
    float mass = 0.55 * k;                                   // the ring's radius squared, in radii: some three quarters at its height
    float reach = 1.0 - smoothstep(2.0, 6.0, r);             // a point mass would bend all the sky; this lets go well inside the mesh
    float inwards = mass * r / (r * r + 0.0225) * reach;     // softened in the middle (0.15 radii), where it would run to infinity
    float twist = spin * 0.45 * mass / (r * r + 0.35) * reach;
    float2 dir = xy / max(r, 1e-4);
    return Turn(dir, twist) * (r - inwards) - xy;
}

// The glowing tear itself. d = distance outside the edge, in radii.
float3 Rim(float d, float2 dir, WormholeLook look)
{
    // Plasma, not a neon tube: hot spots crawl along it.
    float c = Cloud(float3(dir * 0.9 + 0.5, look.time * 0.13));
    float flicker = 0.35 + 1.5 * c * c;
    float a = abs(d);
    float core = exp(-a * a / (0.0042 * 0.0042)) * 9.0;
    float body = exp(-a / 0.010) * 2.2;
    float glow = exp(-a / (d > 0.0 ? 0.060 : 0.045)) * 0.34;
    float3 white = Heat(lerp(look.rimTint, float3(1.0, 1.0, 1.0), 0.86), look);
    return (white * core + lerp(look.rimTint, white, 0.45) * body + look.rimTint * glow) * flicker * (1.0 + 1.6 * look.burst) * (1.0 - 0.87 * Dark(look.stage));
}

// Filaments thrown off the tear, swept round as they leave. d >= 0.
float3 Corona(float d, float2 dir, float sweep, WormholeLook look)
{
    float2 around = Turn(dir, d * sweep + look.time * 0.012);
    float hair = 0.6 * Threads(float3(around * 1.6 + 0.5, d * 0.80 - look.time * 0.035), 3.0)
               + 0.4 * Threads(float3(around * 3.3 + 0.2, d * 1.30 - look.time * 0.050), 4.0);
    float lock = Cloud(float3(around * 0.42 + 0.5, d * 0.10 - look.time * 0.022));
    float reach = 0.024 + 0.062 * lock * lock + 0.22 * look.burst;
    float fade = exp(-d / reach);
    float mist = lock * exp(-d / 0.11) * 0.10;
    return look.rimTint * (hair * (0.25 + 0.75 * lock) * fade * 1.9 + mist) + Heat(float3(0.6, 0.85, 1.0), look) * hair * hair * hair * fade * fade * 1.4;
}

// The whole mouth as seen at one point of its plane. xy: the point; ray: where the eye looks, in tunnel space.
// front: 1 when looking in, 0 when looking from behind, where the opening is only a lens.
// Returns light and, in w, how much of what is behind is covered.
// A slow storm of cloud spinning round the rim: a fat torus of the game's cloud noise, thicker outside, with feather
// streaks swept round it, glowing blue where the rim lights it. Marched along the eye's ray through a slab round the
// mouth's plane, starting where the ray crosses that plane, so it is a real volume seen from any side (all but nearly
// edge on, where the slab is out of the opening surface's reach). Returns light, and in w how much it hides behind it.

float4 CloudRing3(float3 o, float3 ray, WormholeLook look, float strength, float side)
{
    float2 xy = o.xy;
    if (strength <= 0.01) return float4(0.0, 0.0, 0.0, 0.0);
    const float H = 1.1, REACH = 2.1;           // the slab holds every layer, tilt and wobble included
    // A ray that never comes within reach of the ring (seen across the plane) costs nothing.
    float across = length(ray.xy);
    if (across > 1e-4 && abs(xy.x * ray.y - xy.y * ray.x) / across > REACH + 1.0) return float4(0.0, 0.0, 0.0, 0.0);
    // Across the slab |z| < H, wherever along the ray it starts (so any surface that starts it gives the same result).
    float tA = -9.0, tB = 9.0;
    if (abs(ray.z) > 1e-3)
    {
        float a = (-H - o.z) / ray.z, b = (H - o.z) / ray.z;
        tA = max(min(a, b), -30.0); tB = min(max(a, b), 30.0);
    }
    else if (abs(o.z) > H) return float4(0.0, 0.0, 0.0, 0.0);
    else { tA = -30.0; tB = 30.0; }
    // And only inside the cylinder the cloud fills: short steps, so its thin skins are never stepped over.
    if (across > 1e-4)
    {
        float mid = -dot(xy, ray.xy) / (across * across);
        float2 near1 = xy + ray.xy * mid;
        float half1 = sqrt(max((REACH + 0.9) * (REACH + 0.9) - dot(near1, near1), 0.0)) / across;
        tA = max(tA, mid - half1); tB = min(tB, mid + half1);
        if (tB <= tA) return float4(0.0, 0.0, 0.0, 0.0);
    }
    // And only what is before the eye, and before anything solid: from inside a ship that flies through the ring, the hull hides
    // it, and it shows through the windows. (What lay behind the eye was added in as well.)
    tA = max(tA, look.sees.x); tB = min(tB, look.sees.y);
    if (tB <= tA) return float4(0.0, 0.0, 0.0, 0.0);
    const int STEPS = 22;
    float stride = (tB - tA) / float(STEPS);
    float dirSpin = look.way < -0.5 ? -1.0 : 1.0;
    float3 light = float3(0.0, 0.0, 0.0);
    float trans = 1.0;
    for (int i = 0; i < STEPS; i++)
    {
        float t = tA + (float(i) + look.dither) * stride;
        float3 p = o + ray * t;
        float rhoW = length(p.xy);
        if (rhoW < 0.25 || rhoW > REACH + 0.9) continue;
        // One body, the same front and back: a torus of gas round the rim, centred on the mouth's plane, with twin flanges
        // curving from its top and bottom out to the plane. It is measured from the ring's own edge at this angle, so
        // while the ring tears open (or gives way) the torus follows its ragged points, and only rounds out as it steadies.
        float ringR = 1.0;
        if (abs(look.stage - 1.0) > 0.002)
        {
            float mv;
            ringR = EdgeRadius(p.xy / max(rhoW, 1e-3), look, mv);
            if (ringR < 0.06) continue;
        }
        float rho = rhoW / ringR;
        float zN = p.z / max(ringR, 0.35);
        if (rho < 0.80) continue;
        // Everything thins to nothing well before the march's outer reach: no edge line, however bright.
        // (From early on, and slowly: seen from the side it must end like smoke, never along a line.)
        float outer = 1.0 - smoothstep(1.15, REACH + 0.70, rho);
        outer *= outer * (1.0 - smoothstep(0.25, 0.80, abs(p.z)));
        float density = 0.0;
        float3 col = float3(0.0, 0.0, 0.0);
        const float TUBE = 0.27;
        float zf = zN;
        float glowR = exp(-(rho - 1.0) * 2.4) * (1.0 + 2.0 * look.burst);
        // The opening's ripples, come up over the rim: round the tube and out along the flanges, fading as they go.
        float turned = abs(atan2(zN, (1.0 + TUBE) - rho));                       // 0 at the rim, a quarter turn at the tube's top
        float way1 = turned < 1.5708 ? 1.0 + turned * TUBE : rho + 1.5708 * TUBE - TUBE;
        float wave;
        Ripple(p.xy, (way1 - rho) * ringR, look, wave);
        wave *= exp(-max(way1 - 1.0, 0.0) / 0.50);
        float glint = max(1.0 + 0.75 * wave, 0.2);
        // The torus: gas flowing round the tube (over the rim and into the throat at an entrance, out over it at an exit)
        // and swirling round the ring as it goes.
        {
            float2 tq = float2(rho - (1.0 + TUBE), zN);
            float shellOff = length(tq) - TUBE * (1.0 + 0.16 * wave);
            float lip = exp(-shellOff * shellOff / (0.05 * 0.05));
            if (lip > 0.01)
            {
                float around = atan2(tq.y, tq.x);
                float2 sw = Turn(p.xy / max(rhoW, 1e-3), look.time * 0.18 * dirSpin);
                float flowL = Threads(float3(sw * 0.38, around * 0.32 - look.time * 0.28 * dirSpin), 5.0);
                float bodyL = Cloud(float3(sw * 0.2 + 0.7, around * 0.25 - look.time * 0.12 * dirSpin));
                float d = lip * (0.3 + 0.7 * flowL) * saturate(bodyL * 1.6 - 0.4) * 1.1;
                density += d;
                float hotL = exp(-max(rho - 1.0, 0.0) * 3.0);
                col += lerp(look.deepTint, look.rimTint * 1.3, saturate(hotL)) * (0.35 + 1.8 * hotL) * d * 1.4 * glint
                     + lerp(look.rimTint, float3(0.8, 0.9, 1.0), 0.45) * flowL * lip * hotL * 0.45;
            }
        }
        if (rho < 0.98) { density *= strength * outer; light += trans * col * strength * outer * stride; trans *= exp(-density * stride * 2.4); continue; }
        // The funnel's skin: a thin sheet of gas with streaks spiralling down it into the hole (out of it at an exit).
        {
            // Twin flanges: from the torus's top and bottom, curving out and down to meet in the plane.
            float flangeH = TUBE * exp(-max(rho - (1.0 + TUBE), 0.0) / 0.42);
            float offF = abs(zN) - flangeH * (1.0 + 0.16 * wave);
            // A skin by the ring, loose gas further out: a thin sheet seen along its length shows as a hard edge.
            float loose = 0.06 + 0.22 * smoothstep(1.1, 1.9, rho);
            float sheet = exp(-offF * offF / (loose * loose)) * pow(0.05 / loose, 0.7) * exp(-(rho - 1.0) * 1.1) * smoothstep(1.0 + TUBE * 0.6, 1.0 + TUBE * 1.2, rho);
            if (sheet > 0.01)
            {
                float lr = log(rho);
                float2 sw = Turn(p.xy / rho, lr * 2.6 + look.time * 0.22 * dirSpin);
                float streak = Threads(float3(sw * 0.33, lr * 0.32 - look.time * 0.06 * dirSpin), 6.0);
                float body = Cloud(float3(sw * 0.18 + 0.4, lr * 0.2 - look.time * 0.03 * dirSpin));
                float d = sheet * (0.25 + 0.75 * streak) * saturate(body * 1.6 - 0.35) * 0.9;
                density += d;
                col += lerp(look.deepTint, look.rimTint * 1.2, saturate(glowR)) * (0.3 + 1.6 * glowR) * d * 1.4 * glint
                     + lerp(look.rimTint, float3(0.78, 0.9, 1.0), 0.4) * streak * sheet * glowR * 0.5;
            }
        }
        // Three bands of cloud, each its own torus: inner fast, outer slow, each tilted a little and slowly wobbling,
        // so the layers slide past one another as they spin.
        for (int L = 0; L < 3; L++)
        {
            float fl = float(L);
            float rc = 1.18 + 0.30 * fl;
            float thick = 0.13 + 0.05 * fl;
            float tiltA = look.time * (0.07 + 0.03 * fl) + fl * 2.1 + look.seed;
            float z = zf + dot(p.xy, float2(cos(tiltA), sin(tiltA))) * (0.04 + 0.03 * fl);
            float2 tor = float2(rho - rc, z * 1.3);
            float body = exp(-dot(tor, tor) / (thick * thick));
            if (body < 0.008) continue;
            float spin = look.time * (0.55 - 0.16 * fl) * dirSpin;
            float2 w = Turn(p.xy, -spin + z * 0.8 + fl * 1.7);
            float gas = Cloud(float3(w * (0.21 - 0.03 * fl) + fl * 0.37, z * 0.4 + look.time * 0.012));
            float feather = Threads(float3(Turn(w, rho * 1.6) * 0.42 + fl * 0.2, z * 0.3 + look.time * 0.01), 5.0);
            float d = body * saturate(gas * 1.7 - 0.6) * (1.0 - 0.18 * fl);
            float glow = exp(-(rho - 1.0) * 2.4) * (1.0 + 2.0 * look.burst);
            density += d;
            col += lerp(1.0, glint, 0.7) * (lerp(look.deepTint * 0.9, look.rimTint * 1.25, saturate(glow)) * (0.25 + 1.4 * glow) * d * 1.6
                  + lerp(look.rimTint, float3(0.75, 0.88, 1.0), 0.4) * feather * body * glow * (0.55 - 0.12 * fl));
        }
        density *= strength * outer;
        light += trans * col * strength * outer * stride;
        trans *= exp(-density * stride * 2.4);
    }
    return float4(light, 1.0 - trans);
}

// The filaments of the edge as seen at another point of view (another depth): for the layers that give the flare depth.
float3 CoronaLayer(float2 xy, float sweep, float gain, float shift, WormholeLook look)
{
    float r = max(length(xy), 1e-4);
    float2 dir = xy / r;
    float moving;
    float R = EdgeRadius(dir, look, moving);
    if (R < 0.3) return float3(0.0, 0.0, 0.0);
    float d = r - R * Wobble(dir, Unsettled(moving, look), look);
    if (d < 0.0 || d > 1.0) return float3(0.0, 0.0, 0.0);
    look.time += shift * 40.0;
    // (It rises softly from its own edge: that one isn't hidden under the bright line, seen from aside it stands well clear of it.)
    return Corona(d, Turn(dir, shift), sweep, look) * smoothstep(0.0, 0.09, d) * smoothstep(1.0, 0.3, d) * smoothstep(0.35, 1.0, R) * gain;
}

float4 CloudRing(float2 xy, float3 ray, WormholeLook look, float strength, float side) { return CloudRing3(float3(xy, 0.0), ray, look, strength, side); }
float3 ShockVolume(float2 xy, float3 ray, float k, WormholeLook look, float side) { return ShockVolume3(float3(xy, 0.0), ray, k, look, side); }

// ---- Dark dust drawn in ----
// An entrance (and a station gate) draws fine soot in out of the space round it: thin dark streaks that wind inwards along
// the same spiral as the funnel's own, faster the closer they come, and dive over the lip into the hole. An exit pours out
// and takes nothing in. The dust doesn't shine: it shows dark against the sky, and against the bright rim as it crosses it,
// and here and there a grain catches the ring's light and glints. It lies in a thin sheet in front of the opening that rises
// gently with the distance, so from the side it is a shallow funnel and not a disc.
#define DUST_REACH 6.5    // how far out it is drawn from, in radii (well inside both the opening's surface and the cards)
#define DUST_TOP 2.1      // and how far in front of the plane it may stand

// How much of it there is at a stage: none until the ring is nearly whole, thinning away as it gives way.
float DustOn(WormholeLook look)
{
    if (look.way < -0.5 || look.ride > 0.5) return 0.0;
    float s = look.stage;
    return s <= 1.0 ? smoothstep(0.50, 1.0, s) : s < 2.0 ? 1.0 - smoothstep(1.15, 1.80, s) : 0.0;
}

// Marched along the eye's ray like the cloud (o, ray as CloudRing3 has them, the true way the eye looks; the front, where the
// dust comes from, is z < 0), so whichever surface starts it gives the same. Returns the light of its glints, and in w how much
// of what is behind it hides. strength: 0..2 (effects.json Dust).
float4 DustVolume(float3 o, float3 ray, WormholeLook look, float strength)
{
    strength *= DustOn(look);
    if (strength <= 0.001) return float4(0.0, 0.0, 0.0, 0.0);
    float across = length(ray.xy);
    if (across > 1e-4 && abs(o.x * ray.y - o.y * ray.x) / across > DUST_REACH) return float4(0.0, 0.0, 0.0, 0.0);
    float tA = -40.0, tB = 40.0;
    if (abs(ray.z) > 1e-3)
    {
        float a = (-DUST_TOP - o.z) / ray.z, b = (0.05 - o.z) / ray.z;
        tA = max(min(a, b), -40.0); tB = min(max(a, b), 40.0);
    }
    else if (o.z < -DUST_TOP || o.z > 0.05) return float4(0.0, 0.0, 0.0, 0.0);
    if (across > 1e-4)
    {
        float mid = -dot(o.xy, ray.xy) / (across * across);
        float2 near1 = o.xy + ray.xy * mid;
        float half1 = sqrt(max(DUST_REACH * DUST_REACH - dot(near1, near1), 0.0)) / across;
        tA = max(tA, mid - half1); tB = min(tB, mid + half1);
    }
    // Only before the eye and before anything solid; and not the dust right at the eye, which would be a smudge on the screen.
    tA = max(tA, look.sees.x + 0.15); tB = min(tB, look.sees.y);
    if (tB <= tA) return float4(0.0, 0.0, 0.0, 0.0);
    const int STEPS = 12;
    float stride = (tB - tA) / float(STEPS);
    float flow = look.time * 0.30;                            // inwards, in the log of the radius each second: faster further in
    float3 glints = lerp(look.rimTint, float3(1.0, 0.95, 0.88), 0.55);
    float3 light = float3(0.0, 0.0, 0.0);
    float trans = 1.0;
    for (int i = 0; i < STEPS; i++)
    {
        float t = tA + (float(i) + look.dither) * stride;
        float3 p = o + ray * t;
        float rho = length(p.xy);
        if (rho < 0.5 || rho > DUST_REACH) continue;
        float h = -p.z, out1 = max(rho - 1.0, 0.0);
        // The sheet: as thin as a veil by the ring, looser further out, the same amount of dust through it everywhere.
        float centre = 0.22 * max(rho - 0.85, 0.0), thick = 0.06 + 0.08 * out1;
        float sheet = exp(-(h - centre) * (h - centre) / (thick * thick)) * 0.10 / thick;
        float shape = sheet * (1.0 - smoothstep(DUST_REACH * 0.45, DUST_REACH * 0.95, rho)) * smoothstep(0.55, 0.95, rho) * smoothstep(-0.04, 0.02, h)
                    * smoothstep(0.15, 0.6, t - look.sees.x);
        if (shape < 0.01) continue;
        float lr = log(rho);
        // Along a streak the spiral's own angle stays the same (CloudRing3's funnel winds the same way), and the dust runs in down it.
        float2 sw = Turn(p.xy / rho, lr * 2.6);
        float v = lr + flow;
        float streak = Threads(float3(sw * 1.4 + 0.2, v * 0.16 + 0.37), 9.0);
        float clump = saturate(Cloud(float3(sw * 0.28 + 0.6, v * 0.06 + 0.11)) * 1.9 - 0.55);
        if (streak * clump < 0.01) continue;
        float grain = 0.5 + 0.5 * Cloud(float3(sw * 3.1 + 0.4, v * 0.85 + h * 0.6));
        float d = shape * streak * clump * grain * (0.45 + 0.55 * exp(-out1 * 0.7)) * strength;
        // The ring lights what is near it: a faint sheen on the dust, and the odd grain that flashes as it tumbles.
        float lit = exp(-out1 * 1.3);
        float2 at = float2(atan2(sw.y, sw.x) * 57.3, v * 55.0), f = frac(at) - 0.5;
        float luck = Hash(floor(at) + look.seed * 7.0);
        float glint = smoothstep(0.96, 1.0, luck) * exp(-dot(f, f) * 28.0) * (0.55 + 0.45 * sin(look.time * (4.0 + 40.0 * luck) + luck * 90.0));
        light += trans * (look.rimTint * 0.05 * d + glints * glint * streak * shape * strength * 6.0) * lit * stride;
        trans *= exp(-d * stride * 9.0);
    }
    return float4(light, 1.0 - trans);
}

// The dust with the rest of what one surface draws: in front of it for those who look in, behind it for those who look from its
// back. side: as MouthCore has it.
float4 WithDust(float4 v, float3 o, float3 ray, WormholeLook look, float strength, float side)
{
    if (strength <= 0.0) return v;
    float4 dust = DustVolume(o, ray, look, strength);
    float cover = 1.0 - (1.0 - v.w) * (1.0 - dust.w);
    return side > 0.0 ? float4(v.rgb * (1.0 - dust.w) + dust.rgb, cover) : float4(v.rgb + dust.rgb * (1.0 - v.w), cover);
}

// The cloud body and the shock wave are drawn exactly once along every line of sight: from the mouth's flat surface
// when the line crosses it steeply, and from two upright cards through the axis (FieldMesh.Cards) when it runs near
// edge on, where the flat surface can't reach both halves. The march gives the same result whichever surface starts
// it, so the hand-over is invisible.
#define CARD_SPLIT 0.25
// How much of it the flat surface draws for this line of sight; the cards draw the rest, so neither ends in a line.
float FromSurface(float rayZ) { return smoothstep(CARD_SPLIT - 0.06, CARD_SPLIT + 0.06, abs(rayZ)); }
// How much the opening may bend what is behind it, for this line of sight. What it bends it lays over the scene as a solid
// layer, and the game averages that with the cards' cloud instead of putting the cloud on top: a dark lens with an edge of its
// own, right through the cloud. So there is none of it left where the cards begin to draw.
float MayBend(float rayZ) { return smoothstep(CARD_SPLIT + 0.06, CARD_SPLIT + 0.50, abs(rayZ)); }   // (a long, gentle fade: seen nearly edge on it never pops)

// How much of the cloud body there is: a faint wisp when space first tears, thickening as the ring steadies, thinning as
// it gives way.
float Stood(WormholeLook look) { return look.stage <= 1.0 ? 0.06 + 0.94 * pow(smoothstep(WARP_UNTIL, 1.0, look.stage), 2.2) * step(WARP_UNTIL, look.stage) : 1.0 - smoothstep(1.2, 1.85, look.stage); }

// How unsteady it is at a stage, 0..1: burning orange while it is torn open, settling to blue as the ring steadies; going
// back through violet to orange as it fails. The bang itself is blue-white. Same curve as MouthCycle.Unsteady.
float Unsteady(float s) { return s < 1.0 ? 1.0 - smoothstep(0.58, 0.98, s) : s <= 2.0 ? smoothstep(1.08, 1.70, s) : 0.0; }

// Which parts of it turn first, 0 (first) .. 1: broad tongues swept round with the cloud, not spokes.
float Patch(float2 xy, WormholeLook look)
{
    float a = atan2(xy.y, xy.x) + 1.5 * length(xy) * (look.way < -0.5 ? -1.0 : 1.0) - look.time * 0.22 + look.seed;
    return saturate(0.5 + 0.30 * sin(a + 0.8 * sin(look.time * 0.31)) + 0.20 * sin(2.0 * a + 1.9 - look.time * 0.13)
                  + 0.35 * (Cloud(float3(xy * 0.22 + 0.4, look.time * 0.03)) - 0.5));
}

// Its colours. From the front, blue when steady and orange when not, the change licking round it in patches (dir: which way
// round); from behind always ember orange. Blended through the edge-on view; a station gate is the same both ways.
void SideTint(inout WormholeLook look, float trueRayZ, float patch1)
{
    float hot = Unsteady(look.stage);
    hot = smoothstep(0.0, 1.0, hot * 1.9 - patch1 * 0.9);
    float3 violet = float3(0.58, 0.32, 0.86), orange = float3(1.0, 0.40, 0.10);
    look.rimTint = hot < 0.5 ? lerp(look.rimTint, violet, hot * 2.0) : lerp(violet, orange, hot * 2.0 - 1.0);
    look.deepTint = lerp(look.deepTint, float3(0.20, 0.050, 0.025), hot);
    float toFront = abs(look.way) < 0.5 ? 1.0 : smoothstep(-0.12, 0.12, trueRayZ) * (1.0 - EMBER);
    look.rimTint = lerp(lerp(float3(1.0, 0.42, 0.12), float3(0.95, 0.15, 0.035), EMBER), look.rimTint, toFront);
    look.deepTint = lerp(float3(0.10, 0.025, 0.01), look.deepTint, toFront);
    // Before any of that, from every side: blood red, all but black.
    float blood = smoothstep(0.0, 1.0, Dark(look.stage) * 1.7 - patch1 * 0.7);
    look.rimTint = lerp(look.rimTint, float3(0.34, 0.004, 0.010), blood);
    look.deepTint = lerp(look.deepTint, float3(0.050, 0.002, 0.005), blood);
}

// The volumes seen from a point p of one of the cards (onYZ: the card in the plane x = 0, else y = 0), ray in the
// mouth's own frame (not mirrored). Only near edge on, and only on the card the ray crosses squarely.
float4 CardVolume(float3 p, float3 ray, WormholeLook look)
{
    float mine = 1.0 - FromSurface(ray.z);
    if (mine <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float side = abs(look.way) < 0.5 ? 1.0 : (ray.z >= 0.0 ? 1.0 : -1.0);
    SideTint(look, ray.z, 0.5);
    look.burst += Flare(look.stage);   // as the opening has it
    float3 o = p; float3 r = ray;
    if (abs(look.way) < 0.5 && ray.z < 0.0) { o.z = -o.z; r.z = -r.z; }   // a gate is the same from either side
    float4 v = CloudRing3(o, r, look, Stood(look) * mine, side);
    if (look.stage > 2.0 && look.sees.y > 0.0) v.rgb += ShockVolume3(o, r, saturate((look.stage - 2.0) / SHOCK_SPAN), look, side) * mine;
    return WithDust(v, o, r, look, DUST * mine, side);
}

float4 MouthCore(float2 xyPlane, float3 ray, float front, WormholeLook look, int steps)
{
    float side = front > 0.5 ? 1.0 : -1.0;
    // One body seen from either side: from behind it is the dark side, ember orange on black (cloud, glow, filaments; the
    // electric edge stays white-hot), blending smoothly through the edge-on view. A station gate is the same both ways.
    SideTint(look, ray.z * side, Patch(xyPlane, look));
    // Near edge on the cards draw the cloud body and the shock wave instead (CardVolume).
    float volumes = FromSurface(ray.z);
    float2 xy = xyPlane;
    // The cloud and the waves are one body in space, not a mirrored pair: they are looked through the way the eye really looks.
    float3 through = float3(ray.xy, ray.z * side);
    float r = max(length(xy), 1e-4);
    // The surface reaches far out for the shock wave and for side views of the cloud ring; until the shock comes, only
    // the ring is drawn out there.
    // The cloud storm grows with the ring: a faint wisp when space first tears, thickening as the ring steadies; it
    // thins away as the ring gives way.
    float stood = Stood(look) * volumes;
    // (Before the far part is told from the near: a standing ring flares a little all the time, and a cloud brighter on one
    // side of that line than on the other shows it as a hard circle.)
    float flare = Flare(look.stage) + look.burst;
    look.burst = flare;
    if (r > 2.05)
    {
        // Out here there is only the cloud ring and, once it has shut, the shock wave.
        float4 far1 = CloudRing(xyPlane, through, look, stood, side);
        if (look.stage > 2.0)
            far1.rgb += ShockVolume(xyPlane, through, saturate((look.stage - 2.0) / SHOCK_SPAN), look, side) * volumes + BangGlow(xyPlane, through, look);
        return WithDust(far1, float3(xyPlane, 0.0), through, look, DUST * volumes, side);
    }
    float2 dir = xy / r;

    // The edge, held by points that each tear at their own time: ragged where it is still tearing, d = outside it in radii.
    float moving;
    float R = EdgeRadius(dir, look, moving);
    // Restless whenever it isn't simply holding open (the stage arrives packed, so 1 is only nearly 1).
    float unsettled = Unsettled(moving, look);
    float open = step(0.002, R);
    float d = open > 0.0 ? r - R * Wobble(dir, unsettled, look) : r;
    float inside = open * smoothstep(0.006, -0.006, d);

    // Before it has torn, only a faint glow where space is gathering. Hottest where it is tearing.
    // Burning unevenly: stretches of the edge flare white while others smoulder, and the stretches crawl.
    float burn = Cloud(float3(dir * 2.2 + 0.4, look.time * 0.35 + r * 0.5));
    float uneven = lerp(1.0, 0.15 + 1.9 * burn * burn, unsettled > 0.0 ? 0.85 : 0.45);
    float3 light = open > 0.0 ? Rim(d, dir, look) * (0.55 + 1.6 * moving) * uneven : look.rimTint * exp(-r * r * 40.0) * 2.5 * flare * (1.0 - 0.80 * Dark(look.stage));
    light += Bolt(xy, look);
    light += look.rimTint * exp(-r * r * 9.0) * 0.10 * saturate(1.2 - look.stage) * smoothstep(0.0, WARP_UNTIL, look.stage);
    // Space being gathered: a faint, broken shimmer drawn inwards, strongest just before it tears.
    float s0 = look.stage;
    float gather = s0 < WARP_UNTIL ? s0 / WARP_UNTIL : s0 < 0.55 ? 1.0 - (s0 - WARP_UNTIL) / (0.55 - WARP_UNTIL) : 0.0;
    if (s0 > 2.0) gather = 0.6 * pow(1.0 - saturate((s0 - 2.0) / (AFTER_UNTIL - 2.0)), 2.0);   // the settling after it shuts
    if (gather > 0.0)
    {
        float bands = pow(0.5 + 0.5 * sin(r * 14.0 + look.time * 5.0 + CloudNoise(float3(dir * 0.8, look.time * 0.1)) * 7.0), 6.0);
        float broken = Cloud(float3(dir * 1.3 + 0.2, r * 1.5 - look.time * 0.25));
        light += look.rimTint * bands * broken * broken * exp(-r * 1.6) * smoothstep(1.5, 0.2, r) * gather * (0.30 + 0.45 * Dark(s0));
    }
    // The shock ring it leaves when it pinches shut.
    if (look.stage > 2.0)
    {
        // The shock wave as it pinches shut: a blinding flash, then a vast rippling sheet of cloudy gas tearing outwards
        // on its own tilted plane (ShockVolume).
        float k = saturate((look.stage - 2.0) / SHOCK_SPAN);
        float flash = exp(-r * r * (2.0 + 30.0 * k)) * pow(1.0 - saturate(k * 3.0), 3.0) * 6.0;
        light += lerp(look.rimTint, float3(0.85, 0.93, 1.0), 0.65) * flash + ShockVolume(xyPlane, through, k, look, side) * volumes + BangGlow(xyPlane, through, look);
    }
    float cover = saturate(dot(light, float3(0.2, 0.35, 0.45)));
    // Dark energy: it doesn't shine, it swallows. A ragged darkness gathers where it will tear and bleeds out round it,
    // putting out the stars behind, in slow tongues that reach and draw back.
    float dark = Dark(s0) * smoothstep(0.06, 0.34, s0);
    if (dark > 0.0)
    {
        float tongues = Cloud(float3(Turn(dir, r * 1.1 - look.time * 0.10) * 0.55 + 0.1, r * 0.35 - look.time * 0.09));
        float reach = 0.26 + 0.85 * tongues * tongues;
        cover = max(cover, dark * 0.94 * exp(-pow(max(d, 0.0) / reach, 1.4)) * (1.0 - smoothstep(1.5, 2.0, r)));
    }

    if (d < 0.012)
    {
        // From behind it looks the same, a funnel going in, but dark grey-red inside: the wrong side of a one-way door.
        WormholeLook inner = look;
        if (front < 0.5 || EMBER > 0.5)
        {
            inner.deepTint = float3(0.09, 0.015, 0.015);
            inner.rimTint = float3(0.30, 0.05, 0.04);
            inner.lightTint = float3(0.42, 0.08, 0.06);
        }
        // Seen through the surface across it: the ripples bend the way in, gather its light on their crests like water over
        // sand, and catch a breath of the ring's own light. By the ring it starts to turn up into the torus.
        float height;
        float2 lean = Ripple(xy, 0.0, look, height);
        float edge = min(d, 0.0);
        float2 tilt = lean + dir * 0.55 * exp(edge / 0.10);
        // (Right at the eye the surface lets go, or the whole view would rock as it is crossed.)
        float settled = smoothstep(0.0, 0.9, look.eyeOut);
        tilt *= settled; height *= settled;
        float3 bent = normalize(ray + float3(tilt * 0.060, 0.0));
        // From afar, a funnel of gas. As the eye comes up to it, the tunnel itself: the very one the ride shows, at the same
        // place, so going through the plane changes nothing.
        float near1 = front > 0.5 || FROM_BEHIND > 0.5 ? 1.0 - smoothstep(0.9, 3.1, look.eyeOut) : 0.0;
        float3 within = float3(0.0, 0.0, 0.0);
        if (near1 < 1.0) within = Interior(float3(xy + tilt * 0.022, 0.0), bent, inner, steps);
        if (near1 > 0.0)
        {
            WormholeLook ride = look;
            ride.ride = 1.0; ride.bend = 0.0; ride.burst = 0.0;
            if (STORM > 0.5) StormTints(ride);
            float gone;
            float2 from = IntoThroat(xy + tilt * 0.012);
            bent = normalize(ray + float3(tilt * 0.016, 0.0));   // far down a straight tunnel a little bending goes a long way
            // An entrance is the tunnel's back end; an exit its front end, and the tunnel lies the other way round.
            // Into its back one goes as into an entrance, seen the other way round.
            bool behind = FROM_BEHIND > 0.5 && front < 0.5, leaving = look.way < -0.5 && !behind;
            float3 at1 = float3(leaving || behind ? -from.x : from.x, from.y, look.tunnelZ);
            float3 to1 = leaving ? float3(-bent.x, bent.y, -bent.z) : float3(behind ? -bent.x : bent.x, bent.yz);
            float3 ahead1 = Tunnel(at1, to1, PlanRoute(ride), ride, leaving ? -1e4 : look.tunnelZ - 1e-3, leaving ? look.tunnelZ + 1e-3 : 1e4, gone);
            within = lerp(within, ahead1 * TUNNEL_GAIN, near1);
        }
        within = lerp(within, look.rimTint * dot(within, float3(0.5, 0.7, 0.6)) * 1.8, 0.96 * dark);   // nothing but red in there at first
        light += within * max(1.0 + 0.34 * height, 0.2) * inside * (front < 0.5 ? lerp(0.6, 1.0, near1) : 1.0) * (1.0 - 0.55 * dark);   // and darker from behind, and at first
        float crest = saturate(height);
        light += lerp(look.rimTint, Heat(float3(0.80, 0.92, 1.0), look), 0.30) * crest * crest * (0.016 + 0.055 * exp(edge / 0.40)) * inside;
        // Gloss: the inside of the edge is a curved, glassy surface. A sheen just inside it, and a highlight that catches
        // the light from one side and slowly slides round. (No second bright line: it read as a double ring.)
        if (d < 0.0)
        {
            float angle = atan2(dir.y, dir.x);
            float sheen = exp(d / 0.06) * inside;
            float catchLight = pow(saturate(dot(dir, float2(-0.55, 0.83)) * 0.5 + 0.5), 7.0)
                             + 0.6 * pow(0.5 + 0.5 * cos(angle - look.time * 0.23 - 2.0), 14.0);
            float3 gloss = lerp(look.rimTint, Heat(float3(0.92, 0.96, 1.0), look), 0.55);
            light += gloss * sheen * (0.08 + 0.75 * catchLight) * smoothstep(0.35, 1.0, R);
        }
        cover = max(cover, inside);
    }
    if (d > -0.004 && open > 0.0)
    {
        // The filaments grow where it has opened, and thrash as it closes.
        float thrash = look.stage > 1.0 ? 1.0 + 1.5 * (look.stage - 1.0) : 1.0;
        // Everything drawn only near the ring fades to nothing before the far zone begins (r 2.05): no seam, at any angle.
        float nearFade = 1.0 - smoothstep(1.55, 2.0, r);
        float3 corona = Corona(max(d, 0.0), dir, 0.9 * thrash, look) * smoothstep(1.0, 0.35, d) * smoothstep(0.35, 1.0, R) * 0.7 * nearFade;
        // Depth: two more veils of filaments a little behind the plane and a little in front, each seen along the eye's
        // ray, so they slide against each other as you move round it, dimmer and deeper-coloured the further back.
        if (abs(ray.z) > 0.15)
        {
            corona += CoronaLayer(xy + ray.xy / ray.z * 0.20, 1.6 * thrash, 0.20, 0.37, look) * lerp(float3(1.0, 1.0, 1.0), look.deepTint * 3.0, 0.35) * nearFade;
            corona += CoronaLayer(xy - ray.xy / ray.z * 0.10, -0.7 * thrash, 0.13, 0.71, look) * nearFade;
        }
        light += corona;
        cover = max(cover, saturate(dot(corona, float3(0.25, 0.35, 0.40))) * 0.6);
    }
    // The cloud storm round the rim, over everything behind it (only while the ring stands; it thins as it gives way).
    float4 storm = CloudRing(xyPlane, through, look, stood, side);
    light = light * (1.0 - storm.w) + storm.rgb;
    cover = 1.0 - (1.0 - cover) * (1.0 - storm.w);
    return WithDust(float4(light, cover), float3(xyPlane, 0.0), through, look, DUST * volumes, side);
}

// How far the opening's surface reaches (FieldMesh.Outer): what it draws fades out softly before that edge, so a wave or
// cloud seen at a grazing angle never ends in a hard line.
#define SURFACE_OUTER 14.0

// The whole mouth as seen at one point of its plane (MouthCore), faded out towards the edge of its surface.
float4 Mouth(float2 xy, float3 ray, float front, WormholeLook look, int steps)
{
    float edge = 1.0 - smoothstep(SURFACE_OUTER * 0.7, SURFACE_OUTER * 0.98, length(xy));
    return MouthCore(xy, ray, front, look, steps) * edge;
}

// ---- The streamers off a ship in the tunnel (Game/Effects/Streamers.cs) ----
// Where the middle of one is across its card at s along it (x), and how steeply it runs there (y): on the block where it
// begins, swinging wider the further it trails.
float2 StreamerAt(float s, float t, float seed)
{
    float a = s * 5.5 - t * 2.1 + seed, b = s * 10.5 - t * 3.3 + seed * 1.7, c = s * 18.0 - t * 4.7 + seed * 2.3;
    float waves = 0.62 * sin(a) + 0.28 * sin(b) + 0.10 * sin(c), bends = 3.41 * cos(a) + 2.94 * cos(b) + 1.80 * cos(c);
    float lean = 0.40 * pow(s, 0.3);
    return float2(lean * s * waves, lean * (1.3 * waves + s * bends));
}

// A smooth swing from 0 up to 1, down to -1 and back as x goes from 0 to 1: nearly a sine, and cheaper.
float Swing(float x) { return 10.4 * x * (1.0 - x) * (1.0 - 2.0 * x); }

// How close q is to the nearest of the threads, each this wide: 1 on one of them, falling away to 0.
float NearThread(float q, float3 threads, float width)
{
    float3 apart = abs(q - threads);
    float near = min(min(apart.x, apart.y), apart.z) / width;
    return exp(-near * near);
}

// Whether a spark is in its cell, softly: thick is how many cells have one there (0 to 1), luck the cell's own number (0 to 1).
// On average that lets in thick + 1/28 of them, and none at all where thick is 0. (Streamer's glow counts on just that.)
float SparkThere(float thick, float luck) { return saturate((thick - luck) * 14.0 + 1.0) * saturate(thick * 28.0); }

// Four numbers from 0 to 1 for one spark, from its cell (along, across) and its layer: integer maths as in KnotHash, cheap
// and the same wherever it is asked. Along it repeats every 1024 cells, as the flow in Streamer is wrapped.
float4 SparkHash(float along, float across, float layer)
{
    uint key = (uint(int(along)) & 1023u) | ((uint(int(across) + 64) & 127u) << 10u) | (uint(int(layer)) << 17u);
    uint h = key * 747796405u + 2891336453u;
    uint word = ((h >> ((h >> 28u) + 4u)) ^ h) * 277803737u;
    word = word ^ (word >> 22u);
    return float4(float(word & 255u), float((word >> 8u) & 255u), float((word >> 16u) & 255u), float(word >> 24u)) / 255.0;
}

#define SPARK_LAYERS 3

// s: how far along, 0..1; y: across, -1..1 (a quarter of its length); strength: 1 as made; burnt: 0 in the tunnel, 1 in
// the dark passage, where it is embers. sStep and yStep: how much s and y change to the next pixel to the right (x) and to the
// next one down (y), which tells how big a pixel is there. Returns light, and how much it covers; sparkle: how much of that
// light is the sparks', which move.
float4 Streamer(float s, float y, float t, float seed, float strength, float burnt, float2 sStep, float2 yStep, out float sparkle)
{
    sparkle = 0.0;
    // Clear at both ends and to both sides, whatever runs along it.
    float ends = smoothstep(0.0, 0.07, s) * pow(saturate(1.0 - s), 1.7), sides = smoothstep(1.0, 0.55, abs(y));
    float shown = ends * sides * strength;
    if (shown <= 0.0) return float4(0.0, 0.0, 0.0, 0.0);
    float2 mid = StreamerAt(s, t, seed);
    float off = y - mid.x, wide = 0.030 + 0.15 * s;
    float breath = 0.65 + 0.35 * sin(s * 9.0 - t * 2.6 + seed * 3.1);
    float haze = (exp(-off * off / (wide * wide)) * 0.65 + exp(-off * off / (wide * wide * 7.0)) * 0.35) * breath;
    float3 light = lerp(float3(0.10, 0.34, 1.0), float3(1.0, 0.16, 0.03), burnt) * haze * 0.13;
    float3 glow = lerp(float3(0.14, 0.42, 1.0), float3(1.0, 0.20, 0.03), burnt), heart = lerp(float3(0.60, 0.84, 1.0), float3(1.0, 0.66, 0.30), burnt);
    float cover = haze * 0.035;

    // The swarm: thousands of sparks, each a point of light a pixel or two wide, thick where they leave the block, flung wider
    // and thinner as they trail, and gathered in threads that wind round each other. They aren't drawn one by one: the streamer
    // is cut into cells that flow back along it, one spark in each, and a pixel looks only at its own cell and the eight round
    // it, in each of three layers of finer and coarser cells. So it costs the same however many there are.
    // Lengths are the streamer's own: across its card, where its middle is, how steeply that runs, and their change per pixel.
    float b = 0.25 * y, centre = 0.25 * mid.x, slope = 0.25 * mid.y;
    float2 bStep = 0.25 * yStep;
    // The swarm's half width, and the pixel's place in it: 0 in the middle, 1 at its edge. And how fast that changes per pixel.
    float spread = 0.010 + 0.055 * s, q = (b - centre) / spread;
    float2 qStep = (bStep - sStep * (slope + q * 0.055)) / spread;
    // Pixels to one length, across: the card is kept turned to the eye, so that way it is never foreshortened.
    float perLength = 1.0 / max(length(bStep), 1e-7);
    // Three threads that leave the block as one and part as they trail, each this wide; and how fast each moves across as s grows.
    float3 threadAt = float3(7.0, 9.3, 11.9) * s - float3(1.9, 2.5, 3.1) * t + seed * float3(0.37, 0.61, 0.83) + float3(0.0, 2.1, 4.2);
    float parting = saturate(s / 0.40), parted = 0.75 * parting * parting * (3.0 - 2.0 * parting), partSlope = 11.25 * parting * (1.0 - parting);
    float3 threads = parted * sin(threadAt), threadSlope = partSlope * sin(threadAt) + parted * float3(7.0, 9.3, 11.9) * cos(threadAt);
    float thread = 0.10 + 0.20 * s;
    // The sparks are thickest in the middle of the swarm and on its threads, and brighter there too. Where they are drawn as their
    // glow, a thread thinner than two and a half pixels on the screen is drawn that wide, and as much fainter as it is wider: so far
    // off it never turns into a hard flickering line, nor gives more light than its sparks would. (So that it keeps its light, the
    // share of a thread that goes with its square is made up for by how much wider it is, and how far it is from the middle of the
    // swarm is taken where the thread itself is.)
    float3 widened = max(float3(1.0, 1.0, 1.0), 2.5 / thread * float3(length(qStep - threadSlope.x * sStep), length(qStep - threadSlope.y * sStep), length(qStep - threadSlope.z * sStep)));
    float3 fromThread = abs(q - threads) / (thread * widened), onThread = exp(-fromThread * fromThread) / widened;
    float3 threadMiddle = exp(-threads * threads * 1.1), onThreadMiddle = threadMiddle * onThread, onThreadSquared = onThreadMiddle * widened * onThread;
    float nearHere = max(max(onThread.x, onThread.y), onThread.z);
    float nearMiddle = max(max(onThreadMiddle.x, onThreadMiddle.y), onThreadMiddle.z) + max(max(onThreadSquared.x, onThreadSquared.y), onThreadSquared.z);
    float middle = exp(-q * q * 1.1);
    float sum = 0.0, hot = 0.0;
    for (int i = 0; i < SPARK_LAYERS; i++)
    {
        float n = float(i);
        // Finer cells hold many small faint sparks, coarser ones fewer and brighter. Each layer runs back at its own pace and
        // sways its own way, so the three slide through each other.
        float along = n < 0.5 ? 420.0 : n < 1.5 ? 200.0 : 80.0;      // cells along the whole streamer
        float rows = n < 0.5 ? 14.0 : n < 1.5 ? 8.0 : 4.0;            // cells across half the swarm
        float pace = n < 0.5 ? 0.42 : n < 1.5 ? 0.50 : 0.36;          // how fast they flow back, in lengths a second
        float size = n < 0.5 ? 0.00035 : n < 1.5 ? 0.0005 : 0.0006;   // a spark's own size, in lengths
        float bright = n < 0.5 ? 1.8 : n < 1.5 ? 2.6 : 4.5;           // and how bright it is, close enough to be seen whole
        float fill = n < 0.5 ? 0.95 : n < 1.5 ? 0.70 : 0.40;          // how many of the cells have one, where they are thickest
        // (Further back they sway wider.)
        float swayAt = s * (6.0 + 2.0 * n) - t * (1.3 + 0.4 * n) + seed * 0.13 + 1.7 * n, swayBy = 0.12 + 0.20 * s;
        float sway = swayBy * sin(swayAt), swaySlope = 0.20 * sin(swayAt) + swayBy * (6.0 + 2.0 * n) * cos(swayAt);
        // The pixel among this layer's cells: along, flowing back (wrapped every 1024 cells, as SparkHash repeats, so nothing
        // jumps), and across. How far one cell is in pixels, either way.
        float2 cell = float2(s * along + 1024.0 * (1.0 - frac(t * pace * along / 1024.0)), (q + sway) * rows);
        float2 uStep = sStep * along, vStep = (qStep + sStep * swaySlope) * rows;
        float det = uStep.x * vStep.y - uStep.y * vStep.x;
        // A spark's size in pixels, never under about one: a smaller one keeps its light, spread over that. So none shimmers in
        // and out as it goes further off or comes nearer.
        float own = size * perLength, drawn = max(own, 0.55), gain = bright * own * own / (drawn * drawn);
        // Cells closer than about two pixels can't each be told apart: there the layer is drawn as the glow its sparks would give.
        float cellPx = 1.0 / max(max(length(uStep), length(vStep)), 1e-6);
        float sharp = saturate(cellPx / (1.6 * drawn) - 1.0);
        // (What the sparks below give on average: how many cells let one in (thick + 1/28) times how bright the thread makes it,
        // (0.5 + 0.5 near), written out so that a widened thread keeps its light; 0.29 for their own brightness and twinkle; the
        // disc each is spread over; and how many cells there are to a pixel.)
        float thin = 0.14 * fill * middle + 1.0 / 28.0;
        float even = (0.5 * thin * (1.0 + nearHere) + 0.43 * fill * nearMiddle) * saturate(28.0 * fill * middle * (0.14 + 0.86 * nearHere))
                   * 0.29 * 6.2832 * drawn * drawn * abs(det);
        float sparks = (1.0 - sharp) * even, hotter = 0.12 * sparks;   // (so many, so faint, they blur into their colour)
        if (sharp > 0.0 && abs(cell.y) < rows * 1.45 + 1.5)
        {
            float inv = 1.0 / (abs(det) > 1e-12 ? det : 1e-12);
            float2 alongPx = float2(vStep.y, -vStep.x) * inv, acrossPx = float2(-uStep.y, uStep.x) * inv;   // one cell either way, in pixels
            float2 home = floor(cell), inside = cell - home;
            float spot = 0.7213 / (drawn * drawn);
            for (int dj = -1; dj <= 1; dj++)
            {
                float row = home.y + float(dj);
                // How thick and bright the sparks are in that row, by its middle (so every pixel a spark touches agrees on it).
                float qRow = (row + 0.5) / rows - sway, near = NearThread(qRow, threads, thread);
                float rowThick = fill * exp(-qRow * qRow * 1.1) * (0.14 + 0.86 * near), rowBright = 0.5 + 0.5 * near;
                if (rowThick < 0.004) continue;
                for (int di = -1; di <= 1; di++)
                {
                    float4 h = SparkHash(home.x + float(di), row, seed * 3.0 + n);
                    float there = SparkThere(rowThick, h.x) * rowBright;   // (softly, so none blinks out as a thread moves off it)
                    if (there <= 0.0) continue;
                    // Where in its cell it is, wandering a little, and how far that is from the pixel.
                    float2 place = float2(0.15 + 0.7 * h.y + 0.13 * Swing(frac(t * (0.4 + 0.9 * h.w) + h.y)),
                                          0.15 + 0.7 * h.z + 0.13 * Swing(frac(t * (0.3 + 0.8 * h.z) + h.x)));
                    float2 d = float2(float(di), float(dj)) + place - inside;
                    float2 px = alongPx * d.x + acrossPx * d.y;
                    float lum = 0.30 + 0.70 * h.w * h.w;
                    float twinkle = 0.55 + 0.45 * Swing(frac(t * (0.8 + 2.2 * h.x) + 3.0 * h.z));
                    float e = there * lum * twinkle * exp2(-dot(px, px) * spot);
                    sparks += sharp * e;
                    hotter += sharp * e * lum * lum * lum;   // (only the brightest burn white)
                }
            }
        }
        sum += gain * sparks;
        hot += gain * hotter;
    }
    // The brightest of them white-hot, the rest their colour.
    light += glow * (sum - hot) + heart * hot;
    cover += 0.10 * sum;
    sparkle = sum * shown;
    return float4(light * shown, saturate(cover * shown));   // (never covering more than all of the pixel, at any strength)
}
// ---- end of Wormhole/WormholeField.hlsli ----

// ---- Solid things ----
// A mouth is a hole in space: what has gone through it is in there, seen through the opening and nowhere else, though the
// game still has it standing behind the opening. So the mouth, its shroud and the tunnel look themselves how far off the
// solid thing in a pixel is, and on which side of the opening.
#define NOTHING_THERE 1e6f
#define SHROUD_WIDTH 1.5f        // FieldMesh.Shroud
#define SHROUD_LENGTH 8.0f
#define SHIP_WIDTH 1.2f          // what passes through is never further from the axis than this
// Rock can't be told from a ship here. But it never moves: from where it begins behind the opening, nothing is taken for a ship.
static float RockAt = SHROUD_LENGTH;
// Seen past the edge a ship is hidden further than that: to where the rock itself does it, as far as the shroud hides it (RockFace.Closed).
static float HiddenTo = SHROUD_LENGTH;
// Those aboard have the rock out of their picture from this close before the opening on (RockFace.AllTheySee, Rocks.cs), in radii.
#define ROCK_GONE 0.35f

// How far off along the line of sight, in radii.
float SolidAt(float2 pixel, float3 screenRay, float radius)
{
#ifdef USES_DEPTH_BUFFER
    float hw = DepthBuffer[uint2(pixel)].r;
    if (hw > 0.0f)
        return ComputeZDepth(hw) * length(screenRay) / radius;
#endif
    return NOTHING_THERE;
}

// How little the game's upscaler may trust what it remembers of a pixel, 0..1. It goes by how solid things move, and our own
// surfaces have no such motion: where the tunnel's wall was and open space is now, it would keep rags of the wall.
static float Forget = 0.0f;
static bool Shielded = false;               // a station's shield is in front of it: counted for its real distance
// How much of a pixel our own picture covers: not what shows through or is bent by it, nor a ship in it.
// DLSS hears nothing of the above. All it is given of a pixel is how the solid thing in it moves and how far off that is; so
// where a rock stood behind the tunnel, its outline was left in it: the tunnel there was carried along with the rock, and all
// round it with the sky. Whatever is behind, what we cover moves as it does where there is nothing but sky.
static float Own = 0.0f;
static float Counts = 1.0f;                 // how much more than other see-through things at the same pixel (OverSky, and under a shield)
static float2 OwnMotion = float2(0.0f, 0.0f);
#ifdef WRITE_MOTION_VECTOR
// As PostProcess/SkyboxMotionVectorsPixel.hlsl has it: only the turning of the view moves the sky.
float2 SkyMotion(float2 pixel)
{
    float3 far1 = ComputeScreenRay(ScreenToUV(int2(pixel - 0.5f))) * 1e5f;
    float4x4 before = (float4x4)MatrixFromWorldTransform(PreviousCamera_.ViewTransform);
    float3 then = mul(mul(far1, (float3x3)Camera_.InvViewAt0Matrix), (float3x3)before);
    float4 clip1 = mul(float4(then, 1.0f), Camera_.ProjectionMatrix);
    return UVToScreen(clip1.xy / clip1.w * float2(0.5f, -0.5f) + 0.5f) - pixel + 0.5f;
}
#endif
// In a pixel where nothing of ours is drawn the game drops what we say: this much of the scene itself is drawn over it then.
#define BARELY 0.004f

// Ships further off than this in the tunnel are lost in the mist, in radii (Course.Mist).
float Mist(float radius) { return max(350.0f / radius, 5.0f); }
float Veil(float away, float radius)
{
    float mist = Mist(radius);
    return smoothstep(0.6f * mist, mist, away);
}

// ---- The light on a ship in the tunnel ----
// Bright gas streams back along the hull. No light of the game's reaches far enough for that, so it is laid over what is
// already drawn: from the depth of a pixel and of those beside it come the place of every bit of a ship and the way it faces.
float3 PlaceAt(int2 pixel)
{
#ifdef USES_DEPTH_BUFFER
    float hw = DepthBuffer[uint2(max(pixel, int2(0, 0)))].r;
    return (hw > 0.0f ? ComputeZDepth(hw) : 1e6f) * ComputeScreenRay(ScreenToUV(float2(pixel)));
#else
    return float3(0.0f, 0.0f, -1e6f);
#endif
}

// p: the place in the tunnel, its way of travel as z, in radii; away: how far off, in metres; scene: the pixel as the game has lit it.
float3 HullLight(float2 pixel, float3 p, float away, bool indoors, float3 scene, WormholeLook look)
{
    // Not in the cabin round the player's eyes, nor on their own hands.
    float there = indoors ? smoothstep(18.0f, 30.0f, away) : smoothstep(2.0f, 6.0f, away);
    if (there <= 0.0f) return float3(0.0f, 0.0f, 0.0f);
    int2 at = int2(pixel);
    float3 here = PlaceAt(at), left = PlaceAt(at - int2(1, 0)), right = PlaceAt(at + int2(1, 0)), up = PlaceAt(at - int2(0, 1)), down = PlaceAt(at + int2(0, 1));
    // Of each pair the one on the same face, or every edge would shine wrongly.
    float3 dx = abs(left.z - here.z) < abs(right.z - here.z) ? here - left : right - here;
    float3 dy = abs(up.z - here.z) < abs(down.z - here.z) ? here - up : down - here;
    float3 n = cross(dx, dy);
    n = length(n) > 1e-9f ? normalize(n) : -normalize(here);
    n = dot(n, here) > 0.0f ? -n : n;
    float facing = saturate(dot(n, -normalize(here)));
    float sideways = 1.0f - abs(dot(n, AxisAhead));                 // the bow and the stern stay dusky
    float stream = smoothstep(0.55f, 0.85f, CloudNoise(float3(p.xy * 0.55f, p.z * 0.32f + look.time * 1.9f)));
    float flash = pow(max(0.0f, sin(look.time * 1.7f) * sin(look.time * 2.9f + 1.0f)), 14.0f) * 3.0f;
    float edge = pow(1.0f - facing, 3.0f);
    // The hull's own paint, as far as the light on it tells.
    float bright = max(scene.r, max(scene.g, scene.b));
    float3 paint = lerp(float3(0.42f, 0.42f, 0.42f), scene / max(bright, 1e-4f) * 0.60f, 0.45f * saturate(bright * 200.0f));
    return there * (paint * (look.rimTint * (0.05f + 0.24f * sideways * stream + 0.5f * flash * sideways) + look.deepTint * 0.10f)
                    + look.rimTint * edge * (0.14f + 0.40f * stream));
}
// How much of the pixel itself goes into what is laid over it: next to nothing, but the game drops what covers nothing.
#define OVER 0.05f

// Where the mist inside hides a ship from those who look in, in radii (Doorway.Deep).
float Deep(float radius) { return min(4.0f, 240.0f / radius); }

// How deep behind an opening a ship that goes in can be, bow and all, in radii. The mask leaves room for it that far, and what
// stands further off is none of it.
float Pocket(float radius) { return min(Deep(radius) + 3.5f, RockAt); }

// Whether a solid thing (a point of it, with the opening at z = 0 and the tunnel along +z) belongs to a ship that has gone in.
bool GoneIn(float3 p, float side, float to) { p.z *= side; return p.z > 0.0f && p.z < to && dot(p.xy, p.xy) < SHIP_WIDTH * SHIP_WIDTH; }

// What to ask of the game for the mask to stand this far off (linear depth, in metres), at a pixel whose own surface is at w.
// The game's OffsetDepth turns a distance into a depth with the far plane's share the wrong way round (HWDepth in
// Common/Math/Projection.hlsli adds what LinearizeDepth adds too), so everything lands nearer, and the more the further off it
// is: the mask stood before the tunnel's own wall, and was lit as if it were a ship. Here that is taken off beforehand.
// And the pass the mask is drawn in has the surface's depth pushed nearer by MAGIC_Z_BIAS before it (Geometry/Template_Vertex.hlsli:
// z times 1.008 against z-fighting), which OffsetDepth reads back as the surface standing 0.8% nearer than it does: so the mask
// landed 0.8% of the surface's own distance short of where it was asked to stand. On the tunnel's far end wall, some 3.5 km off,
// that put the mask at the exit (0.5% and half a metre behind its plane) some 25 m before the plane instead: the see-through pass
// took it for a ship in there, lit it as a hull, and the end wall stood in the exit as a blue square while the far sky faded.
#define MASK_Z_BIAS 1.008f
float Further(float wanted, float w)
{
    float share = 2.0f * Camera_.ProjectionMatrix._33 / Camera_.ProjectionMatrix._43;
    return 1.0f / max(1.0f / wanted - share, 1e-7f) - w / MASK_Z_BIAS;
}

// How well a ship inside is seen through the opening: not at all when that is seen so near edge on that it is a sliver.
float Open(float rayZ) { return smoothstep(0.12f, 0.30f, abs(rayZ)); }

// Whether a line of sight goes through the opening on its way to something: within its torn edge, as that runs just now, and
// a little more. (Held against a true circle, the cloud had a step in it all round, just inside the edge.)
bool Through(float3 eye, float3 ray, float solidAt, float more, WormholeLook look)
{
    float plane = -eye.z / (abs(ray.z) > 1e-4f ? ray.z : 1e-4f);
    if (plane <= 0.0f || plane >= solidAt) return false;
    float2 hit = eye.xy + ray.xy * plane;
    float r = length(hit), stir;
    return r < 1.3f && r < EdgeRadius(hit / max(r, 1e-4f), look, stir) + more;
}

// How far the cloud round the ring is seen, along a line of sight from where it meets our surface (look.sees.y): up to the first
// solid thing, unless that isn't there for who looks. While a ship passes, what has gone in is hidden but through the opening
// (the shroud), and what is seen through it is only that: else what stands behind the opening is hidden, our own mask first of all.
float SeenUpTo(float3 eye, float3 ray, float solidAt, float surfaceAt, bool passing, float side, WormholeLook look)
{
    bool unseen = Through(eye, ray, solidAt, 0.03f, look);
    if (passing && GoneIn(eye + ray * solidAt, side, unseen ? RockAt : HiddenTo)) unseen = !unseen || Open(ray.z) <= 0.5f;
    return unseen ? 1e5f : solidAt - surfaceAt;
}

// Whether what a line of sight ends at has gone in and is seen past the edge of the opening, where it isn't there for who looks.
// (Not where the line goes through the opening, before that thing or after: the opening is drawn there, and covers it.)
bool PastEdge(float3 eye, float3 ray, float solidAt, float side, WormholeLook look)
{
    return solidAt < NOTHING_THERE * 0.5f && GoneIn(eye + ray * solidAt, side, HiddenTo) && !Through(eye, ray, NOTHING_THERE, 0.0f, look);
}

// Whether a line of sight meets the opening's flat surface, well within the reach of that (Mouth fades it out from 9.8 radii on).
bool Meets(float3 eye, float3 ray)
{
    float plane = -eye.z / (abs(ray.z) > 1e-4f ? ray.z : 1e-4f);
    return plane > 0.0f && length(eye.xy + ray.xy * plane) < SURFACE_OUTER * 0.7f;
}

// What has gone in and is hidden, behind the cloud round the ring and the glow of its rim: there one surface draws all of ours
// over the sky, and counts for all there is. That is the opening's surface, with the cards' share of the cloud as well, the two
// averaged as the game averages them beside the ship (ResolveOIT.hlsl); and the cards, where a line of sight doesn't meet it. The
// shroud's sky, the cloud and the rim would only be averaged (the game sorts nothing), and the ship would stand in them as its own
// pale shadow, with a gap in the bright line of the rim.
void OverSky(inout float4 ours, float4 cards, float2 uv, float emissivity)
{
    float open = (1.0f - ours.w) * (1.0f - cards.w);
    ours.rgb = (ours.rgb + cards.rgb) / max(ours.w + cards.w, 0.01f) * max(1.0f - open, 0.01f) + min(SampleSkyboxColor(uv) / emissivity, 4.0f) * open;
    ours.w = 1.0f;
    Own = 1.0f;
    Counts = 100.0f;
}

#ifdef USES_LBUFFER
// Whether the solid thing in a pixel, on the line of sight through a place on the screen, is of a ship that has gone in.
bool GoneThere(float2 pixel, float2 uv, float3 across, float3 upward, float3 normal, float3 eye1, float side1, float scale)
{
    float3 sight = ComputeScreenRay(uv);
    float there = SolidAt(pixel, sight, scale);
    sight = normalize(sight);
    return there < NOTHING_THERE * 0.5f && GoneIn(eye1 + float3(dot(sight, across), dot(sight, upward), -dot(sight, normal)) * there, side1, HiddenTo);
}

// What a mouth bends: the scene looked up along from (in view space) instead of straight through it. Not the opening itself,
// which stands in the scene as well (it would be seen a second time, beside itself), nor a ship that has gone in (it isn't
// there for those outside). eye1: the eye in the mouth's frame; across, upward, normal: its axes; w: the depth of the pixel.
float3 BentScene(float3 from, float2 screenUV, float w, float3 across, float3 upward, float3 normal, float3 eye1, float R, bool passing, float side1, float scale)
{
    float2 fromUV = ComputeUV(from / -from.z);
    // (Where what it bends lies off the screen there is nothing to show: it eases back to the scene as it is over the screen's outer
    // fifth, not a tenth, so turning the view never shows an edge.)
    float sound = ComputeRefractionFalloff(fromUV, w, 0.2f);
    float3 scene = ApplyRefractionFalloff(screenUV, LBuffer.SampleLevel(LinearSampler, fromUV, 0).rgb, sound);
    float3 fromRay = float3(dot(from, across), dot(from, upward), -dot(from, normal));
    float2 hits = eye1.xy - fromRay.xy * (eye1.z / (abs(fromRay.z) > 1e-4f ? fromRay.z : 1e-4f));
    float3 sky = SampleSkyboxColor(fromUV);
    if (passing)
    {
        // (The colour is mixed from four pixels, so all four are asked: the one alone was sky right beside the ship, and a thin bright
        // line was left all round it. And where the scene eases back to this pixel's own, that one is asked too, but only for its share:
        // what is bent to here may be hull that is still out.)
        float2 mixed = max(UVToScreen(saturate(fromUV)), 0.0f);
        bool gone = false;
        for (int k = 0; k < 4; k++)
            gone = gone || GoneThere(mixed + float2(float(k % 2), float(k / 2)), fromUV, across, upward, normal, eye1, side1, scale);
        if (gone) scene = sky;
        else if (sound < 1.0f && GoneThere(UVToScreen(screenUV) + 0.5f, screenUV, across, upward, normal, eye1, side1, scale))
            scene = lerp(SampleSkyboxColor(screenUV), LBuffer.SampleLevel(LinearSampler, fromUV, 0).rgb, sound);
    }
    return lerp(scene, min(sky, 4.0f), eye1.z * fromRay.z < 0.0f ? smoothstep(R + 0.22f, R + 0.12f, length(hits)) : 0.0f);
}
#endif

#ifdef PASS_UNLIT
#define NOTHING_HERE { discard; return; }
#else
#define NOTHING_HERE return
#endif

void __MaterialPixel(
    const in StageTransfer input,
    const in SafeZoneFieldMaterial materialInstance,
    const in ColorScaleCustomData entityInstanceCustomData,
    const in EmptyCustomData instanceCustomData,
    const in EmptyCustomData globalCustomData,
    inout MaterialOutputInterface output)
{
    // (The middle of the pixel. SV_Position has the half in it already: half a pixel off, the opening and the cards were not agreed on
    // which side of the edge a line of sight passes.)
    float2 screenUV = ScreenToUV(input.PositionScreenSpace.xy - 0.5f);
    float3 screenRay = ComputeScreenRay(screenUV);
    float3 eyeRay = normalize(screenRay);
    float3 normal = normalize(input.Custom.NormalView);
    float2 at = input.Custom.TexCoordFar;
    // How much that place changes to the next pixel to the right and to the next one down: the streamers draw their sparks a
    // pixel or two wide by it, however far off they are. (Taken here, before anything branches, where the pixels side by side
    // that it is worked out from are all still doing the same thing.)
    float2 atRight = ddx(at), atDown = ddy(at);
    int steps = (int)materialInstance.CollisionHighlightDistance;
    // For the mask: how much further off than this surface it stands, in metres.
    float further = 0.0f;
#ifdef PASS_UNLIT
    if (materialInstance.RefractiveIndex > 2.5f || (materialInstance.RefractiveIndex > 0.5f && materialInstance.RefractiveIndex < 1.5f)) NOTHING_HERE;
    steps = max(8, steps / 2);   // (seen by itself only through a shield)
#endif

    uint packed = entityInstanceCustomData.PackedColor;
    WormholeLook look;
    look.rimTint = float3(materialInstance.UVScale.x, materialInstance.UVScale.y, materialInstance.HighlightStrength);
    look.deepTint = float3(0.20f, 0.13f, 0.42f);
    look.lightTint = float3(1.0f, 0.74f, 0.66f);
    float way = materialInstance.HighlightFalloffPower;
    if (way < -1.5f)
    {
        EmberNow = 1.0f;   // the way out of the dark passage
        way = -1.0f;
    }
    look.time = fmod(Engine_.AnimationFrameTime, 3600.0f);
    look.burst = 0.0f;
    // (From 3072 up the mouth holds open, and the rest says how deep the ship passing through it reaches: Rules/MouthBits.cs.)
    bool heldOpen = (packed & 0xFFFu) >= 3072u;
    look.stage = heldOpen ? 1.0f : float(packed & 0xFFFu) / 3071.0f * 2.6f;
    float passingDeep = heldOpen ? float(((packed & 0xFFFu) - 3072u) & 63u) / 7.875f : 0.0f;
    float maskShare = float(((packed >> 12) & 3u) + 1u) * 0.25f;
    look.seed = float((packed >> 14) & 63u);
    look.arcDir = float((packed >> 20) & 63u);
    look.arcLife = float((packed >> 26) & 63u) / 63.0f;
    look.wakeAt = float2(0.0f, 0.0f);
    look.wakeAge = -1.0f;
    look.wakeAge2 = -1.0f;
    uint sizeBits = asuint(entityInstanceCustomData.Scale);
    bool isTunnel = materialInstance.RefractiveIndex > 1.5f && materialInstance.RefractiveIndex < 2.5f;
    bool passing = !isTunnel && (sizeBits & 0x200u) != 0u, aboard = !isTunnel && (sizeBits & 0x400u) != 0u;
    float side1 = !isTunnel && (sizeBits & 0x800u) != 0u ? -1.0f : 1.0f;   // which side of the opening they are on once in
    Shielded = !isTunnel && materialInstance.RefractiveIndex < 3.5f && (sizeBits & 0x1000u) != 0u;   // (a bolt's or a streamer's size is a plain length: every other one had that bit set, and was all but gone)
    float said = side1 > 0.0f ? materialInstance.EdgeSmoothness : materialInstance.TransitionCloseDistance;
    if (!isTunnel && said > 0.5f)
    {
        HiddenTo = floor(said / 16.0f) / 7.875f;
        RockAt = clamp(fmod(said, 16.0f) - 1.0f, 0.02f, SHROUD_LENGTH);
    }
    // (And no further in than the ship reaches that goes through, where that is told: whatever else is behind the opening is seen. A ship
    // that only stood there was painted over by the opening's back and by the ring's cloud, all but its windows, and another opening, by
    // its mask, was taken for a ship as well and cleared away to the bare sky.)
    if (passing && passingDeep > 0.0f) HiddenTo = min(HiddenTo, passingDeep + 0.1f);
    // (Whole numbers below 2^24, so they come apart exactly.)
    float strengths = materialInstance.TransitionFarDistance;
    if (!isTunnel && materialInstance.RefractiveIndex < 1.5f && strengths >= 0.0f && strengths < 1e6f)
    {
        // (And 262144 more for a Citizen tunnel, so what is seen of it through the opening is drawn so too: FieldMaterial.Strengths.)
        StyleNow = strengths >= 262144.0f ? 1.0f : 0.0f;
        strengths -= 262144.0f * StyleNow;
        TearBendNow = floor(strengths / 1024.0f) / 100.0f;
#ifndef PASS_UNLIT
        DustNow = fmod(strengths, 1024.0f) / 100.0f;   // (not in the mask: that stays exactly what stands behind the opening)
#endif
    }
#ifdef PASS_UNLIT
    if (isTunnel ? (sizeBits & 0x1FCu) != 0x100u : (sizeBits & 0x2000u) == 0u) NOTHING_HERE;   // (in the lanes)
#endif
    // In the tunnel those bits say how far along it is; its ends stand open. (Taken for a mouth only just forming, the waves on
    // the entrance's surface were gone from one frame to the next as the ship was moved.)
    if (isTunnel) look.stage = 1.0f;
    if (isTunnel && way > 2.0f)
    {
        StormNow = 1.0f;
        StormTints(look);
    }
    if (!isTunnel && (sizeBits & 7u) != 7u)
    {
        // (Rules/Wake.cs: where in bits 0-5, the first one's age in 23-31, how much younger the second is in 20-22 and 6-8.)
        look.wakeAt = (float2(float(sizeBits & 7u), float((sizeBits >> 3) & 7u)) - 3.0f) / 3.0f;
        look.wakeAge = float(packed >> 23) / 511.0f * 7.0f;
        uint gap = ((packed >> 20) & 7u) << 3 | ((sizeBits >> 6) & 7u);
        look.wakeAge2 = gap == 0u ? -1.0f : look.wakeAge - float(gap) * 7.0f / 63.0f;
        look.arcDir = 0.0f;
        look.arcLife = 0.0f;
    }
    // Shown as it was made the tunnel needs no lifting: 3 and 0.7 are guesses at what the game's eye would do to it.
    Strength = max(materialInstance.EmissivityStrength, 0.001f);
    Eye = Post_.Contrast > 500.0f ? exp2(Post_.Contrast - 1000.0f) : 0.0f;
    float lift = Eye > 0.0f ? 1.0f / 3.0f : 1.0f, stormLift = Eye > 0.0f ? 1.0f : 0.7f;
    TunnelGain = materialInstance.AnimationSpeed.x * lift * (isTunnel && StormNow > 0.5f ? stormLift : 1.0f);
    look.ride = 0.0f;
    look.way = way;
    look.bend = 1.0f;
    look.eyeOut = 99.0f;
    look.tunnelZ = 0.0f;
    look.path = -1.0f;
    look.cells = 0.0f;
    look.routeSeed = 0.0f;
    look.flies = 0.0f;
    look.clearAt = 0.0f;
    look.cleared = -1.0f;
    look.farSky = 0.0f;
    // A new pattern every frame: the game's own anti-aliasing then blends it away.
    look.dither = frac(52.9829189f * frac(dot(input.PositionScreenSpace.xy, float2(0.06711056f, 0.00583715f))) + float(Engine_.FrameId & 255u) * 0.618034f);
#ifdef PASS_UNLIT
    // An opening's mask comes and goes a quarter of its pixels at a time, never all at once (Rules/MaskFade.cs): a new pattern every
    // frame, which the game's anti-aliasing blends into an even share.
    if (!isTunnel && look.dither >= maskShare) NOTHING_HERE;
#endif

    float4 result;
    float3 across = normalize(input.Custom.TangentView.xyz);
    float3 upward = cross(normal, across);
    // The axis points at the viewer, and the tunnel runs the other way.
    float3 ray = float3(dot(eyeRay, across), dot(eyeRay, upward), -dot(eyeRay, normal));
    RayDX = ddx(ray); RayDY = ddy(ray);
    // The sky beyond a tunnel's exit (FarSkyWay), found here, before anything branches, so that the skybox is sampled as finely as the
    // game samples it. While the ship is in the lane the tunnel's material may say how it stands to the tunnel: three numbers of a turn,
    // none past 1 (else nothing is known). Once the ship is out (the same bits as "landed" below) it is the sky round the view itself.
    float3 farTurn = float3(materialInstance.EdgeSmoothness, materialInstance.TransitionCloseDistance, materialInstance.TransitionFarDistance);
    bool farKnown = isTunnel && max(abs(farTurn.x), max(abs(farTurn.y), abs(farTurn.z))) <= 1.0f;
    float3 farBy = farKnown && (sizeBits & 0x20FCu) != 0x2000u ? farTurn : float3(0.0f, 0.0f, 0.0f);
    float3 farWay = FarSkyWay(eyeRay, across, upward, normal, farBy);
    float3 farDX = ddx(farWay), farDY = ddy(farWay);
    float surfaceAt = input.PositionScreenSpace.w * length(screenRay) / entityInstanceCustomData.Scale;
    float solidAt = SolidAt(input.PositionScreenSpace.xy, screenRay, entityInstanceCustomData.Scale);
    look.sees = float2(-surfaceAt, solidAt - surfaceAt);
    output.NormalView = normal;
    output.Color = (ColorLinearPremultiplied)float4(0.0f, 0.0f, 0.0f, 0.0f);
    output.ColorOpacity = 0.0f;
    if (materialInstance.RefractiveIndex > 4.5f)
    {
        // A streamer off a block at the back of the ship: a breath of blue haze that starts on the block, flutters and is gone
        // before it ends, with a swarm of tiny points of light running down it in threads. Drawn on the first card only, which
        // is kept turned to face the eye (Streamers.cs). x: how far along it, 0 to 1; y: across it, a quarter of its length to 1.
        result = float4(0.0f, 0.0f, 0.0f, 0.0f);
        float sparkle = 0.0f;
        if (at.x < 1.5f)
            result = Streamer(saturate(at.x), at.y, look.time, float((packed >> 8) & 0xFFu), float(packed & 0xFFu) / 255.0f * 3.0f, way > 2.0f ? 1.0f : 0.0f,
                              float2(atRight.x, atDown.x), float2(atRight.y, atDown.y), sparkle);
        result.rgb = AsMade(result.rgb);
        // (It moves in ways the game can't follow: remembered, it would smear and stutter. A spark covers next to nothing, so its
        // light says so as well: else the upscaler, holding on to past frames, would wipe the tiny moving points out or drag tails.)
        Forget = max(smoothstep(0.0f, 0.06f, result.w), smoothstep(0.0f, 0.10f, sparkle));
    }
    else if (materialInstance.RefractiveIndex > 3.5f)
    {
        // A bolt: a jagged line that jumps to a new path twice as it flickers out, with finer ones branching off.
        float life = float(packed & 0xFFu) / 255.0f, seed1 = float((packed >> 8) & 0xFFu) + floor(life * 2.99f) * 17.0f;
        bool second = at.x > 1.5f;
        float s1 = second ? at.x - 2.0f : at.x;
        float ends = smoothstep(0.0f, 0.06f, s1) * smoothstep(1.0f, 0.90f, s1);
        float jag = 0.0f, size1 = 0.46f, often = 5.0f;
        for (int o1 = 0; o1 < 4; o1++)
        {
            float cell = s1 * often, k1 = floor(cell);
            float2 key = float2(k1 + 31.0f * float(o1), seed1 + (second ? 9.0f : 0.0f));
            jag += (lerp(Hash(key), Hash(key + float2(1.0f, 0.0f)), frac(cell)) - 0.5f) * size1;
            size1 *= 0.5f; often *= 2.3f;
        }
        float off1 = abs(at.y - jag * ends), glow1 = 0.0f;
        float fork = s1 * 3.0f, stem = floor(fork);
        float twig = abs(at.y - (jag * ends + (frac(fork) * (Hash(float2(stem, seed1 + 3.0f)) - 0.5f) * 1.5f + 0.08f * (Hash(float2(floor(s1 * 40.0f), seed1)) - 0.5f))));
        float bright = exp(-life * 2.6f) * (0.55f + 0.45f * Hash(float2(floor(life * 11.0f), seed1)));
        glow1 = exp(-off1 * off1 / 0.00045f) * 5.0f + exp(-off1 / 0.045f) * 0.55f + exp(-twig * twig / 0.00018f) * 1.3f * step(0.45f, Hash(float2(stem, seed1 + 8.0f)));
        glow1 *= bright * smoothstep(1.0f, 0.7f, abs(at.y));
        Forget = saturate(glow1);
        result = float4(AsMade(float3(0.72f, 0.70f, 1.0f) * glow1), saturate(glow1 * 0.5f));
    }
    else if (materialInstance.RefractiveIndex > 2.5f)
    {
        // The shroud: where a ship that has gone in would be seen from outside, the sky that is behind it.
        float3 sky = SampleSkyboxColor(screenUV) / max(materialInstance.EmissivityStrength, 0.001f);
        float wall = floor((at.x + 8.0f) / 16.0f), u = at.x - wall * 16.0f;
        float3 p = wall < 0.5f ? float3(SHROUD_WIDTH, u, at.y) : wall < 1.5f ? float3(-SHROUD_WIDTH, u, at.y)
                 : wall < 2.5f ? float3(u, SHROUD_WIDTH, at.y) : wall < 3.5f ? float3(u, -SHROUD_WIDTH, at.y)
                 : float3(u, at.y, wall < 4.5f ? SHROUD_LENGTH : -SHROUD_LENGTH);
        // Each line of sight is drawn once, from the wall it leaves the box by.
        float leaves = wall < 0.5f ? ray.x : wall < 1.5f ? -ray.x : wall < 2.5f ? ray.y : wall < 3.5f ? -ray.y : wall < 4.5f ? ray.z : -ray.z;
        float3 eye = p - ray * surfaceAt;
        // Only the ship that goes through, as deep and as wide as it is (Wake.PackRoom): whoever else is about there is seen.
        float3 solid = eye + ray * solidAt;
        float roomDeep = float((packed >> 20) & 63u) / 7.875f, roomWide = float(packed >> 26) / 50.0f;
        // Masked from everyone outside, on whichever side of the opening they are, its own crew as well when their view is out there:
        // through the opening they see all of it, and nothing of it past the edge.
        bool hide = passing && leaves > 0.0f && solidAt < surfaceAt && GoneIn(solid, side1, SHROUD_LENGTH) && solid.z * side1 < roomDeep && length(solid.xy) < roomWide;
        if (hide && eye.z * ray.z < 0.0f)
        {
            // Through the opening it is seen, and the opening draws it; and where the opening is behind it, the opening covers it.
            float2 through = eye.xy - ray.xy * (eye.z / ray.z);
            float stir1;
            float2 way1 = through / max(length(through), 1e-4f);
            // (Its surface has a pin-hole in the very middle, where its triangles would meet: FieldMesh.Opening. From behind, a dot of the
            // ship showed there.)
            hide = length(through) > EdgeRadius(way1, look, stir1) || (eye.z * side1 > 0.0f && length(through) < 0.001f);
        }
        Forget = hide ? 1.0f : 0.0f;
        result = hide ? float4(min(sky, 4.0f), 1.0f) : float4(0.0f, 0.0f, 0.0f, 0.0f);
        Own = result.w;
        // (A station's shield draws the scene over again, with the ship in it, and that would be averaged with this.)
        if (hide && Shielded) Counts = 100.0f;
    }
    else if (materialInstance.RefractiveIndex > 0.5f && materialInstance.RefractiveIndex < 1.5f)
    {
        // A card: each line of sight is drawn from the one it crosses more squarely, so exactly once.
        bool second = at.x > 16.0f;
        float3 p = second ? float3(at.x - 32.0f, 0.0f, at.y) : float3(0.0f, at.x, at.y);
        bool mine = second ? abs(ray.y) > abs(ray.x) : abs(ray.x) >= abs(ray.y);
        bool gate = abs(way) < 0.5f;
        look.time *= gate && ray.z < 0.0f ? -1.0f : 1.0f;   // (which way an exit flows is look.way's to say)
        float3 eye = p - ray * surfaceAt;
        look.sees.y = SeenUpTo(eye, ray, solidAt, surfaceAt, passing, side1, look);
        bool hidden = passing && PastEdge(eye, ray, solidAt, side1, look);
        result = mine && !(hidden && Meets(eye, ray)) ? CardVolume(p, ray, look) : float4(0.0f, 0.0f, 0.0f, 0.0f);
        result.rgb = AsMade(result.rgb);
        if (hidden && result.w > 0.002f)
            OverSky(result, float4(0.0f, 0.0f, 0.0f, 0.0f), screenUV, max(materialInstance.EmissivityStrength, 0.001f));
    }
    else
    {
        if (materialInstance.RefractiveIndex > 1.5f)
        {
            // The eye is inside: where it is, worked out from the place on the box it looks at.
            float far1 = surfaceAt;
            float wall = floor((at.x + 8.0f) / 16.0f), u = at.x - wall * 16.0f;
            float3 p = wall < 0.5f ? float3(1.5f, u, at.y) : wall < 1.5f ? float3(-1.5f, u, at.y)
                     : wall < 2.5f ? float3(u, 1.5f, at.y) : wall < 3.5f ? float3(u, -1.5f, at.y)
                     : float3(u, at.y, wall < 4.5f ? 32.0f : -32.0f);
            float3 eye = p - ray * far1;
            // The box stands on an end of the tunnel while that is near, else on the ship. held: where the end is in the gas.
            uint stands = sizeBits & 3u;
            // (With nothing along the way and yet "flies": the ship is out in the world again, its box on the exit itself, and the
            // field says how far the exit has cleared since, over ExitFade. Rules/TunnelRoute.cs PackOut.)
            bool landed = (sizeBits & 0x20FCu) == 0x2000u;
            bool farMask = false;   // (the far sky in the mask, below)
            // (On the way in through an opening that isn't at rest that field is its stage and its seed instead. Rules/TunnelRoute.cs PackStage.)
            bool tinted = (sizeBits & 0x22FCu) == 0x200u;
            float held = landed || tinted ? 0.0f : float(packed >> 18) / 160.0f * (stands < 2u ? -1.0f : 1.0f);
            if ((stands & 1u) == 0u) eye.z += held;
            bool far2 = !landed && !tinted && (packed >> 18) >= 16383u;
            float backZ = stands < 2u && !far2 ? held : -1e4f, frontZ = stands >= 2u && !far2 ? held : 1e4f;
            // Out in the world, with everything solid on the tunnel's own side out of the picture, only a line of sight that leaves by
            // its open end, past the hole, has anything behind the wall to keep out: there it is masked, as close as can be, at the
            // wall or where the line crosses the end's plane, whichever is nearer. Behind the walls on the tunnel's own side there is
            // nothing solid, so no mask, and the game's haze has nothing to lie on.
            bool outsideOnly = (sizeBits & 0x5FCu) == 0x500u;
            float endZ0 = ray.z < 0.0f ? backZ : frontZ;
            float leaves = abs(endZ0) < 900.0f && abs(ray.z) > 1e-5f ? (endZ0 - eye.z) / ray.z : -1.0f;
#ifdef PASS_UNLIT
            // (Along the end's plane the mask goes on a little way into the tunnel's own side, thinner and thinner, so that where it
            // stops is never a line on the wall: the haze it has there, as far off as the wall is, fades out instead.)
            float away = backZ > -900.0f ? ray.z : frontZ < 900.0f ? -ray.z : 1.0f;
            if (outsideOnly && leaves <= 0.0f && look.dither >= 1.0f - smoothstep(0.0f, 0.2f, away)) NOTHING_HERE;
#endif
            // Our own mask is nothing solid (it is drawn without the jitter this pass has, so it is never to the hair where it should be).
            if (solidAt > min(far1 * 0.99f, Mist(entityInstanceCustomData.Scale))) solidAt = NOTHING_THERE;
            float veil = 1.0f, hull = 0.0f;
            float3 p1 = eye + ray * solidAt;
            if (solidAt < far1)
            {
                // Something solid stands before the wall. In the tunnel it is simply there. Outside an end it shows through that
                // end only; past its edge the wall is in the way.
                float endZ = p1.z < backZ ? backZ : p1.z > frontZ ? frontZ : 0.0f;
                bool outside = p1.z < backZ || p1.z > frontZ;
                if (!outside) veil = Veil(solidAt, entityInstanceCustomData.Scale);
                hull = outside ? 0.0f : (1.0f - veil) * smoothstep(0.0f, 0.2f, min(p1.z - backZ, frontZ - p1.z));
                if ((outside && length(eye.xy + ray.xy * ((endZ - eye.z) / (abs(ray.z) > 1e-5f ? ray.z : 1e-5f))) < 0.9f))
                    NOTHING_HERE;
            }
            look.ride = 1.0f;
            // (Its web, 0..5, and 16 more for Citizen: Rules/TunnelRoute.cs Told.)
            float told = materialInstance.CollisionHighlightDistance;
            StyleNow = told >= 15.5f ? 1.0f : 0.0f;
            BranchesNow = clamp(told - 16.0f * StyleNow, 0.0f, 5.0f);
            look.cells = float((sizeBits >> 2) & 63u);
            look.routeSeed = float((sizeBits >> 8) & 15u);
            look.path = float(packed & 0x3FFFFu) / 32.0f;   // (Rules/TunnelRoute.cs PathSteps)
            look.flies = (sizeBits & 0x2000u) != 0u && !landed ? 1.0f : 0.0f;
            if (landed) look.cleared = float(packed >> 18) / 16383.0f;
            look.clearAt = Deep(entityInstanceCustomData.Scale);
            look.farSky = farKnown ? 1.0f : 0.0f;
            // The ripple the ship sent over the entrance as it went in runs on behind it (Wake.Lasting: some 2.7 s old by now, as shown).
            if (look.cells > 0.5f && stands == 0u) look.wakeAge = 2.7f + look.path * 0.1f;
            if (look.cells < 0.5f)
            {
                // At a mouth's plane nothing lies ahead, and the field says how long ago a ship broke the surface.
                look.wakeAge = (packed & 0x3FFFFu) == 0u ? -1.0f : (float(packed & 0x3FFFFu) - 1.0f) / 1024.0f;
                look.path = -1.0f;
            }
            float dark1 = 0.0f;
            if (tinted && StormNow < 0.5f)
            {
                // Its colour goes in with the eye: as MouthCore has it, at the place where the eye passed.
                WormholeLook opening1 = look;
                opening1.stage = float((packed >> 18) & 255u) / 255.0f * 2.0f;
                opening1.seed = float(packed >> 26);
                SideTint(opening1, 1.0f, Patch(eye.xy, opening1));
                look.rimTint = opening1.rimTint; look.deepTint = opening1.deepTint;
                dark1 = Dark(opening1.stage) * smoothstep(0.06f, 0.34f, opening1.stage);
            }
            AxisAcross = across; AxisUpward = upward; AxisAhead = -normal;
            SkyGain = 1.0f / max(materialInstance.EmissivityStrength, 0.001f);   // the sky's own brightness, whatever the effect's
            float2 lean = float2(0.0f, 0.0f);
            result = float4(0.0f, 0.0f, 0.0f, 0.0f);
            if (veil > 0.0f)
            {
            result = Passage(eye, ray, look, backZ, frontZ, lean);
            Own = result.w * veil;
            result.rgb = lerp(result.rgb, look.rimTint * dot(result.rgb, float3(0.5f, 0.7f, 0.6f)) * 1.8f, 0.96f * dark1) * (1.0f - 0.55f * dark1);
            result.rgb = AsMade(result.rgb * TunnelGain);
            // Wide open space: nothing of the wall that may have been here a moment ago.
            float open1 = 1.0f - result.w;
            Forget = max(0.2f, smoothstep(0.02f, 0.30f, open1));
#ifdef PASS_UNLIT
            // Once the ship is out, the sky drawn in the exit's hole lies over what really stands beyond it and fades away (FarCover):
            // the mask carries it too, on as many of the hole's pixels as it covers, standing where the line of sight crosses the exit's
            // plane. Else the game's haze lay over the far side's stations and rocks from the first frame out, pale shapes over that sky.
            // Where the see-through pass takes that mask for something solid out there (nearer than the mist, within the hole) it draws
            // nothing over it, and the mask is all the picture; elsewhere it is drawn over the mask, which is then only what lies behind.
            // (This pass has no depth to read: whatever is nearer than the mask keeps it out by the depth test, the ship's bow and those
            // still in the tunnel with it; what is out there beyond the plane fades in with the far side.)
            if (landed && farKnown && ray.z > 0.0f && leaves > 0.0f && open1 > 0.01f
                && look.dither < FarCover(landed, farKnown, look.cleared, frontZ - eye.z, look.clearAt))
            {
                bool alone = leaves * 1.005f + 0.5f / entityInstanceCustomData.Scale <= min(far1 * 0.99f, Mist(entityInstanceCustomData.Scale))
                    && length(eye.xy + ray.xy * leaves) < 0.9f;
                float3 farLight = min(FarSkyLight(FarSkyWay(eyeRay + across * lean.x + upward * lean.y, across, upward, normal, farBy), farDX, farDY) / max(materialInstance.EmissivityStrength, 0.001f), 4.0f);
                result.rgb = alone ? result.rgb + farLight * open1 : farLight;
                result.w = 1.0f;
                Own = 1.0f;
                farMask = true;
            }
#endif
#ifndef PASS_UNLIT
            // Through the exit, what is open of its hole shows the sky beyond it (FarSkyWay), the ripples on its surface bending it as they
            // bend what is behind (below). Only here, over the scene: in the mask it would stand in the scene as something solid would.
            float farShare = ray.z > 0.0f && frontZ < 900.0f ? open1 * FarCover(landed, farKnown, look.cleared, frontZ - eye.z, look.clearAt) : 0.0f;
            if (farShare > 0.001f)
            {
                float3 farSight = eyeRay + across * lean.x + upward * lean.y;
                result.rgb += min(FarSkyLight(FarSkyWay(farSight, across, upward, normal, farBy), farDX, farDY) / max(materialInstance.EmissivityStrength, 0.001f), 4.0f) * farShare;
                result.w += farShare;
            }
#endif
            // Through an end is what really stands there: the stars, the ship's bow. The ripples on its surface bend it.
#ifdef USES_LBUFFER
            float away = (1.0f - result.w) * smoothstep(0.0f, 0.004f, length(lean));
            float3 bent = eyeRay + across * lean.x + upward * lean.y;
            if (away > 0.002f && bent.z < -0.01f)
            {
                float2 bentUV = ComputeUV(bent / -bent.z);
                float sound = ComputeRefractionFalloff(bentUV, input.PositionScreenSpace.w, 0.1f);
                result.rgb += ApplyRefractionFalloff(screenUV, LBuffer.SampleLevel(LinearSampler, bentUV, 0).rgb, sound) * away / max(materialInstance.EmissivityStrength, 0.001f);
                result.w += away;
            }
            if (result.w < BARELY)
            {
                result.rgb += LBuffer.SampleLevel(LinearSampler, screenUV, 0).rgb * (BARELY - result.w) / max(materialInstance.EmissivityStrength, 0.001f);
                result.w = BARELY;
            }
#endif
            result *= veil;
            }
#ifdef USES_LBUFFER
            if (hull > 0.0f && materialInstance.AnimationSpeed.y > 0.0f)
            {
                float3 scene = LBuffer.SampleLevel(LinearSampler, screenUV, 0).rgb;
                float3 lit = AsMade(HullLight(input.PositionScreenSpace.xy, p1, solidAt * entityInstanceCustomData.Scale, (sizeBits & 0x1000u) != 0u, scene, look) * TunnelGain * materialInstance.AnimationSpeed.y);
                result.rgb += (lit + scene * OVER / max(materialInstance.EmissivityStrength, 0.001f)) * hull;
                result.w += OVER * hull;
                Forget = max(Forget * veil, 0.35f * hull);   // it runs, and the hull under it stands
            }
#endif
            if (result.w <= 0.0f) NOTHING_HERE;
            // A little behind the wall, or where the mist hides everything, if that is nearer: ships in here are nearer still.
            float mask = min(far1 * 1.005f + 0.5f / entityInstanceCustomData.Scale, Mist(entityInstanceCustomData.Scale) * 1.02f);
            if ((outsideOnly || farMask) && leaves > 0.0f) mask = min(mask, leaves * 1.005f + 0.5f / entityInstanceCustomData.Scale);
            further = Further(mask * entityInstanceCustomData.Scale / length(screenRay), input.PositionScreenSpace.w);
        }
        else
        {
            // A gate opens into its tunnel from either side; on the far side it streams out towards the eye.
            bool gate = abs(way) < 0.5f;
            // (Our own mask, as above. While a ship goes through it stands far behind, and the ship is to be told to the hair.)
            if (!passing && solidAt < surfaceAt && solidAt > surfaceAt * 0.99f) solidAt = surfaceAt * 1.005f;
            float3 thing = float3(at, 0.0f) + ray * (solidAt - surfaceAt);
            // How far in a ship is seen: to where the mist hides it, and no further than to the rock. Those aboard see all of it, by the time
            // the rock is out of their picture.
            float deep1 = min(Deep(entityInstanceCustomData.Scale), RockAt), clear2 = aboard ? 1.0f : 0.0f;
            if (aboard && RockAt < SHROUD_LENGTH)
            {
                float3 eye2 = float3(at, 0.0f) - ray * surfaceAt;
                clear2 = look.stage > 0.7f && look.stage < 1.5f ? smoothstep(ROCK_GONE, 0.5f * ROCK_GONE, abs(eye2.z)) * smoothstep(0.8f, 0.6f, length(eye2.xy)) : 0.0f;
                if (clear2 > 0.0f) RockAt = HiddenTo = SHROUD_LENGTH;
            }
            float pocket = Pocket(entityInstanceCustomData.Scale);
            // While a ship passes, just behind it, as deep as it reaches now, where that is told: nothing else is in there.
            if (passing && passingDeep > 0.0f) pocket = min(pocket, passingDeep + 0.1f);
            // (Before the opening it is only hidden: there the opening covers it.)
            bool inside = passing && solidAt < NOTHING_THERE * 0.5f
                && GoneIn(thing, side1, solidAt < surfaceAt ? min(Deep(entityInstanceCustomData.Scale) + 3.5f, HiddenTo) : pocket);
            if (solidAt < surfaceAt && !inside)
                NOTHING_HERE;
            // Just behind the opening; while a ship goes through, behind that, and further by as much again as our own mask may be read
            // nearer than it stands (as above: meant half a metre and half a percent of the way behind, it is read up to a percent before
            // the opening). Standing just behind the ship without that, it was taken for a part of the ship in there, and the whole
            // opening was cleared over it: only the rim was left, and the sky showed through.
            float slack = passing ? 0.5f + 0.02f * input.PositionScreenSpace.w : 0.0f;
            // (From behind, the ship in there is before the opening, and what is still out beyond it: under a station's shield that is
            // masked as well, for the shield draws over again all it finds there.)
            float room1 = Shielded && ray.z * side1 < 0.0f ? 0.0f : pocket * 1.03f / max(abs(ray.z), 0.05f) * entityInstanceCustomData.Scale / length(screenRay);
            further = Further(input.PositionScreenSpace.w + slack + (passing ? room1 : 0.5f + 0.005f * input.PositionScreenSpace.w), input.PositionScreenSpace.w);
            look.sees.y = SeenUpTo(float3(at, 0.0f) - ray * surfaceAt, ray, solidAt, surfaceAt, passing, side1, look);
            float front = gate ? 1.0f : step(0.0f, ray.z);
            look.time *= gate && ray.z < 0.0f ? -1.0f : 1.0f;   // (which way an exit flows is look.way's to say)
            float3 seen = float3(ray.xy, abs(ray.z));
            // Close to, the opening shows the tunnel itself, with the sky in it.
            look.eyeOut = surfaceAt * abs(ray.z);
            // The tunnel's own axes: out of an exit, and into the back of any mouth but a gate's, it runs the other way round.
            bool back1 = !gate && front < 0.5f, turned1 = back1 || (!gate && way < -0.5f);
            BehindNow = back1 ? 1.0f : 0.0f;
            StormNow = back1 || EmberNow > 0.5f ? 1.0f : 0.0f;
            TunnelGain = materialInstance.AnimationSpeed.x * lift * (StormNow > 0.5f ? stormLift : 1.0f);
            AxisAcross = turned1 ? -across : across; AxisUpward = upward; AxisAhead = turned1 ? normal : -normal;
            SkyGain = 1.0f / max(materialInstance.EmissivityStrength, 0.001f);
            result = Mouth(at, seen, front, look, steps);
            result.rgb = AsMade(result.rgb);

            // The shield's refraction, as a lens: strongest at the tear, across the whole opening from behind, outside it only close by.
            // Space bends round it: the warp as it forms, closes and leaves its shock ring, and from behind a lens.
            float r = length(at);
            float moving;
            float R = EdgeRadius(at / max(r, 1e-4f), look, moving);
            if (inside && solidAt > surfaceAt && (front > 0.5f) == (side1 > 0.0f))
            {
                // A ship in there: clear to those aboard, fading into the mist for those who look in.
                float seen1 = max(clear2, 1.0f - smoothstep(0.30f * deep1, deep1, abs(thing.z)));
                float clear1 = seen1 * smoothstep(R, R - 0.06f, r) * Open(ray.z);
                result *= 1.0f - clear1;
#ifdef USES_LBUFFER
                if (clear1 > 0.0f && materialInstance.AnimationSpeed.y > 0.0f)
                {
                    WormholeLook within1 = look;
                    if (StormNow > 0.5f) StormTints(within1);
                    float3 scene = LBuffer.SampleLevel(LinearSampler, screenUV, 0).rgb;
                    float3 lit = HullLight(input.PositionScreenSpace.xy, turned1 ? float3(-thing.x, thing.y, -thing.z) : thing, solidAt * entityInstanceCustomData.Scale, false, scene, within1) * TunnelGain * materialInstance.AnimationSpeed.y;
                    lit = AsMade(lit * (aboard ? 1.0f : 1.7f));   // (seen from out in the sunlight it would look all but black)
                    clear1 *= smoothstep(0.0f, 0.2f, abs(thing.z));
                    result.rgb += (lit + scene * OVER / max(materialInstance.EmissivityStrength, 0.001f)) * clear1;
                    result.w += OVER * clear1;
                }
#endif
            }
            Own = result.w;
            if (Shielded && inside && solidAt < surfaceAt && Own > 0.99f) Counts = 100.0f;   // (as in the shroud: its back covers what has gone in)
            float lens = r < R ? (1.0f - front) * smoothstep(0.15f, 0.95f, r) * 0.6f : (1.0f - smoothstep(1.0f, 1.28f, r)) * step(0.8f, R) * 0.5f;
            float2 shockDir;
            float warp = Warp(r, ShockR(at, gate ? seen : ray, look, shockDir), look);
#ifdef USES_LBUFFER
            // What is behind is looked up where space was pushed from, by the same measure as in the preview. (The shield's own
            // refraction goes by the slope alone: far off, where a wave should hardly stir the stars, it stood there like glass.)
            // (Half what it was before 0.8.27: "a little more subtle, like half the effect", the operator.)
            float pull = (warp * 3.0f + lens * 0.10f) * 0.5f;
            // As it tears, far more: the stars round it pulled into arcs and dragged round with its spin (TearShift), easing into
            // the gentle bending above by the time it stands open.
            float2 tear = TearBendNow > 0.0f ? TearShift(at, way < -0.5f ? -1.0f : 1.0f, look, 0.5f * TearBendNow) : float2(0.0f, 0.0f);
            float bends = smoothstep(0.0015f, 0.020f, max(abs(pull), length(tear))) * MayBend(ray.z) * (1.0f - result.w);
            float3 outward = (across * at.x + upward * at.y) / max(r, 0.001f);
            float3 sideways = across * tear.x + upward * tear.y;
            float3 from = normalize(eyeRay * surfaceAt - outward * pull + sideways);
            if (bends > 0.004f && from.z < -0.01f)
            {
                float3 eye1 = float3(at, 0.0f) - ray * surfaceAt;
                float3 scene = BentScene(from, screenUV, input.PositionScreenSpace.w, across, upward, normal, eye1, R, passing, side1, entityInstanceCustomData.Scale);
                if (length(tear) > 0.004f)
                {
                    // Space is still being torn and wrenched round: what is seen through it is smeared along the way it is pulled,
                    // a short streak, longer the harder it is bent (four more looks, from a little less to a little more).
                    float taken = 1.0f;
                    float3 to = eyeRay * surfaceAt - outward * pull;
                    for (int k = 0; k < 4; k++)
                    {
                        float3 from1 = normalize(to + sideways * (0.85f + 0.075f * (float(k) + look.dither)));
                        if (from1.z < -0.01f)
                        {
                            scene += BentScene(from1, screenUV, input.PositionScreenSpace.w, across, upward, normal, eye1, R, passing, side1, entityInstanceCustomData.Scale);
                            taken += 1.0f;
                        }
                    }
                    scene /= taken;
                }
                result.rgb += scene * bends / max(materialInstance.EmissivityStrength, 0.001f);
                result.w = saturate(result.w + bends);
            }
#endif
#ifndef PASS_UNLIT
            float3 eye2 = float3(at, 0.0f) - ray * surfaceAt;
            if (passing && Meets(eye2, ray) && PastEdge(eye2, ray, solidAt, side1, look))
            {
                float4 cards = CardVolume(float3(at, 0.0f), ray, look);
                cards.rgb = AsMade(cards.rgb);
                if (result.w + cards.w > 0.002f)
                    OverSky(result, cards, screenUV, max(materialInstance.EmissivityStrength, 0.001f));
            }
#endif
            // The rim is where the opening's picture ends and space begins: the same there.
            float band = smoothstep(0.85f, 0.97f, r / max(R, 0.05f)) * (1.0f - smoothstep(1.25f, 1.5f, r / max(R, 0.05f)));
            Forget = max(0.35f * result.w, 0.7f * band);   // (it has no motion of its own to go by, and the view flies past it)
#ifdef USES_LBUFFER
            if (band > 0.05f && result.w < BARELY)
            {
                result.rgb += LBuffer.SampleLevel(LinearSampler, screenUV, 0).rgb * (BARELY - result.w) / max(materialInstance.EmissivityStrength, 0.001f);
                result.w = BARELY;
            }
#endif
        }
    }

#ifdef PASS_UNLIT
    if (Own < 0.99f) NOTHING_HERE;
    // (The pass takes the exposure off again: what is see-through is written without it.)
    output.Color = (ColorLinearPremultiplied)float4(result.rgb * materialInstance.EmissivityStrength * (Post_.EnableExposure == 1 ? GetFrameExposure() : 1.0f), 1.0f);
    output.ColorOpacity = 1.0f;
    output.LinearDepthOffset = further;
    return;
#endif
#ifdef WRITE_MOTION_VECTOR
    OwnMotion = SkyMotion(input.PositionScreenSpace.xy);
#endif
    // (The game adds it all up in half floats, which end at 65504: a hundred times the brightest of its stars is more than that.)
    if (Counts > 2.0f) result.rgb = min(result.rgb, 600.0f / max(materialInstance.EmissivityStrength, 0.001f));
    // The light is already what reaches the eye, so it isn't multiplied by the cover.
    output.NormalView = normal;
    output.Color = (ColorLinearPremultiplied)float4(result.rgb * materialInstance.EmissivityStrength * INVERSE_COLOR_BOOST, result.w);
    output.ColorOpacity = result.w;
}

// The game doesn't sort what is see-through: it averages it, and counts what is further off for less, a hundredth past some
// 150 m. Seen through a cockpit's glass a tunnel would all but vanish behind the glass's own faint sheen, and the soft glow of
// a distant mouth would be lost. Ours counts for what it covers, however far it is: unless a station's shield is in front of it,
// which then shows over it as it should, but for where ours hides a ship: the shield would show it.
#ifdef PASS_TRANSPARENT
#include <Common/TBuffer.hlsli>
void WormholeTBufferWrite(out TBufferOutput output, float3 color, float3 addColor, float alpha, float linearZ, float weightFactor
#ifdef WRITE_MOTION_VECTOR
    , float3 motion
#endif
    )
{
#ifdef WRITE_MOTION_VECTOR
    TBufferWrite(output, color, addColor, alpha, Shielded && Counts < 2.0f ? linearZ : 0.0f, weightFactor * Counts, motion);
#else
    TBufferWrite(output, color, addColor, alpha, Shielded && Counts < 2.0f ? linearZ : 0.0f, weightFactor * Counts);
#endif
#ifdef WRITE_MOTION_VECTOR
    output.MotionVector = float4(OwnMotion, 0.0f, Own >= 0.5f ? 1.0f : 0.0f);
#endif
#ifdef FSR_MASKS
    output.Reactive = Forget;
    output.TransComp = Forget;
#endif
}
#undef TBufferWrite
#define TBufferWrite WormholeTBufferWrite
#endif

#include <Geometry/Passes/Pass_Pixel.hlsli>
