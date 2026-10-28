// 老电影滤镜 —— UGUI overlay 用。
// 盖在 UIEndPanel 最上层的一张全屏 Image/RawImage 上，普通 alpha 混合，
// 只画胶片脏东西（颗粒/尘点/竖划痕/暗角/明暗闪烁），透出下面的字幕。
// 不读背景(无 grab pass)，URP / Built-in 都能跑。
// 动画全靠 _Time，不需要脚本；画面抖动(跳帧位移)在字幕 RectTransform 上做更合适。
Shader "UI/OldFilm"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite (留空即可)", 2D) = "white" {}
        _Color ("脏东西色调(暖白偏黄更像胶片)", Color) = (1, 0.96, 0.86, 1)
        _Intensity ("总强度", Range(0,1)) = 1

        [Header(Grain)]
        _GrainStrength ("颗粒强度", Range(0,1)) = 0.35
        _GrainScale ("颗粒密度", Range(0.1,2)) = 0.6

        [Header(Dust)]
        _DustStrength ("尘点数量", Range(0,1)) = 0.3

        [Header(Scratch)]
        _ScratchStrength ("划痕强度", Range(0,1)) = 0.5

        [Header(Vignette)]
        _VignetteStrength ("暗角强度", Range(0,1)) = 0.55
        _VignetteStart ("暗角起始(越小越大片)", Range(0,1)) = 0.45

        [Header(Flicker)]
        _FlickerStrength ("闪烁强度", Range(0,0.5)) = 0.12

        [Header(Timing)]
        _FrameRate ("跳帧率(越低越抖/越老)", Range(1,30)) = 12

        // 下面是 UGUI/Mask 常规属性，保持兼容
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos   : SV_POSITION;
                float2 uv    : TEXCOORD0;
                float4 color : COLOR;
            };

            fixed4 _Color;
            float _Intensity;
            float _GrainStrength;
            float _GrainScale;
            float _DustStrength;
            float _ScratchStrength;
            float _VignetteStrength;
            float _VignetteStart;
            float _FlickerStrength;
            float _FrameRate;

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color; // Image 上的颜色/alpha 可整体淡入淡出这层滤镜
                return o;
            }

            // 常用 hash，返回 0..1
            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;

                // 时间量化成离散帧 -> 老电影"跳帧/不稳"的核心
                float fr = max(_FrameRate, 0.0001);
                float t  = floor(_Time.y * fr) / fr;

                // --- 颗粒 grain：按屏幕像素采样，和图大小无关 ---
                float2 gp = uv * _ScreenParams.xy * (_GrainScale * 0.5) + float2(t * 37.0, t * 17.0);
                float grain = (hash21(gp) - 0.5) * 2.0; // -1..1

                // --- 尘点 dust：稀疏的亮点，按格子抽 ---
                float2 dcell = floor(uv * (_GrainScale * 180.0) + t * 23.0);
                float dseed = hash21(dcell);
                float dust = step(1.0 - _DustStrength * 0.03, dseed);

                // --- 竖划痕 scratch：几条随机 x 的竖线，按帧出现/消失 ---
                float scratch = 0.0;
                [unroll]
                for (int s = 0; s < 3; s++)
                {
                    float seed   = hash21(float2(t * 3.1 + s * 11.0, s * 7.0));
                    float active = step(0.6, hash21(float2(seed * 13.0, t + s * 5.0))); // 不是每帧都有
                    float lineX  = seed;                                                 // 0..1 位置
                    float w      = 0.0012 + 0.0022 * hash21(float2(s * 3.0, t));          // 粗细
                    float ln     = smoothstep(w, 0.0, abs(uv.x - lineX));
                    scratch = max(scratch, ln * active);
                }
                scratch *= _ScratchStrength;

                // --- 暗角 vignette ---
                float dist = length(uv - 0.5) * 1.41421356;                  // 中心0 角落~1
                float vig  = smoothstep(_VignetteStart, 1.0, dist) * _VignetteStrength;

                // --- 明暗闪烁 flicker：整屏按帧忽明忽暗 ---
                float flick = (hash21(float2(t, t * 1.37)) - 0.5) * 2.0 * _FlickerStrength;

                // 亮贡献(往暖白推) vs 暗贡献(往黑推)
                float bright = saturate(dust + scratch + max(grain, 0.0) * _GrainStrength + max(flick, 0.0));
                float dark   = saturate(vig + max(-grain, 0.0) * _GrainStrength + max(-flick, 0.0));

                // 单 pass 无分支：谁强用谁的颜色，alpha 取较大者
                float  a   = max(bright, dark);
                float3 rgb = lerp(float3(0.0, 0.0, 0.0), _Color.rgb, step(dark, bright));

                a *= _Intensity * _Color.a * i.color.a; // 受总强度 + Image 颜色alpha(淡入淡出)控制

                return fixed4(rgb, saturate(a));
            }
            ENDCG
        }
    }

    Fallback "UI/Default"
}
