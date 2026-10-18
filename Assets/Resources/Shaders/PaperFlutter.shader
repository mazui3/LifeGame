// 纸片波动：让sprite像风中的纸一样轻轻起伏。
// 做法是在片元着色器里扰动UV——不是把网格顶点推来推去（sprite只有4个顶点，做不出平滑波浪），
// 而是采样时去取偏移过的位置，视觉上等价于纸面在波动。
// 摆幅按高度加权：脚下不动、越往上越飘，像一张下端被按住的纸
Shader "Sprites/PaperFlutter"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _WaveAmplitude ("Wave Amplitude", Range(0, 0.1)) = 0.012
        _WaveFrequency ("Wave Frequency", Range(0, 30)) = 6
        _WaveSpeed ("Wave Speed", Range(0, 20)) = 2.5
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha // 和Unity内置sprite着色器一致（预乘alpha）

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                fixed4 color : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float _WaveAmplitude;
            float _WaveFrequency;
            float _WaveSpeed;

            v2f vert(appdata_t IN)
            {
                v2f OUT;
                OUT.vertex = UnityObjectToClipPos(IN.vertex);
                OUT.texcoord = IN.texcoord;
                OUT.color = IN.color * _Color;
                return OUT;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;

                // 乘uv.y是关键：底部(y=0)完全不动，越往上摆幅越大
                float wave = sin(uv.y * _WaveFrequency + _Time.y * _WaveSpeed);
                uv.x += wave * _WaveAmplitude * uv.y;

                fixed4 c = tex2D(_MainTex, uv) * IN.color;
                c.rgb *= c.a;
                return c;
            }
            ENDCG
        }
    }
}
