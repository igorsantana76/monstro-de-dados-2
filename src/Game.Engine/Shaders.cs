using Raylib_cs;

namespace Game.Engine;

/// <summary>Shader sources, written once for WebGL and adapted to desktop OpenGL.</summary>
internal static class Shaders
{
    public static Shader Load(string? vertex, string fragment)
    {
        bool web = OperatingSystem.IsBrowser();
        string? vs = vertex is null ? null : web ? "#version 100\nprecision highp float;\n" + vertex
            : "#version 330\n#define attribute in\n#define varying out\n" + vertex;
        string fs = web ? "#version 100\nprecision highp float;\nprecision highp sampler2D; // the default is low, too coarse for depth\n" + fragment
            : "#version 330\n#define varying in\n#define texture2D texture\nout vec4 outColor;\n#define gl_FragColor outColor\n" + fragment;
        Shader shader = Raylib.LoadShaderFromMemory(vs!, fs);
        if (shader.Id == 0 || shader.Id == Rlgl.GetShaderIdDefault()) throw new InvalidOperationException("this device could not build the 3D shaders");
        return shader;
    }

    // Ordered 4x4 dithering: opacity and light steps become pixel patterns instead of blends.
    private const string Dither = @"
float bayer2(vec2 a) { a = floor(a); return fract(a.x / 2.0 + a.y * a.y * 0.75); }
float bayer(vec2 a) { return bayer2(0.5 * a) * 0.25 + bayer2(a) + 0.03125; }
";

    /// <summary>Slow hills and valleys over the plane, about -2 to 2. <see cref="Terrain.Waves"/> is the same in C#.</summary>
    private const string Waves = @"
float waves(vec2 p) { return sin(p.x + sin(p.y * 0.7) * 1.3) + sin(p.y * 1.1 + sin(p.x * 0.6 + 1.7) * 1.4); }
";

    public const string BodyVertex = @"
attribute vec3 vertexPosition;
attribute vec3 vertexNormal;
attribute vec2 vertexTexCoord;
attribute vec4 copyX;
attribute vec4 copyY;
attribute vec4 copyZ;
attribute vec4 copyTint;
attribute vec4 copyLook;
uniform vec4 uView[4];
uniform vec4 uShadow[4];
varying vec2 vUv;
varying vec3 vNormal;
varying vec3 vWorld;
varying vec3 vInShadow;
varying vec4 vTint;
varying vec4 vLook;
void main()
{
    vec4 p = vec4(vertexPosition, 1.0);
    vec4 w = vec4(dot(p, copyX), dot(p, copyY), dot(p, copyZ), 1.0);
    vWorld = w.xyz;
    vNormal = vec3(dot(vertexNormal, copyX.xyz), dot(vertexNormal, copyY.xyz), dot(vertexNormal, copyZ.xyz));
    vUv = vertexTexCoord;
    vTint = copyTint;
    vLook = copyLook;
    vec4 s = vec4(w.xyz, 1.0);
    vInShadow = vec3(dot(s, uShadow[0]), dot(s, uShadow[1]), dot(s, uShadow[2])) * 0.5 + 0.5;
    gl_Position = vec4(dot(w, uView[0]), dot(w, uView[1]), dot(w, uView[2]), dot(w, uView[3]));
}";

    public const string BodyFragment = Dither + Waves + @"
varying vec2 vUv;
varying vec3 vNormal;
varying vec3 vWorld;
varying vec3 vInShadow;
varying vec4 vTint;
varying vec4 vLook;
uniform sampler2D texture0;
uniform sampler2D uShadowMap;
uniform float uPass;
uniform vec3 uSunWay;
uniform vec3 uSun;
uniform vec3 uSky;
uniform vec3 uGround;
uniform vec3 uFog;
uniform vec3 uFocus;
uniform vec3 uEye;
uniform vec4 uTuning;     // light bands, rim, shadow strength, shadow texel
uniform vec2 uFogRange;
uniform vec4 uLightAt[6]; // place and reach
uniform vec4 uLight[6];   // colour, and 1 when it is on
uniform float uMist;      // how much air lies between here and the horizon
uniform vec3 uPatch;      // tint of the darker patches of the ground
uniform vec4 uPath;       // colour of the trails, and their width
uniform vec4 uAir;        // shadow of the clouds, how far they have drifted, and strength of the lamps
void main()
{
    vec4 t = texture2D(texture0, vUv);
    float grid = bayer(gl_FragCoord.xy);
    if (t.a < 0.2 || vLook.z < grid * 0.98) discard;
    if (uPass > 0.5) { gl_FragColor = vec4(1.0); return; }
    float lit = max(t.a < 0.8 ? 1.0 : 0.0, vLook.y);
    vec3 color = t.rgb * vTint.rgb;
    vec3 n = normalize(vNormal);
    if (vLook.w > 0.7 && vLook.w < 0.8) n = normalize(n * 0.35 + vec3(0.0, 1.0, 0.0)); // thin plants take the light of the ground
    // The last number of the look says what this is: 1 a body with a lit rim, 0.75 a plant, 0.5 the ground, 0.25 a landmark on the horizon.
    bool ground = vLook.w > 0.4 && vLook.w < 0.6, distant = vLook.w > 0.2 && vLook.w < 0.3;
    if (ground && n.y > 0.9 && lit < 0.5)
    {
        float patches = clamp(waves(vWorld.xz * 0.017 + 9.0) * 0.4 + 0.5, 0.0, 1.0);
        color *= mix(vec3(1.0), uPatch, floor(patches * 3.0 + grid * 0.9) / 3.0);
        if (abs(waves(vWorld.xz * 0.011 + 3.0)) + grid * 0.07 < uPath.w) color = mix(color, uPath.rgb * (0.7 + dot(t.rgb, vec3(0.5))), 0.8);
    }
    float facing = max(dot(n, uSunWay), 0.0);
    float shade = 1.0;
    if (vInShadow.x > 0.0 && vInShadow.x < 1.0 && vInShadow.y > 0.0 && vInShadow.y < 1.0 && vInShadow.z < 1.0)
    {
        float bias = 0.0016 + 0.004 * (1.0 - facing);
        if (vInShadow.z - bias > texture2D(uShadowMap, vInShadow.xy).r) shade = 1.0 - uTuning.z;
    }
    if (uAir.x > 0.0) shade *= 1.0 - uAir.x * floor(clamp(waves(vWorld.xz * 0.012 - uAir.yz) - 0.3, 0.0, 1.0) * 2.0 + grid * 0.9) * 0.5;
    float bands = uTuning.x;
    float sun = floor(facing * shade * bands + grid * 0.8) / bands;
    vec3 light = mix(uGround, uSky, n.y * 0.5 + 0.5) + uSun * sun;
    for (int i = 0; i < 6; i++)
    {
        if (uLight[i].w < 0.5) break; // the ones in use come first
        vec3 to = uLightAt[i].xyz - vWorld;
        float fall = max(0.0, 1.0 - dot(to, to) / (uLightAt[i].w * uLightAt[i].w + 0.001));
        if (fall <= 0.0) continue;
        fall = fall * fall * (0.45 + 0.55 * max(dot(n, normalize(to + vec3(0.0, 0.01, 0.0))), 0.0));
        light += uLight[i].rgb * uAir.w * (floor(fall * 5.0 + grid * 0.8) / 5.0);
    }
    vec3 away = normalize(uEye - vWorld);
    float rim = pow(1.0 - max(dot(n, away), 0.0), 3.0) * uTuning.y * step(0.9, vLook.w);
    vec3 final = mix(color * light + uSky * rim, color * 1.12, lit);
    final = mix(final, vec3(1.0, 0.98, 0.94), vLook.x);
    float far = clamp((length(vWorld.xz - uFocus.xz) - uFogRange.x) / (uFogRange.y - uFogRange.x), 0.0, 1.0);
    far = floor(far * 8.0 + grid * 0.9) / 8.0;
    if (distant) far = mix(1.0, uMist, clamp(vWorld.y / 70.0, 0.0, 1.0)); // the feet are lost in the mist
    final = mix(final, uFog, min(far, 1.0));
    gl_FragColor = vec4(final, max(lit * (1.0 - far), vLook.x * 0.6));
}";

    /// <summary>Keeps only what glows and smears it along one axis.</summary>
    public const string GlowFragment = @"
varying vec2 fragTexCoord;
uniform sampler2D texture0;
uniform vec2 uStep;
uniform float uFirst;
vec3 pick(vec2 at) { vec4 c = texture2D(texture0, at); return uFirst > 0.5 ? c.rgb * c.a : c.rgb; }
void main()
{
    vec3 sum = pick(fragTexCoord) * 0.26;
    sum += (pick(fragTexCoord + uStep) + pick(fragTexCoord - uStep)) * 0.2;
    sum += (pick(fragTexCoord + uStep * 2.0) + pick(fragTexCoord - uStep * 2.0)) * 0.12;
    sum += (pick(fragTexCoord + uStep * 3.0) + pick(fragTexCoord - uStep * 3.0)) * 0.05;
    gl_FragColor = vec4(sum, 1.0);
}";

    /// <summary>The sky where nothing was drawn, then outline from depth, glow, colour steps and vignette.</summary>
    public const string FinishFragment = Dither + @"
varying vec2 fragTexCoord;
uniform sampler2D texture0;
uniform sampler2D uDepth;
uniform sampler2D uGlow;
uniform vec2 uTexel;
uniform vec4 uTuning;  // outline, outline depth, glow, colour steps
uniform vec2 uFade;    // depths where outlines start to go and are gone, with the fog
uniform vec4 uRange;   // near, far, vignette, how fast the floor itself gets deeper
uniform vec3 uAhead;   // the way the camera looks, and half of the picture to the right and up
uniform vec3 uRight;
uniform vec3 uUp;
uniform vec3 uEye;
uniform vec3 uFog;
uniform vec3 uSkyTop;
uniform vec3 uSunWay;
uniform vec2 uAir;     // 0 day, 1 dusk, 2 space; seconds
uniform vec4 uMood;    // tint of the moment, and flash
uniform vec4 uLand;    // where the hero is, how far the floor is drawn from there (0 for all of it), and the size of the map
float hash(vec2 p) { vec3 q = fract(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float noise(vec2 p)
{
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
float puffs(vec2 p) { return noise(p) * 0.55 + noise(p * 2.1 + 7.0) * 0.3 + noise(p * 4.3 + 3.0) * 0.15; }
vec3 stars(vec3 way, float grid)
{
    vec2 p = way.xz / (1.0 + abs(way.y)) * 58.0, cell = floor(p);
    float h = hash(cell + 11.0);
    if (h < 0.93) return vec3(0.0);
    vec2 at = fract(p) - 0.5;
    float twinkle = 0.7 + 0.3 * sin(uAir.y * (1.0 + h * 3.0) + h * 90.0);
    return max(abs(at.x), abs(at.y)) < 0.05 + 0.1 * fract(h * 71.0) ? mix(vec3(0.75, 0.85, 1.0), vec3(1.0, 0.85, 0.7), fract(h * 37.0)) * twinkle : vec3(0.0);
}
vec3 sky(vec2 at, float grid)
{
    vec3 way = normalize(uAhead + uRight * (at.x * 2.0 - 1.0) + uUp * (at.y * 2.0 - 1.0));
    float high = max(way.y, 0.0);
    if (uLand.z > 0.0 && way.y < 0.0)
    {
        // Floor too far to be drawn is still there, lost in the fog: its edge stays where the map ends, whoever walks.
        vec2 spot = uEye.xz - way.xz / way.y * uEye.y;
        if (min(spot.x, spot.y) > 0.0 && max(spot.x, spot.y) < uLand.w && length(spot - uLand.xy) > uLand.z) return uFog;
    }
    if (uAir.x > 1.5)
    {
        // Space all around: gas, stars, and a world that broke apart. Seen from above it slides a little, far below the floor.
        way = normalize(way + vec3(uEye.x, 0.0, uEye.z) * 0.0005 * max(-way.y - 0.5, 0.0));
        vec2 p = floor(vec2(way.x - way.z * 0.7, way.y * 1.2 + way.z * 0.5 + way.x * 0.2) * 80.0) / 80.0;
        float gas = clamp(puffs(p * 3.4 + 5.0) * 2.2 - 0.75, 0.0, 1.0);
        vec3 color = mix(uSkyTop, uFog, floor(gas * 5.0 + grid * 0.9) / 5.0);
        color = mix(color, vec3(0.86, 0.36, 0.42), floor(clamp(puffs(p * 2.6 + 21.0) * 3.0 - 1.75, 0.0, 1.0) * 3.0 + grid * 0.9) / 3.0 * 0.55);
        color += stars(way, grid);
        vec3 center = normalize(vec3(-0.1, 0.1, -0.99)), side = normalize(cross(vec3(0.0, 1.0, 0.0), center)), top = cross(center, side);
        if (dot(way, center) > 0.0)
        {
            vec2 q = floor(vec2(dot(way, side), dot(way, top)) * 150.0) / 150.0;
            float crack = q.x * 0.8 + q.y * 0.6 + (noise(q * 30.0) - 0.5) * 0.06;
            vec2 slid = crack > 0.05 ? q - vec2(0.05, 0.035) : q; // the piece that is drifting away
            float r = length(slid) / 0.15;
            if (r < 1.0 && (crack < 0.03 || crack > 0.075))
            {
                float light = clamp(dot(normalize(vec3(slid / 0.15, sqrt(1.0 - r * r))), normalize(vec3(-0.6, 0.6, 0.5))), 0.0, 1.0);
                float land = step(0.52, puffs(slid * 21.0));
                vec3 ground = mix(vec3(0.24, 0.3, 0.62), vec3(0.72, 0.5, 0.42), land);
                color = ground * (0.14 + 1.05 * floor(light * 4.0 + grid * 0.9) / 4.0);
                if (abs(crack - 0.05) < 0.05) color = mix(color, vec3(1.0, 0.55, 0.2), 0.8);
            }
            vec2 bit = floor(q * 60.0);
            if (crack > 0.0 && abs(crack - 0.055) < 0.03 && length(q) < 0.19 && hash(bit + 5.0) > 0.72) color = vec3(0.5, 0.36, 0.36);
        }
        return color;
    }
    float rise = pow(min(high * 1.3, 1.0), uAir.x > 0.5 ? 0.75 : 0.6);
    vec3 color = mix(uFog, uSkyTop, floor(rise * 12.0 + grid * 0.95) / 12.0);
    if (uAir.x > 0.5)
    {
        if (way.y < 0.0)
        {
            // The temple stands above a sea of clouds.
            vec2 p = (uEye.xz + way.xz / max(-way.y, 0.03) * (uEye.y + 160.0)) * 0.011;
            float thick = puffs(floor(p * 26.0) / 26.0 + uAir.y * 0.02);
            float fade = clamp(-way.y * 4.0, 0.0, 1.0);
            return mix(uFog, mix(vec3(0.5, 0.34, 0.62), vec3(1.0, 0.8, 0.8), floor(clamp(thick * 2.2 - 0.6, 0.0, 1.0) * 5.0 + grid * 0.9) / 5.0), fade);
        }
        color += stars(way, grid) * clamp(high * 3.0 - 0.5, 0.0, 1.0);
        // A great striped sun, low.
        vec3 center = normalize(vec3(-0.05, 0.12, -1.0));
        vec2 q = vec2(dot(way, normalize(cross(vec3(0.0, 1.0, 0.0), -center))), way.y - center.y);
        float r = length(q);
        if (dot(way, center) > 0.0 && r < 0.36) color = mix(color, vec3(1.0, 0.72, 0.6), floor((1.0 - r / 0.36) * 5.0 + grid * 0.9) / 5.0 * 0.5);
        if (dot(way, center) > 0.0 && r < 0.17 && (q.y > 0.02 || fract(q.y * 26.0) > 0.2 - q.y * 2.4)) color = mix(vec3(1.0, 0.42, 0.62), vec3(1.0, 0.93, 0.6), clamp(floor((q.y + 0.17) * 26.0 + grid) / 8.8, 0.0, 1.0));
    }
    // Flat clouds of big pixels, drifting.
    vec2 p = way.xz / (high + 0.14) * 1.5 + uAir.y * vec2(0.014, 0.006);
    float thick = puffs(floor(p * 18.0) / 18.0) - 0.05 * step(high, 0.05);
    vec3 cloud = uAir.x > 0.5 ? mix(vec3(1.0, 0.66, 0.68), uSkyTop, 0.12) : vec3(1.0, 0.99, 0.96);
    if (way.y > 0.012 && thick > 0.5) color = mix(color, cloud, thick > 0.6 ? 0.95 : thick > 0.55 ? 0.75 : 0.45);
    if (uAir.x < 0.5) { float d = dot(way, uSunWay); if (d > 0.9975) color = vec3(1.0, 0.98, 0.86); else if (d > 0.95) color = mix(color, vec3(1.0, 0.96, 0.8), floor((d - 0.95) * 20.0 * 4.0 + grid * 0.9) / 4.0 * 0.6); }
    return color;
}
float deep(vec2 at)
{
    float z = texture2D(uDepth, at).r * 2.0 - 1.0;
    return 2.0 * uRange.x * uRange.y / (uRange.y + uRange.x - z * (uRange.y - uRange.x));
}
void main()
{
    vec4 c = texture2D(texture0, fragTexCoord);
    vec3 color = c.rgb;
    bool open = texture2D(uDepth, fragTexCoord).r >= 0.99999;
    if (open) color = sky(fragTexCoord, bayer(fragTexCoord / uTexel));
    else if (uTuning.x > 0.0)
    {
        float here = deep(fragTexCoord);
        float gap = max(max(deep(fragTexCoord + vec2(uTexel.x, 0.0)), deep(fragTexCoord - vec2(uTexel.x, 0.0))),
            max(deep(fragTexCoord + vec2(0.0, uTexel.y)), deep(fragTexCoord - vec2(0.0, uTexel.y)))) - here;
        if (gap > uTuning.y + uRange.w * here * here) color *= 1.0 - uTuning.x * (1.0 - c.a) * clamp((uFade.y - here) / (uFade.y - uFade.x), 0.0, 1.0);
    }
    if (uTuning.z > 0.0) color += texture2D(uGlow, fragTexCoord).rgb * uTuning.z;
    color = color * uMood.rgb + uMood.w;
    vec2 off = fragTexCoord - 0.5;
    color *= 1.0 - uRange.z * dot(off, off) * 2.0;
    if (uTuning.w > 1.0) color = floor(color * uTuning.w + bayer(fragTexCoord / uTexel)) / uTuning.w;
    gl_FragColor = vec4(color, 1.0);
}";
}
