using Raylib_cs;

namespace Game.Engine;

/// <summary>Shader sources, written once for WebGL and adapted to desktop OpenGL.</summary>
public static class Shaders
{
    /// <summary>Set by a host whose OpenGL is OpenGL ES 2, like the browser and the Switch.</summary>
    public static bool UseEs2 { get; set; }

    public static Shader Load(string? vertex, string fragment)
    {
        bool web = UseEs2 || OperatingSystem.IsBrowser();
        string? vs = vertex is null ? null : web ? "#version 100\nprecision highp float;\n" + vertex
            : "#version 330\n#define attribute in\n#define varying out\n" + vertex;
        string fs = web ? "#version 100\nprecision highp float;\nprecision highp sampler2D; // the default is low, too coarse for depth\n" + fragment
            : "#version 330\n#define varying in\n#define texture2D texture\nout vec4 outColor;\n#define gl_FragColor outColor\n" + fragment;
        Shader shader = Raylib.LoadShaderFromMemory(vs!, fs);
        if (shader.Id == 0 || shader.Id == Rlgl.GetShaderIdDefault()) throw new InvalidOperationException("this device could not build the 3D shaders");
        return shader;
    }

    // Ordered 4x4 dithering: opacity becomes a pattern instead of a blend, which would need sorting.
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
uniform vec3 uEye;
uniform float uPass;
uniform float uFar;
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
    // Scenery in the air (0.125, and 0.19 with a shadow) keeps its place in the picture but takes the depth of the floor behind it, or of the far sky,
    // so whatever stands on the floor is drawn over it. A little of its own depth stays, to sort its parts.
    if (uPass < 0.5 && copyLook.w > 0.1 && copyLook.w < 0.2 && gl_Position.w > 1.0)
    {
        float most = max(uFar * 0.95 / gl_Position.w, 1.0), drop = uEye.y - w.y;
        float reach = drop > 0.01 ? clamp((uEye.y - 0.05) / drop, 1.0, most) : most;
        vec4 back = vec4(uEye + (w.xyz - uEye) * mix(1.0, reach, 0.998), 1.0);
        gl_Position.z = dot(back, uView[2]) / dot(back, uView[3]) * gl_Position.w;
    }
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
uniform vec4 uTuning;     // where light turns to shade, rim, strength of the shade, shadow texel
uniform vec3 uShade;      // colour the shaded side leans to
uniform float uPixel;     // world units a pixel covers, one unit away from the camera
uniform vec2 uFogRange;
uniform vec4 uLightAt[6]; // place and reach
uniform vec4 uLight[6];   // colour, and 1 when it is on
uniform float uMist;      // how much air lies between here and the horizon
uniform vec3 uPatch;      // tint of the darker patches of the ground
uniform vec4 uPath;       // colour of the trails, and their width
uniform vec4 uAir;        // shadow of the clouds, how far they have drifted, and strength of the lamps
uniform vec4 uRim;       // fog at the edge of the map: how far inside it begins and how far outside it hides all, and the distances from the hero where it starts to count and counts whole
uniform vec2 uMap;       // size of the map, and how much earlier the fog of a far edge begins, by the distance
float shore(vec2 p, vec2 hero)
{
    vec2 beyond = max(-p, p - uMap.x);
    float far = length(p - hero), inside = max(uRim.x, far * uMap.y);
    return clamp((max(beyond.x, beyond.y) + inside) / (inside + uRim.y), 0.0, 1.0) * clamp((far - uRim.z) / (uRim.w - uRim.z), 0.0, 1.0);
}
uniform vec3 uDrain;      // how far around the focus the colour is gone, and the light left in the grey (third)
// A hard edge with one soft pixel; 'soft' is how much the value changes over a pixel.
float edge(float at, float value, float soft) { return clamp((value - at) / soft + 0.5, 0.0, 1.0); }
// The four neighbours in the shadow map blended and cut in two again: a clean edge in place of squares.
float sunlight(vec2 at, float z)
{
    vec2 p = at / uTuning.w - 0.5, f = fract(p), o = (floor(p) + 0.5) * uTuning.w;
    float a = step(z, texture2D(uShadowMap, o).r), b = step(z, texture2D(uShadowMap, o + vec2(uTuning.w, 0.0)).r);
    float c = step(z, texture2D(uShadowMap, o + vec2(0.0, uTuning.w)).r), d = step(z, texture2D(uShadowMap, o + vec2(uTuning.w)).r);
    return smoothstep(0.35, 0.65, mix(mix(a, b, f.x), mix(c, d, f.x), f.y));
}
void main()
{
    vec4 t = texture2D(texture0, vUv);
    bool shades = uPass > 0.5 && vLook.w > 0.15 && vLook.w < 0.2; // a bird: its shadow is whole, however faint it is itself
    bool picture = vLook.w > 0.35 && vLook.w < 0.4;
    if (t.a < (picture ? 0.5 : 0.2) || !shades && vLook.z < bayer(gl_FragCoord.xy) * 0.98) discard;
    if (uPass > 0.5 && vLook.z < 0.97 && vLook.w > 0.1 && vLook.w < 0.15) discard; // what the wind carries casts no shadow on the bodies
    if (uPass > 0.5) { gl_FragColor = vec4(1.0); return; }
    float lit = max(t.a < 0.8 ? 1.0 : 0.0, vLook.y);
    vec3 color = t.rgb * vTint.rgb, n = normalize(vNormal), away = uEye - vWorld;
    float reach = length(away), pixel = reach * uPixel;
    away /= reach;
    // The last number of the look says what this is: 1 a body with a lit rim, 0.75 a plant, 0.5 the ground, 0.25 a landmark on the horizon.
    bool body = vLook.w > 0.9, plant = vLook.w > 0.7 && vLook.w < 0.8, ground = vLook.w > 0.4 && vLook.w < 0.6, distant = vLook.w > 0.2 && vLook.w < 0.3, air = vLook.w > 0.1 && vLook.w < 0.2;
    if (plant) n = normalize(n * 0.35 + vec3(0.0, 1.0, 0.0)); // thin plants take the light of the ground
    float floorPixel = pixel / max(dot(n, away), 0.08); // a pixel covers more of a floor seen from low
    if (ground && n.y > 0.9 && lit < 0.5)
    {
        float wide = waves(vWorld.xz * 0.017 + 9.0) * 0.4 + 0.5, trail = abs(waves(vWorld.xz * 0.011 + 3.0));
        color *= mix(vec3(1.0), uPatch, 0.55 * edge(0.35, wide, floorPixel * 0.012) + 0.45 * edge(0.72, wide, floorPixel * 0.012));
        float outside = edge(uPath.w, trail, floorPixel * 0.02), border = edge(uPath.w - 0.022, trail, floorPixel * 0.02);
        color = mix(uPath.rgb * mix(vec3(1.06), vec3(0.74, 0.68, 0.62), border), color, outside);
    }
    float facing = dot(n, uSunWay), sun = edge(uTuning.x, facing, clamp(pixel * 0.3, 0.02, 0.3));
    if (sun > 0.0 && vInShadow.x > 0.0 && vInShadow.x < 1.0 && vInShadow.y > 0.0 && vInShadow.y < 1.0 && vInShadow.z < 1.0)
        sun *= sunlight(vInShadow.xy, vInShadow.z - 0.0018 - 0.005 * (1.0 - max(facing, 0.0)));
    if (uAir.x > 0.0) sun *= 1.0 - uAir.x * 0.6 * edge(0.9, waves(vWorld.xz * 0.012 - uAir.yz), floorPixel * 0.025);
    // The shaded side is another hue, not the same one darker.
    vec3 bright = uSky * 0.42 + uSun * 0.92, dark = mix(bright, mix(uGround, uSky, 0.72) * uShade, uTuning.z);
    vec3 light = mix(dark, bright + uSun * 0.16 * edge(0.86, facing, 0.03), sun);
    if (!ground)
        for (int i = 0; i < 6; i++)
        {
            if (uLight[i].w < 0.5) break; // the ones in use come first
            vec3 to = uLightAt[i].xyz - vWorld;
            float fall = 1.0 - dot(to, to) / (uLightAt[i].w * uLightAt[i].w + 0.001);
            if (fall <= 0.0) continue;
            fall *= 0.45 + 0.55 * max(dot(n, normalize(to + vec3(0.0, 0.01, 0.0))), 0.0);
            light += uLight[i].rgb * uAir.w * 0.4 * edge(0.45, fall, 0.03);
        }
    vec3 final = color * light;
    if (body)
    {
        float glint = edge(0.965, dot(n, normalize(uSunWay + away)), 0.01) * sun;
        float rim = edge(0.66, (1.0 - max(dot(n, away), 0.0)) * (0.62 + 0.45 * facing), 0.04);
        final += (color * 0.35 + uSun * 0.16) * uTuning.y * max(glint * 0.7, rim * (0.25 + 0.45 * sun));
    }
    final = mix(final, color * 1.12, lit);
    final = mix(final, vec3(1.0, 0.98, 0.94), vLook.x);
    float far = clamp((length(vWorld.xz - uFocus.xz) - uFogRange.x) / (uFogRange.y - uFogRange.x), 0.0, 1.0);
    if (uRim.y > -1000.0) far = max(far, shore(vWorld.xz, uFocus.xz));
    if (distant) far = mix(1.0, uMist, clamp(vWorld.y / 70.0, 0.0, 1.0)); // the feet are lost in the mist
    final = mix(final, uFog, far);
    // Surfaces 0.94 (the hero) and 0.06 (its sparks) keep their colours.
    if (uDrain.x > 0.0 && !(vLook.w > 0.92 && vLook.w < 0.96) && !(vLook.w > 0.04 && vLook.w < 0.09))
    {
        float gray = dot(final, vec3(0.3, 0.59, 0.11));
        gray = mix(gray, gray * gray * (3.0 - 2.0 * min(gray, 1.0)), 0.6) * uDrain.z;
        final = mix(final, vec3(gray), clamp((uDrain.x - length(vWorld.xz - uFocus.xz)) / (4.0 + uDrain.x * 0.25), 0.0, 1.0));
    }
    // Alpha is how much it glows. 0.04 marks a plant, inked in its own green, and 0.08 what is seen through, which has no ink.
    if (air) { gl_FragColor = vec4(final, 0.08); return; } // no halo: it would spread over the bodies
    gl_FragColor = vec4(final, max(max(lit * (1.0 - far), vLook.x * 0.6), vLook.z < 0.97 ? 0.08 : (plant || !body) ? 0.04 : 0.0));
}";

    /// <summary>
    /// A strip laid on the floor, along which waves of light run (Trail.cs). It costs only the pixels it covers, and nothing to the rest of the ground.
    /// The place is on the map; the texture coordinates are the way across the strip, from -1 to 1, and along it, one unit for each wave.
    /// </summary>
    public const string WaveVertex = @"
attribute vec3 vertexPosition;
attribute vec2 vertexTexCoord;
attribute float show;
uniform vec4 uView[4];
varying vec2 vWay;
varying float vShow;
void main()
{
    vec4 w = vec4(vertexPosition, 1.0);
    vWay = vertexTexCoord;
    vShow = show;
    gl_Position = vec4(dot(w, uView[0]), dot(w, uView[1]), dot(w, uView[2]), dot(w, uView[3]));
}";

    public const string WaveFragment = @"
varying vec2 vWay;
varying float vShow;
void main()
{
    float crest = (fract(vWay.y) - 0.5) * 7.0, wave = vShow * exp(-crest * crest - vWay.x * vWay.x * 4.0) * (1.0 - vWay.x * vWay.x);
    gl_FragColor = vec4(mix(vec3(1.0, 0.17, 0.13), vec3(1.0, 0.5, 0.35), wave * wave * 0.6), wave);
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

    /// <summary>A painted sky where nothing was drawn, then ink from depth, glow, colour and vignette.</summary>
    public const string FinishFragment = @"
varying vec2 fragTexCoord;
uniform sampler2D texture0;
uniform sampler2D uDepth;
uniform sampler2D uGlow;
uniform vec2 uTexel;
uniform vec4 uTuning;  // ink, depth that makes a line, glow, colour
uniform vec3 uInk;     // width in pixels, strength on folds, and 1 for lines looked for in every direction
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
uniform float uNight;  // how much of the day is gone
uniform vec4 uMood;    // tint of the moment, and flash
uniform vec2 uDrain;   // how much of the colour of the sky is gone, and the light left in the grey
uniform vec4 uLand;    // where the hero is, how far the floor is drawn from there (0 for all of it), and the size of the map
float hash(vec2 p) { vec3 q = fract(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float noise(vec2 p)
{
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
float puffs(vec2 p) { return noise(p) * 0.55 + noise(p * 2.1 + 7.0) * 0.3 + noise(p * 4.3 + 3.0) * 0.15; }
float size() { return 2.0 * length(uUp) * uTexel.y; } // of a pixel, as an angle
float cut(float at, float v, float steep) { return clamp((v - at) / (steep * size()) + 0.5, 0.0, 1.0); }
vec3 stars(vec3 way)
{
    vec2 p = way.xz / (1.0 + abs(way.y)) * 58.0, cell = floor(p);
    float h = hash(cell + 11.0);
    if (h < 0.93) return vec3(0.0);
    float twinkle = 0.7 + 0.3 * sin(uAir.y * (1.0 + h * 3.0) + h * 90.0);
    return mix(vec3(0.75, 0.85, 1.0), vec3(1.0, 0.85, 0.7), fract(h * 37.0)) * twinkle * (1.0 - cut(0.06 + 0.12 * fract(h * 71.0), length(fract(p) - 0.5), 58.0));
}
// Heaps of cloud standing on the horizon: a lit crown and a shaded belly.
vec3 clouds(vec3 color, vec3 way, vec3 crown, vec3 belly)
{
    // Around the horizon on a circle whose radius is the height, so there is no seam where it closes.
    float up = way.y * 9.0, drift = uAir.y * 0.02;
    vec2 circle = normalize(way.xz);
    float base = noise(circle * 2.9 + 40.0 + drift) * 1.7 - 0.25 - up * 1.02;
    if (base < -1.0 || way.y < 0.0) return color;
    float shape = base + puffs(circle * (7.0 + up * 1.7) + 40.0 + drift) * 1.5;
    float under = base + puffs(circle * (7.3 + up * 1.7) + 40.15 + drift) * 1.5 - 0.12;
    return mix(color, mix(crown, belly, cut(0.8, under, 18.0)), cut(0.55, shape, 18.0) * smoothstep(0.0, 0.06, way.y) * 0.96);
}
vec3 space(vec3 way)
{
    // Space all around: gas in flat layers, stars, and a world that broke apart.
    vec2 p = vec2(way.x - way.z * 0.7, way.y * 1.2 + way.z * 0.5 + way.x * 0.2);
    float gas = puffs(p * 3.4 + 5.0), warm = puffs(p * 2.6 + 21.0);
    vec3 color = mix(uSkyTop, uFog, 0.3 * cut(0.42, gas, 6.0) + 0.3 * cut(0.54, gas, 6.0) + 0.25 * cut(0.66, gas, 6.0));
    color = mix(color, vec3(0.86, 0.36, 0.42), 0.24 * cut(0.62, warm, 5.0) + 0.26 * cut(0.72, warm, 5.0));
    color += stars(way);
    vec3 center = normalize(vec3(-0.1, 0.1, -0.99)), side = normalize(cross(vec3(0.0, 1.0, 0.0), center)), top = cross(center, side);
    if (dot(way, center) > 0.0)
    {
        vec2 q = vec2(dot(way, side), dot(way, top));
        float crack = q.x * 0.8 + q.y * 0.6 + (noise(q * 30.0) - 0.5) * 0.06;
        vec2 slid = crack > 0.05 ? q - vec2(0.05, 0.035) : q; // the piece that is drifting away
        float r = length(slid) / 0.15;
        if (r < 1.0 && (crack < 0.03 || crack > 0.075))
        {
            float light = dot(normalize(vec3(slid / 0.15, sqrt(1.0 - r * r))), normalize(vec3(-0.6, 0.6, 0.5)));
            color = mix(vec3(0.24, 0.3, 0.62), vec3(0.72, 0.5, 0.42), cut(0.52, puffs(slid * 21.0), 40.0));
            color *= mix(vec3(0.3, 0.26, 0.5), vec3(1.0), cut(0.2, light, 8.0)) + 0.18 * cut(0.8, light, 8.0);
            if (abs(crack - 0.05) < 0.045) color = vec3(1.0, 0.6, 0.24);
            color = mix(color, vec3(0.1, 0.07, 0.2), cut(0.965, r, 7.0));
        }
        vec2 bit = floor(q * 60.0);
        if (crack > 0.0 && abs(crack - 0.055) < 0.03 && length(q) < 0.19 && hash(bit + 5.0) > 0.72 && length(fract(q * 60.0) - 0.5) < 0.38) color = vec3(0.5, 0.36, 0.36);
    }
    return color;
}
vec3 sky(vec2 at)
{
    vec3 way = normalize(uAhead + uRight * (at.x * 2.0 - 1.0) + uUp * (at.y * 2.0 - 1.0));
    if (uLand.z > 0.0 && way.y < 0.0)
    {
        // Floor too far to be drawn is still there, lost in the fog: its edge stays where the map ends, whoever walks.
        vec2 spot = uEye.xz - way.xz / way.y * uEye.y;
        if (min(spot.x, spot.y) > 0.0 && max(spot.x, spot.y) < uLand.w && length(spot - uLand.xy) > uLand.z) return uFog;
    }
    // Seen from above, space slides a little, far below the floor.
    if (uAir.x > 1.5) return space(normalize(way + vec3(uEye.x, 0.0, uEye.z) * 0.0005 * max(-way.y - 0.5, 0.0)));
    float high = max(way.y, 0.0);
    vec3 color = mix(uFog, uSkyTop, pow(min(high * 1.4, 1.0), 0.75));
    if (uAir.x < 0.5)
    {
        if (uNight > 0.0) color += stars(way) * uNight * clamp(high * 3.0 - 0.3, 0.0, 1.0);
        color = clouds(color, way, mix(vec3(1.0, 1.0, 0.98), vec3(0.36, 0.44, 0.7), uNight), mix(vec3(0.76, 0.87, 0.97), vec3(0.2, 0.27, 0.5), uNight));
        return mix(color, mix(vec3(1.0, 0.98, 0.86), vec3(0.9, 0.95, 1.0), uNight), cut(0.9975, dot(way, uSunWay), 0.08));
    }
    if (way.y < 0.0)
    {
        // The temple stands above a sea of clouds.
        vec2 p = (uEye.xz + way.xz / max(-way.y, 0.03) * (uEye.y + 160.0)) * 0.011;
        float thick = puffs(p + uAir.y * 0.02), steep = 4.0 / max(-way.y, 0.03);
        vec3 sea = mix(mix(vec3(0.62, 0.42, 0.7), vec3(0.86, 0.6, 0.76), cut(0.42, thick, steep)), vec3(1.0, 0.82, 0.82), cut(0.58, thick, steep));
        return mix(uFog, sea * mix(vec3(1.0), vec3(0.36, 0.32, 0.58), uNight), clamp(-way.y * 2.6, 0.0, 1.0));
    }
    color += stars(way) * clamp(high * 3.0 - 0.5, 0.0, 1.0);
    // A great striped sun, low, with two flat halos.
    vec3 center = normalize(vec3(-0.05, 0.12, -1.0));
    if (dot(way, center) > 0.0)
    {
        vec2 q = vec2(dot(way, normalize(cross(vec3(0.0, 1.0, 0.0), -center))), way.y - center.y);
        float r = length(q);
        color = mix(color, vec3(1.0, 0.72, 0.6), (1.0 - uNight) * (0.22 * (1.0 - cut(0.34, r, 1.0)) + 0.22 * (1.0 - cut(0.25, r, 1.0))));
        float stripe = q.y > 0.02 ? 1.0 : cut(0.2 - q.y * 2.4, fract(q.y * 26.0), 26.0);
        color = mix(color, mix(vec3(1.0, 0.42, 0.62), vec3(1.0, 0.88, 0.56), 0.5 * cut(-0.03, q.y, 1.0) + 0.5 * cut(0.06, q.y, 1.0)), (1.0 - uNight) * stripe * (1.0 - cut(0.17, r, 1.0)));
    }
    if (uNight > 0.0) color = mix(color, vec3(0.92, 0.9, 1.0), uNight * cut(0.9975, dot(way, uSunWay), 0.08));
    return clouds(color, way, mix(vec3(1.0, 0.74, 0.72), vec3(0.42, 0.34, 0.68), uNight), mix(vec3(0.72, 0.46, 0.74), vec3(0.26, 0.2, 0.48), uNight));
}
uniform vec4 uRim;       // fog at the edge of the map: how far inside it begins and how far outside it hides all, and the distances from the hero where it starts to count and counts whole
uniform vec2 uMap;       // size of the map, and how much earlier the fog of a far edge begins, by the distance
float shore(vec2 p, vec2 hero)
{
    vec2 beyond = max(-p, p - uMap.x);
    float far = length(p - hero), inside = max(uRim.x, far * uMap.y);
    return clamp((max(beyond.x, beyond.y) + inside) / (inside + uRim.y), 0.0, 1.0) * clamp((far - uRim.z) / (uRim.w - uRim.z), 0.0, 1.0);
}
float deep(float z) { return 2.0 * uRange.x * uRange.y / (uRange.y + uRange.x - (z * 2.0 - 1.0) * (uRange.y - uRange.x)); }
float raw(vec2 at) { return texture2D(uDepth, at).r; }
// The nearest and the farthest neighbours on a line through here, and how much the surface bends along it.
void probe(inout float gap, inout float fold, vec2 o, float z, float near)
{
    float a = raw(fragTexCoord + o), b = raw(fragTexCoord - o);
    gap = max(gap, max(a, b));
    // A neighbour much nearer or farther is another body, not a fold of this one.
    if (max(abs(a - z), abs(b - z)) * near < 5.0) fold = max(fold, abs(a + b - 2.0 * z));
}
void main()
{
    vec4 c = texture2D(texture0, fragTexCoord);
    vec3 color = c.rgb;
    float z = raw(fragTexCoord);
    if (z >= 0.99999)
    {
        color = sky(fragTexCoord);
        color = mix(color, vec3(dot(color, vec3(0.3, 0.59, 0.11))) * uDrain.y, uDrain.x);
    }
    else if (uTuning.x > 0.0)
    {
        float here = deep(z), fade = clamp((uFade.y - here) / (uFade.y - uFade.x), 0.0, 1.0);
        if (uRim.y > -1000.0) fade *= 1.0 - min(shore((uEye + (uAhead + uRight * (fragTexCoord.x * 2.0 - 1.0) + uUp * (fragTexCoord.y * 2.0 - 1.0)) * here).xz, uLand.xy) * 1.6, 1.0);
        if (fade > 0.0)
        {
            // Lines are thicker on what is close.
            float r = max(1.0, uInk.x * clamp(150.0 / here, 0.55, 1.7)), gap = z, fold = 0.0, units = here * here / uRange.x;
            probe(gap, fold, vec2(uTexel.x, 0.0) * r, z, units);
            probe(gap, fold, vec2(0.0, uTexel.y) * r, z, units);
            if (uInk.z > 0.5)
            {
                probe(gap, fold, uTexel * r * 0.707, z, units);
                probe(gap, fold, vec2(uTexel.x, -uTexel.y) * r * 0.707, z, units);
            }
            float limit = uTuning.y + uRange.w * here * here * 1.5;
            // In a plane the stored depth is linear over the picture, so what is left over is a fold.
            fold = fold * units / (2.0 * r);
            float ink = max(smoothstep(limit * 0.8, limit * 1.2, deep(gap) - here), uInk.y * smoothstep(0.45, 0.75, fold - here * 0.0012));
            bool leaf = c.a > 0.02 && c.a < 0.06;
            if (c.a > 0.06 && c.a < 0.1) ink = 0.0;
            vec3 line = leaf ? color * vec3(0.62, 0.7, 0.66) : color * vec3(0.16, 0.12, 0.24) + vec3(0.02, 0.01, 0.05);
            color = mix(color, line, ink * fade * uTuning.x * (1.0 - 0.75 * c.a));
        }
    }
    if (uTuning.z > 0.0) color += texture2D(uGlow, fragTexCoord).rgb * uTuning.z;
    color = color * uMood.rgb + uMood.w;
    color = mix(vec3(dot(color, vec3(0.3, 0.59, 0.11))), color, uTuning.w);
    vec2 off = fragTexCoord - 0.5;
    gl_FragColor = vec4(clamp(color * (1.0 - uRange.z * dot(off, off) * 2.0), 0.0, 1.0), 1.0);
}";

    private const string Smooth = @"
varying vec2 fragTexCoord;
uniform sampler2D texture0;
uniform vec2 uTexel;
float bright(vec3 c) { return dot(c, vec3(0.3, 0.59, 0.11)); }
vec3 at(vec2 o) { return texture2D(texture0, fragTexCoord + o * uTexel).rgb; }
vec3 smoothed()
{
    vec3 here = at(vec2(0.0));
    float m = bright(here), a = bright(at(vec2(-0.5, -0.5))), b = bright(at(vec2(0.5, -0.5))), c = bright(at(vec2(-0.5, 0.5))), d = bright(at(vec2(0.5, 0.5)));
    float low = min(m, min(min(a, b), min(c, d))), high = max(m, max(max(a, b), max(c, d)));
    if (high - low < max(0.04, high * 0.1)) return here;
    // Along the line, not across it.
    vec2 way = vec2((c + d) - (a + b), (a + c) - (b + d));
    way = clamp(way / (min(abs(way.x), abs(way.y)) + max((a + b + c + d) * 0.03, 0.008)), -8.0, 8.0);
    vec3 near = 0.5 * (at(way * -0.1667) + at(way * 0.1667)), wide = near * 0.5 + 0.25 * (at(way * -0.5) + at(way * 0.5));
    float w = bright(wide);
    return w < low || w > high ? near : wide;
}
";

    /// <summary>Softens the stairs of slanted lines while the picture goes to the screen (after FXAA).</summary>
    public const string SmoothFragment = Smooth + @"
void main() { gl_FragColor = vec4(smoothed(), 1.0); }";

    // How far something is, from the depth that was stored.
    private const string Depths = @"
uniform sampler2D uDepth;
uniform vec3 uRange; // near, far, and where the background begins
float behind(vec2 at) { return smoothstep(uRange.z, uRange.z * 2.2, 2.0 * uRange.x * uRange.y / (uRange.y + uRange.x - (texture2D(uDepth, at).r * 2.0 - 1.0) * (uRange.y - uRange.x))); }
";

    /// <summary>Smears only what lies behind the one in focus, whose colours must not leak out. Alpha counts how much of it there was.</summary>
    public const string BehindFragment = @"
varying vec2 fragTexCoord;
uniform sampler2D texture0;
uniform vec2 uStep;
uniform float uFirst;" + Depths + @"
vec4 pick(float i)
{
    vec2 at = fragTexCoord + uStep * i;
    vec4 c = texture2D(texture0, at);
    return uFirst > 0.5 ? vec4(c.rgb, 1.0) * behind(at) : c;
}
void main()
{
    gl_FragColor = pick(0.0) * 0.2 + (pick(1.0) + pick(-1.0)) * 0.17 + (pick(2.0) + pick(-2.0)) * 0.12 + (pick(3.0) + pick(-3.0)) * 0.07 + (pick(4.0) + pick(-4.0)) * 0.04;
}";

    /// <summary>One body in focus: the rest is out of focus and darker, with rays of light opening behind the body, or one of the powers in flat colours.</summary>
    public const string SpotlightFragment = Smooth + Depths + @"
uniform sampler2D uSoft;
uniform vec4 uSpot;   // where the light opens, how wide the picture is, seconds
uniform vec4 uTuning; // darkness behind, rays, softening of the edges, and how far the darkness of the bottom climbs
uniform vec3 uRays;
uniform vec2 uPower; // which one, as StartDef.Powers counts them, and how much of the world shows through
float hash(vec2 p) { vec3 q = fract(p.xyx * 0.1031); q += dot(q, q.yzx + 33.33); return fract((q.x + q.y) * q.z); }
float noise(vec2 p)
{
    vec2 i = floor(p), f = fract(p);
    f = f * f * (3.0 - 2.0 * f);
    return mix(mix(hash(i), hash(i + vec2(1.0, 0.0)), f.x), mix(hash(i + vec2(0.0, 1.0)), hash(i + vec2(1.0, 1.0)), f.x), f.y);
}
float puffs(vec2 p) { return noise(p) * 0.5 + noise(p * 2.1 + 7.0) * 0.28 + noise(p * 4.3 + 3.0) * 0.14 + noise(p * 8.7) * 0.08; }
float cut(float at, float v) { return smoothstep(at - 0.008, at + 0.008, v); }
vec3 ramp(float v, vec3 a, vec3 b, vec3 c, vec3 d, vec3 e) { return mix(mix(mix(mix(a, b, cut(0.2, v)), c, cut(0.4, v)), d, cut(0.6, v)), e, cut(0.8, v)); }
// Two cell distances: the crack between plates is where they are equal.
vec3 cells(vec2 p)
{
    vec2 i = floor(p), f = fract(p);
    float a = 9.0, b = 9.0, id = 0.0;
    for (int y = -1; y <= 1; y++) for (int x = -1; x <= 1; x++)
    {
        vec2 g = vec2(float(x), float(y)), o = vec2(hash(i + g), hash(i + g + 19.0));
        float d = length(g + o * 0.86 - f);
        if (d < a) { b = a; a = d; id = hash(i + g + 5.0); } else if (d < b) b = d;
    }
    return vec3(a, b - a, id);
}
vec3 fire(vec2 p, float t)
{
    float flame = puffs(vec2(p.x * 3.2, p.y * 1.7 - t * 1.5) + puffs(vec2(p.x * 2.0 + 9.0, p.y * 2.0 - t * 0.9)) * 1.1);
    float v = flame * 1.5 - (p.y + 0.42) * 0.72 + 0.1;
    vec3 c = ramp(v, vec3(0.2, 0.02, 0.09), vec3(0.56, 0.04, 0.08), vec3(0.95, 0.2, 0.04), vec3(1.0, 0.56, 0.06), vec3(1.0, 0.92, 0.45));
    vec2 e = vec2(p.x * 13.0 + sin(p.y * 5.0 + t) * 0.8, p.y * 13.0 - t * 3.4), i = floor(e);
    return hash(i) > 0.9 ? mix(vec3(1.0, 0.85, 0.35), c, smoothstep(0.05, 0.16, length(fract(e) - 0.5))) : c;
}
vec3 water(vec2 p, float t)
{
    // Light through the water, then a great wave that curls.
    float web = min(cells(p * 4.0 + vec2(t * 0.25, sin(t * 0.4) * 0.3)).y, cells(p * 5.3 - vec2(t * 0.2, 0.0) + 4.0).y);
    vec3 c = mix(vec3(0.01, 0.12, 0.36), vec3(0.0, 0.42, 0.68), smoothstep(-0.5, 0.5, p.y));
    c = mix(c, vec3(0.3, 0.92, 0.94), (1.0 - smoothstep(0.03, 0.075, web)) * 0.75);
    for (int i = 0; i < 3; i++)
    {
        float k = float(i), top = 0.18 - k * 0.2 + sin(p.x * (2.6 + k) + t * (0.9 + k * 0.3) + k * 2.0) * 0.09 + (puffs(vec2(p.x * 5.0 + t, k * 7.0 + t * 0.4)) - 0.5) * 0.1;
        float under = top - p.y;
        vec3 body = mix(vec3(0.02, 0.5, 0.78), vec3(0.01, 0.16, 0.46), k * 0.42);
        body = mix(body, vec3(0.1, 0.78, 0.92), cut(0.55, fract(under * 9.0 + sin(p.x * 6.0 + t + k) * 0.35)) * 0.45);
        c = mix(c, body, cut(0.0, under));
        c = mix(c, vec3(0.93, 1.0, 1.0), cut(0.0, under) * (1.0 - cut(0.022 + 0.03 * noise(vec2(p.x * 16.0 + t * 2.0, k)), under)));
    }
    return c;
}
vec3 earth(vec2 p, float t)
{
    vec3 big = cells(p * 3.1 + 2.0), small = cells(p * 8.0 + 7.0);
    float light = 0.5 + 0.5 * big.z, beat = 0.75 + 0.25 * sin(t * 1.6 - length(p) * 7.0);
    vec3 c = mix(vec3(0.24, 0.13, 0.08), vec3(0.62, 0.38, 0.16), cut(0.62, light) * 0.5 + cut(0.82, light) * 0.5);
    c *= 0.82 + 0.3 * cut(0.5, small.z);
    c = mix(c, c * 0.55, 1.0 - cut(0.05, small.y));
    float crack = big.y + (puffs(p * 11.0) - 0.5) * 0.1;
    c = mix(c, vec3(0.1, 0.05, 0.05), 1.0 - cut(0.16, crack));
    c = mix(c, vec3(0.12, 0.72, 0.28), 1.0 - cut(0.085, crack));
    return mix(c, vec3(0.8, 1.0, 0.45) * beat + 0.1, 1.0 - cut(0.035, crack));
}
float bolt(vec2 p, float t, float k)
{
    float turn = floor(t * 1.7 + k * 0.37), x = (hash(vec2(turn, k)) - 0.5) * 1.9;
    float way = x + (noise(vec2(p.y * 5.0, turn * 3.0 + k)) - 0.5) * 0.4 + (noise(vec2(p.y * 21.0, turn + k)) - 0.5) * 0.1;
    return (1.0 - smoothstep(0.004, 0.012, abs(p.x - way))) * step(fract(t * 1.7 + k * 0.37), 0.45);
}
vec3 air(vec2 p, float t)
{
    float r = length(p), a = atan(p.y, p.x), arm = a + 1.6 * log(r + 0.05) + t * 0.45;
    float v = puffs(vec2(cos(arm), sin(arm)) * 2.2 + vec2(r * 3.0 - t * 0.2, 5.0)) * 0.8 + 0.32 * (0.5 + 0.5 * sin(arm * 3.0));
    vec3 c = ramp(v, vec3(0.13, 0.08, 0.36), vec3(0.3, 0.24, 0.66), vec3(0.44, 0.52, 0.92), vec3(0.66, 0.84, 1.0), vec3(0.96, 1.0, 1.0));
    c = mix(c, vec3(0.94, 0.98, 1.0), 1.0 - smoothstep(0.02, 0.3, r));
    return c + vec3(0.8, 0.75, 1.0) * (bolt(p, t, 1.0) + bolt(p, t, 2.0));
}
vec3 element(float n, vec2 p, float t) { return n < 0.5 ? fire(p, t) : n < 1.5 ? water(p, t) : n < 2.5 ? earth(p, t) : air(p, t); }
vec3 elements(vec2 p, float t, float kind)
{
    if (kind < 4.5) return element(kind - 1.0, p, t);
    float r = length(p), a = atan(p.y, p.x) / 6.28318 + 0.5;
    if (kind < 5.5)
    {
        // Four worlds that meet behind the one in focus; the border is lightning.
        a += (noise(vec2(r * 9.0, floor(t * 9.0))) - 0.5) * 0.05 * smoothstep(0.0, 0.4, r) + (noise(vec2(r * 3.0, 3.0)) - 0.5) * 0.06;
        float part = fract(a + 0.125) * 4.0, n = floor(part), rim = min(fract(part), 1.0 - fract(part)) * r;
        // From the left, clockwise from below: water, earth, air and fire.
        vec3 c = element(n < 0.5 ? 1.0 : n < 1.5 ? 2.0 : n < 2.5 ? 3.0 : 0.0, p, t);
        c = mix(c, vec3(0.05, 0.02, 0.1), 1.0 - smoothstep(0.016, 0.02, rim));
        return mix(c, vec3(1.0, 1.0, 0.92), 1.0 - smoothstep(0.005, 0.01, rim));
    }
    if (uSpot.z < 1.0) { p *= 1.75; r *= 1.75; }
    // A gate: four powers chase each other around a ring, over the deep.
    float swirl = a - 0.12 / (r + 0.12) - t * 0.09 + (puffs(p * 4.0 + t * 0.2) - 0.5) * 0.14, part = fract(swirl) * 4.0, n = floor(part);
    vec3 tone = n < 0.5 ? vec3(1.0, 0.3, 0.05) : n < 1.5 ? vec3(0.98, 0.72, 0.1) : n < 2.5 ? vec3(0.12, 0.8, 0.36) : vec3(0.05, 0.56, 1.0);
    float ring = 1.0 - abs(r - 0.47) / 0.2 + (puffs(vec2(swirl * 24.0, r * 6.0 - t * 1.4)) - 0.5) * 1.5, tail = 0.5 + 0.5 * fract(part);
    vec3 deep = mix(vec3(0.05, 0.02, 0.14), tone * 0.3, cut(0.5, puffs(p * 3.0 - t * 0.1)) * 0.6);
    deep = mix(deep, tone * 0.55, cut(-0.3, ring) * 0.7);
    vec3 c = mix(deep, tone, cut(0.12, ring * tail));
    c = mix(c, mix(tone, vec3(1.0), 0.65), cut(0.62, ring * tail));
    return r < 0.3 ? mix(c, mix(tone, vec3(1.0), 0.8), 0.25) : c;
}
void main()
{
    vec2 uv = fragTexCoord, h = uTexel * 0.5;
    float back = (behind(uv + h) + behind(uv - h) + behind(uv + vec2(h.x, -h.y)) + behind(uv + vec2(-h.x, h.y))) * 0.25;
    vec3 color = uTuning.z > 0.5 ? smoothed() : at(vec2(0.0));
    vec2 q = (uv - uSpot.xy) * vec2(uSpot.z, 1.0);
    float r = length(q);
    if (back > 0.0)
    {
        vec4 soft = texture2D(uSoft, uv);
        vec3 far = soft.a > 0.01 ? soft.rgb / soft.a : color;
        // The light: flat steps around the body, and wedges that turn slowly, some one way and some the other.
        float a = atan(q.y, q.x) / 6.28318, wedge = 0.0, soften = 0.004 / max(r, 0.05);
        for (int i = 0; i < 2; i++)
        {
            float n = i == 0 ? 11.0 : 7.0, t = fract(a * n + uSpot.w * (i == 0 ? 0.05 : -0.035));
            wedge += smoothstep(0.0, soften * n, t) * smoothstep(0.0, soften * n, 0.42 - t) * (i == 0 ? 0.6 : 0.4);
        }
        float halo = (1.0 - smoothstep(0.0, 0.006, r - 0.34)) * 0.35 + (1.0 - smoothstep(0.0, 0.006, r - 0.5)) * 0.25;
        far = mix(far, far * far, 0.35) * (1.0 - uTuning.x * smoothstep(0.1, 0.9, r));
        far = mix(far, uRays, uTuning.y * clamp(halo + wedge * smoothstep(0.1, 0.5, r) * (1.0 - smoothstep(0.7, 1.5, r)), 0.0, 1.0));
        if (uPower.x > 0.5)
        {
            float light = dot(far, vec3(0.3, 0.59, 0.11));
            vec3 power = elements(q, uSpot.w, uPower.x);
            // A light behind the body, so that its dark side still stands out.
            far = power * (1.0 - uPower.y * 0.75 * (0.75 - light)) + uRays * 0.2 * (1.0 - smoothstep(0.1, 0.45, r));
        }
        color = mix(color, far, back);
    }
    if (uPower.x > 0.5 && uPower.x < 4.5)
    {
        // The power also passes in front, low.
        float t = uSpot.w, n = uPower.x;
        float rise = n < 1.5 ? puffs(vec2(uv.x * uSpot.z * 7.0, uv.y * 4.0 - t * 1.9)) * 0.4 - 0.07 : n < 2.5 ? 0.1 + sin(uv.x * uSpot.z * 5.0 - t * 1.2) * 0.025 + puffs(vec2(uv.x * 9.0 - t, t * 0.5)) * 0.06
            : n < 3.5 ? 0.05 + 0.1 * noise(vec2(uv.x * uSpot.z * 4.0, 3.0)) + 0.05 * abs(fract(uv.x * uSpot.z * 5.0) - 0.5) : puffs(vec2(uv.x * uSpot.z * 3.0 - t * 0.6, uv.y * 3.0)) * 0.34 - 0.06;
        vec3 a = n < 1.5 ? vec3(1.0, 0.42, 0.04) : n < 2.5 ? vec3(0.02, 0.42, 0.74) : n < 3.5 ? vec3(0.2, 0.1, 0.08) : vec3(0.72, 0.8, 1.0);
        vec3 b = n < 1.5 ? vec3(1.0, 0.85, 0.3) : n < 2.5 ? vec3(0.9, 1.0, 1.0) : n < 3.5 ? vec3(0.5, 0.95, 0.35) : vec3(0.95, 0.98, 1.0);
        float in_ = rise - uv.y;
        color = mix(color, n < 1.5 ? mix(a, b, cut(0.05, in_)) : mix(b, a, cut(n < 3.5 ? 0.012 : 0.05, in_)), cut(0.0, in_) * (n > 3.5 ? 0.75 : 1.0));
    }
    color *= 1.0 - 0.75 * (1.0 - smoothstep(0.0, max(uTuning.w, 0.001), uv.y));
    gl_FragColor = vec4(color, 1.0);
}";

    /// <summary>The name of the game: lights the shape that tools/SpriteGen cut, as metal in two flat tones with a gleam that passes.</summary>
    public const string LogoFragment = @"
varying vec2 fragTexCoord;
varying vec4 fragColor;
uniform sampler2D texture0;
uniform vec3 uTop;
uniform vec3 uBottom;
uniform vec3 uSide;
uniform vec2 uShine; // place of the gleam, and a flash over all of it
void main()
{
    vec2 uv = fragTexCoord;
    vec4 m = texture2D(texture0, uv);
    float face = smoothstep(0.2, 0.4, m.b), high = m.b * 2.0 - 1.0;
    // Each line has its own horizon mirrored in it.
    float edge = 0.5 + 0.05 * sin(uv.x * 34.0) + 0.03 * sin(uv.x * 81.0);
    vec3 metal = mix(uTop, uBottom, smoothstep(0.0, 1.1, high));
    metal = mix(metal * 1.04, mix(uBottom, uSide, 0.22), smoothstep(edge - 0.012, edge + 0.012, high) * (1.0 - 0.75 * smoothstep(edge, 1.05, high)));
    vec2 lean = (m.rg - 0.5) * 2.0;
    float slope = smoothstep(0.5, 0.9, length(lean)), light = dot(lean, vec2(-0.45, -0.89));
    metal = mix(metal, light > 0.0 ? mix(metal, vec3(1.0), 0.25 + 0.65 * light) : mix(metal, uSide, 0.3 - 0.5 * light), slope);
    float across = uv.x + uv.y * 0.3 - uShine.x;
    metal += (1.0 - smoothstep(0.0, 0.03, abs(across))) * 0.75 + (1.0 - smoothstep(0.0, 0.008, abs(across - 0.055))) * 0.5 + uShine.y;
    vec3 side = uSide * (0.25 + 0.95 * m.r) * step(0.02, m.r) + vec3(0.025, 0.015, 0.05);
    gl_FragColor = vec4(mix(side, metal, face), m.a * fragColor.a);
}";
}
