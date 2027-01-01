using System;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace OxygenOptional {
    // Only the open guide owns a player. Each recorded frame is a set of RGB
    // spans over a fixed scene, so time-based seeking never replays missed frames.
    internal sealed class BloomPreview : MonoBehaviour {
        const int Width=864,Height=360,Size=Width*Height*3;
        Texture2D texture;
        byte[] data,pixels;
        int[] offsets;
        float started,framesPerSecond;
        int current=-1;

        internal Texture2D Open(string key) {
            try {
                using(var stream=typeof(BloomPreview).Assembly.GetManifestResourceStream("OxygenOptional.Guide"+key+".bytes")){
                    if(stream==null)throw new FileNotFoundException(key);
                    int size=new BinaryReader(stream).ReadInt32();
                    if(size<8+Size || size>16*1024*1024)throw new InvalidDataException(key);
                    using(var decoder=new DeflateStream(stream,CompressionMode.Decompress)){
                        data=new byte[size];
                        for(int pos=0;pos<size;){
                            int n=decoder.Read(data,pos,size-pos);
                            if(n==0)throw new EndOfStreamException(key);
                            pos+=n;
                        }
                    }
                }
                int frames=BitConverter.ToInt32(data,4);
                if(BitConverter.ToInt32(data,0)!=0x31464f4f || (frames!=40 && frames!=120))
                    throw new InvalidDataException(key);
                offsets=new int[frames];
                int at=8+Size;
                for(int i=0;i<frames;i++){
                    int len=BitConverter.ToInt32(data,at);
                    at+=4;
                    if(len<0 || len>data.Length-at)throw new InvalidDataException(key);
                    offsets[i]=at;
                    int stop=at+len;
                    while(at<stop){
                        int dst=BitConverter.ToInt32(data,at),n=BitConverter.ToUInt16(data,at+4);
                        at+=6;
                        if(n==0 || n>stop-at || dst<0 || dst>Size-n)throw new InvalidDataException(key);
                        at+=n;
                    }
                }
                if(at!=data.Length)throw new InvalidDataException(key);
                pixels=new byte[Size];
                texture=new Texture2D(Width,Height,TextureFormat.RGB24,false);
                texture.name="Guide"+key;
                texture.wrapMode=TextureWrapMode.Clamp;
                // The original capture has one image per KAnim frame.
                framesPerSecond=key=="Bloom3"?27f:30f;
                started=Time.unscaledTime;
                Draw(8);
                return texture;
            } catch(Exception e) {
                enabled=false;
                Debug.LogWarning("[OxygenOptional] "+key+" preview: "+e.Message);
                Destroy(this);
                return null;
            }
        }

        void Update() {
            int frame=(8+Mathf.FloorToInt((Time.unscaledTime-started)*framesPerSecond))%offsets.Length;
            if(frame!=current)Draw(frame);
        }
        void Draw(int frame) {
            Buffer.BlockCopy(data,8,pixels,0,Size);
            int pos=offsets[frame],end=pos+BitConverter.ToInt32(data,pos-4);
            while(pos<end){
                int dst=BitConverter.ToInt32(data,pos),n=BitConverter.ToUInt16(data,pos+4);
                Buffer.BlockCopy(data,pos+6,pixels,dst,n);
                pos+=6+n;
            }
            texture.LoadRawTextureData(pixels);
            texture.Apply(false,false);
            current=frame;
        }
        void OnDestroy() {
            if(texture!=null)Destroy(texture);
            data=pixels=null;
            offsets=null;
        }
    }
}
