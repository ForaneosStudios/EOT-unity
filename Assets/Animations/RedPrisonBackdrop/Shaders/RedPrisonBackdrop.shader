Shader "Echoes/RedPrisonBackdrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _ClipArea ("World Clip Area", Vector) = (-35, 8, 475, 74)
        _Feather ("Edge Feather UV", Vector) = (.075, .11, 0, 0)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "CanUseSpriteAtlas"="False" }
        Cull Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            Tags { "LightMode"="SRPDefaultUnlit" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 _ClipArea, _Feather;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct v2f { float4 position : SV_POSITION; float2 uv : TEXCOORD0; float2 world : TEXCOORD1; fixed4 color : COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld, v.vertex).xy;
                o.uv = v.uv; o.color = v.color;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                clip(i.world.x - _ClipArea.x); clip(i.world.y - _ClipArea.y);
                clip(_ClipArea.z - i.world.x); clip(_ClipArea.w - i.world.y);
                float2 edge = smoothstep(float2(0,0), max(float2(.001,.001), _Feather.xy), min(i.uv, 1.0 - i.uv));
                fixed4 color = tex2D(_MainTex, i.uv) * i.color;
                color.a *= edge.x * edge.y;
                return color;
            }
            ENDCG
        }
    }
}
