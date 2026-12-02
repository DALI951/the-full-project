Shader "Hidden/AoE4PostProcess"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _VignetteIntensity ("Vignette Intensity", Float) = 0.14
        _Warmth ("Sun Warmth", Float) = 1.0
        _LushGreensBoost ("Lush Greens Boost", Float) = 1.10
    }
    SubShader
    {
        Cull Off
        ZWrite Off
        ZTest Always

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float _VignetteIntensity;
            float _Warmth;
            float _LushGreensBoost;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float3 ACESFilm(float3 x)
            {
                return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
            }

            // Ultra-fast single-tap cinematic golden-hour ACES grading (runs at 60+ FPS on ANY GPU!)
            fixed4 frag(v2f i) : SV_Target
            {
                float3 col = tex2D(_MainTex, i.uv).rgb;
                float luma = dot(col, float3(0.299, 0.587, 0.114));

                // Filmic ACES tonemapping
                col = lerp(col, ACESFilm(col * 1.08), 0.68);

                // Warm golden highlights + cool slate shadow bounce
                float hi = smoothstep(0.45, 0.92, luma);
                col = lerp(col, col * float3(1.07, 1.03, 0.91), hi * 0.28 * _Warmth);

                float sh = 1.0 - smoothstep(0.06, 0.42, luma);
                col = lerp(col, col * float3(0.93, 0.95, 1.05), sh * 0.20);

                // Subtle meadow vibrancy
                float gDiff = saturate((col.g - max(col.r, col.b)) * 4.0);
                col = lerp(col, col * float3(0.97, _LushGreensBoost, 0.92), gDiff * 0.35);

                // Soft cinema frame vignette
                float2 d = i.uv - 0.5;
                col *= saturate(1.0 - dot(d, d) * 1.7 * _VignetteIntensity);

                return fixed4(col, 1.0);
            }
            ENDCG
        }
    }
    FallBack Off
}
