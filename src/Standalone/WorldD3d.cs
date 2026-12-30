// Original, world-space coverage compositing pass for Moono 2026.12.27.03.
// Only uses locally compiled HLSL and newly constructed shader metadata.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Text;

namespace NewEffects {
    public static class WorldD3d {
        const BindingFlags Any=BindingFlags.Instance|BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        const string Rendering="OniMoono.Engine.Rendering.";
        const string Assets="OniMoono.Assets.Shaders.";
        static readonly string[] TextureNames={"_MainTex","_State","_Fill","_Solid","_Contact","_Modern"};
        // Moono passes Unity's column vectors in their native order. Keep world depth.
        const string Vertex=@"
cbuffer WorldProjection : register(b0) {
    column_major float4x4 unity_MatrixMVP;
};
float4 vsMain(float3 worldVertex : POSITION0,out float2 world : TEXCOORD0) : SV_Position {
    world=worldVertex.xy;
    return mul(unity_MatrixMVP,float4(worldVertex,1.0));
}";
        const string Pixel=@"
Texture2D<float4> _MainTex : register(t0);
Texture2D<float4> _State   : register(t1);
Texture2D<float4> _Fill    : register(t2);
Texture2D<float4> _Solid   : register(t3);
Texture2D<float4> _Contact : register(t4);
Texture2D<float4> _Modern  : register(t5);

SamplerState s_MainTex : register(s0);
SamplerState s_State   : register(s1);
SamplerState s_Fill    : register(s2);
SamplerState s_Solid   : register(s3);
SamplerState s_Contact : register(s4);
SamplerState s_Modern  : register(s5);

cbuffer CoverageControls : register(b0) {
    float _Transparency;
    float _IceGain;
    float _ClearOpacity;
    float _DenseOpacity;
};
float2 modernWeight(float2 p,float2 size) {
    uint w,h;
    _Contact.GetDimensions(w,h);
    if(w!=uint(size.x))return float2(0.,0.);
    float2 f=frac(p), c=floor(p)+0.5;
    float2 d=(1.-f)*(1.-f), u=f*f;
    float2 lo=(c-d)/size, hi=(c+u)/size;
    float4 center=_Contact.Load(int3(int2(c),0));
    int walls=int(center.a*255.+.5);
    float3 sw=_Contact.SampleLevel(s_Contact,lo,0).rgb, ne=_Contact.SampleLevel(s_Contact,hi,0).rgb;
    float3 nw=_Contact.SampleLevel(s_Contact,float2(lo.x,hi.y),0).rgb, se=_Contact.SampleLevel(s_Contact,float2(hi.x,lo.y),0).rgb;
    if((walls&1)!=0)sw=center.rgb*(1.-d.x)*(1.-d.y);
    if((walls&2)!=0)se=center.rgb*(1.-u.x)*(1.-d.y);
    if((walls&4)!=0)nw=center.rgb*(1.-d.x)*(1.-u.y);
    if((walls&8)!=0)ne=center.rgb*(1.-u.x)*(1.-u.y);
    float3 m=sw+ne+nw+se;
    return float2(m.g/max(m.r+m.g,0.0001),m.b/max(m.g,0.0001));
}
float4 sampleColumn(float2 p,float2 size) {
    float2 lo=floor(p-0.5)+0.5;
    float4 a=_State.SampleLevel(s_State,lo/size,0);
    float4 b=_State.SampleLevel(s_State,(lo+float2(0,1))/size,0);
    return lerp(a,b,p.y-lo.y);
}
float4 psMain(float4 pixel : SV_Position,float2 world : TEXCOORD0) : SV_Target0 {
    uint width,height,w,h;
    _MainTex.GetDimensions(width,height);
    // Use the actual pixel center. All three signal RTs share this full-size viewport.
    float2 uv=pixel.xy/float2(width,height);
    float4 v=_MainTex.Sample(s_MainTex,uv);
    float coverage=sqrt(saturate(v.a));
    if(coverage==0.0) discard;
    _State.GetDimensions(w,h);
    float2 size=float2(w,h);
    float2 p=world;
    float2 cell=floor(p)+0.5;
    float4 state=_State.Sample(s_State,cell/size);
    if(_Fill.Sample(s_Fill,cell/size).a==0.0) {
        float2 at=float2(cell.x,p.y);
        state=sampleColumn(at,size);
        float4 candidate=sampleColumn(at+float2(sign(p.x-cell.x),0),size);
        if(candidate.a>state.a) state=candidate;
    }
    float frost=saturate(1.0-state.a*10.0);
    frost*=frost;
    float3 tint=v.rgb/coverage;
    float2 optics=_Solid.Sample(s_Solid,uv).rg/coverage;
    float3 cold=optics.g+(optics.r-optics.g)*state.rgb;
    float4 classic=float4(lerp(tint,cold,_IceGain*frost),coverage*lerp(_Transparency,1.0,0.6*frost));
    float2 edge=modernWeight(p,size);
    float weight=edge.x;
    if(weight>0.) {
        float4 current=_Modern.SampleLevel(s_Modern,uv,0);
        float opacity=lerp(_ClearOpacity,_DenseOpacity,edge.y);
        float a=sqrt(saturate(current.a))*lerp(opacity,1.,0.6*frost);
        float alpha=lerp(classic.a,a,weight);
        classic=float4(lerp(classic.rgb*classic.a,current.rgb,weight)/max(alpha,0.0001),alpha);
    }
    return classic;
}";
        [DllImport("d3dcompiler_47.dll",ExactSpelling=true,CharSet=CharSet.Ansi)]
        static extern int D3DCompile(byte[] source, UIntPtr length,string filename,
            IntPtr defines,IntPtr include,string entry,string profile,uint flags,uint flags2,
            out IntPtr result,out IntPtr errors);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate IntPtr BlobAddress(IntPtr blob);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate UIntPtr BlobSize(IntPtr blob);
        static byte[] Bytes(IntPtr blob) {
            if(blob==IntPtr.Zero)throw new InvalidOperationException("Empty D3D compiler blob");
            var table=Marshal.ReadIntPtr(blob);
            var get=(BlobAddress)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(table,IntPtr.Size*3),typeof(BlobAddress));
            var size=(BlobSize)Marshal.GetDelegateForFunctionPointer(
                Marshal.ReadIntPtr(table,IntPtr.Size*4),typeof(BlobSize));
            var result=new byte[checked((int)size(blob).ToUInt64())];
            Marshal.Copy(get(blob),result,0,result.Length);
            return result;
        }
        static byte[] Compile(bool pixel) {
            byte[] src=Encoding.ASCII.GetBytes(pixel?Pixel:Vertex);
            var result=IntPtr.Zero; var errors=IntPtr.Zero;
            try {
                var hr=D3DCompile(src,(UIntPtr)src.Length,"Coverage.hlsl",IntPtr.Zero,IntPtr.Zero,
                    pixel?"psMain":"vsMain",pixel?"ps_5_0":"vs_5_0",1u<<11,0,out result,out errors);
                if(hr<0)throw new InvalidOperationException(errors==IntPtr.Zero?
                    "Coverage compile failed 0x"+hr.ToString("X8"):Encoding.UTF8.GetString(Bytes(errors)));
                return Bytes(result);
            } finally {
                if(result!=IntPtr.Zero)Marshal.Release(result);
                if(errors!=IntPtr.Zero)Marshal.Release(errors);
            }
        }

        // The game mod compiler targets the older Unity reference assemblies.
        // Bridge byte[] -> ReadOnlySpan<byte> only for Moono's public DXBC reader.
        static Func<byte[],object> Reader(Type dxbc) {
            var read=dxbc.GetMethod("Read",BindingFlags.Static|BindingFlags.Public);
            var ctor=read.GetParameters()[0].ParameterType.GetConstructor(new[]{typeof(byte[])});
            var method=new DynamicMethod("ParseCoverageDxbc",typeof(object),new[]{typeof(byte[])});
            var il=method.GetILGenerator();
            il.Emit(OpCodes.Ldarg_0);
            il.Emit(OpCodes.Newobj,ctor);
            il.Emit(OpCodes.Call,read);
            il.Emit(OpCodes.Ret);
            return (Func<byte[],object>)method.CreateDelegate(typeof(Func<byte[],object>));
        }
        static object New(Type t,params object[] args) {
            return Activator.CreateInstance(t,Any & ~BindingFlags.Static,null,args,null);
        }
        static FieldInfo Field(object x,string name) {
            for(Type t=x.GetType();t!=null;t=t.BaseType) {
                var f=t.GetField(name,Any|BindingFlags.DeclaredOnly);
                if(f!=null)return f;
            }
            throw new MissingFieldException(x.GetType().FullName,name);
        }
        static object Get(object x,string name){return Field(x,name).GetValue(x);}
        static void Set(object x,string name,object v){Field(x,name).SetValue(x,v);}
        static void Prop(object x,string name,object v){x.GetType().GetProperty(name,Any).SetValue(x,v,null);}
        static Array Only(object x){
            var a=Array.CreateInstance(x.GetType(),1);
            a.SetValue(x,0);return a;
        }
        sealed class Schema {
            readonly Assembly engine,assets;
            readonly Type fields;
            readonly MethodInfo add;
            readonly string[] empty=new string[0];
            readonly Func<byte[],object> parse;
            Type E(string n){return engine.GetType(Rendering+n,true);}
            Type A(string n){return assets.GetType(Assets+n,true);}
            internal Schema(Assembly engine) {
                this.engine=engine;
                fields=E("ShaderPass").GetField("Data",Any).FieldType;
                assets=fields.Assembly;
                add=fields.GetMethod("Add",Any);
                parse=Reader(A("DxbcContainer"));
            }
            object Map(params object[] pairs) {
                var map=New(fields);
                for(int i=0;i<pairs.Length;i+=2)add.Invoke(map,new[]{pairs[i],pairs[i+1]});
                return map;
            }
            object Value(float f){return Map("val",f,"name","");}
            object PassState() {
                var src=Value(5);var dst=Value(10);var zero=Value(0);
                var blend=Map("srcBlend",src,"destBlend",dst,"srcBlendAlpha",src,
                    "destBlendAlpha",dst,"blendOp",zero,"blendOpAlpha",zero,"colMask",Value(15));
                var stencil=Map("comp",Value(8),"pass",zero,"fail",zero,"zFail",zero);
                var state=Map("rtBlend0",blend,"zTest",Value(4),"zWrite",zero,"culling",zero,
                    "offsetFactor",zero,"offsetUnits",zero,"alphaToMask",zero,
                    "stencilRef",zero,"stencilReadMask",Value(255),"stencilWriteMask",Value(255),
                    "stencilOp",stencil,"stencilOpFront",stencil,"stencilOpBack",stencil);
                return Map("m_State",state);
            }
            object Stage(object programs, object data, bool pixel) {
                int index=pixel?1:0, gpu=pixel?18:16;
                string stage=pixel?"progFragment":"progVertex";
                var program=New(A("D3d11Program"));
                Prop(program,"Dxbc",parse(Compile(pixel)));
                Prop(program,"GpuProgramType",gpu);
                var head=new byte[(int)A("D3d11Program").GetField("PrefixBytes",Any).GetRawConstantValue()];
                if(pixel)head[1]=head[3]=(byte)TextureNames.Length;
                head[2]=1;
                Prop(program,"Prefix",head);
                Prop(program,"ChannelMask",pixel?0u:1u);
                var properties=New(A("ShaderParameters"));
                var constant=A("ShaderConstant");
                var members=Array.CreateInstance(constant,pixel?4:1);
                string buffer=pixel?"CoverageControls":"WorldProjection";
                if(pixel) {
                    members.SetValue(New(constant,"_Transparency",0,1,1,false,0,0),0);
                    members.SetValue(New(constant,"_IceGain",0,1,1,false,0,4),1);
                    members.SetValue(New(constant,"_ClearOpacity",0,1,1,false,0,8),2);
                    members.SetValue(New(constant,"_DenseOpacity",0,1,1,false,0,12),3);
                    for(int i=0;i<TextureNames.Length;i++) {
                        ((IList)Get(properties,"Textures")).Add(
                            New(A("ShaderTextureParameter"),TextureNames[i],i,i,2,false));
                    }
                } else {
                    members.SetValue(New(constant,"unity_MatrixMVP",0,4,4,true,0,0),0);
                }
                ((IList)Get(properties,"ConstantBuffers")).Add(
                    New(A("ShaderConstantBuffer"),buffer,pixel?16:64,members));
                ((IList)Get(properties,"ConstantBufferBindings")).Add(
                    New(A("ShaderBufferParameter"),buffer,0,0));
                var bindings=A("D3d11Bindings").GetMethod("From",Any).Invoke(null,new[]{properties});
                var issues=(IList)bindings.GetType().GetMethod("Check",Any).Invoke(bindings,new[]{program});
                if(issues.Count!=0)throw new InvalidOperationException(stage+" "+issues[0]);
                ((IDictionary)Get(programs,"d3d11Programs")).Add(index,program);
                var cache=(IDictionary)Get(programs,"parameters");
                var key=New(cache.GetType().GetGenericArguments()[0],data,stage,index);
                cache.Add(key,properties);
                return New(A("PlayerSubprogram"),stage,gpu,index,index,empty,null);
            }
            internal object Native(string name) {
                var programs=New(E("ShaderPrograms"),null,4u,null);
                var data=PassState();
                var variants=New(A("D3d11Variants"));
                var stageNames=(string[])A("PlayerSubprograms").GetField("Stages",Any).GetValue(null);
                var stageType=A("PlayerSubprogram");
                var stages=Array.CreateInstance(stageType.MakeArrayType(),stageNames.Length);
                for(int i=0;i<stageNames.Length;i++) {
                    string s=stageNames[i];
                    stages.SetValue(s=="progVertex"||s=="progFragment"?
                        Only(Stage(programs,data,s=="progFragment")):Array.CreateInstance(stageType,0),i);
                }
                Prop(variants,"Stages",stages);
                var pass=New(E("ShaderPass"));
                Set(pass,"Name","COVERAGE"); Set(pass,"UseName","");
                Set(pass,"ShaderName",name); Set(pass,"KeywordNames",empty);
                Set(pass,"Tags",new Dictionary<string,string>());
                Set(pass,"Data",data);Set(pass,"d3d11Variants",variants);
                var sub=New(E("SubShader"));
                Set(sub,"Passes",Only(pass));
                Set(sub,"Tags",new Dictionary<string,string>{{"Queue","Transparent"},{"RenderType","Transparent"}});
                var native=New(E("ShaderNative"));
                Set(native,"Name",name);Set(native,"ShaderName",name);
                Set(native,"SubShaders",Only(sub));Set(native,"Platforms",new uint[]{4u});
                Set(native,"d3d11Programs",programs);Set(native,"d3d11ProgramsLoaded",true);
                return native;
            }
        }
        public static object Create(Type shaderType,string name) {
            if(shaderType==null || shaderType.FullName!="UnityEngine.Shader" ||
                shaderType.Assembly.GetName().Name!="OniMoono.UnityEngine")
                throw new NotSupportedException("Expected Moono's UnityEngine.Shader");
            if(String.IsNullOrWhiteSpace(name))throw new ArgumentException("Missing shader name");
            var native=new Schema(shaderType.Assembly).Native(name);
            var make=shaderType.BaseType.GetMethod("ConstructBound",Any).MakeGenericMethod(shaderType);
            return make.Invoke(null,new object[]{shaderType,native});
        }
    }
}
