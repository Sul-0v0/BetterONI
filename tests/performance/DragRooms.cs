using System;
using System.Diagnostics;
using OxygenOptional;
using F=Grid.BuildFlags;

static class Grid {
    [Flags] public enum BuildFlags : byte {
        Solid=1, Foundation=2, Door=4, DupePassable=8, DupeImpassable=16,
        CritterImpassable=32, FakeFloor=192, Any=255
    }
    public static int WidthInCells,CellCount;
    public static byte[] WorldIdx,Visible;
    public static BuildFlags[] BuildMasks;

    public static void Create(int width,int height) {
        WidthInCells=width;
        CellCount=width*height;
        WorldIdx=new byte[CellCount];
        Visible=new byte[CellCount];
        Array.Fill(Visible,(byte)255);
        BuildMasks=new BuildFlags[CellCount];
        PropertyTextures.IsFogOfWarEnabled=true;
    }
}
static class PropertyTextures { public static bool IsFogOfWarEnabled; }

public static class Tests {
    static DragRoomCount count;
    static int checkedBoxes;
    static void Expect(int available,int unknown,string context) {
        if(count.Available!=available || count.Unknown!=unknown)
            throw new InvalidOperationException($"{context}: expected {available} available, {unknown} hidden, "+
                $"got {count.Available} available, {count.Unknown} hidden");
    }

    // Deliberately use a full scan and separate bit tests, independent of the
    // production code's clipping, cache, bit mask and strip arithmetic.
    static void Compare(int x,int y,int w,int h,int world,float time,bool paused) {
        int width=Grid.WidthInCells,height=Grid.CellCount/width;
        int available=0,unknown=0;
        for(int row=y;row<y+h;row++) {
            if(row<0 || row>=height) continue;
            for(int col=x;col<x+w;col++) {
                if(col<0 || col>=width) continue;
                int cell=row*width+col;
                if(Grid.WorldIdx[cell]!=world) continue;
                if(PropertyTextures.IsFogOfWarEnabled && Grid.Visible[cell]==0) { unknown++; continue; }
                var mask=Grid.BuildMasks[cell];
                if((mask&F.Door)==0 && (mask&F.Solid)==0 && (mask&F.Foundation)==0) available++;
            }
        }
        count.Update(x,y,w,h,world,time,paused);
        if(count.Available!=available || count.Unknown!=unknown)
            Expect(available,unknown,$"box {checkedBoxes} ({x},{y}) {w}x{h}, world {world}, t={time}, paused={paused}");
        checkedBoxes++;
    }
    static void Examples() {
        Grid.Create(16,2);
        count=default;
        // A plan has no completed foundation. Its underlying cell still counts
        // as solid if it is unmined. Ladders and equipment are not boundaries.
        F[] row={
            0, F.Door, F.Door|F.Foundation|F.Solid, F.Solid|F.Foundation,
            F.Foundation, F.Foundation|F.DupePassable, F.Solid, 0,
            F.Solid, F.DupePassable, F.CritterImpassable, F.FakeFloor,
            0, F.Solid, 0, 0
        };
        row.CopyTo(Grid.BuildMasks,0);
        Grid.Visible[0]=1;
        Grid.Visible[12]=Grid.Visible[13]=0;
        Grid.WorldIdx[14]=1;
        Grid.WorldIdx[15]=255;
        Compare(0,0,16,1,0,0,true);
        Expect(5,2,"open/closed doors, tiles, plans, devices, fog");
        Compare(0,0,16,1,1,0,true);
        Expect(1,0,"other world");
        Compare(0,0,16,1,0,0,true);
        PropertyTextures.IsFogOfWarEnabled=false;
        Compare(0,0,16,1,0,1,false);
        Expect(6,0,"fog disabled");
        for(int x=0;x<16;x++) Compare(x,0,1,1,0,1,true);
        Compare(-3,-1,7,4,0,1,true);
        Compare(14,0,6,2,0,1,true);
        Compare(16,0,12,1,0,1,true);
        Compare(1,-3,12,2,0,1,true);
        Compare(0,2,16,2,0,1,true);
        count.Reset();
        Expect(0,0,"reset");

        Grid.Create(256,1);
        for(int i=0;i<256;i++) Grid.BuildMasks[i]=(F)i;
        Compare(0,0,256,1,0,1,true);
        Expect(32,0,"all build flag combinations");
    }
    static void Changes() {
        Grid.Create(200,100);
        count.Reset();
        Compare(0,0,200,100,0,0,true);
        Grid.BuildMasks[2500]=F.Door;
        Grid.Visible[113]=0;
        count.Update(0,0,200,100,0,2,true);
        Expect(20000,0,"paused stationary cache");
        Compare(0,0,200,100,0,2.25f,false);
        Expect(19998,1,"resume refresh");
        Grid.BuildMasks[2500]=0;
        Grid.Visible[113]=255;
        count.Update(0,0,200,100,0,2.3f,false);
        Expect(19998,1,"reuse recent frame");
        Compare(0,0,200,100,0,2.46f,false);
        Expect(20000,0,"running refresh");
        Grid.BuildMasks[2500]=F.Foundation;
        for(int i=1;i<16;i++) count.Update(0,0,200-i,100,0,2.46f+i/60f,false);
        Compare(0,0,184,100,0,2.73f,false);
        Expect(18399,0,"moving box refresh");
        count.Reset();
        Grid.BuildMasks[2500]=0;
        Compare(0,0,184,100,0,2.73f,true);
    }
    static void Invalidations() {
        Grid.Create(12,4);
        count.Reset();
        Grid.Visible[3]=0;
        Grid.BuildMasks[4]=F.Foundation;
        void Read()=>count.Update(0,0,12,4,0,1,true);
        Read(); Expect(46,1,"initial grid");
        PropertyTextures.IsFogOfWarEnabled=false;
        var visible=Grid.Visible; Grid.Visible=null;
        Read(); Expect(47,0,"fog immediately disabled while paused");
        PropertyTextures.IsFogOfWarEnabled=true;
        Read(); Expect(0,0,"missing visible array");
        Grid.Visible=visible;
        Read(); Expect(46,1,"visible array restored");
        var masks=Grid.BuildMasks; Grid.BuildMasks=null;
        Read(); Expect(0,0,"missing build masks");
        Grid.BuildMasks=masks;
        Read(); Expect(46,1,"build masks restored");
        var worlds=Grid.WorldIdx; Grid.WorldIdx=null;
        Read(); Expect(0,0,"missing worlds");
        Grid.WorldIdx=worlds;
        Read(); Expect(46,1,"worlds restored");
        Grid.WidthInCells=0;
        Read(); Expect(0,0,"uninitialized grid");
        Grid.WidthInCells=12;
        Compare(0,0,12,4,0,1,true);
        Compare(0,0,0,4,0,1,true);
        Compare(0,0,12,4,0,1,true);
        Compare(0,0,12,0,0,1,true);
        Compare(0,0,12,4,0,1,true);
        // Keep the rectangle, world and time identical but replace the row stride.
        Grid.Create(16,4);
        Compare(0,0,12,4,0,1,true);
        Expect(48,0,"changed grid pitch");
        Compare(0,0,12,4,0,2,false);
        Grid.BuildMasks[0]=F.Door;
        count.Update(0,0,12,4,0,2.199f,false);
        Expect(48,0,"before refresh deadline");
        Compare(0,0,12,4,0,2.2f,false);
        Expect(47,0,"refresh at deadline");
        Grid.BuildMasks[1]=F.Foundation;
        Compare(0,0,11,4,0,2.21f,false);
        Expect(42,0,"sim changed inside moving selection");
        Grid.BuildMasks[0]=0;
        Compare(0,0,11,4,0,2.22f,true);
        Expect(43,0,"pause immediately refreshes the box");
    }
    static void Randomized() {
        const int width=256,height=192;
        Grid.Create(width,height);
        count.Reset();
        var random=new Random(766861);
        for(int cell=0;cell<Grid.CellCount;cell++) {
            int x=cell%width;
            Grid.WorldIdx[cell]=(byte)(x<172 ? 0 : x>175 ? 1 : 255);
            Grid.Visible[cell]=(byte)(random.Next(5)==0 ? 0 : random.Next(1,256));
            Grid.BuildMasks[cell]=(F)(random.Next(4)==0 ? random.Next(256) : random.Next(32)*8);
        }
        for(int run=0;run<128;run++) {
            int x=random.Next(-20,50),y=random.Next(-30,30);
            int w=random.Next(132,300),h=random.Next(90,210);
            bool paused=run%2==0;
            PropertyTextures.IsFogOfWarEnabled=run%3!=0;
            for(int i=0;i<32;i++) {
                x+=random.Next(-4,5); y+=random.Next(-4,5);
                w+=random.Next(-3,4); h+=random.Next(-2,3);
                int world=run%5==0 ? 1 : 0;
                int step=run*32+i;
                // Interleave small drags, horizontal and vertical lines, large
                // overlapping rectangles, complete jumps, and world switches.
                if(i==28) Compare(x,y,1,h,world,step/60f,paused);
                else if(i==29) Compare(x,y,w,1,world,step/60f,paused);
                else if(i==30) Compare(width-8,height-9,8,9,world,step/60f,paused);
                else if(i==31) Compare(0,0,width,height,1-world,step/60f,paused);
                else Compare(x,y,w,h,world,step/60f,paused);
            }
        }
    }
    static string Performance() {
        const int w=512,h=768,iterations=8192;
        Grid.Create(w,h);
        for(int cell=0;cell<Grid.CellCount;cell++) {
            if(cell%11==0) Grid.Visible[cell]=0;
            if(cell%7==0) Grid.BuildMasks[cell]=F.Door;
        }
        count.Reset();
        Compare(0,0,w,h,0,0,true);
        int full=count.Available;
        Compare(0,0,w-1,h,0,0,true);
        int smaller=count.Available;
        for(int i=0;i<256;i++) count.Update(0,0,w-i%2,h,0,1,true);
        long sum=0;
        long t0=Stopwatch.GetTimestamp(),bytes=GC.GetAllocatedBytesForCurrentThread();
        for(int i=0;i<32;i++) {
            count.Reset();
            count.Update(0,0,w,h,0,1,true);
            sum+=count.Available;
        }
        long t1=Stopwatch.GetTimestamp();
        for(int i=0;i<iterations;i++) {
            count.Update(0,0,w-i%2,h,0,1,true);
            sum+=count.Available;
        }
        long t2=Stopwatch.GetTimestamp();
        for(int i=0;i<iterations;i++) {
            count.Update(0,0,w-1,h,0,i+2,true);
            sum+=count.Available;
        }
        long elapsed=Stopwatch.GetTimestamp(),allocated=GC.GetAllocatedBytesForCurrentThread()-bytes;
        if(sum!=32L*full+iterations/2L*(full+smaller)+iterations*(long)smaller)
            throw new Exception("Large rectangle checksum mismatch");
        if(allocated!=0) throw new Exception($"Room count allocated {allocated} managed bytes");
        double us=1e6/Stopwatch.Frequency;
        return $"{w}x{h} full {(t1-t0)*us/32:F2} us, paused one-column change {(t2-t1)*us/iterations:F2} us, "+
            $"stationary {(elapsed-t2)*us/iterations:F3} us per update, zero managed bytes (offline)";
    }
    public static string Run() {
        checkedBoxes=0;
        Examples();
        Changes();
        Invalidations();
        Randomized();
        string perf=Performance();
        return $"PASS {checkedBoxes} room-area comparisons, door/tile/plan/visibility cases and refresh checks. "+perf;
    }
}
