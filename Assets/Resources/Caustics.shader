// Draws a tiling, animated caustics pattern into a texture (with Graphics.Blit). The
// underwater effect hangs it on the sun as a light cookie, so the sea floor ripples with light.
Shader "Hidden/LastSignal/Caustics"
{
    Properties
    {
        _MainTex ("Unused", 2D) = "white" {}
        _Base ("Dark Level", Range(0, 1)) = 0.45
    }

    SubShader
    {
        ZTest Always Cull Off ZWrite Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _Base;
            float _CausticTime;

            fixed4 frag(v2f_img i) : SV_Target
            {
                const float TAU = 6.28318530718;
                float time = _CausticTime * 0.5 + 23.0;
                float2 p = fmod(i.uv * TAU, TAU) - 250.0;
                float2 q = p;
                float c = 1.0;
                const float inten = 0.005;
                for (int n = 0; n < 5; n++)
                {
                    float t = time * (1.0 - (3.5 / float(n + 1)));
                    q = p + float2(cos(t - q.x) + sin(t + q.y), sin(t - q.y) + cos(t + q.x));
                    c += 1.0 / length(float2(p.x / (sin(q.x + t) / inten), p.y / (cos(q.y + t) / inten)));
                }
                c /= 5.0;
                c = 1.17 - pow(c, 1.4);
                float light = saturate(pow(abs(c), 8.0));
                return fixed4((_Base + light * (1.0 - _Base)).xxx, 1);
            }
            ENDCG
        }
    }
}
