using System;
using UnityEngine;
namespace NewEffects {
    internal static class ViewProgram {
        const string Vert=@"#version 330 core
in vec3 in_POSITION0;
uniform vec4 hlslcc_mtx4x4unity_MatrixMVP[4];
out vec2 uv;
out vec2 world;
void main() {
    mat4 project=mat4(hlslcc_mtx4x4unity_MatrixMVP[0],hlslcc_mtx4x4unity_MatrixMVP[1],
                      hlslcc_mtx4x4unity_MatrixMVP[2],hlslcc_mtx4x4unity_MatrixMVP[3]);
    gl_Position=project*vec4(in_POSITION0,1.);
    world=in_POSITION0.xy;
    uv=(gl_Position.xy/gl_Position.w+1.)*.5;
}
";
        const string Frag=@"#version 330 core
in vec2 uv;
in vec2 world;
uniform sampler2D _MainTex;
uniform float _Transparency;
uniform sampler2D _State;
uniform sampler2D _Fill;
uniform sampler2D _Solid;

uniform sampler2D _Contact;
uniform sampler2D _Modern;
uniform float _IceGain;
uniform float _ClearOpacity;
uniform float _DenseOpacity;

layout(location=0) out vec4 SV_Target0;
// Quadratic B-spline on cell centers. Four bilinear reads cover the
// 3x3 neighborhood with continuous slopes even around one-cell corners.
vec2 modernWeight(vec2 p,vec2 size) {
  if(textureSize(_Contact,0).x!=int(size.x))return vec2(0.);
  vec2 f=fract(p), c=floor(p)+0.5;
  vec2 d=(1.-f)*(1.-f), u=f*f;
  vec2 lo=(c-d)/size, hi=(c+u)/size;
  vec4 center=texelFetch(_Contact,ivec2(c),0);
  int walls=int(center.a*255.+.5);
  vec3 sw=texture(_Contact,lo).rgb, ne=texture(_Contact,hi).rgb;
  vec3 nw=texture(_Contact,vec2(lo.x,hi.y)).rgb, se=texture(_Contact,vec2(hi.x,lo.y)).rgb;
  if((walls&1)!=0)sw=center.rgb*(1.-d.x)*(1.-d.y);
  if((walls&2)!=0)se=center.rgb*(1.-u.x)*(1.-d.y);
  if((walls&4)!=0)nw=center.rgb*(1.-d.x)*(1.-u.y);
  if((walls&8)!=0)ne=center.rgb*(1.-u.x)*(1.-u.y);
  vec3 m=sw+ne+nw+se;
  return vec2(m.g/max(m.r+m.g,0.0001),m.b/max(m.g,0.0001));
}
vec4 sampleColumn(vec2 p,vec2 size) {

  vec2 lo=floor(p-0.5)+0.5;
  vec4 a=texture(_State,lo/size);
  vec4 b=texture(_State,(lo+vec2(0.,1.))/size);
  float t=p.y-lo.y;
  return mix(a,b,t);

}
void main() {
  vec4 v=texture(_MainTex,uv);
  float coverage=sqrt(clamp(v.a,0.0,1.0));
  if(coverage==0.0) discard;
  vec2 size=vec2(textureSize(_State,0));
  vec2 p=world;
  vec2 cell=floor(p)+0.5;
  vec4 state=texture(_State,cell/size);
  if(texture(_Fill,cell/size).a==0.0){
    vec2 at=vec2(cell.x,p.y);
    vec4 best=sampleColumn(at,size);
    vec4 test=sampleColumn(at+vec2(sign(p.x-cell.x),0),size);
    if(test.a>best.a)best=test;
    state=best;
  }
  float frost=clamp(1.0-state.a*10.,0.,1.);
  frost*=frost;
  vec3 tint=v.rgb/coverage;
  vec2 optics=texture(_Solid,uv).rg/coverage;
  vec3 cold=optics.g+(optics.r-optics.g)*state.rgb;
  vec4 classic=vec4(mix(tint,cold,_IceGain*frost),coverage*mix(_Transparency,1.,.6*frost));
  vec2 edge=modernWeight(p,size);
  float weight=edge.x;
  if(weight>0.) {
    vec4 current=texture(_Modern,uv);
    // The current shader returns coverage, with RGB already composited
    // over black. Restore the missing background contribution only once.
    float opacity=mix(_ClearOpacity,_DenseOpacity,edge.y);
    float a=sqrt(clamp(current.a,0.,1.))*mix(opacity,1.,.6*frost);
    float alpha=mix(classic.a,a,weight);
    classic=vec4(mix(classic.rgb*classic.a,current.rgb,weight)/max(alpha,0.0001),alpha);
  }
  SV_Target0=classic;
}
";
        internal static Shader Create() {
            const string name="OxygenOptional/ClassicLiquid";
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Direct3D11)
                return (Shader)WorldD3d.Create(typeof(Shader),name);
            return (Shader)MoonoGlsl.Create(typeof(Shader),name,Vert,Frag,true,1u);
        }
    }
}
