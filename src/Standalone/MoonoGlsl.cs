// Runtime program builder for Moono 2026.12.27.03. No game files or shader registry access.
// Use on the main thread with an original GLSL pair and destroy the material, then the shader.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace NewEffects {
    public static class MoonoGlsl {
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public |
            BindingFlags.Instance | BindingFlags.Static;
        const string Prefix = "OniMoono.Engine.Rendering.";

        static object New(Type t, params object[] args) {
            return Activator.CreateInstance(t,Any & ~BindingFlags.Static,null,args,null);
        }
        static FieldInfo Field(object instance, string name) {
            for(Type t=instance.GetType();t!=null;t=t.BaseType) {
                var field=t.GetField(name,Any|BindingFlags.DeclaredOnly);
                if(field!=null) return field;
            }
            throw new MissingFieldException(instance.GetType().FullName,name);
        }
        static void Set(object instance, string name, object value) {
            Field(instance,name).SetValue(instance,value);
        }
        static Array Only(object item) {
            var a=Array.CreateInstance(item.GetType(),1);
            a.SetValue(item,0);
            return a;
        }
        sealed class State {
            readonly Type type;
            readonly MethodInfo add;
            public State(Type t) { type=t; add=t.GetMethod("Add",Any); }
            object Map(params object[] pairs) {
                var map=New(type);
                for(int i=0;i<pairs.Length;i+=2) add.Invoke(map,new[]{pairs[i],pairs[i+1]});
                return map;
            }
            object Value(float v) { return Map("val",v,"name",""); }
            public object Pass(bool alpha) {
                var src=Value(alpha ? 5 : 1);
                var dst=Value(alpha ? 10 : 0);
                var zero=Value(0);
                var blend=Map("srcBlend",src,"destBlend",dst,"srcBlendAlpha",src,
                    "destBlendAlpha",dst,"blendOp",zero,"blendOpAlpha",zero,"colMask",Value(15));
                var stencil=Map("comp",Value(8),"pass",zero,"fail",zero,"zFail",zero);
                var state=Map("rtBlend0",blend,"zTest",Value(4),"zWrite",zero,"culling",zero,
                    "offsetFactor",zero,"offsetUnits",zero,"alphaToMask",zero,
                    "stencilRef",zero,"stencilReadMask",Value(255),"stencilWriteMask",Value(255),
                    "stencilOp",stencil,"stencilOpFront",stencil,"stencilOpBack",stencil);
                return Map("m_State",state);
            }
        }

        // Only the new shader advertises GLCore. Vulkan uses its native GLSL translation route.
        // No Harmony patch, disk lookup, shader cloning or global renderer switches.
        public static object Create(Type shaderType,string name,string vertex,string fragment,
            bool alpha=true,uint channelMask=1u) {
            if(shaderType==null || shaderType.FullName!="UnityEngine.Shader" ||
                shaderType.Assembly.GetName().Name!="OniMoono.UnityEngine")
                throw new NotSupportedException("Expected Moono's UnityEngine.Shader");
            if(String.IsNullOrWhiteSpace(name) || String.IsNullOrWhiteSpace(vertex) ||
                String.IsNullOrWhiteSpace(fragment))throw new ArgumentException("Missing shader input");
            var engine=shaderType.Assembly;
            var keywords=new string[0];
            var source=New(engine.GetType(Prefix+"ShaderVariant",true));
            Set(source,"BlobIndex",0);
            Set(source,"Keywords",keywords);
            Set(source,"VertexSource",vertex);
            Set(source,"FragmentSource",fragment);
            Set(source,"ChannelMask",channelMask);
            var programs=New(engine.GetType(Prefix+"ShaderPrograms",true),null,15u,null);
            ((IDictionary)Field(programs,"variants").GetValue(programs)).Add(0,source);
            var index=New(engine.GetType(Prefix+"ProgramVariant",true),0,keywords,-1);
            var pass=New(engine.GetType(Prefix+"ShaderPass",true));
            Set(pass,"Name","BASE");
            Set(pass,"Type",0);
            Set(pass,"UseName","");
            Set(pass,"ShaderName",name);
            Set(pass,"KeywordNames",keywords);
            Set(pass,"Tags",new Dictionary<string,string>());
            Set(pass,"Variants",Only(index));
            Set(pass,"Data",new State(Field(pass,"Data").FieldType).Pass(alpha));
            var sub=New(engine.GetType(Prefix+"SubShader",true));
            Set(sub,"Passes",Only(pass));
            Set(sub,"Tags",new Dictionary<string,string>{{"Queue","Transparent"},{"RenderType","Transparent"}});
            var native=New(engine.GetType(Prefix+"ShaderNative",true));
            Set(native,"Name",name);
            Set(native,"ShaderName",name);
            Set(native,"SubShaders",Only(sub));
            Set(native,"Platforms",new uint[]{15u});
            Set(native,"HasOpenGLCorePrograms",true);
            Set(native,"programs",programs);
            Set(native,"programsLoaded",true);
            var construct=shaderType.BaseType.GetMethod("ConstructBound",Any);
            return construct.MakeGenericMethod(shaderType).Invoke(null,new object[]{shaderType,native});
        }
    }
}
