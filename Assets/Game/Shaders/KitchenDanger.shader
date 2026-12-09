// Flat danger shapes (platform stripe, vertical column): magenta #F81BBA with a white #FFFFFF core line.
// Drawn on a stretched quad; the shape is fully defined here, nothing is baked into art.
//  _Alpha    : overall opacity (column 0.35-0.40, stripe 1)
//  _Core     : width of the white core relative to the quad (0..1), along _CoreAxis (0 = horizontal line, 1 = vertical)
//  _Pulse    : 0..1 brightness pulse driven by code (telegraph progress)
Shader "Kitchen/Danger"
{
    Properties
    {
        [MainTexture] _MainTex ("Unused", 2D) = "white" {}
        _DangerColor ("Danger Color", Color) = (0.9725,0.1059,0.7294,1)
        _CoreColor ("Core Color", Color) = (1,1,1,1)
        _Alpha ("Alpha", Range(0,1)) = 1
        _Core ("Core width", Range(0,1)) = 0.25
        _CoreAxis ("Core axis", Float) = 0
        _CoreAlpha ("Core alpha", Range(0,1)) = 1
        _Pulse ("Pulse", Range(0,1)) = 0
        _Progress ("Windup progress", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off ZWrite Off
        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _DangerColor; half4 _CoreColor; half _Alpha; half _Core; half _CoreAxis; half _CoreAlpha; half _Pulse; half _Progress;
        CBUFFER_END
        struct A { float3 p : POSITION; float2 uv : TEXCOORD0; float4 col : COLOR; };
        struct V { float4 p : SV_POSITION; float2 uv : TEXCOORD0; half4 col : COLOR; };
        V vert(A v) { V o; o.p = TransformObjectToHClip(v.p); o.uv = v.uv; o.col = v.col; return o; }
        half4 frag(V i) : SV_Target
        {
            float d = _CoreAxis > 0.5 ? abs(i.uv.x - 0.5) : abs(i.uv.y - 0.5);
            half core = 1 - smoothstep(_Core * 0.5 - 0.02, _Core * 0.5 + 0.02, d);
            // the white core grows with the windup: from the centre outward on a stripe, from the floor up on a column
            half grow = _CoreAxis > 0.5 ? step(i.uv.y, _Progress) : step(abs(i.uv.x - 0.5) * 2.0, _Progress);
            core *= grow;
            half4 c = _DangerColor;
            c.rgb = lerp(c.rgb, _CoreColor.rgb, core * _CoreAlpha);
            c.rgb = lerp(c.rgb, 1, _Pulse * 0.25);
            c.a = _Alpha * lerp(1, 1.6, core * _CoreAlpha) * i.col.a;
            return saturate(c);
        }
        ENDHLSL
        Pass { Tags { "LightMode"="Universal2D" } HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            ENDHLSL }
    }
}
