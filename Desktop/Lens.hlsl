// Inverse sample a rounded shoulder more strongly than the center.
// The transient distortion disappears when the moving pill settles.
sampler2D image : register(s0);
float4 main(float2 uv : TEXCOORD) : COLOR {
    float2 p = uv * 2 - 1;
    float2 side = saturate((abs(p) - float2(0.60, 0.0)) * float2(2.5, 1.0));
    float radius = saturate(dot(side,side));
    float bend = 0.026 + radius * radius * 0.115;
    float2 sampleUV = uv - p * bend * float2(0.47, 0.82);
    return tex2D(image, sampleUV) * saturate((1.0 - radius) * 18);
}
