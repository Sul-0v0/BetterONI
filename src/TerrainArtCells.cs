using System;
using System.Collections.Generic;

namespace OxygenOptional {
    // One bit for each cardinal neighbour (N,E,S,W). A corner only
    // contributes if both bordering sides join the current drawing.
    internal sealed class TerrainArtCells {
        internal const int Pitch=72, Guard=4, Side=64, Slots=21;
        internal struct Stamp {
            internal int x,y,slot;
            internal byte tone; // 0 planned, 1 valid cursor, 2 invalid cursor
            internal byte trim; // Two endpoints per exposed side, clockwise from NW.
        }
        static readonly int[] slots=Index();
        static int[] Index() {
            int n=0;
            var table=new int[256];
            for(int mask=0;mask<256;mask++) {
                int sides=mask&15;
                int corners=sides&((sides>>1)|(sides<<3));
                if(((mask>>4)&~corners)!=0)continue;
                table[mask]=n;
                n+=mask==0?1:9;
            }
            return table;
        }
        internal static int Slot(int mask,int x,int y) {
            return mask==0?0:slots[mask]+x%3+(2-y%3)*3;
        }
        const int Shift=4;
        readonly int width,height,stride;
        readonly HashSet<int>[] buckets;
        TerrainArtCells adjacent;
        int cursor=-1;
        bool valid;
        internal int Count {get;private set;}
        internal bool Dirty {get;private set;}
        internal readonly List<Stamp> visible=new List<Stamp>();
        internal TerrainArtCells(int w,int h) {
            width=w;height=h;
            stride=((w-1)>>Shift)+1;
            buckets=new HashSet<int>[stride*(((h-1)>>Shift)+1)];
        }
        int Bucket(int x,int y){return (x>>Shift)+(y>>Shift)*stride;}
        // Only same-material neighbours can open an outline. The other layer
        // participates in margin trimming and invalidation, never stamp selection.
        internal void Join(TerrainArtCells other) {
            if(other==null || other==this || width!=other.width || height!=other.height)
                throw new ArgumentException("Incompatible terrain grids");
            adjacent=other;
            other.adjacent=this;
            Invalidate();
        }
        void Invalidate() {
            Dirty=true;
            if(adjacent!=null)adjacent.Dirty=true;
        }
        internal bool Add(int cell) {
            int key=Bucket(cell%width,cell/width);
            var bucket=buckets[key];
            if(bucket==null)buckets[key]=bucket=new HashSet<int>();
            if(!bucket.Add(cell))return false;
            Count++; Invalidate();
            return true;
        }
        internal void Remove(int cell) {
            int key=Bucket(cell%width,cell/width);
            var bucket=buckets[key];
            if(bucket==null || !bucket.Remove(cell))return;
            if(bucket.Count==0)buckets[key]=null;
            Count--; Invalidate();
        }
        internal void Cursor(int cell,bool allowed) {
            if(cursor==cell && valid==allowed)return;
            bool affectsOutline=(valid && cursor>=0) || (allowed && cell>=0);
            cursor=cell;valid=allowed;
            if(affectsOutline)Invalidate();
            else Dirty=true;
        }
        bool Contains(int cell,int key) {
            if(valid && cursor==cell)return true;
            var bucket=buckets[key];
            return bucket!=null && bucket.Contains(cell);
        }
        bool Present(int x,int y,int world,byte[] worlds) {
            if((uint)x>=(uint)width || (uint)y>=(uint)height)return false;
            int cell=y*width+x;
            if(worlds!=null && worlds[cell]!=world)return false;
            return Contains(cell,Bucket(x,y));
        }
        internal int Mask(int x,int y,int world=0,byte[] worlds=null) {
            int bits=0;
            if(Present(x,y+1,world,worlds))bits|=1;
            if(Present(x+1,y,world,worlds))bits|=2;
            if(Present(x,y-1,world,worlds))bits|=4;
            if(Present(x-1,y,world,worlds))bits|=8;
            if((bits&3)==3 && Present(x+1,y+1,world,worlds))bits|=16;
            if((bits&6)==6 && Present(x+1,y-1,world,worlds))bits|=32;
            if((bits&12)==12 && Present(x-1,y-1,world,worlds))bits|=64;
            if((bits&9)==9 && Present(x-1,y+1,world,worlds))bits|=128;
            return bits;
        }
        // The two cells meeting along a straight contour must sample the same
        // endpoint. Keep inside corners fixed and ignore isolated diagonals.
        bool TrimEnd(int x,int y,bool facing,int world,byte[] worlds) {
            return !Present(x,y,world,worlds) && (facing || adjacent.Present(x,y,world,worlds));
        }
        int Edge(int x,int y,int dx,int dy,bool previous,bool next,int world,byte[] worlds) {
            x+=dx; y+=dy;
            bool facing=adjacent.Present(x,y,world,worlds);
            bool a=previous?TrimEnd(x-dy,y+dx,facing,world,worlds):facing;
            bool b=next?TrimEnd(x+dy,y-dx,facing,world,worlds):facing;
            return (a?1:0)|(b?2:0);
        }
        byte Trim(int x,int y,int mask,int world,byte[] worlds) {
            if(adjacent==null || (adjacent.Count==0 && !adjacent.valid))return 0;
            bool n=(mask&1)!=0,e=(mask&2)!=0,s=(mask&4)!=0,w=(mask&8)!=0;
            int bits=0;
            if(!n)bits|=Edge(x,y,0,1,w,e,world,worlds);
            if(!e)bits|=Edge(x,y,1,0,n,s,world,worlds)<<2;
            if(!s)bits|=Edge(x,y,0,-1,e,w,world,worlds)<<4;
            if(!w)bits|=Edge(x,y,-1,0,s,n,world,worlds)<<6;
            return (byte)bits;
        }
        void Emit(int cell,byte tone,int world,byte[] worlds) {
            int x=cell%width,y=cell/width;
            int mask=tone==2?0:Mask(x,y,world,worlds);
            visible.Add(new Stamp {x=x,y=y,tone=tone,slot=Slot(mask,x,y),
                trim=tone==2?(byte)0:Trim(x,y,mask,world,worlds)});
        }
        // Bounds are inclusive chunk coordinates, never the full colony.
        internal void Collect(int left,int bottom,int right,int top,int world,byte[] worlds) {
            visible.Clear();
            for(int cy=bottom;cy<=top;cy++) for(int cx=left;cx<=right;cx++) {
                var bucket=buckets[cx+cy*stride];
                if(bucket==null)continue;
                foreach(int cell in bucket)if(cell!=cursor && worlds[cell]==world)Emit(cell,0,world,worlds);
            }
            if(cursor>=0 && worlds[cursor]==world) {
                int cx=(cursor%width)>>Shift,cy=(cursor/width)>>Shift;
                if(cx>=left && cx<=right && cy>=bottom && cy<=top)
                    Emit(cursor,valid?(byte)1:(byte)2,world,worlds);
            }
            Dirty=false;
        }
    }
}
