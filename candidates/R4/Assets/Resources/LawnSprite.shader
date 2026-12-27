Shader "Garden/LawnSprite"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [HideInInspector] _RendererColor ("Renderer color", Color) = (1,1,1,1)
        [HideInInspector] _Flip ("Flip", Vector) = (1,1,1,1)
        _Wash ("Silhouette", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex SpriteVert
            #pragma fragment LawnFragment
            #include "UnitySprites.cginc"

            fixed _Wash;
            fixed4 LawnFragment(v2f input) : SV_Target
            {
                fixed4 pixel = SampleSpriteTexture(input.texcoord);
                pixel.rgb = lerp(pixel.rgb, fixed3(1,1,1), _Wash);
                pixel *= input.color;
                pixel.rgb *= pixel.a;
                return pixel;
            }
            ENDCG
        }
    }
}
