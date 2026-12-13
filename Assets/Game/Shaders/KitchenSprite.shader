// One sprite shader for the whole game (URP 2D).
//  _Flash      : flat white fill for the impact frame (0..1)
//  _Outline    : danger outline amount (0..1): magenta #F81BBA band with a white #FFFFFF core,
//                drawn only inside _OutlineRect (object-space rect, the attacking part). Never baked into frames.
//  _Alpha      : per-renderer alpha (invulnerability blink, fades)
//  _Tint       : multiply colour
Shader "Kitchen/Sprite"
{
    Properties
    {
        [MainTexture] _MainTex ("Sprite", 2D) = "white" {}
        _Flash ("Flash", Range(0,1)) = 0
        _FlashColor ("Flash Color", Color) = (1,1,1,1)
        _Outline ("Outline", Range(0,1)) = 0
        _OutlineWidth ("Outline Width (texels)", Float) = 16
        _OutlineRect ("Outline Rect (object space xMin,yMin,xMax,yMax)", Vector) = (-100,-100,100,100)
        _DangerColor ("Danger Color", Color) = (0.9725,0.1059,0.7294,1)
        _CoreColor ("Core Color", Color) = (1,1,1,1)
        _Alpha ("Alpha", Range(0,1)) = 1
        _Tint ("Tint", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "IgnoreProjector"="True" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Off
        ZWrite Off

        HLSLINCLUDE
        // Built like URP's own sprite shader (Core2D, sprite instancing): a SpriteRenderer's texture, colour and flip reach every draw.
        // Without this, the editor drew hundreds of sprites made in one frame with a single texture.
        #include "Packages/com.unity.render-pipelines.universal/Shaders/2D/Include/Core2D.hlsl"
        TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_TexelSize;
            half _Flash; half4 _FlashColor; half _Outline; float _OutlineWidth; float4 _OutlineRect;
            half4 _DangerColor; half4 _CoreColor; half _Alpha; half4 _Tint;
        CBUFFER_END

        struct Attributes { COMMON_2D_INPUTS half4 color : COLOR; UNITY_SKINNED_VERTEX_INPUTS };
        struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; float2 posOS : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

        Varyings vert(Attributes v)
        {
            Varyings o = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(v);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
            UNITY_SKINNED_VERTEX_COMPUTE(v);
            SetUpSpriteInstanceProperties();
            v.positionOS = UnityFlipSprite(v.positionOS, unity_SpriteProps.xy);
            o.positionCS = TransformObjectToHClip(v.positionOS);
            o.uv = v.uv;
            o.posOS = v.positionOS.xy;
            o.color = v.color * unity_SpriteColor;
            return o;
        }

        half SampleA(float2 uv) { return SAMPLE_TEXTURE2D_LOD(_MainTex, sampler_MainTex, uv, 0).a; }

        half4 frag(Varyings i) : SV_Target
        {
            half4 c = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color * _Tint;
            c.rgb = lerp(c.rgb, _FlashColor.rgb, _Flash * step(0.02, c.a));
            if (_Outline > 0.001 && c.a < 0.5)
            {
                bool inRect = i.posOS.x >= _OutlineRect.x && i.posOS.y >= _OutlineRect.y && i.posOS.x <= _OutlineRect.z && i.posOS.y <= _OutlineRect.w;
                if (inRect)
                {
                    // distance to the silhouette, sampled on 3 rings x 12 directions
                    float2 t = _MainTex_TexelSize.xy * _OutlineWidth;
                    half nearest = 2;
                    [unroll] for (int r = 1; r <= 3; r++)
                    {
                        [unroll] for (int k = 0; k < 12; k++)
                        {
                            float a = k * 0.5235988;
                            float2 o = float2(cos(a), sin(a)) * t * (r / 3.0);
                            if (SampleA(i.uv + o) > 0.5) nearest = min(nearest, r / 3.0);
                        }
                    }
                    if (nearest <= 1)
                    {
                        // rings: 1/3 magenta, 2/3 white core, 1 magenta. The inner ring must stay magenta: a wide pose
                        // fills its cell, the sprite's edge clips the outer ring, and the danger colour has to survive
                        half core = step(abs(nearest - 0.667), 0.1);
                        half4 band = lerp(_DangerColor, _CoreColor, core * 0.85);
                        band.a = _Outline;
                        c = band;
                    }
                }
            }
            c.a *= _Alpha;
            return c;
        }
        ENDHLSL

        Pass
        {
            Tags { "LightMode"="Universal2D" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ SKINNED_SPRITE
            ENDHLSL
        }
    }
}
