Shader "Custom/AoE4Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.14, 0.46, 0.54, 0.85)
        _DeepColor    ("Deep Color", Color)    = (0.06, 0.22, 0.38, 0.96)
        _SunColor     ("Sun Specular", Color)  = (1.0, 0.90, 0.68, 1.0)
        _FoamColor    ("Shore Foam", Color)    = (0.80, 0.88, 0.90, 0.65)
        _WaveSpeed    ("Wave Speed", Float)    = 0.85
        _WaveScale    ("Wave Scale", Float)    = 0.55
    }
    SubShader
    {
        Tags { "Queue"="Transparent-50" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 pos      : SV_POSITION;
                float2 uv       : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
            };

            fixed4 _ShallowColor;
            fixed4 _DeepColor;
            fixed4 _SunColor;
            fixed4 _FoamColor;
            float _WaveSpeed;
            float _WaveScale;

            v2f vert(appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = v.uv;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float t = _Time.y * _WaveSpeed;
                float2 wp = i.worldPos.xz * _WaveScale;

                // Lightweight shimmering water waves
                float w1 = sin(wp.x * 1.6 + t * 1.2 + cos(wp.y * 1.1 - t * 0.7));
                float w2 = cos(wp.y * 2.1 - t * 0.9 + sin(wp.x * 1.4 + t * 0.8));
                float wave = (w1 + w2) * 0.5;

                // Circular natural pond edge fade
                float2 centered = (i.uv - 0.5) * 2.0;
                float radial = length(centered) + wave * 0.035;
                if (radial > 0.98) discard;

                float depthT = saturate(1.0 - radial);
                float shoreFade = smoothstep(0.98, 0.76, radial);

                fixed3 col = lerp(_ShallowColor.rgb, _DeepColor.rgb, smoothstep(0.08, 0.75, depthT));

                // Gentle sunlit wave glints
                float glint = pow(saturate(wave * 0.5 + 0.5), 6.0);
                col += _SunColor.rgb * glint * 0.24;

                // Subtle foam along bank
                float foam = smoothstep(0.66, 0.90, radial) * (0.5 + 0.5 * sin(radial * 16.0 - t * 2.4));
                col = lerp(col, _FoamColor.rgb, foam * 0.45);

                float alpha = lerp(_ShallowColor.a, _DeepColor.a, depthT) * shoreFade;
                return fixed4(col, alpha);
            }
            ENDCG
        }
    }
    FallBack Off
}
