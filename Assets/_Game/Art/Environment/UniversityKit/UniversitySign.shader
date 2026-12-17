Shader "AFTER HOURS/Architectural Lettering"
{
 Properties { _MainTex("Glyph atlas",2D)="white"{} }
 SubShader {
 Tags {"RenderPipeline"="UniversalPipeline" "Queue"="AlphaTest" "RenderType"="TransparentCutout"}
 Pass {
 Cull Back ZWrite On ZTest LEqual
 HLSLPROGRAM
 #pragma vertex vert
 #pragma fragment frag
 #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
 struct Vertex {float4 pos:POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 struct Pixel {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;half4 color:COLOR;};
 TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
 Pixel vert(Vertex v){Pixel p;p.pos=TransformObjectToHClip(v.pos.xyz);p.uv=v.uv;p.color=v.color;return p;}
 half4 frag(Pixel p):SV_Target {half a=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,p.uv).a;clip(a-.45);return half4(p.color.rgb,1);}
 ENDHLSL
 }
 }
}