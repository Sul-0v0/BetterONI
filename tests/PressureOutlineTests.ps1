#requires -Version 7.4
$ErrorActionPreference='Stop'
# The hatch must cover each marked cell once, including holes, isolated cells
# and runs cut off by the viewport. Exercise the renderer's real span builder.
$source=Get-Content -LiteralPath "$PSScriptRoot/../src/ColonyOverlaysOutline.cs" -Raw
Add-Type -TypeDefinition ($source + @'
namespace OxygenOptional {
    public static class PressureOutlineTests {
        public static int Run() {
            var coverage=new GasCoverage();
            int count=0;
            for(int w=4;w>=1;w--) for(int h=4;h>=1;h--) for(int origin=0;origin<16;origin++) {
                int x0=(origin%4)*77,y0=(origin/4)*61;
                coverage.SetArea(x0,y0,w,h);
                for(int mask=0;mask<1<<(w*h);mask++) {
                    for(int i=0;i<w*h;i++) coverage.cells[i]=(mask&(1<<i))!=0;
                    coverage.Collect();
                    int actual=0;
                    foreach(var run in coverage.spans) {
                        int x=run.x-x0,y=run.y-y0,r=run.right-x0;
                        if(x<0 || y<0 || r>w || y>=h || r<=x) throw new Exception("Bad span");
                        if(x>0 && coverage.cells[y*w+x-1] || r<w && coverage.cells[y*w+r])
                            throw new Exception("Unmerged neighbors");
                        for(int i=x;i<r;i++) {
                            int bit=1<<(y*w+i);
                            if((actual&bit)!=0) throw new Exception("Duplicate cell");
                            actual|=bit;
                        }
                    }
                    if(actual!=mask) throw new Exception("Wrong coverage "+w+"x"+h+" offset "+origin+" mask "+mask);
                    count++;
                }
            }
            coverage.SetArea(0,0,256,256);
            for(int i=0;i<65536;i++) coverage.cells[i]=((i+i/256)%2)==0;
            coverage.Collect();
            if(coverage.spans.Count!=32768) throw new Exception("Large checkerboard");
            coverage.SetArea(100,99,78,47);
            coverage.Collect();
            if(coverage.spans.Count!=0) throw new Exception("Stale cells after zoom");
            return count;
        }
    }
}
'@)
$count=[OxygenOptional.PressureOutlineTests]::Run()
"PASS $count binary gas grids, all sizes up to 4x4 and 16 origins; large checkerboard and buffer reuse"
