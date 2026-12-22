Shader "Sleigh/UI Pixel Flash"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Flash ("Flash", Range(0,1)) = 0
        _Fray ("Pixel breakup", Range(0,1)) = 0
        _FlashColor ("Flash Color", Color) = (1,1,1,1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 texcoord : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 vertex : SV_POSITION; fixed4 color : COLOR; float2 texcoord : TEXCOORD0; float4 worldPosition : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            sampler2D _MainTex; fixed4 _Color, _TextureSampleAdd, _FlashColor; float4 _ClipRect; float _Flash, _Fray; float4 _MainTex_TexelSize;
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition=v.vertex; o.vertex=UnityObjectToClipPos(v.vertex); o.texcoord=v.texcoord; o.color=v.color*_Color; return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                fixed4 c=tex2D(_MainTex,i.texcoord)+_TextureSampleAdd;
                // Bring black and near-black sprite ink into the same plum ramp as the new atlas.
                #ifdef UNITY_COLORSPACE_GAMMA
                const half3 ink = half3(.157,.082,.149);
                #else
                const half3 ink = half3(.0212,.0075,.0194);
                #endif
                c.rgb=max(c.rgb,ink);
                c*=i.color;
                // Keep the plum contour readable at the peak of a heavy hit.
                half isInk = 1 - step(.048, dot(abs(c.rgb - ink), half3(1,1,1)));
                c.rgb=lerp(c.rgb,_FlashColor.rgb,saturate(_Flash) * (1 - isInk * .68));
                if (_Fray > 0)
                {
                    // Threshold in sprite texels. Clusters stay attached to the animated limbs.
                    float2 cell = floor(i.texcoord * _MainTex_TexelSize.zw / 3);
                    float noise = frac(52.982 * frac(dot(cell, float2(.06711,.00584))));
                    float remaining = noise - _Fray;
                    c.a *= step(0, remaining);
                    c.rgb = lerp(c.rgb, half3(1,.55,.12), 1 - step(.115, remaining));
                }
                #ifdef UNITY_UI_CLIP_RECT
                c.a*=UnityGet2DClipping(i.worldPosition.xy,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
