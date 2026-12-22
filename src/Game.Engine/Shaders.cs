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

    public const string BodyFragment = Dither + @"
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
void main()
{
    vec4 t = texture2D(texture0, vUv);
    float grid = bayer(gl_FragCoord.xy);
    if (t.a < 0.2 || vLook.z < grid * 0.98) discard;
    if (uPass > 0.5) { gl_FragColor = vec4(1.0); return; }
    float lit = max(t.a < 0.8 ? 1.0 : 0.0, vLook.y);
    vec3 color = t.rgb * vTint.rgb;
    vec3 n = normalize(vNormal);
    float facing = max(dot(n, uSunWay), 0.0);
    float shade = 1.0;
    if (vInShadow.x > 0.0 && vInShadow.x < 1.0 && vInShadow.y > 0.0 && vInShadow.y < 1.0)
    {
        float bias = 0.0016 + 0.004 * (1.0 - facing);
        if (vInShadow.z - bias > texture2D(uShadowMap, vInShadow.xy).r) shade = 1.0 - uTuning.z;
    }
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
        light += uLight[i].rgb * (floor(fall * 5.0 + grid * 0.8) / 5.0);
    }
    vec3 away = normalize(uEye - vWorld);
    float rim = pow(1.0 - max(dot(n, away), 0.0), 3.0) * uTuning.y * vLook.w;
    vec3 final = mix(color * light + uSky * rim, color * 1.12, lit);
    final = mix(final, vec3(1.0, 0.98, 0.94), vLook.x);
    float far = clamp((length(vWorld.xz - uFocus.xz) - uFogRange.x) / (uFogRange.y - uFogRange.x), 0.0, 1.0);
    far = floor(far * 8.0 + grid * 0.9) / 8.0;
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

    /// <summary>Outline from depth, glow, colour steps and vignette.</summary>
    public const string FinishFragment = Dither + @"
varying vec2 fragTexCoord;
uniform sampler2D texture0;
uniform sampler2D uDepth;
uniform sampler2D uGlow;
uniform vec2 uTexel;
uniform vec4 uTuning;  // outline, outline depth, glow, colour steps
uniform vec2 uFade;    // depths where outlines start to go and are gone, with the fog
uniform vec4 uRange;   // near, far, vignette, how fast the floor itself gets deeper
float deep(vec2 at)
{
    float z = texture2D(uDepth, at).r * 2.0 - 1.0;
    return 2.0 * uRange.x * uRange.y / (uRange.y + uRange.x - z * (uRange.y - uRange.x));
}
void main()
{
    vec4 c = texture2D(texture0, fragTexCoord);
    vec3 color = c.rgb;
    if (uTuning.x > 0.0)
    {
        float here = deep(fragTexCoord);
        float gap = max(max(deep(fragTexCoord + vec2(uTexel.x, 0.0)), deep(fragTexCoord - vec2(uTexel.x, 0.0))),
            max(deep(fragTexCoord + vec2(0.0, uTexel.y)), deep(fragTexCoord - vec2(0.0, uTexel.y)))) - here;
        if (gap > uTuning.y + uRange.w * here * here) color *= 1.0 - uTuning.x * (1.0 - c.a) * clamp((uFade.y - here) / (uFade.y - uFade.x), 0.0, 1.0);
    }
    if (uTuning.z > 0.0) color += texture2D(uGlow, fragTexCoord).rgb * uTuning.z;
    vec2 off = fragTexCoord - 0.5;
    color *= 1.0 - uRange.z * dot(off, off) * 2.0;
    if (uTuning.w > 1.0) color = floor(color * uTuning.w + bayer(fragTexCoord / uTexel)) / uTuning.w;
    gl_FragColor = vec4(color, 1.0);
}";
}
