Shader "Custom/FogOfWar"
{
    Properties
    {
        _FogTex ("Fog Texture", 2D) = "white" {}
        _MapHalfSize ("Map Half Size", Float) = 100
        _BlurRadius ("Edge Softness", Float) = 0.0075
    }
    SubShader
    {
        Tags { "Queue"="Transparent+100" "RenderType"="Transparent" }
        LOD 100
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -2, -2

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 vertex : SV_POSITION; float3 worldPos : TEXCOORD0; };

            sampler2D _FogTex;
            float _MapHalfSize;
            float _BlurRadius;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 uv = (i.worldPos.xz + _MapHalfSize) / (_MapHalfSize * 2.0);
                float r = _BlurRadius;
                // Ultra-fast 5-tap smooth filter (zero expensive per-pixel noise loops!)
                fixed4 c  = tex2D(_FogTex, uv) * 0.40;
                c += tex2D(_FogTex, uv + float2( r,  r)) * 0.15;
                c += tex2D(_FogTex, uv + float2(-r,  r)) * 0.15;
                c += tex2D(_FogTex, uv + float2( r, -r)) * 0.15;
                c += tex2D(_FogTex, uv + float2(-r, -r)) * 0.15;
                return c;
            }
            ENDCG
        }
    }
}
