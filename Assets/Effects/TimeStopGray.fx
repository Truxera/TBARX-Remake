sampler input : register(s0);

float2 imageSize;
float4 frame;
float2 offset;
float pixelation;
#define MOVERS 15
float4 movers[MOVERS];

float d2min(float2 p, float4 m)
{
    float2 a = p - m.xy, b = p - m.zw;
    return min(dot(a, a), dot(b, b));
}

float4 PixelShaderFunction(float2 t : TEXCOORD0) : COLOR0
{
    float aspect = imageSize.x, strength = imageSize.y;
    float2 p = float2(t.x * aspect, t.y);

    float d2 = d2min(p, frame);
    [unroll] for (int i = 0; i < MOVERS; i++) d2 = min(d2, d2min(p, movers[i]));
    float R2 = offset.y * offset.y;
    float inner = R2 * 0.36;
    float keep = saturate((d2 - inner) / (R2 - inner));

    float2 v = p - frame.xy;
    float len2 = max(dot(v, v), 0.000001);
    float invLen = rsqrt(len2);
    float len = len2 * invLen;
    float inRing = saturate((pixelation - len) * 33.33);
    float e = (len - pixelation) * 4;
    float band = max(1 - e * e, 0);

    float disp = (inRing * 0.35 + band * 0.65) * strength * 0.05 * keep;
    float2 off = v * invLen * disp;
    off.x /= aspect;
    float4 c = tex2D(input, t - off);

    float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
    c.rgb = lerp(c.rgb, lum.xxx, keep * max(inRing, offset.x));

    c.rgb = lerp(c.rgb, 1 - c.rgb, strength * strength * inRing * keep);
    return c;
}

technique Technique1
{
    pass p0
    {
        PixelShader = compile ps_3_0 PixelShaderFunction();
    }
}
