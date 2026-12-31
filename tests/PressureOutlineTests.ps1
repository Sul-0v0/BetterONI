#requires -Version 7.4
$ErrorActionPreference='Stop'
# Each marked cell gets one tile. Only the exposed sides should have dashes,
# including the edges of holes, isolated cells and the viewport.
$source=Get-Content -LiteralPath "$PSScriptRoot/../src/ColonyOverlaysOutline.cs" -Raw
Add-Type -TypeDefinition ($source + @'
namespace OxygenOptional {
    public static class PressureOutlineTests {
        // Build an independent reference by erasing both sides of every
        // shared edge. -1 is empty, 0 is a filled cell with no exposed side.
        static int Verify(GasCoverage coverage,int x0,int y0,int w,int h,int[] expected,bool[] seen) {
            Array.Clear(seen,0,w*h);
            for(int i=0;i<w*h;i++) {
                if(!coverage.cells[i]) { expected[i]=-1; continue; }
                expected[i]=15;
                if(i%w!=0 && expected[i-1]>=0) {
                    expected[i]&=~1;
                    expected[i-1]&=~2;
                }
                if(i>=w && expected[i-w]>=0) {
                    expected[i]&=~4;
                    expected[i-w]&=~8;
                }
            }
            coverage.Collect();
            int rectangles=0;
            for(int edges=0;edges<16;edges++) {
                foreach(var run in coverage.spans[edges]) {
                    rectangles++;
                    int x=run.x-x0,y=run.y-y0,r=run.right-x0,t=run.top-y0;
                    if(x<0 || y<0 || r>w || t>h || r<=x || t<=y) throw new Exception("Bad rectangle");
                    for(int row=y;row<t;row++) {
                        if((x>0 && expected[row*w+x-1]==edges) || (r<w && expected[row*w+r]==edges))
                            throw new Exception("Unmerged neighbors with identical edges");
                        for(int i=row*w+x;i<row*w+r;i++) {
                            if(seen[i]) throw new Exception("Duplicate cell");
                            if(expected[i]!=edges) throw new Exception("Cell "+i+" expected edges "+expected[i]+" got "+edges);
                            seen[i]=true;
                        }
                    }
                    if(t<h && (x==0 || expected[t*w+x-1]!=edges) && (r==w || expected[t*w+r]!=edges)) {
                        int end=x;
                        while(end<r && expected[t*w+end]==edges) end++;
                        if(end==r) throw new Exception("Unmerged matching runs");
                    }
                }
            }
            for(int i=0;i<w*h;i++) if(seen[i]!=(expected[i]>=0))
                throw new Exception("Wrong coverage at cell "+i);
            if(coverage.Empty!=(rectangles==0)) throw new Exception("Incorrect empty flag");
            return rectangles;
        }
        public static int Run() {
            var coverage=new GasCoverage();
            if(coverage.spans.Length!=16) throw new Exception("Expected all 16 edge masks");
            var expected=new int[65536];
            var seen=new bool[65536];
            int count=0;
            for(int w=4;w>=1;w--) for(int h=4;h>=1;h--) for(int origin=0;origin<16;origin++) {
                int x0=(origin%4)*77,y0=(origin/4)*61;
                coverage.SetArea(x0,y0,w,h);
                for(int mask=0;mask<1<<(w*h);mask++) {
                    for(int i=0;i<w*h;i++) coverage.cells[i]=(mask&(1<<i))!=0;
                    try { Verify(coverage,x0,y0,w,h,expected,seen); }
                    catch(Exception ex) {
                        throw new Exception(w+"x"+h+" offset "+origin+" mask "+mask+": "+ex.Message,ex);
                    }
                    count++;
                }
            }
            coverage.SetArea(0,0,256,256);
            for(int i=0;i<65536;i++) coverage.cells[i]=((i+i/256)%2)==0;
            if(Verify(coverage,0,0,256,256,expected,seen)!=32768 || coverage.spans[15].Count!=32768)
                throw new Exception("Large checkerboard");
            Array.Fill(coverage.cells,true,0,65536);
            if(Verify(coverage,0,0,256,256,expected,seen)!=9 || coverage.spans[0].Count!=1)
                throw new Exception("Full grid");
            coverage.SetArea(100,99,78,47);
            if(Verify(coverage,100,99,78,47,expected,seen)!=0) throw new Exception("Stale cells after zoom");
            return count;
        }
    }
}
'@)
$count=[OxygenOptional.PressureOutlineTests]::Run()
if($count -ne 1199264) { throw "Unexpected grid count $count" }
"PASS $count binary gas grids, all sizes up to 4x4 and 16 origins, exposed sides only, maximal equal-mask runs, checkerboard, full grid, buffer reuse"
