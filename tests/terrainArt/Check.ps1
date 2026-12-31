$ErrorActionPreference='Stop'
$source=[IO.File]::ReadAllText((Join-Path $PSScriptRoot '../../src/TerrainArtCells.cs'))
Add-Type -Language CSharp -TypeDefinition ($source+@'
namespace OxygenOptional {
    public static class TerrainArtTest {
        static void Require(bool value,string detail) {
            if(!value)throw new InvalidOperationException(detail);
        }
        // Independent neighbourhood oracle. The first row is at the bottom in Grid.
        static int Mask(int occupied,int x,int y) {
            Func<int,int,bool> has=(u,v)=>(uint)u<3 && (uint)v<3 && (occupied&(1<<(u+3*v)))!=0;
            int result=0;
            int[] dx={0,1,0,-1},dy={1,0,-1,0};
            for(int i=0;i<4;i++) {
                int j=(i+1)%4;
                if(!has(x+dx[i],y+dy[i]))continue;
                result|=1<<i;
                if(has(x+dx[j],y+dy[j]) && has(x+dx[i]+dx[j],y+dy[i]+dy[j]))result|=16<<i;
            }
            return result;
        }
        public static string Run() {
            var masks=new SortedSet<int>();
            int stamps=0;
            for(int n=0;n<512;n++) {
                var grid=new TerrainArtCells(3,3);
                int expected=0;
                for(int i=0;i<9;i++)if((n&(1<<i))!=0) {
                    Require(grid.Add(i) && !grid.Add(i),"duplicate plan");
                    expected++;
                }
                grid.Collect(0,0,0,0,0,new byte[9]);
                Require(grid.visible.Count==expected && !grid.Dirty,"stale plan");
                foreach(var s in grid.visible) {
                    int value=Mask(n,s.x,s.y);
                    Require(s.tone==0 && grid.Mask(s.x,s.y)==value,"outline edges");
                    masks.Add(value);stamps++;
                }
            }
            Require(masks.Count==47,"normalised masks");
            int slot=0;
            foreach(int mask in masks)for(int y=2;y>=0;y--)for(int x=0;x<3;x++) {
                Require(TerrainArtCells.Slot(mask,x,y)==(mask==0?0:slot),"atlas ordering");
                if(mask!=0 || (x==0 && y==2))slot++;
            }
            Require(slot==415,"atlas size");
            var g=new TerrainArtCells(256,128);
            var worlds=new byte[256*128];
            int a=15*256+15,b=a+1;
            g.Add(a);g.Cursor(b,true);
            g.Collect(0,0,1,0,0,worlds);
            Require(g.visible.Count==2 && g.visible[1].tone==1 && g.Mask(15,15)==2,"cursor joins across chunk");
            for(int i=0;i<10000;i++)g.Cursor(b,true);
            Require(!g.Dirty,"static cursor invalidated");
            g.Collect(0,0,0,0,0,worlds);
            Require(g.visible.Count==1 && g.visible[0].slot!=0,"offscreen cursor");
            worlds[b]=1;
            g.Collect(0,0,1,0,0,worlds);
            Require(g.visible.Count==1 && g.visible[0].slot==0,"joined inactive world");
            worlds[b]=0;
            g.Cursor(b,false);
            Require(g.Dirty && g.Mask(15,15)==0,"illegal cursor connected");
            g.Collect(0,0,1,0,0,worlds);
            Require(g.visible[1].tone==2 && g.visible[1].slot==0,"illegal cursor stamp");
            g.Add(b);g.Cursor(-1,false);
            g.Collect(0,0,0,0,0,worlds);
            Require(g.visible.Count==1 && g.Mask(15,15)==2,"clipped neighbour");
            g.Remove(a);g.Remove(b);
            Require(g.Count==0 && g.Dirty,"clear plans");
            for(int i=0;i<worlds.Length;i++){
                worlds[i]=(byte)(i>>14);
                g.Add(i);
            }
            g.Collect(0,0,15,7,1,worlds);
            Require(g.visible.Count==16384,"large visible region");
            foreach(var s in g.visible)Require(s.y>=64,"inactive world");
            g.Collect(1,1,1,1,0,worlds);
            Require(g.visible.Count==256,"chunk culling");
            return "PASS 512 layouts, "+stamps+" planned cells, 47 masks, "+slot+" stamps, cursor and culling";
        }
    }
}
'@)
[OxygenOptional.TerrainArtTest]::Run()
