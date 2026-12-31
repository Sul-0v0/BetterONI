using System;

namespace OxygenOptional {
    // Count the selected part of the world. A probed room can extend beyond
    // the box, and a single box can contain more than one enclosed room.
    internal struct DragRoomCount {
        // RoomProber.IsCavityBoundary checks these three flags, even for open
        // doors and permeable tiles. Equipment and blueprints aren't walls.
        const Grid.BuildFlags Walls=Grid.BuildFlags.Solid|Grid.BuildFlags.Foundation|Grid.BuildFlags.Door;
        internal int Available,Unknown;
        int left,bottom,right,top,world,stride;
        bool valid,fog,wasPaused;
        float refresh;

        internal void Reset() { this=default(DragRoomCount); }

        internal void Update(int x,int y,int width,int height,int worldId,float now,bool paused) {
            int pitch=Grid.WidthInCells;
            bool hidden=PropertyTextures.IsFogOfWarEnabled;
            if(pitch<=0 || Grid.CellCount<=0 || width<=0 || height<=0 ||
               Grid.BuildMasks==null || Grid.WorldIdx==null || (hidden && Grid.Visible==null)) { Reset(); return; }
            // Half-open ranges; clamp each coordinate before linear indexing.
            int l=Math.Max(0,x), b=Math.Max(0,y);
            int r=Math.Min(pitch,x+width), t=Math.Min(Grid.CellCount/pitch,y+height);
            if(r<=l || t<=b) { Reset(); return; }
            bool reusable=valid && pitch==stride && worldId==world && fog==hidden && wasPaused==paused;
            bool same=reusable && l==left && r==right && b==bottom && t==top;
            if(same && (paused || now<refresh)) return;
            stride=pitch; world=worldId; fog=hidden; wasPaused=paused;
            int a=Math.Max(l,left),z=Math.Min(r,right),c=Math.Max(b,bottom),d=Math.Min(t,top);
            // Reuse a stationary paused grid. The two non-overlapping fringes
            // cost less than a full recount only for sufficiently similar boxes.
            if(reusable && paused && a<z && c<d &&
               2L*(z-a)*(d-c)>(long)(right-left)*(top-bottom)) {
                Fringe(left,bottom,right,top,a,c,z,d,-1);
                Fringe(l,b,r,t,a,c,z,d,1);
            } else {
                Available=Unknown=0;
                Read(l,b,r,t,1);
            }
            left=l; bottom=b; right=r; top=t;
            valid=true;
            refresh=now+.2f;
        }
        void Fringe(int l,int b,int r,int t,int x0,int y0,int x1,int y1,int sign) {
            if(b<y0) Read(l,b,r,y0,sign);
            if(y1<t) Read(l,y1,r,t,sign);
            if(l<x0) Read(l,y0,x0,y1,sign);
            if(x1<r) Read(x1,y0,r,y1,sign);
        }
        void Read(int l,int b,int r,int t,int sign) {
            var ids=Grid.WorldIdx;
            var masks=Grid.BuildMasks;
            var visible=Grid.Visible;
            int free=0,unseen=0;
            for(int y=b;y<t;y++) {
                int last=y*stride+r;
                for(int i=y*stride+l;i<last;i++) {
                    if(ids[i]!=world) continue;
                    if(fog && visible[i]==0) { unseen++; continue; }
                    if((masks[i]&Walls)==0) free++;
                }
            }
            Available+=sign*free;
            Unknown+=sign*unseen;
        }
    }
}
