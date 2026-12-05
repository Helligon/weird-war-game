// One flat colour per face, shaded by a fixed light so the shapes read. Needs no lights in the scene.
// In Resources so that the build includes it.
Shader "WeirdWar/Greybox"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        // 4 is LessEqual, the usual depth test; 8 draws over everything already there.
        _ZTest ("Depth test", Float) = 4
        // 0 draws the colour as given on every face.
        _Shade ("Face shading", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }
        Pass
        {
            ZTest [_ZTest]

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Shade;

            struct v2f
            {
                float4 position : SV_POSITION;
                float3 normal : TEXCOORD0;
            };

            v2f vert(appdata_base v)
            {
                v2f o;
                o.position = UnityObjectToClipPos(v.vertex);
                o.normal = UnityObjectToWorldNormal(v.normal);
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // A level top is exactly the colour given; sides are darker.
                float light = 0.55 + 0.45 * saturate(normalize(i.normal).y);
                return fixed4(_Color.rgb * lerp(1, light, _Shade), 1);
            }
            ENDCG
        }
    }
}
