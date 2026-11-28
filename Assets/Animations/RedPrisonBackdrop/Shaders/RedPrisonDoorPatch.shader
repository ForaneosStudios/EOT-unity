Shader "Echoes/RedPrisonDoorPatch"
{
    Properties
    {
        [PerRendererData] _MainTex ("Original sprite", 2D) = "white" {}
        _ClipArea ("Door region in world coordinates", Vector) = (0,0,1,1)
        _EdgeFade ("Edge blend in world units", Float) = .3
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "CanUseSpriteAtlas"="False" }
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
            float4 _ClipArea;
            float _EdgeFade;
            struct appdata { float4 vertex:POSITION; float2 uv:TEXCOORD0; fixed4 color:COLOR; };
            struct v2f { float4 position:SV_POSITION; float2 uv:TEXCOORD0; float2 world:TEXCOORD1; fixed4 color:COLOR; };
            v2f vert(appdata v)
            {
                v2f o;
                o.position=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xy;
                o.uv=v.uv; o.color=v.color;
                return o;
            }
            fixed4 frag(v2f i):SV_Target
            {
                float2 edge=min(i.world-_ClipArea.xy,_ClipArea.zw-i.world);
                clip(min(edge.x,edge.y));
                fixed4 color=tex2D(_MainTex,i.uv)*i.color;
                color.a*=smoothstep(0,max(.001,_EdgeFade),min(edge.x,edge.y));
                return color;
            }
            ENDCG
        }
    }
}
