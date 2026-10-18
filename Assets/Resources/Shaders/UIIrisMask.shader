// 切图过场用的圆形遮罩：圆内透明（看得见地图），圆外是纯色（黑幕）。
// 圆心和半径由代码传进来，半径为0时整屏全黑，半径足够大时整屏透明
Shader "UI/IrisMask"
{
    Properties
    {
        // UI组件（RawImage/Image）会把自己的贴图写进_MainTex，
        // 不声明的话Canvas每帧重建时都会报"doesn't have a texture property '_MainTex'"
        _MainTex ("Texture", 2D) = "white" {}
        _Color ("Color", Color) = (0,0,0,1)
        _Center ("Center (uv)", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Radius", Float) = 2
        _Softness ("Edge Softness", Float) = 0.005
        _Aspect ("Aspect (w/h)", Float) = 1.7778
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
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t
            {
                float4 vertex : POSITION;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _Center;
            float _Radius;
            float _Softness;
            float _Aspect;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.texcoord;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 d = i.uv - _Center.xy;
                d.x *= _Aspect; // 按屏幕宽高比校正，保证是正圆而不是椭圆

                float dist = length(d);
                // 圆内alpha=0（透明），圆外alpha=1（黑幕），边缘用softness羽化
                float alpha = smoothstep(_Radius - _Softness, _Radius + _Softness, dist);

                // RawImage没贴图时_MainTex是纯白，乘上去等于不变；
                // 以后想给黑幕加噪点/纹理，直接给RawImage挂张图就行
                fixed4 tex = tex2D(_MainTex, i.uv);
                return fixed4(_Color.rgb * tex.rgb, _Color.a * tex.a * alpha);
            }
            ENDCG
        }
    }
}
