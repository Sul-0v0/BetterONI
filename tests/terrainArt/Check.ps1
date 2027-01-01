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
        static int Bit(int x,int y) {
            return (uint)x<3 && (uint)y<3 ? 1<<(x+3*y) : 0;
        }
        static int Trim(int own,int other,int x,int y) {
            // Each endpoint belongs to one or two same-material cells. It moves
            // only if their exposed edges touch another material and no own cell.
            int[] dx={0,1,0,-1},dy={1,0,-1,0};
            int expected=0;
            for(int end=0;end<8;end++) {
                int side=end/2,along=(side+((end&1)==0?3:1))%4;
                int u=x+dx[side],v=y+dy[side];
                int across=Bit(u,v);
                if((own&Bit(x+dx[along],y+dy[along]))!=0)
                    across|=Bit(u+dx[along],v+dy[along]);
                if((across&own)==0 && (across&other)!=0)expected|=1<<end;
            }
            return expected;
        }
        static void CheckLayer(TerrainArtCells layer,int own,int other,byte[] worlds) {
            int remaining=own;
            layer.Collect(0,0,0,0,0,worlds);
            foreach(var s in layer.visible) {
                int bit=Bit(s.x,s.y);
                Require((remaining&bit)!=0 && s.tone==0,"duplicate or foreign layer stamp");
                remaining&=~bit;
                int expected=Mask(own,s.x,s.y);
                Require(layer.Mask(s.x,s.y)==expected &&
                    s.slot==TerrainArtCells.Slot(expected,s.x,s.y),"foreign plan removed an outline");
                int trim=Trim(own,other,s.x,s.y);
                if(s.trim!=trim)throw new InvalidOperationException("Trim at "+s.x+","+s.y+
                    " own="+own+" other="+other+" expected="+trim+" actual="+s.trim);
            }
            Require(remaining==0 && !layer.Dirty,"missing mixed plan or stale layer");
        }
        static void MixedLayouts() {
            // All 3^9 assignments of empty, tile and wall, including isolated diagonals.
            var worlds=new byte[9];
            for(int n=0;n<19683;n++) {
                var tile=new TerrainArtCells(3,3);
                var wall=new TerrainArtCells(3,3);
                tile.Join(wall);
                int t=0,w=0;
                for(int cell=0,k=n;cell<9;cell++,k/=3) {
                    if(k%3==1) {tile.Add(cell);t|=1<<cell;}
                    if(k%3==2) {wall.Add(cell);w|=1<<cell;}
                }
                CheckLayer(tile,t,w,worlds);
                CheckLayer(wall,w,t,worlds);
            }
        }
        static void MixedChanges() {
            var tile=new TerrainArtCells(32,32);
            var wall=new TerrainArtCells(32,32);
            tile.Join(wall);
            var worlds=new byte[32*32];
            int a=15*32+15,east=a+1,north=a+32;
            tile.Add(a);
            tile.Collect(0,0,0,0,0,worlds);
            wall.Cursor(east,true);
            Require(tile.Dirty && tile.Mask(15,15)==0,"valid wall cursor merged with tile");
            tile.Collect(0,0,0,0,0,worlds);
            wall.Collect(1,0,1,0,0,worlds);
            Require(tile.visible.Count==1 && tile.visible[0].slot==0 && tile.visible[0].trim==12 &&
                wall.visible.Count==1 && wall.visible[0].tone==1 &&
                wall.visible[0].slot==0 && wall.visible[0].trim==192,"mixed cursor across clipped chunks");
            wall.Cursor(east,true);
            Require(!tile.Dirty && !wall.Dirty,"stationary mixed cursor invalidated layers");
            wall.Cursor(east,false);
            Require(tile.Dirty && tile.Mask(15,15)==0,"illegal wall cursor connected");
            tile.Collect(0,0,0,0,0,worlds);
            wall.Collect(0,0,1,1,0,worlds);
            Require(tile.visible[0].trim==0 && wall.visible.Count==1 && wall.visible[0].tone==2 &&
                wall.visible[0].slot==0 && wall.visible[0].trim==0,"illegal mixed cursor stamp");
            wall.Cursor(-1,false);
            tile.Collect(0,0,1,1,0,worlds);
            wall.Add(east);
            Require(tile.Dirty && tile.Mask(15,15)==0,"wall addition did not refresh independent outline");
            wall.Add(north);
            wall.Collect(0,0,1,1,0,worlds);
            tile.Cursor(north+1,true);
            Require(wall.Dirty && wall.Mask(16,15)==0 && tile.Mask(15,15)==0,
                "four-chunk mixed outlines");
            tile.Collect(0,0,1,1,0,worlds);
            wall.Collect(1,0,1,0,0,worlds);
            Require(tile.visible.Count==2 && tile.visible[0].trim==15 && tile.visible[1].trim==240 &&
                wall.visible[0].trim==195,"four-chunk mixed corner");
            worlds[east]=1;
            tile.Collect(0,0,0,0,0,worlds);
            wall.Collect(1,0,1,0,1,worlds);
            Require(tile.visible[0].trim==3 && wall.visible[0].trim==0,"mixed trim across worlds");
            worlds[east]=0;
            wall.Collect(0,0,1,1,0,worlds);
            tile.Cursor(-1,false);
            Require(wall.Dirty,"departed cursor did not refresh adjacent layer");
            wall.Collect(1,0,1,0,0,worlds);
            Require(wall.visible[0].trim==192,"departed cursor left a mixed corner");
            tile.Collect(0,0,1,1,0,worlds);
            wall.Remove(east);
            Require(tile.Dirty,"wall removal did not refresh tile");
            tile.Collect(0,0,1,1,0,worlds);
            Require(tile.visible[0].trim==3,"removed wall left tile trim");
            wall.Collect(0,0,1,1,0,worlds);
            tile.Remove(a);
            Require(wall.Dirty,"tile removal did not refresh wall");
            wall.Collect(0,0,1,1,0,worlds);
            Require(wall.visible[0].trim==0,"removed tile left wall trim");
            // A vertical run crosses a chunk boundary. Only its lower half faces
            // an east wall. Both copies of their shared endpoint must still agree.
            wall.Remove(north);
            tile.Add(a);tile.Add(north);wall.Add(east);
            tile.Collect(0,0,0,1,0,worlds);
            Require(tile.visible[0].trim==12 && tile.visible[1].trim==8,"separated shared endpoint");
            tile.Cursor(north+1,true);
            tile.Collect(0,0,0,0,0,worlds);
            Require(tile.visible[0].trim==8,"same-material inside corner distorted");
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
            MixedLayouts();
            MixedChanges();
            return "PASS 512 single and 19683 mixed layouts, "+stamps+" single-layer cells, 47 masks, "+slot+" stamps, cursor and culling";
        }
    }
}
'@)
[OxygenOptional.TerrainArtTest]::Run()
